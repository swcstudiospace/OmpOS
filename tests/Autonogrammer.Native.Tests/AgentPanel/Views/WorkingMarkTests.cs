using System.Xml.Linq;
using Autonogrammer.Contracts.Agents;
using Autonogrammer.Contracts.Streaming;
using Autonogrammer.Native.Views.AgentPanel;
using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.Presentation.Kanban;
using Autonogrammer.Presentation.Runs;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.AgentPanel.Views;

/// <summary>
/// Phase 99-02, the glowing working mark: the accent Shadow.Glow token resolves in both variants, the halo carries
/// the catalogue transition with its reduced-motion override, the mark renders its three modes without ever
/// changing size, and the host predicate follows the session through every busy state (streaming, tool-running,
/// queued), steadies while the agent waits on the user, and hides when idle.
/// </summary>
public sealed class WorkingMarkTests
{
    private static readonly DateTimeOffset Stamp = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static StreamEvent Stream(StreamEventPayload payload) => new()
    {
        Seq = 1,
        SessionId = "s1",
        CorrelationId = "s1/turn-1",
        Timestamp = Stamp,
        Payload = payload,
    };

    /// <summary>The glow token resolves under both theme variants as one soft accent halo in the variant's accent.</summary>
    [Fact]
    public async Task TheGlowTokenResolvesInBothVariants()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var application = Application.Current!;

            application.TryGetResource("Autonogrammer.Shadow.Glow", ThemeVariant.Light, out var light)
                .ShouldBeTrue("the glow token must resolve in Light");
            var lightShadows = light.ShouldBeOfType<BoxShadows>();
            lightShadows.Count.ShouldBe(1);
            lightShadows[0].Color.ShouldBe(Color.FromArgb(0x8C, 0x6D, 0x28, 0xD9), "the Light glow is the Light accent at 55% alpha");
            lightShadows[0].Blur.ShouldBe(16);

            application.TryGetResource("Autonogrammer.Shadow.Glow", ThemeVariant.Dark, out var dark)
                .ShouldBeTrue("the glow token must resolve in Dark");
            var darkShadows = dark.ShouldBeOfType<BoxShadows>();
            darkShadows.Count.ShouldBe(1);
            darkShadows[0].Color.ShouldBe(Color.FromArgb(0x8C, 0xA7, 0x8B, 0xFA), "the Dark glow is the Dark accent at 55% alpha");
            darkShadows[0].Blur.ShouldBe(16);
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under full motion the halo carries the catalogue's Normal opacity transition, not a literal.</summary>
    [Fact]
    public async Task TheHaloCarriesTheCatalogueTransition()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var mark = new WorkingMark();
            var window = ViewHarness.Show(mark);

            var transition = mark.HaloLayer.Transitions?.OfType<DoubleTransition>().SingleOrDefault();
            transition.ShouldNotBeNull("the motion-glow-halo class must set the halo's opacity transition");
            transition.Property.ShouldBe(Border.OpacityProperty);
            transition.Duration.ShouldBe(TimeSpan.FromMilliseconds(200), "the halo fade reads the Normal motion token");

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under a reduced-motion ancestor the catalogue override empties the halo's transition.</summary>
    [Fact]
    public async Task ReducedMotionEmptiesTheHaloTransition()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var mark = new WorkingMark();
            var window = ViewHarness.Show(mark, reducedMotion: true);

            (mark.HaloLayer.Transitions?.Count ?? 0).ShouldBe(0, "the halo must have no transitions under reduced motion");

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Hidden is transparent in both layers; the slot is already reserved at its full size.</summary>
    [Fact]
    public async Task HiddenIsTransparent()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var mark = new WorkingMark();
            var window = ViewHarness.Show(mark);

            mark.Mode.ShouldBe(WorkingMarkMode.Hidden);
            mark.MarkImage.Opacity.ShouldBe(0);
            mark.HaloLayer.Opacity.ShouldBe(0);
            mark.IsPulsing.ShouldBeFalse();

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Pulsing under full motion: the mark shows and the halo carries the pulse class and breathes.</summary>
    [Fact]
    public async Task PulsingBreathesUnderFullMotion()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var mark = new WorkingMark { Mode = WorkingMarkMode.Pulsing };
            var window = ViewHarness.Show(mark);

            mark.IsPulsing.ShouldBeTrue();
            mark.HaloLayer.Classes.Contains("motion-glow-pulse").ShouldBeTrue();
            mark.MarkImage.Opacity.ShouldBe(1);

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Pulsing under reduced motion: the mark and halo stand at full level and the pulse class is never added.</summary>
    [Fact]
    public async Task PulsingStandsStillUnderReducedMotion()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var mark = new WorkingMark { Mode = WorkingMarkMode.Pulsing };
            var window = ViewHarness.Show(mark, reducedMotion: true);

            mark.IsPulsing.ShouldBeFalse();
            mark.HaloLayer.Classes.Contains("motion-glow-pulse").ShouldBeFalse();
            mark.HaloLayer.Opacity.ShouldBe(1, "under reduced motion the halo stands at the level the mode set");
            mark.MarkImage.Opacity.ShouldBe(1);

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Steady: the mark is lit, the halo stands at its steady level, and nothing breathes.</summary>
    [Fact]
    public async Task SteadyIsLitAndStill()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var mark = new WorkingMark { Mode = WorkingMarkMode.Steady };
            var window = ViewHarness.Show(mark);

            mark.MarkImage.Opacity.ShouldBe(1);
            mark.HaloLayer.Opacity.ShouldBe(0.85);
            mark.HaloLayer.Classes.Contains("motion-glow-pulse").ShouldBeFalse();
            mark.IsPulsing.ShouldBeFalse();

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The reserved slot never changes size across the three modes, so the mark never shifts the layout.</summary>
    [Fact]
    public async Task TheSlotNeverChangesSize()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var mark = new WorkingMark();
            var window = ViewHarness.Show(mark);
            var hidden = mark.Bounds;

            mark.Mode = WorkingMarkMode.Steady;
            ViewHarness.Settle(window);
            mark.Bounds.ShouldBe(hidden, "steady must not change the slot size");

            mark.Mode = WorkingMarkMode.Pulsing;
            ViewHarness.Settle(window);
            mark.Bounds.ShouldBe(hidden, "pulsing must not change the slot size");

            mark.Mode = WorkingMarkMode.Hidden;
            ViewHarness.Settle(window);
            mark.Bounds.ShouldBe(hidden, "hiding must not change the slot size");

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>
    /// The host predicate on a real session model: idle hides, a held run pulses, streaming pulses, an approval
    /// steadies, completion while the run is held still pulses, a queued follow-up pulses, and the end of the run hides.
    /// </summary>
    [Fact]
    public async Task ThePredicateFollowsEveryBusyState()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.RunAsync(async () =>
        {
            var clock = new ManualTimeProvider();
            var row = PanelFixtures.Row("s1", SessionLifecycle.Created, clock);
            var scheduler = new RunInputScheduler(new ScriptedRunInput());
            using var model = PanelFixtures.Session(row, clock, scheduler: scheduler);

            model.WorkingMark.ShouldBe(WorkingMarkMode.Hidden, "an idle session hides the mark");

            scheduler.RunStarted();
            model.WorkingMark.ShouldBe(WorkingMarkMode.Pulsing, "a run held active pulses, even before the first event");

            model.Session.ApplyEvent(Stream(new TextDeltaPayload { Delta = "working" }));
            model.WorkingMark.ShouldBe(WorkingMarkMode.Pulsing, "streaming pulses");

            model.Session.MarkAwaitingApproval();
            model.WorkingMark.ShouldBe(WorkingMarkMode.Steady, "waiting on the user steadies the mark");

            model.Session.ApplyEvent(Stream(new CompletedPayload { Reason = "end_turn" }));
            model.WorkingMark.ShouldBe(WorkingMarkMode.Pulsing, "the run is still held, so the mark still pulses");

            scheduler.QueueFollowUp("one more thing");
            model.WorkingMark.ShouldBe(WorkingMarkMode.Pulsing, "a queued follow-up pulses");

            await scheduler.RunCompletedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            model.WorkingMark.ShouldBe(WorkingMarkMode.Pulsing, "the queued follow-up starts its own run at once");

            await scheduler.RunCompletedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            model.WorkingMark.ShouldBe(WorkingMarkMode.Hidden, "with nothing held or queued the mark hides");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The row status feeds the predicate: a Running row pulses and a NeedsApproval row steadies, with no run held locally.</summary>
    [Fact]
    public async Task TheRowStatusFeedsThePredicate()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var clock = new ManualTimeProvider();

            var runningRow = PanelFixtures.Row("run-1", SessionLifecycle.Running, clock);
            using var running = PanelFixtures.Session(runningRow, clock);
            running.WorkingMark.ShouldBe(WorkingMarkMode.Pulsing, "a Running row is working");

            var approvalRow = PanelFixtures.Row("wait-1", SessionLifecycle.Running, clock, options: PanelFixtures.WithLive(RuntimeStatus.NeedsAttention));
            using var waiting = PanelFixtures.Session(approvalRow, clock);
            waiting.WorkingMark.ShouldBe(WorkingMarkMode.Steady, "a row that needs approval waits on the user");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The session notifies WorkingMark as its signals change, so a host can follow it like the shell does.</summary>
    [Fact]
    public async Task TheSessionNotifiesWorkingMarkChanges()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var clock = new ManualTimeProvider();
            var row = PanelFixtures.Row("s1", SessionLifecycle.Created, clock);
            var scheduler = new RunInputScheduler(new ScriptedRunInput());
            using var model = PanelFixtures.Session(row, clock, scheduler: scheduler);
            var notified = 0;
            model.PropertyChanged += (_, e) =>
            {
                if (string.Equals(e.PropertyName, nameof(AgentSessionViewModel.WorkingMark), StringComparison.Ordinal))
                {
                    notified++;
                }
            };

            scheduler.RunStarted();
            notified.ShouldBeGreaterThan(0, "starting a run must raise WorkingMark");

            var before = notified;
            model.Session.ApplyEvent(Stream(new TextDeltaPayload { Delta = "working" }));
            notified.ShouldBeGreaterThan(before, "streaming must raise WorkingMark");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The main view hosts the mark in the status row, in the slot left of the status words.</summary>
    [Fact]
    public void TheMainViewHostsTheMarkAtTheLeftEndOfTheStatusRow()
    {
        var name = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var path = Path.Combine(ShellHarness.RepoRoot(), "src", "Autonogrammer.Native.Views", "MainView.axaml");
        var document = XDocument.Load(path);
        var row = document.Descendants()
            .Single(element => string.Equals((string?)element.Attribute(name), "StatusRow", StringComparison.Ordinal));

        var mark = row.Elements()
            .Single(element => string.Equals(element.Name.LocalName, "WorkingMark", StringComparison.Ordinal));
        ((string?)mark.Attribute(name)).ShouldBe("WorkingMarkView");
        ((string?)mark.Attribute("Grid.Column")).ShouldBe("0", "the mark takes the left end of the status row");

        var words = row.Elements()
            .Single(element => string.Equals(element.Name.LocalName, "TextBlock", StringComparison.Ordinal));
        ((string?)words.Attribute(name)).ShouldBe("StatusLine");
        ((string?)words.Attribute("Grid.Column")).ShouldBe("1", "the status words follow the mark");
    }
}
