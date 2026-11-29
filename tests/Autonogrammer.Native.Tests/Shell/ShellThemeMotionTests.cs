using System.Xml.Linq;
using Autonogrammer.Presentation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Shell;

/// <summary>
/// Phase 83-02 in the shell: the chrome is styled from the tokens by the shell sheet in both variants, the swapped panes carry the
/// catalogue's pane transition under full motion and none under reduced motion, and a pane that takes the thread's place fades in
/// under full motion and simply appears under reduced motion. The loading state is a designed card in both variants.
/// </summary>
public sealed class ShellThemeMotionTests
{
    /// <summary>The top bar, the rail and the thread draw the colour roles of the variant the window is showing, in both variants.</summary>
    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public async Task TheShellChromeDrawsTheVariantTokens(string variantName)
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var variant = string.Equals(variantName, "Dark", StringComparison.Ordinal) ? ThemeVariant.Dark : ThemeVariant.Light;
            var window = ShellHarness.Show();
            window.RequestedThemeVariant = variant;
            ShellHarness.Settle(window);

            var main = ShellHarness.MainViewOf(window);
            Colour(main.FindControl<Border>("TopBar")!.Background).ShouldBe(Role(variant, "SurfaceSunken"));
            Colour(main.FindControl<Border>("RailRegion")!.Background).ShouldBe(Role(variant, "SurfaceSunken"));
            Colour(main.FindControl<Border>("ThreadRegion")!.Background).ShouldBe(Role(variant, "Surface"));
            Role(ThemeVariant.Light, "SurfaceSunken").ShouldNotBe(Role(ThemeVariant.Dark, "SurfaceSunken"));
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under full motion every swapped pane of the shell carries the pane transition of the catalogue.</summary>
    [Fact]
    public async Task TheSwappedPanesCarryThePaneTransitionUnderFullMotion()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var window = ShellHarness.Show(MotionPreference.System);

            foreach (var pane in PaneHosts(window))
            {
                pane.Classes.Contains("motion-pane").ShouldBeTrue($"{pane.Name} must carry the motion-pane class");
                (pane.Transitions?.Count ?? 0).ShouldBeGreaterThan(0, $"{pane.Name} must carry the pane transition under full motion");
            }
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under reduced motion the catalogue's override leaves every swapped pane with no transition.</summary>
    [Fact]
    public async Task ReducedMotionLeavesTheSwappedPanesWithoutTransitions()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var window = ShellHarness.Show(MotionPreference.Reduced);

            foreach (var pane in PaneHosts(window))
            {
                (pane.Transitions?.Count ?? 0).ShouldBe(0, $"{pane.Name} must have no transitions under reduced motion");
            }
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>
    /// Opening the Agents view shows its pane in place of the transcript. Under full motion the fade is armed at once: the pane starts
    /// transparent and the transition carries it in (a settle finds it on its way). Under reduced motion nothing is set: the pane
    /// simply appears at full opacity.
    /// </summary>
    [Theory]
    [InlineData("System")]
    [InlineData("Reduced")]
    public async Task OpeningTheAgentsViewFadesInOrAppearsAtOnce(string motionName)
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var motion = string.Equals(motionName, "Reduced", StringComparison.Ordinal) ? MotionPreference.Reduced : MotionPreference.System;
            var window = ShellHarness.Show(motion);
            var main = ShellHarness.MainViewOf(window);
            ShellHarness.ShowToolsView(window);
            main.FindControl<ToggleButton>("AgentsToggle")!.IsChecked = true;

            var agents = main.FindControl<ContentControl>("AgentsHost")!;
            agents.IsVisible.ShouldBeTrue();
            main.FindControl<ContentControl>("TranscriptHost")!.IsVisible.ShouldBeFalse();
            if (motion == MotionPreference.Reduced)
            {
                agents.Opacity.ShouldBe(1, "reduced motion never starts a fade");
            }
            else
            {
                agents.Opacity.ShouldBe(0, "the fade starts the pane transparent, its restore still queued");
                ShellHarness.Settle(window);

                // The restore has landed as the pane's own value; the transition carries the rendered opacity to it
                // on the animation clock, which the headless host does not advance deterministically - the same
                // reason the catalogue tests assert transitions and durations, never sampled mid-flight values.
                agents.GetBaseValue(Visual.OpacityProperty).ShouldBe(1);
            }
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The loading state is a designed card: the raised role, the large radius and a large step of padding, in both variants.</summary>
    [Fact]
    public async Task TheLoadingStateIsADesignedCardInBothVariants()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var border = new Border { Classes = { "shell-state-loading" } };
            var window = new Window { Content = border, Width = 320, Height = 200 };
            window.Show();

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                ShellHarness.Settle(window);
                Colour(border.Background).ShouldBe(Role(variant, "SurfaceRaised"));
            }

            border.CornerRadius.ShouldBe(new CornerRadius(12));
            border.Padding.ShouldBe(new Thickness(24));
            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The shell sheet declares the whole chrome: the regions moved out of the views and the designed states.</summary>
    [Fact]
    public void TheShellSheetDeclaresTheChromeSelectors()
    {
        var path = Path.Combine(ShellHarness.RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "Shell", "SurfaceStyles.axaml");
        var document = XDocument.Load(path);
        var selectors = document.Descendants()
            .Where(static element => string.Equals(element.Name.LocalName, "Style", StringComparison.Ordinal))
            .Select(static element => (string?)element.Attribute("Selector"))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var selector in new[]
        {
            "UserControl.surface-cowork",
            "Border.shell-topbar",
            "TextBlock.shell-workspace",
            "TabStrip.top-tabs TabStripItem",
            "Border.rail",
            "Border.rail.wide",
            "Border.shell-rail",
            "TextBlock.tool-group",
            "Border.shell-rail-footer",
            "Border.shell-thread",
            "Border.shell-tool-header",
            "StackPanel.shell-state",
            "Border.shell-state-loading",
        })
        {
            selectors.Contains(selector).ShouldBeTrue($"the shell sheet must declare {selector}");
        }
    }

    private static Control[] PaneHosts(MainWindow window)
    {
        var main = ShellHarness.MainViewOf(window);
        return
        [
            main.FindControl<Border>("ThreadRegion")!,
            main.FindControl<ContentControl>("TranscriptHost")!,
            main.FindControl<ContentControl>("AgentsHost")!,
            main.FindControl<ContentControl>("ToolHost")!,
            main.FindControl<ContentControl>("KanbanHost")!,
        ];
    }

    private static Color Colour(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    private static Color Role(ThemeVariant variant, string role)
    {
        Application.Current!.TryGetResource("Autonogrammer.Color." + role, variant, out var value).ShouldBeTrue();
        return ((ISolidColorBrush)value!).Color;
    }
}
