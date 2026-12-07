using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.UI.Components.Thread;
using Bunit;
using Shouldly;
using Xunit;

namespace Autonogrammer.UI.Tests;

/// <summary>
/// The working mark (Phase 99-05): the web rendering of the desktop WorkingMark - the brand mark in a reserved slot
/// at the left end of the status row, decorative, carrying its mode for the stylesheet: hidden while idle, steady
/// while the agent waits on the user, pulsing while it works.
/// </summary>
public sealed class WorkingMarkTests : UiTestContext
{
    /// <summary>Every mode renders as its data-mode word, with the halo and the mark layers the glow styles drive.</summary>
    [Theory]
    [InlineData(WorkingMarkMode.Hidden, "hidden")]
    [InlineData(WorkingMarkMode.Steady, "steady")]
    [InlineData(WorkingMarkMode.Pulsing, "pulsing")]
    public void TheMarkCarriesItsModeAndBothLayers(WorkingMarkMode mode, string wire)
    {
        var cut = Render<WorkingMark>(parameters => parameters.Add(p => p.Mode, mode));

        var mark = cut.Find(".autonogrammer-working-mark");
        mark.GetAttribute("data-mode").ShouldBe(wire);
        mark.GetAttribute("aria-hidden").ShouldBe("true", "the mark is decorative: the status words beside it carry the meaning");
        cut.Find(".autonogrammer-working-mark-halo").ShouldNotBeNull();
        cut.Find(".autonogrammer-working-mark-image").ShouldNotBeNull();
    }
}
