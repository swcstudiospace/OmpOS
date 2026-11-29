using System.Xml.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Styling;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests;

/// <summary>
/// The motion foundation (Phase 83-01): the <c>Autonogrammer.Motion.*</c> tokens resolve in both theme variants, the
/// transition catalogue classes carry the token durations, and the reduced-motion overrides empty every catalogue
/// transition. The XML test parses the theme files directly, like <see cref="ThemeContrastTests"/>.
/// </summary>
public sealed class MotionTokenTests
{
    private const string XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly (string Key, TimeSpan Value)[] Durations =
    [
        ("Autonogrammer.Motion.Duration.Fast", TimeSpan.FromMilliseconds(100)),
        ("Autonogrammer.Motion.Duration.Normal", TimeSpan.FromMilliseconds(200)),
        ("Autonogrammer.Motion.Duration.Slow", TimeSpan.FromMilliseconds(320)),
        ("Autonogrammer.Motion.Duration.SkeletonPulse", TimeSpan.FromMilliseconds(1600)),
        ("Autonogrammer.Motion.Duration.RunningPulse", TimeSpan.FromMilliseconds(1200)),
    ];

    private static readonly (string Key, Type Type)[] Easings =
    [
        ("Autonogrammer.Motion.Easing.EaseOut", typeof(CubicEaseOut)),
        ("Autonogrammer.Motion.Easing.EaseInOut", typeof(CubicEaseInOut)),
        ("Autonogrammer.Motion.Easing.Linear", typeof(LinearEasing)),
    ];

    /// <summary>Every motion token is declared inside both the Light and the Dark dictionary, with the same value.</summary>
    [Fact]
    public void BothVariantsDeclareEveryMotionToken()
    {
        var document = LoadThemeDocument("AutonogrammerTokens.axaml");
        var key = XName.Get("Key", XamlNamespace);

        foreach (var variant in new[] { "Light", "Dark" })
        {
            var dictionary = document.Descendants()
                .First(element => string.Equals(element.Name.LocalName, "ResourceDictionary", StringComparison.Ordinal)
                    && string.Equals((string?)element.Attribute(key), variant, StringComparison.Ordinal));
            var declared = dictionary.Descendants()
                .Select(element => (string?)element.Attribute(key))
                .Where(static name => name is not null)
                .ToHashSet(StringComparer.Ordinal);

            foreach (var (token, _) in Durations)
            {
                declared.Contains(token).ShouldBeTrue($"{token} must be declared in the {variant} dictionary");
            }

            foreach (var (token, _) in Easings)
            {
                declared.Contains(token).ShouldBeTrue($"{token} must be declared in the {variant} dictionary");
            }
        }
    }

    /// <summary>The duration and easing tokens resolve at runtime under both theme variants, with the declared values.</summary>
    [Fact]
    public async Task MotionTokensResolveInBothVariants()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var application = Application.Current!;

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                foreach (var (token, expected) in Durations)
                {
                    application.TryGetResource(token, variant, out var value).ShouldBeTrue($"{token} must resolve in {variant}");
                    value.ShouldBeOfType<TimeSpan>().ShouldBe(expected, $"{token} in {variant}");
                }

                foreach (var (token, expectedType) in Easings)
                {
                    application.TryGetResource(token, variant, out var value).ShouldBeTrue($"{token} must resolve in {variant}");
                    value.ShouldNotBeNull().GetType().ShouldBe(expectedType, $"{token} in {variant}");
                }
            }
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The dialogue catalogue class carries the token durations (Fast fade, Normal settle), not literals.</summary>
    [Fact]
    public async Task TheDialogClassCarriesTheTokenDurations()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var border = new Border { Classes = { "motion-dialog" } };
            var window = new Window { Content = border, Width = 320, Height = 200 };
            window.Show();

            var transitions = border.Transitions.ShouldNotBeNull("the motion-dialog class must set transitions");
            transitions.OfType<DoubleTransition>().Single().Duration.ShouldBe(TimeSpan.FromMilliseconds(100));
            transitions.OfType<TransformOperationsTransition>().Single().Duration.ShouldBe(TimeSpan.FromMilliseconds(200));

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Under a reduced-motion ancestor, every catalogue class keeps no transition.</summary>
    [Fact]
    public async Task ReducedMotionEmptiesEveryCatalogueTransition()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var panel = new StackPanel();
            panel.Classes.Add("reduced-motion");
            var targets = new Animatable[]
            {
                new Border { Classes = { "motion-pane" } },
                new Border { Classes = { "motion-card" } },
                new Border { Classes = { "motion-expand" } },
                new Border { Classes = { "motion-dialog" } },
                new Button { Classes = { "motion-selection" } },
            };
            foreach (var target in targets)
            {
                panel.Children.Add((Control)target);
            }

            var window = new Window { Content = panel, Width = 320, Height = 200 };
            window.Show();

            foreach (var target in targets)
            {
                (target.Transitions?.Count ?? 0).ShouldBe(0, $"{target.GetType().Name} must have no transitions under reduced motion");
            }

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Without the reduced-motion class, the same catalogue targets do carry transitions (the override is what removes them).</summary>
    [Fact]
    public async Task FullMotionKeepsTheCatalogueTransitions()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var border = new Border { Classes = { "motion-pane" } };
            var window = new Window { Content = border, Width = 320, Height = 200 };
            window.Show();

            (border.Transitions?.Count ?? 0).ShouldBeGreaterThan(0, "motion-pane must set transitions under full motion");

            window.Close();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Every transition style in MotionStyles.axaml has a reduced-motion override with an empty Transitions setter.</summary>
    [Fact]
    public void EveryCatalogueTransitionHasAReducedMotionOverrideInTheSameFile()
    {
        var document = LoadThemeDocument("MotionStyles.axaml");
        var styles = document.Descendants()
            .Where(static element => string.Equals(element.Name.LocalName, "Style", StringComparison.Ordinal))
            .ToList();

        static string Selector(XElement style) => (string?)style.Attribute("Selector") ?? string.Empty;

        static bool SetsTransitions(XElement style) => style.Elements().Any(static element =>
            string.Equals(element.Name.LocalName, "Setter", StringComparison.Ordinal)
            && string.Equals((string?)element.Attribute("Property"), "Transitions", StringComparison.Ordinal)
            && element.Descendants().Any(static inner => inner.Name.LocalName.EndsWith("Transition", StringComparison.Ordinal)));

        static bool SetsEmptyTransitions(XElement style) => style.Elements().Any(static element =>
            string.Equals(element.Name.LocalName, "Setter", StringComparison.Ordinal)
            && string.Equals((string?)element.Attribute("Property"), "Transitions", StringComparison.Ordinal)
            && !element.Descendants().Any(static inner => inner.Name.LocalName.EndsWith("Transition", StringComparison.Ordinal)));

        var overridden = styles
            .Where(style => Selector(style).Contains("reduced-motion", StringComparison.Ordinal) && SetsEmptyTransitions(style))
            .Select(style => Selector(style).Split(' ').Last())
            .ToHashSet(StringComparer.Ordinal);

        var catalogue = styles
            .Where(style => !Selector(style).Contains("reduced-motion", StringComparison.Ordinal) && SetsTransitions(style))
            .Select(style => Selector(style).Split(' ').Last())
            .ToList();

        catalogue.ShouldNotBeEmpty("the catalogue must declare transition styles");
        foreach (var selector in catalogue)
        {
            overridden.Contains(selector).ShouldBeTrue($"{selector} needs a reduced-motion override in MotionStyles.axaml");
        }
    }

    private static XDocument LoadThemeDocument(string fileName)
    {
        var path = Path.Combine(ShellHarness.RepoRoot(), "src", "Autonogrammer.Native.Views", "Themes", fileName);
        File.Exists(path).ShouldBeTrue($"the theme file must exist at {path}");
        return XDocument.Load(path);
    }
}
