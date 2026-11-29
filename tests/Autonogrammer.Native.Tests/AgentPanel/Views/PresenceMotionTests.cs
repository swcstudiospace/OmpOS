using Autonogrammer.Contracts.Agents;
using Autonogrammer.Contracts.Streaming;
using Autonogrammer.Native.Views.AgentPanel;
using Autonogrammer.Presentation.AgentPanel;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.AgentPanel.Views;

/// <summary>
/// Phase 83-03 on the Agent Panel: every rail row carries the agent avatar with its presence dot in the status role, and the thread
/// header's streaming indicator breathes only under full motion without ever changing size. (The row fill itself already moves on the
/// shared library's ListBoxItem transition; an extra transition on the recycled row frame faulted Avalonia's transition lifecycle in
/// the rail's swap-and-detach test, so the frame deliberately carries none.)
/// </summary>
public sealed class PresenceMotionTests
{
    private static (AgentRailView Rail, SessionCatalogModel Catalog, Window Window) OpenRail(bool reducedMotion = false)
    {
        var clock = new ManualTimeProvider();
        var fake = new FakeSessionCatalog();
        var now = clock.GetUtcNow();
        fake.Sessions.Add(PanelFixtures.Summary("run-1", SessionLifecycle.Running, now.AddMinutes(-10), now.AddSeconds(-2), "Build the rail", "task-7"));
        fake.Sessions.Add(PanelFixtures.Summary("done-1", SessionLifecycle.Completed, now.AddMinutes(-40), now.AddMinutes(-30), "Write the docs"));
        fake.Sessions.Add(PanelFixtures.Summary("idle-1", SessionLifecycle.Created, now.AddMinutes(-5), now.AddSeconds(-2), "Idle one"));

        var catalog = PanelFixtures.Catalog(fake, clock);
        var rail = new AgentRailView { DataContext = catalog };
        var window = ViewHarness.Show(rail, reducedMotion);
        return (rail, catalog, window);
    }

    private static List<AgentAvatar> Avatars(Control rail) => [.. rail.GetVisualDescendants().OfType<AgentAvatar>()];

    /// <summary>Every row draws an avatar at the avatar size, its glyph bound to the row and its dot filled in the row's status role.</summary>
    [Fact]
    public async Task EveryRowCarriesAnAvatarWithItsPresenceDot()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var (rail, catalog, window) = OpenRail();

            var avatars = Avatars(rail);
            avatars.Count.ShouldBe(catalog.Rows.Count);
            for (var index = 0; index < catalog.Rows.Count; index++)
            {
                var row = catalog.Rows[index];
                var avatar = avatars[index];
                avatar.Glyph.IconKey.ShouldBe(row.IconKey, $"row {row.Id} must draw its glyph in the avatar");
                avatar.Tone.ShouldBe(StatusGlyphs.ToneOf(row.Status));
                avatar.PresenceDot.Classes.Contains(StatusGlyphs.FillClassOf(avatar.Tone)).ShouldBeTrue($"row {row.Id} dot must be filled in its status role");
                avatar.Bounds.Width.ShouldBe(28, 1, "the avatar is drawn at the Autonogrammer.Size.Avatar token");
            }

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The status indicators switch hides the avatar with the glyph: the disc and the dot are indicators too.</summary>
    [Fact]
    public async Task TheIndicatorsSwitchHidesTheAvatar()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var (rail, _, window) = OpenRail();
            var list = rail.FindControl<ListBox>("AgentRows")!;
            list.Classes.Add("no-status-indicators");
            ViewHarness.Settle(window);

            foreach (var avatar in Avatars(rail))
            {
                avatar.IsEffectivelyVisible.ShouldBeFalse("the avatar hides with the status indicators");
            }

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Active under full motion, the indicator's dots carry the three wave classes and the dots show.</summary>
    [Fact]
    public async Task TheStreamingIndicatorBreathesUnderFullMotion()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var indicator = new StreamingIndicator { Active = true };
            var window = ViewHarness.Show(indicator);

            indicator.IsBreathing.ShouldBeTrue();
            indicator.DotList[0].Classes.Contains("wave-0").ShouldBeTrue();
            indicator.DotList[1].Classes.Contains("wave-1").ShouldBeTrue();
            indicator.DotList[2].Classes.Contains("wave-2").ShouldBeTrue();
            indicator.FindControl<StackPanel>("Dots")!.Opacity.ShouldBe(1);

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Active under reduced motion, the dots show but stand still: no wave class is ever added.</summary>
    [Fact]
    public async Task TheStreamingIndicatorStandsStillUnderReducedMotion()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var indicator = new StreamingIndicator { Active = true };
            var window = ViewHarness.Show(indicator, reducedMotion: true);

            indicator.IsBreathing.ShouldBeFalse();
            foreach (var dot in indicator.DotList)
            {
                dot.Classes.Any(static name => name.StartsWith("wave-", StringComparison.Ordinal)).ShouldBeFalse();
            }

            indicator.FindControl<StackPanel>("Dots")!.Opacity.ShouldBe(1, "the dots still show under reduced motion; they just do not move");
            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Turning the indicator off only turns the dots transparent: its size never changes, so the header never shifts.</summary>
    [Fact]
    public async Task TheStreamingIndicatorNeverChangesSize()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var indicator = new StreamingIndicator { Active = true };
            var window = ViewHarness.Show(indicator);
            var activeSize = indicator.Bounds.Size;

            indicator.Active = false;
            ViewHarness.Settle(window);

            indicator.Bounds.Size.ShouldBe(activeSize, "deactivating the indicator must not change its size");
            indicator.FindControl<StackPanel>("Dots")!.Opacity.ShouldBe(0);
            indicator.IsBreathing.ShouldBeFalse();

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>An activated (streaming) session turns the header's indicator on; a session that never activated leaves it off.</summary>
    [Fact]
    public async Task TheHeaderIndicatorFollowsTheSession()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.RunAsync(async () =>
        {
            var clock = new ManualTimeProvider();
            var row = PanelFixtures.Row("s1", SessionLifecycle.Running, clock, title: "Build the rail");
            var scheduler = PanelFixtures.ActiveScheduler(new ScriptedRunInput());
            using var model = PanelFixtures.Session(
                row,
                clock,
                scheduler: scheduler,
                context: ScriptedContextSource.Returning(PanelFixtures.Context()),
                recorder: static (_, _) => Task.CompletedTask);

            var idleHeader = new ThreadHeaderView { DataContext = model };
            var idleWindow = ViewHarness.Show(idleHeader);
            idleHeader.Streaming.Active.ShouldBeFalse("a session that is not streaming leaves the indicator off");
            idleWindow.Close();

            await model.ActivateAsync().ConfigureAwait(true);
            model.Session.ApplyEvent(Stream(new TextDeltaPayload { Delta = "hi" }));
            var header = new ThreadHeaderView { DataContext = model };
            var window = ViewHarness.Show(header);
            header.Streaming.Active.ShouldBeTrue("a streaming session turns the indicator on");
            header.Streaming.IsBreathing.ShouldBeTrue();
            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private static StreamEvent Stream(StreamEventPayload payload) => new()
    {
        Seq = 1,
        SessionId = "s1",
        CorrelationId = "s1/turn-1",
        Timestamp = new DateTimeOffset(2026, 10, 20, 9, 30, 0, TimeSpan.Zero),
        Payload = payload,
    };
}
