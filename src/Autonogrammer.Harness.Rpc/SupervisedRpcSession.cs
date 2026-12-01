using System.Collections.Frozen;
using Autonogrammer.Harness.Abstractions;

namespace Autonogrammer.Harness.Rpc;

/// <summary>
/// Supervises one RPC session from outside the protocol layer: when an established session dies
/// (transport loss, process death, protocol fault), the supervisor respawns omp through the starter,
/// replays <c>switch_session</c> on the same session file, re-admits the restored queue and retries
/// the failed operation once. Start failures pass through untouched: a session that never started
/// is never revived.
/// </summary>
internal sealed class SupervisedRpcSession :
    IOmpSession, IOmpLiveSteering, IOmpSessionIdentity, IOmpSessionCommands, IOmpModelControl, IOmpSessionOptions
{
    private readonly IRpcSessionStarter _starter;
    private readonly SupervisionOptions _options;
    private readonly Lock _gate = new();
    private IOmpSession _current;
    private bool _started;
    private bool _disposed;
    private bool _reconnecting;
    private Task? _reviveTask;

    /// <summary>Initializes a new instance of the <see cref="SupervisedRpcSession"/> class. Starts nothing.</summary>
    /// <param name="starter">Respawns omp when the session dies. Not owned; not disposed.</param>
    /// <param name="inner">The session to supervise. Ownership transfers to this instance.</param>
    /// <param name="options">Revive bounds. Defaults apply when null.</param>
    public SupervisedRpcSession(IRpcSessionStarter starter, IOmpSession inner, SupervisionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(starter);
        ArgumentNullException.ThrowIfNull(inner);
        _starter = starter;
        _current = inner;
        _options = options ?? new SupervisionOptions();
        Attach(inner);
    }

    /// <summary>Occurs when silent attempts are exhausted and the supervisor keeps trying visibly.</summary>
    public event EventHandler? Reconnecting;

    /// <summary>Occurs when a revive cycle restores a working session.</summary>
    public event EventHandler? Reconnected;

    /// <summary>Occurs when a revive cycle exhausts its attempts and the failure surfaces.</summary>
    public event EventHandler? ReviveFailed;

    /// <summary>Gets whether a revive cycle is visibly retrying. Bind the session card to this.</summary>
    public bool IsReconnecting
    {
        get
        {
            lock (_gate)
            {
                return _reconnecting;
            }
        }
    }

    /// <inheritdoc />
    public HarnessState State => CurrentOrNull?.State ?? HarnessState.Disposed;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> AdvertisedCapabilities => CurrentOrNull?.AdvertisedCapabilities ?? FrozenDictionary<string, string>.Empty;

    /// <inheritdoc />
    public string? NativeSessionId => (CurrentOrNull as IOmpSessionIdentity)?.NativeSessionId;

    /// <inheritdoc />
    public IReadOnlyList<OmpCommand> Commands => (CurrentOrNull as IOmpSessionCommands)?.Commands ?? [];

    /// <inheritdoc />
    public event EventHandler? CommandsChanged;

    /// <inheritdoc />
    public IReadOnlyList<OmpModelChoice> ModelChoices => (CurrentOrNull as IOmpModelControl)?.ModelChoices ?? [];

    /// <inheritdoc />
    public string? CurrentModelId => (CurrentOrNull as IOmpModelControl)?.CurrentModelId;

    /// <inheritdoc />
    public bool? SupportsImages => (CurrentOrNull as IOmpModelControl)?.SupportsImages;

    /// <inheritdoc />
    public event EventHandler? ModelChanged;

    /// <inheritdoc />
    public IReadOnlyList<OmpSessionOption> Options => (CurrentOrNull as IOmpSessionOptions)?.Options ?? [];

    /// <inheritdoc />
    public event EventHandler? OptionsChanged;

    /// <inheritdoc />
    public bool IsSupported => (CurrentOrNull as IOmpLiveSteering)?.IsSupported ?? false;

    private IOmpSession Current
    {
        get
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _current;
            }
        }
    }

    private IOmpSession? CurrentOrNull
    {
        get
        {
            lock (_gate)
            {
                return _disposed ? null : _current;
            }
        }
    }

    /// <inheritdoc />
    public async Task CreateAsync(CancellationToken cancellationToken)
    {
        IOmpSession inner = Current;
        await inner.CreateAsync(cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _started = true;
        }
    }

    /// <inheritdoc />
    public async Task ResumeAsync(string sessionId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        IOmpSession inner = Current;
        await inner.ResumeAsync(sessionId, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _started = true;
        }
    }

    /// <inheritdoc />
    public IAsyncEnumerable<HarnessEvent> SubmitPromptAsync(string prompt, PromptOptions options, CancellationToken cancellationToken) =>
        new ResilientPromptStream(this, prompt, options, cancellationToken);

    /// <inheritdoc />
    public Task CancelAsync(CancellationToken cancellationToken) =>
        TryGuardedAsync((inner, token) => inner.CancelAsync(token), cancellationToken);

    /// <inheritdoc />
    public Task<OmpSteerResult> SteerAsync(string text, OmpSteerLane queue, CancellationToken cancellationToken) =>
        GuardedAsync((inner, token) =>
            (inner as IOmpLiveSteering)?.SteerAsync(text, queue, token)
            ?? Task.FromResult(new OmpSteerResult(OmpSteerOutcome.Failed, queue, "Live steering is not supported by the current session.")),
            cancellationToken);

    /// <inheritdoc />
    public Task<OmpModelSwitchResult> SetModelAsync(string value, CancellationToken cancellationToken) =>
        GuardedAsync((inner, token) =>
            (inner as IOmpModelControl)?.SetModelAsync(value, token)
            ?? Task.FromResult(new OmpModelSwitchResult(OmpModelSwitchOutcome.NoModelOption, null, "Model control is not supported by the current session.")),
            cancellationToken);

    /// <inheritdoc />
    public Task<OmpOptionSetResult> SetOptionAsync(string configId, string value, CancellationToken cancellationToken) =>
        GuardedAsync((inner, token) =>
            (inner as IOmpSessionOptions)?.SetOptionAsync(configId, value, token)
            ?? Task.FromResult(new OmpOptionSetResult(OmpOptionSetOutcome.UnknownOption, null, "Session options are not supported by the current session.")),
            cancellationToken);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        IOmpSession inner;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _reconnecting = false;
            inner = _current;
        }

        Detach(inner);
        await inner.DisposeAsync().ConfigureAwait(false);
    }

    private async Task<T> GuardedAsync<T>(Func<IOmpSession, CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        int attempt = 0;
        while (true)
        {
            IOmpSession inner = Current;
            try
            {
                return await call(inner, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (ShouldRevive(exception, attempt))
            {
                attempt++;
                await ReviveAsync(attempt, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                if (attempt > 0)
                {
                    FailRevive();
                }

                throw;
            }
        }
    }

    private async Task TryGuardedAsync(Func<IOmpSession, CancellationToken, Task> call, CancellationToken cancellationToken)
    {
        int attempt = 0;
        while (true)
        {
            IOmpSession inner = Current;
            try
            {
                await call(inner, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (Exception exception) when (ShouldRevive(exception, attempt))
            {
                attempt++;
                await ReviveAsync(attempt, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                if (attempt > 0)
                {
                    FailRevive();
                }

                throw;
            }
        }
    }

    private bool ShouldRevive(Exception exception, int attempt)
    {
        lock (_gate)
        {
            if (_disposed || !_started || attempt >= _options.MaxAttempts)
            {
                return false;
            }
        }

        return exception switch
        {
            InvalidHarnessTransitionException => false,
            ProcessStartHarnessException => false,
            BackpressureHarnessException => false,
            HarnessException => true,
            ObjectDisposedException => true,
            _ => false,
        };
    }

    private async Task ReviveAsync(int attempt, CancellationToken cancellationToken)
    {
        Task shared;
        bool joined;
        lock (_gate)
        {
            if (_reviveTask is { } running && !running.IsCompleted)
            {
                shared = running;
                joined = true;
            }
            else
            {
                shared = ReviveCoreAsync(attempt);
                _reviveTask = shared;
                joined = false;
            }
        }

        try
        {
            await shared.ConfigureAwait(false);
        }
        finally
        {
            if (!joined)
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_reviveTask, shared))
                    {
                        _reviveTask = null;
                    }
                }
            }
        }
    }

    private async Task ReviveCoreAsync(int attempt)
    {
        if (attempt > 1)
        {
            double backoff = _options.InitialDelay.TotalMilliseconds * Math.Pow(2, attempt - 2);
            TimeSpan delay = TimeSpan.FromMilliseconds(Math.Min(backoff, _options.MaxDelay.TotalMilliseconds));
            await Task.Delay(delay, CancellationToken.None).ConfigureAwait(false);
        }

        if (attempt > _options.MaxSilentAttempts)
        {
            lock (_gate)
            {
                _reconnecting = true;
            }

            Reconnecting?.Invoke(this, EventArgs.Empty);
        }

        IOmpSession failed = Current;
        RestoredQueue? restored = await DrainQueueAsync(failed).ConfigureAwait(false);
        IOmpSession next;
        try
        {
            next = await RespawnAsync(failed).ConfigureAwait(false);
        }
        catch (Exception)
        {
            FailRevive();
            throw;
        }

        try
        {
            await ReAdmitAsync(next, restored, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            await next.DisposeAsync().ConfigureAwait(false);
            FailRevive();
            throw;
        }

        await SwapAsync(next, failed).ConfigureAwait(false);
        bool visible;
        lock (_gate)
        {
            visible = _reconnecting;
            _reconnecting = false;
        }

        if (visible)
        {
            Reconnected?.Invoke(this, EventArgs.Empty);
        }
    }

    private static async Task<RestoredQueue?> DrainQueueAsync(IOmpSession failed)
    {
        if (failed is not OmpRpcSession rpc)
        {
            return null;
        }

        try
        {
            return await rpc.AbortAndRestoreQueueAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (HarnessException)
        {
            return null;
        }
    }

    private async Task<IOmpSession> RespawnAsync(IOmpSession failed)
    {
        string? sessionPath = (failed as IOmpSessionIdentity)?.NativeSessionId;
        return sessionPath is null
            ? await _starter.CreateAsync(CancellationToken.None).ConfigureAwait(false)
            : await _starter.ResumeAsync(sessionPath, CancellationToken.None).ConfigureAwait(false);
    }

    private static async Task ReAdmitAsync(IOmpSession next, RestoredQueue? restored, CancellationToken cancellationToken)
    {
        if (restored is null)
        {
            return;
        }

        if (next is IOmpLiveSteering steering)
        {
            foreach (QueuedInput input in restored.Steering)
            {
                _ = await steering.SteerAsync(input.Text, OmpSteerLane.Steering, cancellationToken).ConfigureAwait(false);
            }
        }

        foreach (QueuedInput input in restored.FollowUp)
        {
            await foreach (HarnessEvent _ in next.SubmitPromptAsync(input.Text, new PromptOptions(), cancellationToken).ConfigureAwait(false))
            {
            }
        }
    }

    private async Task SwapAsync(IOmpSession next, IOmpSession failed)
    {
        lock (_gate)
        {
            Detach(failed);
            _current = next;
            Attach(next);
        }

        CommandsChanged?.Invoke(this, EventArgs.Empty);
        ModelChanged?.Invoke(this, EventArgs.Empty);
        OptionsChanged?.Invoke(this, EventArgs.Empty);
        await failed.DisposeAsync().ConfigureAwait(false);
    }

    private void FailRevive()
    {
        lock (_gate)
        {
            _reconnecting = false;
        }

        ReviveFailed?.Invoke(this, EventArgs.Empty);
    }

    private void Attach(IOmpSession session)
    {
        if (session is IOmpSessionCommands commands)
        {
            commands.CommandsChanged += OnInnerCommandsChanged;
        }

        if (session is IOmpModelControl control)
        {
            control.ModelChanged += OnInnerModelChanged;
        }

        if (session is IOmpSessionOptions options)
        {
            options.OptionsChanged += OnInnerOptionsChanged;
        }
    }

    private void Detach(IOmpSession session)
    {
        if (session is IOmpSessionCommands commands)
        {
            commands.CommandsChanged -= OnInnerCommandsChanged;
        }

        if (session is IOmpModelControl control)
        {
            control.ModelChanged -= OnInnerModelChanged;
        }

        if (session is IOmpSessionOptions options)
        {
            options.OptionsChanged -= OnInnerOptionsChanged;
        }
    }

    private void OnInnerCommandsChanged(object? sender, EventArgs args) => CommandsChanged?.Invoke(this, EventArgs.Empty);

    private void OnInnerModelChanged(object? sender, EventArgs args) => ModelChanged?.Invoke(this, EventArgs.Empty);

    private void OnInnerOptionsChanged(object? sender, EventArgs args) => OptionsChanged?.Invoke(this, EventArgs.Empty);


    private sealed class ResilientPromptStream : IAsyncEnumerable<HarnessEvent>
    {
        private readonly SupervisedRpcSession _owner;
        private readonly string _prompt;
        private readonly PromptOptions _options;
        private readonly CancellationToken _cancellationToken;

        public ResilientPromptStream(SupervisedRpcSession owner, string prompt, PromptOptions options, CancellationToken cancellationToken)
        {
            _owner = owner;
            _prompt = prompt;
            _options = options;
            _cancellationToken = cancellationToken;
        }

        public IAsyncEnumerator<HarnessEvent> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new ResilientEnumerator(_owner, _prompt, _options, _cancellationToken);
    }

    private sealed class ResilientEnumerator : IAsyncEnumerator<HarnessEvent>
    {
        private readonly SupervisedRpcSession _owner;
        private readonly string _prompt;
        private readonly PromptOptions _options;
        private readonly CancellationToken _cancellationToken;
        private IAsyncEnumerator<HarnessEvent>? _stream;
        private int _attempt;

        public ResilientEnumerator(SupervisedRpcSession owner, string prompt, PromptOptions options, CancellationToken cancellationToken)
        {
            _owner = owner;
            _prompt = prompt;
            _options = options;
            _cancellationToken = cancellationToken;
        }

        public HarnessEvent Current => _stream?.Current ?? throw new InvalidOperationException("The prompt stream has not produced an event.");

        public async ValueTask<bool> MoveNextAsync()
        {
            while (true)
            {
                try
                {
                    _stream ??= _owner.Current.SubmitPromptAsync(_prompt, _options, _cancellationToken).GetAsyncEnumerator(_cancellationToken);
                    return await _stream.MoveNextAsync().ConfigureAwait(false);
                }
                catch (Exception exception) when (_owner.ShouldRevive(exception, _attempt))
                {
                    _attempt++;
                    await _owner.ReviveAsync(_attempt, _cancellationToken).ConfigureAwait(false);
                    await DisposeStreamAsync().ConfigureAwait(false);
                    _stream = null;
                }
                catch
                {
                    if (_attempt > 0)
                    {
                        _owner.FailRevive();
                    }

                    throw;
                }
            }
        }

        public async ValueTask DisposeAsync() => await DisposeStreamAsync().ConfigureAwait(false);

        private async Task DisposeStreamAsync()
        {
            if (_stream is { } stream)
            {
                _stream = null;
                await stream.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}
