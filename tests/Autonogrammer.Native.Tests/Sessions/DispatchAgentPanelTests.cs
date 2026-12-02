using Autonogrammer.Contracts.Agents;
using Autonogrammer.Contracts.Dispatch;
using Autonogrammer.Dispatch.Client;
using Autonogrammer.Native.Engine;
using Autonogrammer.Native.Tests.AgentPanel.Shell;
using Autonogrammer.Native.Views.Sessions;
using Autonogrammer.Presentation;
using Autonogrammer.Presentation.AgentPanel;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Sessions;

/// <summary>
/// The panel a head with a paired dispatch device builds: one selected session whose sends enqueue the prompt for the
/// device, read the command back once, and show that outcome as a stage. The fake implements the actual
/// <see cref="IDispatchClient"/>; only the enqueue-prompt and read-back members are exercised.
/// </summary>
public sealed class DispatchAgentPanelTests
{
    /// <summary>The panel is ready with exactly one session, which is selected and carries the motion setting of the head.</summary>
    [Fact]
    public async Task ThePanelHoldsOneSelectedSessionThatCarriesTheMotionSetting()
    {
        await using var headless = TestAppBuilder.StartSession();
        await headless.RunAsync(() =>
        {
            using var panel = DispatchAgentPanel.Create(new FakeDispatchClient(), "device-1", new UnconnectedToolApprovalBridge(), null, MotionPreference.Reduced);

            panel.State.ShouldBe(PanelState.Ready);
            panel.SessionCount.ShouldBe(1);
            var selected = panel.Selected.ShouldNotBeNull();
            selected.Id.ShouldBe(DispatchAgentPanel.SessionId);
            AgentSessionRuntime.For(selected).ShouldNotBeNull().Motion.ShouldBe(MotionPreference.Reduced);
            return Task.CompletedTask;
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>A send enqueues the prompt for the panel's device, reads the command back once, and shows its completion as a succeeded stage.</summary>
    [Fact]
    public async Task ASendEnqueuesThePromptForTheDeviceAndShowsTheCompletedCommand()
    {
        await using var headless = TestAppBuilder.StartSession();
        await headless.RunAsync(async () =>
        {
            var token = TestContext.Current.CancellationToken;
            var client = new FakeDispatchClient { PolledState = DispatchCommandState.Completed };
            using var panel = DispatchAgentPanel.Create(client, "device-1", new UnconnectedToolApprovalBridge(), null, MotionPreference.System);
            var selected = panel.Selected.ShouldNotBeNull();
            var runtime = AgentSessionRuntime.For(selected).ShouldNotBeNull();

            (await runtime.Composer.SendFromAsync("hello device").ConfigureAwait(true)).ShouldBeTrue();
            await ShellWait.UntilAsync(
                () => !runtime.Composer.IsStreaming && selected.Timeline.StatusOf(StageSource.Omp) == StageStatus.Succeeded,
                "the dispatch command to be reported",
                token).ConfigureAwait(true);

            client.Enqueued.ShouldBe([("device-1", "hello device")]);
            client.ReadBack.ShouldBe(["cmd-1"]);
            runtime.Runs.IsRunActive.ShouldBeFalse();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>A command the device reports as failed shows as a failed stage.</summary>
    [Fact]
    public async Task AFailedCommandShowsAsAFailedStage()
    {
        await using var headless = TestAppBuilder.StartSession();
        await headless.RunAsync(async () =>
        {
            var token = TestContext.Current.CancellationToken;
            var client = new FakeDispatchClient { PolledState = DispatchCommandState.Failed };
            using var panel = DispatchAgentPanel.Create(client, "device-1", new UnconnectedToolApprovalBridge(), null, MotionPreference.System);
            var selected = panel.Selected.ShouldNotBeNull();
            var runtime = AgentSessionRuntime.For(selected).ShouldNotBeNull();

            (await runtime.Composer.SendFromAsync("hello device").ConfigureAwait(true)).ShouldBeTrue();
            await ShellWait.UntilAsync(
                () => !runtime.Composer.IsStreaming && selected.Timeline.StatusOf(StageSource.Omp) == StageStatus.Failed,
                "the failed dispatch command to be reported",
                token).ConfigureAwait(true);

            client.Enqueued.ShouldBe([("device-1", "hello device")]);
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>An enqueue failure surfaces as a failed stage, not as a thrown send or a faulted turn.</summary>
    [Fact]
    public async Task AnEnqueueFailureShowsAsAFailedStageAndDoesNotThrow()
    {
        await using var headless = TestAppBuilder.StartSession();
        await headless.RunAsync(async () =>
        {
            var token = TestContext.Current.CancellationToken;
            var client = new FakeDispatchClient { EnqueueFailure = new InvalidOperationException("hub unreachable") };
            using var panel = DispatchAgentPanel.Create(client, "device-1", new UnconnectedToolApprovalBridge(), null, MotionPreference.System);
            var selected = panel.Selected.ShouldNotBeNull();
            var runtime = AgentSessionRuntime.For(selected).ShouldNotBeNull();

            (await runtime.Composer.SendFromAsync("hello device").ConfigureAwait(true)).ShouldBeTrue();
            await ShellWait.UntilAsync(
                () => !runtime.Composer.IsStreaming && selected.Timeline.StatusOf(StageSource.Omp) == StageStatus.Failed,
                "the failed enqueue to be reported",
                token).ConfigureAwait(true);

            client.EnqueueAttempts.ShouldBe(1);
            client.ReadBack.ShouldBeEmpty();
            runtime.ErrorText.ShouldBeNull();
            runtime.Runs.IsRunActive.ShouldBeFalse();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The fake dispatch client of these tests: it records enqueues and reads, and answers with a fixed polled state.</summary>
    private sealed class FakeDispatchClient : IDispatchClient
    {
        /// <summary>Gets the prompts enqueued, with the device each was addressed to.</summary>
        public List<(string DeviceId, string Prompt)> Enqueued { get; } = [];

        /// <summary>Gets the command identifiers read back.</summary>
        public List<string> ReadBack { get; } = [];

        /// <summary>Gets the number of enqueue attempts, including a failed one.</summary>
        public int EnqueueAttempts { get; private set; }

        /// <summary>Gets or sets the failure the next enqueue throws, or null to accept it.</summary>
        public Exception? EnqueueFailure { get; set; }

        /// <summary>Gets or sets the state the read-back reports.</summary>
        public DispatchCommandState PolledState { get; set; } = DispatchCommandState.Completed;

        /// <inheritdoc/>
        public Task<DispatchPairResponse> PairAsync(DispatchPairRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <inheritdoc/>
        public Task<DispatchDeviceListResponse> ListDevicesAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <inheritdoc/>
        public Task<DispatchCommandAcceptedResponse> EnqueueCommandAsync(string deviceId, CreateDispatchCommandRequest request, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <inheritdoc/>
        public Task<DispatchCommandAcceptedResponse> EnqueueCommandAsync(string deviceId, string prompt, CancellationToken cancellationToken = default)
        {
            EnqueueAttempts++;
            if (EnqueueFailure is { } failure)
            {
                return Task.FromException<DispatchCommandAcceptedResponse>(failure);
            }

            Enqueued.Add((deviceId, prompt));
            return Task.FromResult(new DispatchCommandAcceptedResponse { CommandId = "cmd-1", Seq = 1, State = "queued" });
        }

        /// <inheritdoc/>
        public Task<DispatchCommandListResponse> ListCommandsAsync(string? deviceId = null, int? limit = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <inheritdoc/>
        public Task<DispatchCommandDto> GetCommandAsync(string id, CancellationToken cancellationToken = default)
        {
            ReadBack.Add(id);
            return Task.FromResult(new DispatchCommandDto { CommandId = id, DeviceId = "device-1", Seq = 1, State = PolledState, Capability = DispatchCapability.Code, Op = DispatchOp.CodePrompt, IssuedAt = 0, ExpiresAt = 0 });
        }

        /// <inheritdoc/>
        public Task<DispatchCommandDto> CancelCommandAsync(string commandId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <inheritdoc/>
        public IAsyncEnumerable<DispatchFeedEventDto> EventsAsync(long? since = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
