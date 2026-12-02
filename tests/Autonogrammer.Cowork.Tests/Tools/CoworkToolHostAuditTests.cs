using System.Text.Json;
using Autonogrammer.Cowork.Abstractions;
using Autonogrammer.Cowork.Tools;
using Shouldly;
using Xunit;

namespace Autonogrammer.Cowork.Tests.Tools;

/// <summary>Required-audit admission for browser effects: intent before effect, fail-closed lockout, non-browser isolation.</summary>
public sealed class CoworkToolHostAuditTests
{
    [Fact]
    public async Task BrowserCall_WritesAuditIntentBeforeEffectAndOutcomeAfter()
    {
        var order = new List<string>();
        var entries = new List<CoworkToolAuditEntry>();
        var audit = new ScriptedAudit(entry =>
        {
            order.Add("audit");
            entries.Add(entry);
        });
        var browser = new ScriptedProvider("browser", "browser_navigate", () =>
        {
            order.Add("invoke");
            return CoworkToolResult.Text("ok");
        });
        var host = Host([browser], audit);
        _ = host.BeginSession(Session());
        var result = await host.InvokeAsync("s", "browser_navigate", Object("{}"), TestContext.Current.CancellationToken);
        result.IsError.ShouldBeFalse();
        order.ShouldBe(["audit", "invoke", "audit"]);
        entries.Count.ShouldBe(2);
        entries[0].CallId.ShouldBe(entries[1].CallId);
        entries[0].ProviderId.ShouldBe("browser");
    }

    [Fact]
    public async Task AuditIntentFailure_BlocksEffectAndLocksBrowserForSession()
    {
        var audit = new ScriptedAudit(_ => { }, failOnCalls: new HashSet<int> { 1 });
        var invoked = 0;
        var browser = new ScriptedProvider("browser", "browser_navigate", () =>
        {
            invoked++;
            return CoworkToolResult.Text("ok");
        });
        var host = Host([browser], audit);
        _ = host.BeginSession(Session());
        var first = await host.InvokeAsync("s", "browser_navigate", Object("{}"), TestContext.Current.CancellationToken);
        first.IsError.ShouldBeTrue();
        Text(first).ShouldBe(CoworkToolHost.BrowserAuditUnavailable);
        invoked.ShouldBe(0);
        var second = await host.InvokeAsync("s", "browser_navigate", Object("{}"), TestContext.Current.CancellationToken);
        second.IsError.ShouldBeTrue();
        Text(second).ShouldBe(CoworkToolHost.BrowserAuditUnavailable);
        invoked.ShouldBe(0);
    }

    [Fact]
    public async Task AuditOutcomeFailure_BlocksNextBrowserCall()
    {
        var audit = new ScriptedAudit(_ => { }, failOnCalls: new HashSet<int> { 2 });
        var invoked = 0;
        var browser = new ScriptedProvider("browser", "browser_navigate", () =>
        {
            invoked++;
            return CoworkToolResult.Text("ok");
        });
        var host = Host([browser], audit);
        _ = host.BeginSession(Session());
        var first = await host.InvokeAsync("s", "browser_navigate", Object("{}"), TestContext.Current.CancellationToken);
        first.IsError.ShouldBeFalse();
        invoked.ShouldBe(1);
        var second = await host.InvokeAsync("s", "browser_navigate", Object("{}"), TestContext.Current.CancellationToken);
        second.IsError.ShouldBeTrue();
        Text(second).ShouldBe(CoworkToolHost.BrowserAuditUnavailable);
        invoked.ShouldBe(1);
    }

    [Fact]
    public async Task BrowserLockout_DoesNotAffectNonBrowserProviders()
    {
        var audit = new ScriptedAudit(_ => { }, failOnCalls: new HashSet<int> { 1 });
        var browserInvoked = 0;
        var artifactInvoked = 0;
        var browser = new ScriptedProvider("browser", "browser_navigate", () =>
        {
            browserInvoked++;
            return CoworkToolResult.Text("browser");
        });
        var artifact = new ScriptedProvider("artifact", "artifact_read", () =>
        {
            artifactInvoked++;
            return CoworkToolResult.Text("artifact");
        });
        var host = Host([browser, artifact], audit);
        _ = host.BeginSession(Session());
        var browserResult = await host.InvokeAsync("s", "browser_navigate", Object("{}"), TestContext.Current.CancellationToken);
        browserResult.IsError.ShouldBeTrue();
        browserInvoked.ShouldBe(0);
        var artifactResult = await host.InvokeAsync("s", "artifact_read", Object("{}"), TestContext.Current.CancellationToken);
        artifactResult.IsError.ShouldBeFalse();
        Text(artifactResult).ShouldBe("artifact");
        artifactInvoked.ShouldBe(1);
        var locked = await host.InvokeAsync("s", "browser_navigate", Object("{}"), TestContext.Current.CancellationToken);
        locked.IsError.ShouldBeTrue();
        browserInvoked.ShouldBe(0);
    }

    private static CoworkToolHost Host(IReadOnlyList<ICoworkToolProvider> providers, ICoworkToolAudit audit) =>
        new(providers, new AllowGate(), new AllowBroker(), new MemoryGrants(), audit);

    private static CoworkSessionContext Session() => new()
    {
        SessionId = "s",
        WorkingDirectory = "/",
        TrustedFolders = [],
        ModelReadsImages = false,
    };

    private static JsonElement Object(string json) => JsonDocument.Parse(json).RootElement;

    private static string Text(CoworkToolResult result) => ((CoworkTextBlock)result.Content[0]).Text;

    private sealed class ScriptedProvider(string providerId, string toolName, Func<CoworkToolResult> onInvoke) : ICoworkToolProvider
    {
        public string ProviderId => providerId;

        public IReadOnlyList<CoworkToolDescriptor> Describe() =>
        [
            new CoworkToolDescriptor
            {
                Name = toolName,
                ProviderId = providerId,
                Description = "Scripted",
                InputSchema = JsonDocument.Parse("{}").RootElement,
                Effect = CoworkToolEffect.ReadOnly,
                Approval = CoworkApprovalRequirement.ByPolicy,
            },
        ];

        public ValueTask<CoworkProviderState> GetStateAsync(CoworkSessionContext session, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new CoworkProviderState(CoworkProviderAvailability.Available, null));

        public ValueTask<CoworkCallPreview> PreviewAsync(CoworkSessionContext session, CoworkToolInvocation invocation, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new CoworkCallPreview("preview", "target", [], null));

        public ValueTask<CoworkToolResult> InvokeAsync(CoworkSessionContext session, CoworkToolInvocation invocation, CancellationToken cancellationToken) =>
            ValueTask.FromResult(onInvoke());

        public ValueTask EndSessionAsync(string sessionId, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private sealed class ScriptedAudit(Action<CoworkToolAuditEntry> record, IReadOnlySet<int>? failOnCalls = null) : ICoworkToolAudit
    {
        private int _calls;

        public ValueTask RecordAsync(CoworkToolAuditEntry entry, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _calls);
            if (failOnCalls is not null && failOnCalls.Contains(call))
            {
                throw new IOException("audit store unavailable");
            }

            record(entry);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class AllowGate : ICoworkPolicyGate
    {
        public ValueTask<CoworkPolicyDecision> DecideAsync(CoworkPolicyRequest request, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new CoworkPolicyDecision(CoworkPolicyOutcome.Allow, false, null));
    }

    private sealed class AllowBroker : ICoworkApprovalBroker
    {
        public ValueTask<CoworkApprovalDecision> RequestAsync(CoworkApprovalRequest request, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new CoworkApprovalDecision(CoworkApprovalOutcome.Allowed));
    }

    private sealed class MemoryGrants : ICoworkGrantStore
    {
        public ValueTask<bool> IsGrantedAsync(CoworkGrantKey key, CancellationToken cancellationToken) => ValueTask.FromResult(false);

        public ValueTask GrantAsync(CoworkGrantKey key, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask RevokeAsync(CoworkGrantKey key, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
