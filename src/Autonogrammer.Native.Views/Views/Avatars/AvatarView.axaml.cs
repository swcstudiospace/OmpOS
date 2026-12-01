using Autonogrammer.Native.Views.AgentPanel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;

namespace Autonogrammer.Native.Views.Avatars;

/// <summary>
/// The unified avatar of a user, an agent or a space (Phase 87): a disc at the <c>Autonogrammer.Size.Avatar</c> token holding an
/// emoji, or the initials of a <see cref="DisplayName"/>, on the colour role of a <see cref="ColorKey"/>, with an optional presence
/// dot in the colour role of a <see cref="PresenceTone"/> at its corner. An explicit <see cref="Initials"/> wins over the derived
/// initials; an <see cref="Emoji"/> wins over both. An <see cref="IconKey"/> names a future glyph: there is no avatar glyph table,
/// so the initials show as the fallback until one exists. It is not a tab stop and is raw to assistive technology; the accessible
/// name is the display name, and the row that owns the avatar carries the meaning in words.
/// </summary>
internal partial class AvatarView : UserControl
{
    /// <summary>The display name the initials are derived from and the accessible name is taken from.</summary>
    public static readonly StyledProperty<string?> DisplayNameProperty =
        AvaloniaProperty.Register<AvatarView, string?>(nameof(DisplayName));

    /// <summary>The initials to show, overriding the ones derived from <see cref="DisplayName"/>.</summary>
    public static readonly StyledProperty<string?> InitialsProperty =
        AvaloniaProperty.Register<AvatarView, string?>(nameof(Initials));

    /// <summary>The emoji to show instead of the initials.</summary>
    public static readonly StyledProperty<string?> EmojiProperty =
        AvaloniaProperty.Register<AvatarView, string?>(nameof(Emoji));

    /// <summary>The key of a future avatar glyph. It is not drawn yet; the initials are its fallback.</summary>
    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<AvatarView, string?>(nameof(IconKey));

    /// <summary>The stable colour key of the disc, one of <c>purple teal amber rose green blue orange slate</c>.</summary>
    public static readonly StyledProperty<string> ColorKeyProperty =
        AvaloniaProperty.Register<AvatarView, string>(nameof(ColorKey), "purple");

    /// <summary>The colour role of the presence dot, or null when there is no presence dot.</summary>
    public static readonly StyledProperty<StatusTone?> PresenceToneProperty =
        AvaloniaProperty.Register<AvatarView, StatusTone?>(nameof(PresenceTone));

    private StatusTone? _drawnPresence;

    /// <summary>Creates an avatar with no name, the purple disc and no presence dot.</summary>
    public AvatarView()
    {
        InitializeComponent();
        Refresh();
    }

    /// <summary>Gets or sets the display name the initials are derived from and the accessible name is taken from.</summary>
    public string? DisplayName
    {
        get => GetValue(DisplayNameProperty);
        set => SetValue(DisplayNameProperty, value);
    }

    /// <summary>Gets or sets the initials to show, overriding the ones derived from <see cref="DisplayName"/>.</summary>
    public string? Initials
    {
        get => GetValue(InitialsProperty);
        set => SetValue(InitialsProperty, value);
    }

    /// <summary>Gets or sets the emoji to show instead of the initials.</summary>
    public string? Emoji
    {
        get => GetValue(EmojiProperty);
        set => SetValue(EmojiProperty, value);
    }

    /// <summary>Gets or sets the key of a future avatar glyph. It is not drawn yet; the initials are its fallback.</summary>
    public string? IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    /// <summary>Gets or sets the stable colour key of the disc. An unknown key draws the purple disc.</summary>
    public string ColorKey
    {
        get => GetValue(ColorKeyProperty);
        set => SetValue(ColorKeyProperty, value);
    }

    /// <summary>Gets or sets the colour role of the presence dot, or null when there is no presence dot.</summary>
    public StatusTone? PresenceTone
    {
        get => GetValue(PresenceToneProperty);
        set => SetValue(PresenceToneProperty, value);
    }

    /// <summary>Gets the disc, for the tests.</summary>
    internal Border DiscBorder => Disc;

    /// <summary>Gets the centred text, for the tests.</summary>
    internal TextBlock CentreLabel => Label;

    /// <summary>Gets the presence dot, for the tests.</summary>
    internal Border PresenceDot => Dot;

    /// <summary>
    /// Derives the initials of a display name: the upper-case first letters of its first two words, or the first two characters
    /// of a single word. A single-character name is padded with <c>?</c> and an empty or whitespace-only name reads <c>?</c>.
    /// </summary>
    /// <param name="displayName">The display name, or null.</param>
    /// <returns>The initials.</returns>
    internal static string InitialsFor(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return "?";
        }

        var words = displayName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length >= 2)
        {
            return new string(
            [
                char.ToUpperInvariant(words[0][0]),
                char.ToUpperInvariant(words[1][0]),
            ]);
        }

        var word = words[0];
        return word.Length == 1
            ? $"{char.ToUpperInvariant(word[0])}?"
            : word[..2].ToUpperInvariant();
    }

    /// <summary>Returns the disc brush token of a colour key. An unknown, empty or null key names the purple disc.</summary>
    /// <param name="colorKey">The colour key, in any casing, or null.</param>
    /// <returns>A token name such as <c>Autonogrammer.Color.Avatar.Purple</c>.</returns>
    internal static string BrushKeyFor(string? colorKey)
    {
        var key = colorKey?.Trim();
        var name =
            string.Equals(key, "teal", StringComparison.OrdinalIgnoreCase) ? "Teal"
            : string.Equals(key, "amber", StringComparison.OrdinalIgnoreCase) ? "Amber"
            : string.Equals(key, "rose", StringComparison.OrdinalIgnoreCase) ? "Rose"
            : string.Equals(key, "green", StringComparison.OrdinalIgnoreCase) ? "Green"
            : string.Equals(key, "blue", StringComparison.OrdinalIgnoreCase) ? "Blue"
            : string.Equals(key, "orange", StringComparison.OrdinalIgnoreCase) ? "Orange"
            : string.Equals(key, "slate", StringComparison.OrdinalIgnoreCase) ? "Slate"
            : "Purple";

        return "Autonogrammer.Color.Avatar." + name;
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == DisplayNameProperty
            || change.Property == InitialsProperty
            || change.Property == EmojiProperty
            || change.Property == IconKeyProperty
            || change.Property == ColorKeyProperty
            || change.Property == PresenceToneProperty)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        Label.Text = !string.IsNullOrWhiteSpace(Emoji)
            ? Emoji.Trim()
            : !string.IsNullOrWhiteSpace(Initials)
                ? Initials.Trim()
                : InitialsFor(DisplayName);

        AutomationProperties.SetName(this, DisplayName);

        _ = Disc.Bind(Border.BackgroundProperty, Disc.GetResourceObservable(BrushKeyFor(ColorKey)));

        if (_drawnPresence is { } drawn)
        {
            Dot.Classes.Remove(StatusGlyphs.FillClassOf(drawn));
        }

        _drawnPresence = PresenceTone;
        Dot.IsVisible = _drawnPresence is not null;
        if (_drawnPresence is { } presence)
        {
            Dot.Classes.Add(StatusGlyphs.FillClassOf(presence));
        }
    }
}
