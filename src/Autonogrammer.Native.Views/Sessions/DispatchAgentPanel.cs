using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Autonogrammer.Contracts.Agents;
using Autonogrammer.Contracts.Dispatch;
using Autonogrammer.Dispatch.Client;
using Autonogrammer.Harness.Abstractions;
using Autonogrammer.Native.Engine;
using Autonogrammer.Presentation;
using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.Presentation.Approvals;

namespace Autonogrammer.Native.Views.Sessions;

/// <summary>
/// Builds an Agent Panel whose one session sends its prompts to a paired device through the dispatch hub instead of a local
/// engine. The send path enqueues the prompt for the device, reads the command back once, and reports that read as a
/// <see cref="StageEvent"/>: a completed command succeeds, a failed, cancelled or expired command fails, and any other state
/// is still running. A failure to enqueue or to read the command back is that failed or degraded stage, never an exception
/// thrown at the composer, so the panel stays usable and the next send can be tried.
/// </summary>
/// <remarks>
/// Uses <see cref="IDispatchClient"/> from <c>Autonogrammer.Dispatch.Client</c>: <c>EnqueueCommandAsync(string, string, CancellationToken)</c>
/// returns a <see cref="DispatchCommandAcceptedResponse"/> whose <c>State</c> is the hub wire name, and
/// <c>GetCommandAsync(string, CancellationToken)</c> returns a non-null <see cref="DispatchCommandDto"/> whose <c>State</c> is a
/// <see cref="Autonogrammer.Contracts.Dispatch.DispatchCommandState"/>.
/// </remarks>
public static class DispatchAgentPanel
{
    /// <summary>The identifier of the one session of the panel.</summary>
    public const string SessionId = "dispatch";

    /// <summary>The title of the one session of the panel.</summary>
    public const string SessionTitle = "Agent";

    /// <summary>The stage identifier of the dispatch command stage.</summary>
    public const string DispatchStageId = "dispatch-command";

    // The host of a panel lives exactly as long as the panel does: nothing else references it.
    private static readonly ConditionalWeakTable<AgentPanelViewModel, DispatchHost> Owners = new();

    /// <summary>Creates the panel with its one session selected.</summary>
    /// <param name="client">The dispatch client that enqueues prompts and reads commands back.</param>
    /// <param name="deviceId">The paired device that receives the prompts.</param>
    /// <param name="approvals">The bridge that records the session's tool-approval decisions.</param>
    /// <param name="workspaceRoot">The workspace folder the session is scoped to, or null for the current folder.</param>
    /// <param name="motion">The motion setting of the head; the session's runtime keeps it.</param>
    /// <returns>The panel view model. Pass it to <see cref="MainView"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> or <paramref name="approvals"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="deviceId"/> is null, empty or white space.</exception>
    public static AgentPanelViewModel Create(IDispatchClient client, string deviceId, IToolApprovalBridge approvals, string? workspaceRoot, MotionPreference motion)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(approvals);

        var now = TimeProvider.System.GetUtcNow();
        var catalog = new SingleSessionCatalog(new SessionSummary
        {
            Id = SessionId,
            Title = SessionTitle,
            Lifecycle = SessionLifecycle.Created,
            CreatedAt = now,
            LastActivity = now,
            WorkspaceRoot = workspaceRoot,
        });
        var host = HostOf(client, deviceId, catalog, approvals, workspaceRoot ?? Environment.CurrentDirectory, motion);
        var panel = new AgentPanelViewModel(host.Model, host);
        Owners.Add(panel, host);
        panel.SelectSession(SessionId);
        return panel;
    }

    private static DispatchHost HostOf(IDispatchClient client, string deviceId, ISessionCatalog catalog, IToolApprovalBridge approvals, string workspaceRoot, MotionPreference motion) =>
        new(client, deviceId, catalog, approvals, workspaceRoot, motion);

    /// <summary>The registry of the panel: it lists its one session and never changes.</summary>
    private sealed class SingleSessionCatalog(SessionSummary session) : ISessionCatalog
    {
        /// <inheritdoc />
        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        /// <inheritdoc />
        public IReadOnlyList<SessionSummary> Snapshot() => [session];
    }

    /// <summary>
    /// The head of the panel: it opens the one session over the dispatch send path. It keeps the rail model and the runtime
    /// for as long as the panel lives.
    /// </summary>
    private sealed class DispatchHost(IDispatchClient client, string deviceId, ISessionCatalog catalog, IToolApprovalBridge approvals, string workspaceRoot, MotionPreference motion) : IAgentPanelHost, IAsyncDisposable
    {
        private AgentSessionRuntime? _runtime;

        /// <summary>Gets the rail model over the one session.</summary>
        public SessionCatalogModel Model { get; } = new(catalog, TimeProvider.System);

        /// <inheritdoc />
        public Task<string> CreateSessionAsync(CancellationToken cancellationToken) =>
            Task.FromException<string>(new InvalidOperationException("A dispatch panel holds the one session of its paired device."));

        /// <inheritdoc />
        public Task<AgentSessionViewModel> OpenSessionAsync(AgentRow row, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(row);
            cancellationToken.ThrowIfCancellationRequested();

            var tracker = new DispatchCommandTracker();
            _runtime = new AgentSessionRuntime(new AgentSessionRuntimeOptions
            {
                Row = row,
                Prompts = new DispatchPromptChannel(client, deviceId, row.Id, tracker),
                Approvals = approvals,
                Scope = new StageObservationScope
                {
                    SessionId = row.Id,
                    WorkspaceRoot = workspaceRoot,
                    SessionStateDirectory = Path.Combine(Path.GetTempPath(), "autonogrammer-dispatch", row.Id),
                },
                Stages = new DispatchStageSource(tracker),
                Context = new NoTaskContextSource(),
                Motion = motion,
            });
            _runtime.StartObserving();
            return Task.FromResult(_runtime.ViewModel);
        }

        /// <inheritdoc />
        public Task CloseSessionAsync(string sessionId, CancellationToken cancellationToken) => Task.CompletedTask;

        /// <inheritdoc />
        public Task ReloadAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        /// <summary>Releases the runtime and the rail model.</summary>
        /// <returns>A task that completes when both are released.</returns>
        public async ValueTask DisposeAsync()
        {
            Model.Dispose();
            if (_runtime is not null)
            {
                await _runtime.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Carries the stage events of finished sends from the send path to the stage source of the same session.</summary>
    private sealed class DispatchCommandTracker
    {
        private readonly Channel<StageEvent> _events = Channel.CreateUnbounded<StageEvent>(new UnboundedChannelOptions { SingleReader = true });

        /// <summary>Gets the events in the order the sends reported them.</summary>
        public ChannelReader<StageEvent> Events => _events.Reader;

        /// <summary>Records one event for the stage source. An event after completion is dropped.</summary>
        /// <param name="stageEvent">The event.</param>
        public void Publish(StageEvent stageEvent) => _events.Writer.TryWrite(stageEvent);

        /// <summary>Ends the event stream, so the stage source ends with the send path.</summary>
        public void Complete() => _events.Writer.TryComplete();
    }

    /// <summary>
    /// The send path of the dispatch session: a prompt is enqueued for the device and the command is read back once. The
    /// stream itself yields no engine events; the outcome reaches the session as a stage event through the tracker, so a
    /// failure to enqueue shows as a failed stage instead of faulting the turn.
    /// </summary>
    private sealed class DispatchPromptChannel(IDispatchClient client, string deviceId, string sessionId, DispatchCommandTracker tracker) : IPromptChannel
    {
        /// <inheritdoc/>
        public async IAsyncEnumerable<HarnessEvent> SubmitAsync(string prompt, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            string commandId;
            string stateText;
            try
            {
                var command = await client.EnqueueCommandAsync(deviceId, prompt, cancellationToken).ConfigureAwait(false);
                commandId = command.CommandId;
                stateText = command.State;
            }
            catch (Exception fault) when (fault is not (OperationCanceledException or OutOfMemoryException))
            {
                tracker.Publish(Event(StageStatus.Failed, $"The prompt could not be sent to the device: {fault.Message}"));
                yield break;
            }

            try
            {
                var latest = await client.GetCommandAsync(commandId, cancellationToken).ConfigureAwait(false);
                stateText = latest.State.ToString();
                tracker.Publish(Event(StatusOf(stateText), $"Command {commandId}: {stateText}."));
            }
            catch (Exception fault) when (fault is not (OperationCanceledException or OutOfMemoryException))
            {
                tracker.Publish(Event(StageStatus.Degraded, $"Command {commandId} was sent, but its status could not be read: {fault.Message}"));
            }

            yield break;
        }

        /// <inheritdoc/>
        public Task CancelAsync(CancellationToken cancellationToken) =>
            // A send is a single enqueue and read-back, so there is no in-flight turn to cancel here.
            Task.CompletedTask;

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            tracker.Complete();
            return ValueTask.CompletedTask;
        }

        private static StageStatus StatusOf(string stateText) =>
            string.Equals(stateText, "Completed", StringComparison.OrdinalIgnoreCase)
                ? StageStatus.Succeeded
                : string.Equals(stateText, "Failed", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(stateText, "Cancelled", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(stateText, "Canceled", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(stateText, "Expired", StringComparison.OrdinalIgnoreCase)
                    ? StageStatus.Failed
                    : StageStatus.Running;

        private StageEvent Event(StageStatus status, string detail) => new()
        {
            SessionId = sessionId,
            Source = StageSource.Omp,
            StageId = DispatchStageId,
            Title = "Dispatch command",
            Status = status,
            Timestamp = TimeProvider.System.GetUtcNow(),
            Detail = detail,
        };
    }

    /// <summary>A stage source that reports each finished send's command outcome and otherwise stays open.</summary>
    private sealed class DispatchStageSource(DispatchCommandTracker tracker) : IStageSource
    {
        /// <inheritdoc />
        public async IAsyncEnumerable<StageEvent> ObserveAsync(StageObservationScope scope, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var stageEvent in tracker.Events.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                yield return stageEvent;
            }
        }
    }

    /// <summary>A task-context source of a session that is bound to no task: it answers a context with no content.</summary>
    private sealed class NoTaskContextSource : ITaskContextSource
    {
        /// <inheritdoc />
        public Task<TaskContext> GetAsync(StageObservationScope scope, CancellationToken cancellationToken) =>
            Task.FromResult(new TaskContext
            {
                Title = SessionTitle,
                SharedMemory = [],
                Lessons = [],
                Warnings = [],
            });
    }
}
