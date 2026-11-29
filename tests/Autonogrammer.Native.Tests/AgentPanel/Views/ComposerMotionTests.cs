using Autonogrammer.Native.Views;
using Autonogrammer.Presentation.Composer;
using Autonogrammer.Presentation.Runs;
using Avalonia.Animation;
using Avalonia.Controls;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.AgentPanel.Views;

/// <summary>
/// Phase 83-03 on the composer: the prompt carries the catalogue's selection transition, and the pending label - the composer's send
/// and streaming feedback - fades in on the catalogue's stream animation under full motion and simply appears under reduced motion.
/// </summary>
public sealed class ComposerMotionTests
{
    private sealed record Rig(ComposerView View, RunInputScheduler Scheduler, Window Window);

    private static Rig Open(bool runActive, bool reducedMotion = false)
    {
        var composer = new ComposerViewModel(
            static _ => Task.FromResult(true),
            static () => Task.CompletedTask);
        var scheduler = new RunInputScheduler(new ScriptedRunInput());
        if (runActive)
        {
            scheduler.RunStarted();
        }

        var view = new ComposerView { DataContext = composer, Runs = scheduler };
        var window = ViewHarness.Show(view, reducedMotion, width: 800, height: 400);
        return new Rig(view, scheduler, window);
    }

    /// <summary>Under full motion the prompt carries the motion-selection class and its two brush transitions at the Fast token (100 ms).</summary>
    [Fact]
    public async Task ThePromptCarriesTheSelectionTransitionUnderFullMotion()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var rig = Open(runActive: false);

            var prompt = rig.View.FindControl<TextBox>("PromptInput")!;
            prompt.Classes.Contains("motion-selection").ShouldBeTrue("the prompt must carry the catalogue's selection class");
            var transitions = prompt.Transitions.ShouldNotBeNull("the prompt must carry transitions under full motion");
            transitions.OfType<BrushTransition>().Count().ShouldBe(2);
            transitions.OfType<BrushTransition>().ShouldAllBe(static transition => transition.Duration == TimeSpan.FromMilliseconds(100));

            rig.Window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under reduced motion the catalogue's override leaves the prompt with no transition.</summary>
    [Fact]
    public async Task ReducedMotionLeavesThePromptWithoutTransitions()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var rig = Open(runActive: false, reducedMotion: true);

            var prompt = rig.View.FindControl<TextBox>("PromptInput")!;
            prompt.Classes.Contains("motion-selection").ShouldBeTrue();
            (prompt.Transitions?.Count ?? 0).ShouldBe(0, "the prompt must have no transitions under reduced motion");

            rig.Window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>While a run is active the pending label shows and, under full motion, carries the stream class that fades it in.</summary>
    [Fact]
    public async Task ThePendingLabelStreamsInWhileARunIsActive()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var rig = Open(runActive: true);

            var label = rig.View.FindControl<TextBlock>("PendingLabel")!;
            label.IsVisible.ShouldBeTrue();
            label.Classes.Contains("motion-stream").ShouldBeTrue("the pending label must fade in on the stream animation under full motion");

            rig.Window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under reduced motion the pending label shows its words without the stream class: it simply appears.</summary>
    [Fact]
    public async Task ThePendingLabelSimplyAppearsUnderReducedMotion()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var rig = Open(runActive: true, reducedMotion: true);

            var label = rig.View.FindControl<TextBlock>("PendingLabel")!;
            label.IsVisible.ShouldBeTrue();
            label.Classes.Contains("motion-stream").ShouldBeFalse("reduced motion never adds the stream class");

            rig.Window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>With no run active there is no pending label and nothing to fade.</summary>
    [Fact]
    public async Task NoRunNoPendingLabel()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var rig = Open(runActive: false);

            var label = rig.View.FindControl<TextBlock>("PendingLabel")!;
            label.IsVisible.ShouldBeFalse();
            label.Classes.Contains("motion-stream").ShouldBeFalse();

            rig.Window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }
}
