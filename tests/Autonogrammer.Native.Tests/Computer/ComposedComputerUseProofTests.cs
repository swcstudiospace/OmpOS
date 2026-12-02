#pragma warning disable CA2007
#pragma warning disable MA0004
using System.Text.Json;
using Autonogrammer.Cowork;
using Autonogrammer.Cowork.Abstractions;
using Autonogrammer.Harness.ComputerUse.Abstractions;
using Autonogrammer.Harness.ComputerUse.Fakes;
using Autonogrammer.Harness.ComputerUse.Policy;
using Autonogrammer.Native.Composition.ComputerUse;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Computer;

/// <summary>
/// Phase 92 composed-head proof: the head built by <see cref="ComputerUseHeadComposition.CreateAsync"/> gates
/// provider injection through the same kill coordinator its indicator Stop trips, disposing the head trips it
/// too, and a signed-out account gate admits no provider action. Only fakes drive the head: no display, no live backend.
/// </summary>
public sealed class ComposedComputerUseProofTests : IDisposable
{
    private const string SessionId = "session-1";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ag-92-proof-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task IndicatorStopTripsTheCoordinatorThatGatesProviderInjection()
    {
        var backend = new FakeComputerUseBackend();
        using var result = await CreateHeadAsync(backend, signedIn: true);
        var provider = result.Provider.ShouldNotBeNull();
        result.KillArmed.ShouldBeTrue();
        (await provider.GetStateAsync(Session(), CancellationToken.None)).Availability.ShouldBe(CoworkProviderAvailability.Available);
        PrepareSession(result);

        var before = await provider.InvokeAsync(Session(), Invocation("call-before"), CancellationToken.None);
        before.IsError.ShouldBeFalse();
        backend.InjectCount.ShouldBe(2);

        result.Indicator.ShouldNotBeNull().Stop.Execute(null);
        await WaitForTripAsync(result);

        result.KillSwitch.ShouldNotBeNull().State.ShouldBe(KillSwitchState.Tripped);
        result.KillArmed.ShouldBeFalse();
        backend.ReleaseCount.ShouldBeGreaterThanOrEqualTo(1);

        var after = await provider.InvokeAsync(Session(), Invocation("call-after"), CancellationToken.None);
        after.IsError.ShouldBeTrue();
        Text(after).ShouldBe(nameof(DenialCode.Revoked));
        backend.InjectCount.ShouldBe(2);
    }

    [Fact]
    public async Task DisposingTheHeadTripsTheCoordinatorThatGatesInjection()
    {
        var backend = new FakeComputerUseBackend();
        var result = await CreateHeadAsync(backend, signedIn: true);
        var core = result.Core.ShouldNotBeNull();
        result.KillArmed.ShouldBeTrue();
        PrepareSession(result);

        result.Dispose();

        core.KillSwitch.State.ShouldBe(KillSwitchState.Tripped);
        backend.ReleaseCount.ShouldBe(1);
        backend.InjectCount.ShouldBe(0);

        var decision = await core.Gate.AuthorizeAsync(Request(), CancellationToken.None);
        decision.ShouldBeOfType<ComputerGateDenied>().Code.ShouldBe(DenialCode.Revoked);

        result.Dispose();
        backend.ReleaseCount.ShouldBe(1);
    }

    [Fact]
    public async Task ASignedOutAccountGateAdmitsNoProviderAction()
    {
        var backend = new FakeComputerUseBackend();
        using var result = await CreateHeadAsync(backend, signedIn: false);
        var provider = result.Provider.ShouldNotBeNull();
        PrepareSession(result);

        (await provider.GetStateAsync(Session(), CancellationToken.None)).Availability.ShouldBe(CoworkProviderAvailability.Unavailable);

        var denied = await provider.InvokeAsync(Session(), Invocation("call-signed-out"), CancellationToken.None);
        denied.IsError.ShouldBeTrue();
        Text(denied).ShouldBe(nameof(DenialCode.Disabled));
        backend.InjectCount.ShouldBe(0);
    }

    private async Task<ComputerUseHeadResult> CreateHeadAsync(FakeComputerUseBackend backend, bool signedIn)
    {
        Directory.CreateDirectory(_root);
        backend.SetWindows(
        [
            Window("target", "notes.app", focused: true),
            Window("indicator", AppCatalogue.IndicatorIdentity, focused: false),
        ]);
        return await ComputerUseHeadComposition.CreateAsync(new ComputerUseHeadOptions
        {
            Platform = ComputerPlatform.X11,
            StateDirectory = _root,
            AccountGate = new FakeGate(signedIn),
            Backend = backend,
            Settings = new MemorySettings(),
            Hotkey = new ConfirmingRegistrar(),
            Prompt = new AllowPrompt(),
            Broker = new AllowBroker(),
            GetVariable = static name => string.Equals(
                name,
                ComputerUseOptionsReader.VariableName(nameof(ComputerUseOptions.Enabled)),
                StringComparison.Ordinal) ? "true" : null,
        }, TestContext.Current.CancellationToken);
    }

    private static void PrepareSession(ComputerUseHeadResult result)
    {
        var core = result.Core.ShouldNotBeNull();
        core.ActionGate.OptIn(SessionId);
        core.ActionGate.NoteFrame(SessionId, "frame-1");
        core.GrantStore.TryCreateFromUser(SessionId, "notes.app", ComputerGrantTier.ClickOnly, ComputerActionOrigin.Local, null, false, out _)
            .ShouldBeTrue();
    }

    private static async Task WaitForTripAsync(ComputerUseHeadResult result)
    {
        for (int i = 0; i < 200 && result.KillSwitch?.State != KillSwitchState.Tripped; i++)
        {
            await Task.Delay(10);
        }
    }

    private static WindowInfo Window(string id, string identity, bool focused) => new()
    {
        Id = id,
        Pid = 2,
        AppIdentity = identity,
        Title = "Notes",
        Bounds = new PixelRect { X = 0, Y = 0, Width = 100, Height = 100 },
        Minimized = false,
        Focused = focused,
        IsOwnProcess = false,
    };

    private static CoworkSessionContext Session() => new()
    {
        SessionId = SessionId,
        WorkingDirectory = "/",
        TrustedFolders = [],
        ModelReadsImages = true,
    };

    private static CoworkToolInvocation Invocation(string callId) =>
        new(SessionId, callId, "computer_click", JsonDocument.Parse("{\"frame\":\"frame-1\"}").RootElement, CoworkTurnOrigin.Local);

    private static ComputerActionRequest Request() => new()
    {
        SessionId = SessionId,
        ToolName = "computer_click",
        FrameId = "frame-1",
        Origin = ComputerActionOrigin.Local,
        ActionHash = new byte[] { 1, 2, 3 },
        Target = new ComputerObservedTarget { WindowId = "target", AppIdentity = "notes.app" },
    };

    private static string Text(CoworkToolResult result) => result.Content[0].ShouldBeOfType<CoworkTextBlock>().Text;

    private sealed class MemorySettings : IComputerUseSettingsStore
    {
        public ValueTask<ComputerUseUserSettings> LoadAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(new ComputerUseUserSettings());

        public ValueTask SaveAsync(ComputerUseUserSettings settings, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private sealed class ConfirmingRegistrar : IGlobalHotkeyRegistrar
    {
        public ValueTask<bool> RegisterAsync(string chord, CancellationToken cancellationToken) => ValueTask.FromResult(true);

        public ValueTask UnregisterAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private sealed class AllowPrompt : IComputerApprovalPrompt
    {
        public ValueTask<ComputerApprovalChoice> RequestAsync(ComputerApprovalFacts facts, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ComputerApprovalChoice.AllowOnce);
    }

    private sealed class AllowBroker : ICoworkApprovalBroker
    {
        public ValueTask<CoworkApprovalDecision> RequestAsync(CoworkApprovalRequest request, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new CoworkApprovalDecision(CoworkApprovalOutcome.Allowed));
    }

    private sealed class FakeGate(bool signedIn) : ICoworkAccountGate
    {
        public bool IsSignedIn => signedIn;

        public string? AccountFolderKey => null;
    }
}

#pragma warning restore CA2007
#pragma warning restore MA0004
