using Autonogrammer.Native.Views.AgentPanel;
using Autonogrammer.Native.Views.Avatars;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Avatars;

/// <summary>
/// The unified avatar (Phase 87): the initials derived from a display name, an explicit initials or emoji override, the
/// presence dot that only a presence tone shows, the disc brush a colour key selects, and the contrast of the initials
/// on every disc colour in both theme variants.
/// </summary>
public sealed class AvatarViewTests
{
    private static readonly string[] ColorKeys = ["purple", "teal", "amber", "rose", "green", "blue", "orange", "slate"];

    /// <summary>The initials of the first two words show, upper-case; a single word gives its first two characters.</summary>
    [Fact]
    public async Task InitialsDerivedFromTheDisplayNameAreShown()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var avatar = Show(new AvatarView { DisplayName = "Ada Lovelace" });
            avatar.CentreLabel.Text.ShouldBe("AL");
            AutomationProperties.GetName(avatar).ShouldBe("Ada Lovelace");
            avatar.Focusable.ShouldBeFalse();
            avatar.DiscBorder.Bounds.Width.ShouldBe(28, 1, "the disc is drawn at the Autonogrammer.Size.Avatar token");

            avatar.DisplayName = "ada";
            avatar.CentreLabel.Text.ShouldBe("AD");

            avatar.DisplayName = "A";
            avatar.CentreLabel.Text.ShouldBe("A?");

            avatar.DisplayName = null;
            avatar.CentreLabel.Text.ShouldBe("?");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>An explicit initials override wins over the derived initials.</summary>
    [Fact]
    public async Task ExplicitInitialsOverrideTheDerivedOnes()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var avatar = Show(new AvatarView { DisplayName = "Ada Lovelace", Initials = "XY" });
            avatar.CentreLabel.Text.ShouldBe("XY");

            avatar.Initials = null;
            avatar.CentreLabel.Text.ShouldBe("AL");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>An emoji wins over both the explicit and the derived initials; an icon key falls back to the initials.</summary>
    [Fact]
    public async Task EmojiOverridesInitialsAndAnIconKeyFallsBackToInitials()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var avatar = Show(new AvatarView { DisplayName = "Research", Emoji = "🚀", IconKey = "space-rocket" });
            avatar.CentreLabel.Text.ShouldBe("🚀");

            avatar.Emoji = null;
            avatar.CentreLabel.Text.ShouldBe("RE", "with no emoji and no glyph table, the icon key shows the initials");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The presence dot is hidden with no tone, and shows in the tone's fill class while a tone is set.</summary>
    [Fact]
    public async Task ThePresenceDotShowsOnlyWhileAPresenceToneIsSet()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var avatar = Show(new AvatarView { DisplayName = "Ada Lovelace" });
            avatar.PresenceDot.IsVisible.ShouldBeFalse();

            avatar.PresenceTone = StatusTone.Success;
            avatar.PresenceDot.IsVisible.ShouldBeTrue();
            avatar.PresenceDot.Classes.Contains(StatusGlyphs.FillClassOf(StatusTone.Success)).ShouldBeTrue();

            avatar.PresenceTone = StatusTone.Error;
            avatar.PresenceDot.Classes.Contains(StatusGlyphs.FillClassOf(StatusTone.Error)).ShouldBeTrue();
            avatar.PresenceDot.Classes.Contains(StatusGlyphs.FillClassOf(StatusTone.Success)).ShouldBeFalse();

            avatar.PresenceTone = null;
            avatar.PresenceDot.IsVisible.ShouldBeFalse();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The disc draws the brush of its colour key; changing the key changes the brush, and an unknown key falls back to purple.</summary>
    [Fact]
    public async Task TheDiscBrushFollowsTheColourKey()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var avatar = Show(new AvatarView { DisplayName = "Ada Lovelace" });
            var purple = BrushOf(avatar, "Autonogrammer.Color.Avatar.Purple");
            ((ISolidColorBrush)avatar.DiscBorder.Background!).Color.ShouldBe(purple, "purple is the default colour key");

            avatar.ColorKey = "teal";
            var window = (Window)TopLevel.GetTopLevel(avatar)!;
            window.UpdateLayout();
            var teal = BrushOf(avatar, "Autonogrammer.Color.Avatar.Teal");
            ((ISolidColorBrush)avatar.DiscBorder.Background!).Color.ShouldBe(teal);
            teal.ShouldNotBe(purple, "changing the colour key must change the disc brush");

            avatar.ColorKey = "not-a-colour";
            window.UpdateLayout();
            ((ISolidColorBrush)avatar.DiscBorder.Background!).Color.ShouldBe(purple, "an unknown colour key falls back to purple");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The initials text colour reads at 4.5:1 or better on every avatar disc colour, in both theme variants.</summary>
    [Fact]
    public async Task TheInitialsContrastWithEveryDiscColourInBothVariants()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            _ = Show(new AvatarView { DisplayName = "Ada Lovelace" });

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                var on = Resource<Color>("Autonogrammer.Color.AccentPurpleOn", variant);
                foreach (var colorKey in ColorKeys)
                {
                    var disc = Resource<Color>(AvatarView.BrushKeyFor(colorKey), variant);
                    ContrastRatio(on, disc).ShouldBeGreaterThanOrEqualTo(4.5, $"{variant}: initials on the {colorKey} disc must read at 4.5:1");
                }
            }
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private static AvatarView Show(AvatarView avatar)
    {
        var window = new Window { Content = avatar, Width = 200, Height = 200 };
        window.Show();
        window.UpdateLayout();
        return avatar;
    }

    private static Color BrushOf(AvatarView avatar, string key) => Resource<Color>(key, avatar.ActualThemeVariant);

    private static T Resource<T>(string key, ThemeVariant variant)
    {
        Application.Current!.TryGetResource(key, variant, out var value).ShouldBeTrue($"{key} must resolve in {variant}");
        if (value is ISolidColorBrush brush && typeof(T) == typeof(Color))
        {
            return (T)(object)brush.Color;
        }

        return (T)value!;
    }

    /// <summary>The WCAG 2.x contrast ratio of two colours, from 1:1 to 21:1.</summary>
    private static double ContrastRatio(Color first, Color second)
    {
        var firstLuminance = RelativeLuminance(first);
        var secondLuminance = RelativeLuminance(second);
        return (Math.Max(firstLuminance, secondLuminance) + 0.05) / (Math.Min(firstLuminance, secondLuminance) + 0.05);
    }

    private static double RelativeLuminance(Color colour)
    {
        static double Linearise(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linearise(colour.R)) + (0.7152 * Linearise(colour.G)) + (0.0722 * Linearise(colour.B));
    }
}
