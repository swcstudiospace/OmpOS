using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;

namespace Autonogrammer.Native.Views.AgentPanel;

/// <summary>
/// The streaming indicator of the thread header (Phase 83-03): three dots that breathe in sequence while the session streams. It follows
/// the skeleton-pulse precedent: the wave classes are added only while motion is full, so under reduced motion the dots stand still at
/// full opacity. The control never changes size - inactive only turns the dots transparent - so the header layout never shifts, and the
/// status words of the chip beside it remain the static cue that carries the meaning.
/// </summary>
internal partial class StreamingIndicator : UserControl
{
    /// <summary>Whether the session is streaming: the dots show, and breathe while motion is full.</summary>
    public static readonly StyledProperty<bool> ActiveProperty =
        AvaloniaProperty.Register<StreamingIndicator, bool>(nameof(Active));

    private static readonly string[] WaveClasses = ["wave-0", "wave-1", "wave-2"];

    private bool _attached;

    /// <summary>Creates a still, transparent indicator.</summary>
    public StreamingIndicator()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets whether the session is streaming.</summary>
    public bool Active
    {
        get => GetValue(ActiveProperty);
        set => SetValue(ActiveProperty, value);
    }

    /// <summary>Gets the dots, for the tests.</summary>
    internal IReadOnlyList<Ellipse> DotList => [Dot0, Dot1, Dot2];

    /// <summary>Gets whether the dots breathe at the moment: active, attached and under full motion.</summary>
    internal bool IsBreathing => Active && _attached && Dot0.Classes.Contains(WaveClasses[0]);

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _attached = true;
        Refresh();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        _attached = false;
        Refresh();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ActiveProperty)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        Dots.Opacity = Active ? 1 : 0;

        var breathe = Active && _attached && !MotionProbe.IsReduced(this);
        var dots = DotList;
        for (var index = 0; index < dots.Count; index++)
        {
            if (breathe)
            {
                if (!dots[index].Classes.Contains(WaveClasses[index]))
                {
                    dots[index].Classes.Add(WaveClasses[index]);
                }
            }
            else
            {
                dots[index].Classes.Remove(WaveClasses[index]);
            }
        }
    }
}
