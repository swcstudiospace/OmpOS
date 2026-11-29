using Avalonia;
using Avalonia.Controls;

namespace Autonogrammer.Native.Views.AgentPanel;

/// <summary>
/// The avatar of one agent (Phase 83-03): a disc holding the status glyph of an <see cref="IconKey"/>, with a presence dot filled in the
/// colour role of a <see cref="Tone"/> at its corner. It is the presence element of the Agents rail: the dot and the glyph say at a glance
/// what the status words beside the row say in full, so the colour never carries the meaning alone. It is not a tab stop and is raw to
/// assistive technology, like the glyph it holds.
/// </summary>
internal partial class AgentAvatar : UserControl
{
    /// <summary>The glyph key from the glyph table.</summary>
    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<AgentAvatar, string?>(nameof(IconKey));

    /// <summary>The colour role of the presence dot.</summary>
    public static readonly StyledProperty<StatusTone> ToneProperty =
        AvaloniaProperty.Register<AgentAvatar, StatusTone>(nameof(Tone), StatusTone.Secondary);

    private StatusTone _drawnTone = StatusTone.Secondary;

    /// <summary>Creates an avatar with no glyph and a quiet dot.</summary>
    public AgentAvatar()
    {
        InitializeComponent();
        Dot.Classes.Add(StatusGlyphs.FillClassOf(_drawnTone));
    }

    /// <summary>Gets or sets the glyph key.</summary>
    public string? IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    /// <summary>Gets or sets the colour role of the presence dot.</summary>
    public StatusTone Tone
    {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    /// <summary>Gets the presence dot, for the tests.</summary>
    internal Border PresenceDot => Dot;

    /// <summary>Gets the glyph inside the disc, for the tests.</summary>
    internal StageIcon Glyph => Icon;

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IconKeyProperty)
        {
            Icon.IconKey = IconKey;
        }
        else if (change.Property == ToneProperty)
        {
            Dot.Classes.Remove(StatusGlyphs.FillClassOf(_drawnTone));
            _drawnTone = Tone;
            Dot.Classes.Add(StatusGlyphs.FillClassOf(_drawnTone));
        }
    }
}
