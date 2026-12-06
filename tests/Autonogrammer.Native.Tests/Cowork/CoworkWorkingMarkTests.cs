using Autonogrammer.Contracts.Controls;
using Autonogrammer.Contracts.Streaming;
using Autonogrammer.Native.Views.AgentPanel;
using Autonogrammer.Native.Views.Cowork;
using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.Presentation.Composer;
using Autonogrammer.Presentation.Cowork;
using Autonogrammer.Presentation.State;
using Avalonia.Controls;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Cowork;

/// <summary>
/// Phase 99-02 on the Cowork chat: its status row (the nearest equivalent of the main chat's StatusLine row) hosts
/// the working mark beside the session's announcement words - pulsing while a turn streams, steady while an
/// approval waits on the user, hidden while idle.
/// </summary>
public sealed class CoworkWorkingMarkTests
{
    private static readonly DateTimeOffset Stamp = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static StreamEvent Stream(StreamEventPayload payload) => new()
    {
        Seq = 1,
        SessionId = "cowork-1",
        CorrelationId = "cowork-1/turn-1",
        Timestamp = Stamp,
        Payload = payload,
    };

    /// <summary>The mark follows the Cowork session: hidden, then pulsing with the announcement, then steady at an approval.</summary>
    [Fact]
    public async Task TheMarkFollowsTheCoworkSession()
    {
        var token = TestContext.Current.CancellationToken;
        await using var session = TestAppBuilder.StartSession();
        await session.RunAsync(() =>
        {
            var queue = new CoworkApprovalQueue();
            var model = new CoworkConversationModel(
                new SessionViewModel(),
                new ComposerViewModel(static _ => Task.FromResult(true), static () => Task.CompletedTask),
                queue);
            var view = (CoworkConversationView)ViewMapping.Create(model);
            var window = new Window { Content = view, Width = 800, Height = 640 };
            try
            {
                window.Show();
                ShellHarness.Settle(window);

                var mark = view.FindControl<WorkingMark>("WorkingMarkView")!;
                var row = view.FindControl<StackPanel>("StatusRow")!;
                var words = view.FindControl<TextBlock>("StatusLine")!;

                mark.Mode.ShouldBe(WorkingMarkMode.Hidden, "an idle Cowork session hides the mark");
                row.IsVisible.ShouldBeFalse();

                model.Session.ApplyEvent(Stream(new TextDeltaPayload { Delta = "working" }));
                ShellHarness.Settle(window);

                mark.Mode.ShouldBe(WorkingMarkMode.Pulsing, "a streaming Cowork turn pulses");
                row.IsVisible.ShouldBeTrue();
                words.Text.ShouldBe("Assistant is responding.", "the announcement words pair with the glow");

                queue.Add(
                    new PendingToolApproval
                    {
                        RequestId = "req-1",
                        ToolName = "read_file",
                        RequestedAt = DateTimeOffset.UnixEpoch,
                        GrantableTools = ["read_file"],
                    },
                    "workspace/notes.md",
                    "host observed read");
                ShellHarness.Settle(window);

                mark.Mode.ShouldBe(WorkingMarkMode.Steady, "an approval waiting on the user steadies the mark");
            }
            finally
            {
                window.Close();
            }

            return Task.CompletedTask;
        }, token).ConfigureAwait(true);
    }
}
