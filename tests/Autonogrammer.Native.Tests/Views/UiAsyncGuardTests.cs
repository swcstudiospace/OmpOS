using System.Collections.Concurrent;
using System.Diagnostics;
using Autonogrammer.Native.Views;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Views;

/// <summary>The shared fire-and-forget boundary: work runs, failures are traced with their origin, and the handler returns immediately.</summary>
public sealed class UiAsyncGuardTests
{
    [Fact]
    public async Task SuccessfulWorkRunsToCompletion()
    {
        var guard = new UiAsyncGuard();
        bool ran = false;

        guard.Run(
            async () =>
            {
                await Task.Delay(1).ConfigureAwait(false);
                ran = true;
            },
            "Test.Origin");

        await WaitForAsync(() => ran).ConfigureAwait(true);
        ran.ShouldBeTrue();
    }

    [Fact]
    public async Task FailedWorkIsTracedWithItsOrigin()
    {
        var guard = new UiAsyncGuard();
        using var capture = new TraceCapture();

        guard.Run(() => Task.FromException(new InvalidOperationException("boom")), "Test.Origin");

        await WaitForAsync(() => capture.HasFailure("Test.Origin")).ConfigureAwait(true);
        capture.HasFailure("Test.Origin").ShouldBeTrue();
    }

    [Fact]
    public void NullWorkAndBlankOriginAreRejected()
    {
        var guard = new UiAsyncGuard();

        Should.Throw<ArgumentNullException>(() => guard.Run(null!, "Test.Origin"));
        Should.Throw<ArgumentException>(() => guard.Run(() => Task.CompletedTask, "  "));
    }

    private static async Task WaitForAsync(Func<bool> done)
    {
        for (int index = 0; index < 200 && !done(); index++)
        {
            await Task.Delay(10).ConfigureAwait(true);
        }
    }

    private sealed class TraceCapture : TraceListener
    {
        private readonly ConcurrentQueue<string> _messages = new();

        public TraceCapture() => Trace.Listeners.Add(this);

        public bool HasFailure(string origin) => _messages.Any(message => message.Contains(origin, StringComparison.Ordinal));

        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message)
        {
            if (message is not null)
            {
                _messages.Enqueue(message);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Trace.Listeners.Remove(this);
            }

            base.Dispose(disposing);
        }
    }
}
