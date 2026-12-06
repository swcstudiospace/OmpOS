using Autonogrammer.Contracts.Agents;
using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.UI.Components.Rail;
using Autonogrammer.UI.Tests.Fakes;
using Bunit;
using Shouldly;
using Xunit;

namespace Autonogrammer.UI.Tests;

/// <summary>The shared gear glyph (99-01): the web glyph table carries the Gear entry, and the rail's Settings affordance draws it in place of the retired sliders icon.</summary>
public sealed class GearGlyphTests : UiTestContext
{
    /// <summary>The Gear key is a real entry of the web glyph table in the secondary role; an unknown key would fall back to the info glyph, and the gear does not.</summary>
    [Fact]
    public void TheGlyphTableCarriesTheGear()
    {
        StatusGlyphs.PathOf(StatusIcon.Gear).ShouldNotBe(StatusGlyphs.PathOf(StatusIcon.Info), StringComparer.Ordinal);
        StatusGlyphs.ToneOf(StatusIcon.Gear).ShouldBe(StatusGlyphs.ToneSecondary);
    }

    /// <summary>The rail's Settings button renders the shared gear glyph.</summary>
    [Fact]
    public void TheRailSettingsButtonDrawsTheGear()
    {
        using var harness = PanelHarness.With(("a", SessionLifecycle.Running, "Alpha"));

        var cut = Render<AgentRail>(parameters => parameters.Add(p => p.Panel, harness.Panel));

        cut.Find("button[aria-label='Settings'] svg.autonogrammer-glyph").GetAttribute("data-icon").ShouldBe(StatusIcon.Gear);
    }

    /// <summary>The rail source keeps no sliders icon: the Settings affordance names the shared Gear key.</summary>
    [Fact]
    public void TheRailSourceKeepsNoSlidersIcon()
    {
        var razor = File.ReadAllText(Path.Combine(CssSources.RepoRoot, "src", "Autonogrammer.UI", "Components", "Rail", "AgentRail.razor"));

        razor.ShouldNotContain("M2.5 4.5h11", Case.Sensitive, "the retired sliders icon is gone from the rail");
        razor.ShouldContain("StatusIcon.Gear");
    }
}
