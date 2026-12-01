#pragma warning disable CA2007
#pragma warning disable MA0004
using Autonogrammer.Cowork.Sessions;

using Autonogrammer.Harness.Automations.Scheduling;
using Autonogrammer.Native.Cowork;
using Autonogrammer.Native.Tests.AgentLoop;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Cowork;

/// <summary>Scheduled Cowork starts through the runner starter seam: project link, trusted folders and memory mode land in session metadata and the prompt is sent as the first turn. Code sessions are never touched.</summary>
public sealed class ScheduledCoworkSessionStarterTests
{
    [Fact]
    public async Task Start_creates_a_project_session_with_meta_and_sends_the_prompt()
    {
        var ct = TestContext.Current.CancellationToken;
        using var root = new TempDir();
        var omp = new ScriptedOmp { AdvertiseAuthentication = true };
        await using var session = TestAppBuilder.StartSession();
        await session.RunAsync(async () =>
        {
            await using var host = Host(root.Path, omp, signedIn: true);
            var starter = new ScheduledCoworkSessionStarter(() => host);
            var result = await starter.StartAsync(
                ScheduledSessionSurface.Cowork, "proj_1", ["/work"], SessionApprovalMode.Manual, null, "scheduled hello", ct).ConfigureAwait(true);
            result.Started.ShouldBeTrue(result.Error);
            result.SessionId.ShouldNotBeNullOrWhiteSpace();

            var meta = new CoworkSessionMetaStore(root.Path, "acct").Get(result.SessionId!);
            meta.ShouldNotBeNull();
            meta.ProjectId.ShouldBe("proj_1");
            meta.TrustedFolders.ShouldBe(["/work"]);
            meta.MemoryOff.ShouldBeFalse();

            (await RequestTextAsync(omp, "session/prompt", ct).ConfigureAwait(true)).ShouldBe("scheduled hello");
            host.ConversationOf(result.SessionId!).ShouldNotBeNull();
        }, ct).ConfigureAwait(true);
    }

    [Fact]
    public async Task The_Code_surface_is_refused_without_touching_any_host()
    {
        var ct = TestContext.Current.CancellationToken;
        using var root = new TempDir();
        var omp = new ScriptedOmp { AdvertiseAuthentication = true };
        await using var host = Host(root.Path, omp, signedIn: true);
        var starter = new ScheduledCoworkSessionStarter(() => host);

        var result = await starter.StartAsync(
            ScheduledSessionSurface.Code, "proj_1", [], SessionApprovalMode.Manual, null, "scheduled hello", ct).ConfigureAwait(true);

        result.Started.ShouldBeFalse();
        result.SessionId.ShouldBeNull();
        result.Error.ShouldNotBeNullOrWhiteSpace();
        omp.Requests("session/prompt").ShouldBeEmpty();
    }

    [Fact]
    public async Task No_host_is_refused()
    {
        var result = await new ScheduledCoworkSessionStarter(() => null).StartAsync(
            ScheduledSessionSurface.Cowork, "proj_1", [], SessionApprovalMode.Manual, null, "scheduled hello", TestContext.Current.CancellationToken).ConfigureAwait(true);

        result.Started.ShouldBeFalse();
        result.SessionId.ShouldBeNull();
        result.Error.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task A_signed_out_gate_is_refused_before_any_session_exists()
    {
        var ct = TestContext.Current.CancellationToken;
        using var root = new TempDir();
        var omp = new ScriptedOmp { AdvertiseAuthentication = true };
        await using var host = Host(root.Path, omp, signedIn: false);
        var starter = new ScheduledCoworkSessionStarter(() => host);

        var result = await starter.StartAsync(
            ScheduledSessionSurface.Cowork, "proj_1", [], SessionApprovalMode.Manual, null, "scheduled hello", ct).ConfigureAwait(true);

        result.Started.ShouldBeFalse();
        result.SessionId.ShouldBeNull();
        omp.Requests("session/prompt").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_cancelled_start_sends_nothing()
    {
        using var root = new TempDir();
        var omp = new ScriptedOmp { AdvertiseAuthentication = true };
        await using var session = TestAppBuilder.StartSession();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await session.RunAsync(async () =>
        {
            await using var host = Host(root.Path, omp, signedIn: true);
            var starter = new ScheduledCoworkSessionStarter(() => host);

            await Should.ThrowAsync<OperationCanceledException>(() => starter.StartAsync(
                ScheduledSessionSurface.Cowork, "proj_1", [], SessionApprovalMode.Manual, null, "scheduled hello", cancelled.Token)).ConfigureAwait(true);
            omp.Requests("session/prompt").ShouldBeEmpty();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    [Fact]
    public async Task A_failed_open_closes_the_partial_session()
    {
        var ct = TestContext.Current.CancellationToken;
        using var root = new TempDir();
        var omp = new ScriptedOmp { AdvertiseAuthentication = true };
        await using var session = TestAppBuilder.StartSession();
        await session.RunAsync(async () =>
        {
            var gate = new FlippingGate();
            await using var host = Host(root.Path, omp, gate: gate);
            var starter = new ScheduledCoworkSessionStarter(() => host);

            var result = await starter.StartAsync(
                ScheduledSessionSurface.Cowork, "proj_1", ["/work"], SessionApprovalMode.Manual, null, "scheduled hello", ct).ConfigureAwait(true);

            result.Started.ShouldBeFalse();
            result.SessionId.ShouldNotBeNullOrWhiteSpace();
            result.Error.ShouldNotBeNullOrWhiteSpace();
            host.ConversationOf(result.SessionId!).ShouldBeNull();
            omp.Requests("session/prompt").ShouldBeEmpty();
        }, ct).ConfigureAwait(true);
    }
    private static CoworkSessionHost Host(
        string root,
        ScriptedOmp? omp = null,
        bool signedIn = true,
        bool transportThrows = false,
        Autonogrammer.Cowork.ICoworkAccountGate? gate = null) =>
        new(new CoworkSessionHostOptions
        {
            StateRoot = root,
            WorkingDirectory = root,
            Gate = gate ?? new Gate(signedIn),
            TransportFactory = transportThrows
                ? static _ => throw new InvalidOperationException("no engine")
                : omp!.TransportFactory,
        });

    private static async Task<string> RequestTextAsync(ScriptedOmp omp, string method, CancellationToken cancellationToken, int index = 0)
    {
        for (var attempt = 0; attempt < 500; attempt++)
        {
            var requests = omp.Requests(method);
            if (requests.Count > index)
            {
                return requests[index]["params"]!["prompt"]![0]!["text"]!.GetValue<string>();
            }

            await Task.Delay(10, cancellationToken).ConfigureAwait(true);
        }

        throw new TimeoutException($"The fake omp never received {method} request {index + 1}.");
    }

    private sealed class Gate(bool signedIn) : Autonogrammer.Cowork.ICoworkAccountGate
    {
        public bool IsSignedIn => signedIn;

        public string? AccountFolderKey => signedIn ? "acct" : null;
    }

    /// <summary>Signs out mid-start: creation's key reads see the account, the open's read throws, so creation succeeds and the open fails. Each host key check reads the gate twice, so creation consumes four reads.</summary>
    private sealed class FlippingGate : Autonogrammer.Cowork.ICoworkAccountGate
    {
        private int _reads;

        public bool IsSignedIn => true;

        public string? AccountFolderKey => Interlocked.Increment(ref _reads) <= 4 ? "acct" : throw new InvalidOperationException("signed out mid-start");
    }

    private sealed class TempDir : IDisposable
    {
        public TempDir() => Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.IO.Path.GetRandomFileName());

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                System.IO.Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
