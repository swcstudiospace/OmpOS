using Autonogrammer.Presentation.AgentPanel;
using Avalonia;
using Avalonia.Controls;

namespace Autonogrammer.Native.Views.AgentPanel;

/// <summary>
/// The working mark of a chat surface (Phase 99-02): the Autonogrammer brand mark at the left end of the status
/// row, glowing while the agent works. In <see cref="WorkingMarkMode.Pulsing"/> the accent halo behind the mark
/// breathes on the catalogue's <c>motion-glow-pulse</c> entry; in <see cref="WorkingMarkMode.Steady"/> (the agent
/// waits on the user) the halo stands lit; in <see cref="WorkingMarkMode.Hidden"/> both layers are transparent.
/// The pulse class is added only while motion is full, so under reduced motion the halo stands at the level the
/// mode set - the skeleton-pulse precedent of <see cref="StreamingIndicator"/>. The control never changes size:
/// its slot is reserved, so the mark's comings and goings never shift the layout. The mark is decorative - the
/// status words beside it carry the meaning - and it is run-state only: panel loading shows no mark.
/// </summary>
internal partial class WorkingMark : UserControl
{
    /// <summary>How the mark shows: hidden while idle, steady while the agent waits on the user, pulsing while it works.</summary>
    public static readonly StyledProperty<WorkingMarkMode> ModeProperty =
        AvaloniaProperty.Register<WorkingMark, WorkingMarkMode>(nameof(Mode));

    private const string PulseClass = "motion-glow-pulse";

    private bool _attached;

    /// <summary>Creates a hidden mark.</summary>
    public WorkingMark()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets how the mark shows.</summary>
    public WorkingMarkMode Mode
    {
        get => GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    /// <summary>Gets the halo layer, for the tests.</summary>
    internal Border HaloLayer => Halo;

    /// <summary>Gets the brand mark image, for the tests.</summary>
    internal Image MarkImage => Mark;

    /// <summary>Gets whether the halo breathes at the moment: pulsing, attached and under full motion.</summary>
    internal bool IsPulsing => Mode == WorkingMarkMode.Pulsing && _attached && Halo.Classes.Contains(PulseClass);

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

        if (change.Property == ModeProperty)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        Mark.Opacity = Mode == WorkingMarkMode.Hidden ? 0 : 1;
        Halo.Opacity = Mode switch
        {
            WorkingMarkMode.Steady => 0.85,
            WorkingMarkMode.Pulsing => 1,
            _ => 0,
        };

        var pulse = Mode == WorkingMarkMode.Pulsing && _attached && !MotionProbe.IsReduced(this);
        if (pulse)
        {
            if (!Halo.Classes.Contains(PulseClass))
            {
                Halo.Classes.Add(PulseClass);
            }
        }
        else
        {
            Halo.Classes.Remove(PulseClass);
        }
    }
}
