using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Autonogrammer.Harness.Abstractions;
using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Rpc.Tests;

/// <summary>The RPC session supervisor: start failures pass through, mid-stream death respawns on the same session file with queue re-admission, and the circuit opens after the attempt budget.</summary>
[SuppressMessage("Reliability", "CA2000", Justification = "Ownership of every scripted session transfers to the supervisor, which disposes the current session on swap and at DisposeAsync.")]
public sealed class SupervisedRpcSessionTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StartFailurePassesThroughWithoutRevive()
    {
        var starter = new ScriptedStarter();
        var inner = new ScriptedSession { NativeSessionId = null, CreateFailure = new ProcessStartHarnessException("no omp") };
        var supervised = new SupervisedRpcSession(starter, inner);
        await using (supervised.ConfigureAwait(false))
        {
            await Should.ThrowAsync<ProcessStartHarnessException>(
                async () => await supervised.CreateAsync(Token).ConfigureAwait(false));

            starter.Creates.ShouldBe(0);
            starter.Resumes.ShouldBe(0);
        }
    }

    [Fact]
    public async Task MidPromptDisconnectRespawnsOnTheSameFileAndRetries()
    {
        var starter = new ScriptedStarter();
        starter.Queue.Enqueue(new ScriptedSession { NativeSessionId = "/tmp/s.jsonl" });
        var first = new ScriptedSession { NativeSessionId = "/tmp/s.jsonl", PromptFailures = 1 };
        var supervised = new SupervisedRpcSession(starter, first, Options());
        await using (supervised.ConfigureAwait(false))
        {
            int reconnecting = 0;
            supervised.Reconnecting += (_, _) => reconnecting++;
            await supervised.CreateAsync(Token);

            List<HarnessEvent> events = [];
            await foreach (HarnessEvent current in supervised.SubmitPromptAsync("hi", new PromptOptions(), Token).ConfigureAwait(false))
            {
                events.Add(current);
            }

            events.Count.ShouldBe(1);
            starter.Resumes.ShouldBe(1);
            starter.ResumePaths.ShouldBe(["/tmp/s.jsonl"]);
            reconnecting.ShouldBe(0);
        }
    }

    [Fact]
    public async Task ExhaustedSilentBudgetRaisesReconnectingThenFails()
    {
        var starter = new ScriptedStarter();
        var inner = new ScriptedSession { NativeSessionId = "/tmp/s.jsonl", PromptFailures = 99 };
        starter.Queue.Enqueue(new ScriptedSession { NativeSessionId = "/tmp/s.jsonl", PromptFailures = 99 });
        starter.Queue.Enqueue(new ScriptedSession { NativeSessionId = "/tmp/s.jsonl", PromptFailures = 99 });
        var supervised = new SupervisedRpcSession(
            starter,
            inner,
            new SupervisionOptions { MaxSilentAttempts = 1, MaxAttempts = 2, InitialDelay = TimeSpan.FromMilliseconds(1) });
        await using (supervised.ConfigureAwait(false))
        {
            int reconnecting = 0;
            int failed = 0;
            supervised.Reconnecting += (_, _) => reconnecting++;
            supervised.ReviveFailed += (_, _) => failed++;
            await supervised.CreateAsync(Token);

            Exception thrown = await Should.ThrowAsync<Exception>(
                async () => await DrainPromptAsync(supervised).ConfigureAwait(false));
            thrown.ShouldBeOfType<DisconnectedHarnessException>();
            reconnecting.ShouldBe(1);
            failed.ShouldBe(1);
            starter.Resumes.ShouldBe(2);
        }
    }

    [Fact]
    public async Task EphemeralSessionRespawnsThroughCreate()
    {
        var starter = new ScriptedStarter();
        starter.Queue.Enqueue(new ScriptedSession { NativeSessionId = null });
        var first = new ScriptedSession { NativeSessionId = null, PromptFailures = 1 };
        var supervised = new SupervisedRpcSession(starter, first, Options());
        await using (supervised.ConfigureAwait(false))
        {
            await supervised.CreateAsync(Token);

            List<HarnessEvent> events = [];
            await foreach (HarnessEvent current in supervised.SubmitPromptAsync("hi", new PromptOptions(), Token).ConfigureAwait(false))
            {
                events.Add(current);
            }

            events.Count.ShouldBe(1);
            starter.Creates.ShouldBe(1);
            starter.Resumes.ShouldBe(0);
        }
    }

    [Fact]
    public async Task NewCallAfterExhaustionStartsANewCycle()
    {
        var starter = new ScriptedStarter { Open = (_, _) => Task.FromResult<IOmpSession>(new ScriptedSession { NativeSessionId = "/tmp/s.jsonl", PromptFailures = 99 }) };
        var first = new ScriptedSession { NativeSessionId = "/tmp/s.jsonl", PromptFailures = 99 };
        var supervised = new SupervisedRpcSession(
            starter,
            first,
            new SupervisionOptions { MaxSilentAttempts = 0, MaxAttempts = 1, InitialDelay = TimeSpan.FromMilliseconds(1) });
        await using (supervised.ConfigureAwait(false))
        {
            await supervised.CreateAsync(Token);

            await Should.ThrowAsync<DisconnectedHarnessException>(() => DrainPromptAsync(supervised));
            await Should.ThrowAsync<DisconnectedHarnessException>(() => DrainPromptAsync(supervised));

            starter.Resumes.ShouldBe(2);
        }
    }

    private static SupervisionOptions Options() =>
        new() { InitialDelay = TimeSpan.FromMilliseconds(1), MaxDelay = TimeSpan.FromMilliseconds(5) };

    private static async Task DrainPromptAsync(SupervisedRpcSession supervised)
    {
        await foreach (HarnessEvent _ in supervised.SubmitPromptAsync("hi", new PromptOptions(), Token).ConfigureAwait(false))
        {
        }
    }

    private sealed class ScriptedStarter : IRpcSessionStarter
    {
        private readonly Lock _gate = new();
        private readonly Queue<ScriptedSession> _queue = new();

        public Func<string?, CancellationToken, Task<IOmpSession>>? Open { get; init; }

        public Queue<ScriptedSession> Queue => _queue;

        public int Creates { get; private set; }

        public int Resumes { get; private set; }

        public List<string> ResumePaths { get; } = [];

        public Task<IOmpSession> CreateAsync(CancellationToken cancellationToken)
        {
            Creates++;
            return Open is null ? Task.FromResult<IOmpSession>(Dequeue()) : Open(null, cancellationToken);
        }

        public Task<IOmpSession> ResumeAsync(string sessionPath, CancellationToken cancellationToken)
        {
            Resumes++;
            lock (_gate)
            {
                ResumePaths.Add(sessionPath);
            }

            return Open is null ? Task.FromResult<IOmpSession>(Dequeue()) : Open(sessionPath, cancellationToken);
        }

        private ScriptedSession Dequeue()
        {
            lock (_gate)
            {
                return _queue.Dequeue();
            }
        }
    }

    private sealed class ScriptedSession : IOmpSession, IOmpSessionIdentity
    {
        private int _promptFailures;

        public string? NativeSessionId { get; init; }

        public Exception? CreateFailure { get; init; }

        public int PromptFailures
        {
            get => _promptFailures;
            init => _promptFailures = value;
        }

        public HarnessState State => HarnessState.Ready;

        public IReadOnlyDictionary<string, string> AdvertisedCapabilities { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public Task CreateAsync(CancellationToken cancellationToken) =>
            CreateFailure is { } failure ? Task.FromException(failure) : Task.CompletedTask;

        public Task ResumeAsync(string sessionId, CancellationToken cancellationToken) => Task.CompletedTask;

        public async IAsyncEnumerable<HarnessEvent> SubmitPromptAsync(string prompt, PromptOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (Interlocked.Decrement(ref _promptFailures) >= 0)
            {
                throw new DisconnectedHarnessException("The fake transport died mid-prompt.");
            }

            yield return new TextDeltaEvent("ok");
            await Task.CompletedTask.ConfigureAwait(false);
        }

        public Task CancelAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
