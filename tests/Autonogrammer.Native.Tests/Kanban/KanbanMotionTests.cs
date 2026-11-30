using Autonogrammer.Presentation.Kanban;
using Avalonia.Animation;
using Avalonia.Controls;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Kanban;

/// <summary>
/// Phase 83-03 on the Kanban surface: the card frame carries the catalogue's card transition, a card that appears or lands in another
/// column fades in on it under full motion and simply appears under reduced motion, and the card dims while a drag of it is in flight.
/// </summary>
public sealed class KanbanMotionTests
{
    /// <summary>Under full motion the card frame carries the motion-card class and its two transitions at the Normal token (200 ms).</summary>
    [Fact]
    public async Task TheCardFrameCarriesTheCardTransitionUnderFullMotion()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            using var fixture = KanbanFixture.Open();
            fixture.Settle();

            var frame = fixture.View.CardViews[0].CardFrame;
            frame.Classes.Contains("motion-card").ShouldBeTrue("the card frame must carry the catalogue's card class");
            var transitions = frame.Transitions.ShouldNotBeNull("the card frame must carry transitions under full motion");
            transitions.OfType<TransformOperationsTransition>().Single().Duration.ShouldBe(TimeSpan.FromMilliseconds(200));
            transitions.OfType<DoubleTransition>().Single().Duration.ShouldBe(TimeSpan.FromMilliseconds(200));
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under reduced motion the catalogue's override leaves the card frame with no transition.</summary>
    [Fact]
    public async Task ReducedMotionLeavesTheCardFrameWithoutTransitions()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            using var fixture = KanbanFixture.Open(reducedMotion: true);
            fixture.Settle();

            var frame = fixture.View.CardViews[0].CardFrame;
            frame.Classes.Contains("motion-card").ShouldBeTrue();
            (frame.Transitions?.Count ?? 0).ShouldBe(0, "the card frame must have no transitions under reduced motion");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>A fade starts the frame transparent with the restore still queued; a settle lands the frame at full opacity.</summary>
    [Fact]
    public async Task FadeInStartsTransparentAndRestoresToFull()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            using var fixture = KanbanFixture.Open();
            fixture.Settle();

            var card = fixture.View.CardViews[0];
            card.FadeIn();

            card.CardFrame.Opacity.ShouldBe(0, "the fade starts the frame transparent, its restore still queued");
            fixture.Settle();
            BaseOpacity(card.CardFrame).ShouldBe(1, "the restore lands as the frame's own value");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under reduced motion a fade sets nothing: the card is simply there at full opacity.</summary>
    [Fact]
    public async Task FadeInUnderReducedMotionSetsNothing()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            using var fixture = KanbanFixture.Open(reducedMotion: true);
            fixture.Settle();

            var card = fixture.View.CardViews[0];
            card.FadeIn();

            card.CardFrame.Opacity.ShouldBe(1, "reduced motion never starts a fade");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Dropping a card into another column fades the moved card in at its new home, and no card is left transparent.</summary>
    [Fact]
    public async Task AMovedCardFadesInAtItsNewColumn()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            using var fixture = KanbanFixture.Open();
            fixture.Settle();

            var card = fixture.View.CardViewOf("run-1")!;
            fixture.View.HandleDrop("archived", "run-1").ShouldBe(KanbanMoveOutcome.Moved);
            card.CardFrame.Opacity.ShouldBe(0, "the moved card starts its fade transparent, its restore still queued");

            fixture.Settle();
            BaseOpacity(card.CardFrame).ShouldBe(1);
            foreach (var view in fixture.View.CardViews)
            {
                BaseOpacity(view.CardFrame).ShouldBe(1, "no card is left transparent after the board settles");
            }
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    // The frame's base opacity: the value the transitions animate towards, without the animation's own in-flight value (the headless
    // animation clock does not advance deterministically) and 1 where opacity was never set at all.
    private static double BaseOpacity(Border frame)
    {
        var value = frame.GetBaseValue(Avalonia.Visual.OpacityProperty);
        return value.HasValue ? value.Value : 1;
    }

    /// <summary>The drag dim is a plain opacity state on the frame: set while the drag flies, restored when it ends.</summary>
    [Fact]
    public async Task TheDragDimSetsAndRestoresTheFrameOpacity()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            using var fixture = KanbanFixture.Open();
            fixture.Settle();

            var card = fixture.View.CardViews[0];
            card.IsDragDimmed.ShouldBeFalse();
            card.SetDragDimmed(true);
            card.IsDragDimmed.ShouldBeTrue();
            BaseOpacity(card.CardFrame).ShouldBe(0.55);
            card.SetDragDimmed(false);
            card.IsDragDimmed.ShouldBeFalse();
            BaseOpacity(card.CardFrame).ShouldBe(1);
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }
}
