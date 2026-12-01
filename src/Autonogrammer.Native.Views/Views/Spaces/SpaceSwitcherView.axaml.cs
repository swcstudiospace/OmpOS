using Autonogrammer.Native.Views.Avatars;
using Autonogrammer.Presentation.Avatars;
using Autonogrammer.Presentation.Spaces;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Autonogrammer.Native.Views.Spaces;

/// <summary>
/// The Space switcher (Phase 88): one focusable button per <see cref="SpaceRow"/> in a vertical stack, each holding
/// the Space's <see cref="AvatarView"/>, its name and, secondarily, the name of the workspace set it wraps. The
/// button of the active Space carries the <c>Selected</c> class. Clicking a button raises
/// <see cref="SpaceSelected"/> with the Space identifier; with no Spaces it shows the empty words and a
/// Create space button that raises <see cref="CreateRequested"/>.
/// </summary>
internal partial class SpaceSwitcherView : UserControl
{
    /// <summary>The Spaces to list, in display order.</summary>
    public static readonly StyledProperty<IReadOnlyList<SpaceRow>?> SpacesProperty =
        AvaloniaProperty.Register<SpaceSwitcherView, IReadOnlyList<SpaceRow>?>(nameof(Spaces));

    /// <summary>The identifier of the active Space, or null to fall back to the row flagged active.</summary>
    public static readonly StyledProperty<string?> ActiveIdProperty =
        AvaloniaProperty.Register<SpaceSwitcherView, string?>(nameof(ActiveId));

    /// <summary>Creates a switcher showing the empty state.</summary>
    public SpaceSwitcherView()
    {
        InitializeComponent();
        CreateSpaceButton.Click += (_, _) => CreateRequested?.Invoke(this, EventArgs.Empty);
        Refresh();
    }

    /// <summary>Occurs when a Space button is clicked. The arguments carry the Space identifier.</summary>
    public event EventHandler<SpaceSelectedEventArgs>? SpaceSelected;

    /// <summary>Occurs when Create space is clicked in the empty state.</summary>
    public event EventHandler? CreateRequested;

    /// <summary>Gets or sets the Spaces to list, in display order. Null shows the empty state.</summary>
    public IReadOnlyList<SpaceRow>? Spaces
    {
        get => GetValue(SpacesProperty);
        set => SetValue(SpacesProperty, value);
    }

    /// <summary>
    /// Gets or sets the identifier of the active Space. When null, the row whose <see cref="SpaceRow.IsActive"/>
    /// is set is the active one; an identifier naming no listed Space leaves none active.
    /// </summary>
    public string? ActiveId
    {
        get => GetValue(ActiveIdProperty);
        set => SetValue(ActiveIdProperty, value);
    }

    /// <summary>Gets the Space buttons in display order, for the tests.</summary>
    internal IReadOnlyList<Button> SpaceButtons => SpaceRows.Children.OfType<Button>().ToArray();

    /// <summary>Gets the empty-state panel, for the tests.</summary>
    internal StackPanel EmptyState => EmptyPanel;

    /// <summary>Gets the empty-state words, for the tests.</summary>
    internal TextBlock EmptyWords => EmptyText;

    /// <summary>Gets the Create space button of the empty state, for the tests.</summary>
    internal Button CreateButton => CreateSpaceButton;

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == SpacesProperty || change.Property == ActiveIdProperty)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var spaces = Spaces ?? [];
        SpaceRows.Children.Clear();
        foreach (var space in spaces)
        {
            SpaceRows.Children.Add(RowButton(space));
        }

        SpaceRows.IsVisible = spaces.Count > 0;
        EmptyPanel.IsVisible = spaces.Count == 0;
    }

    private Button RowButton(SpaceRow space)
    {
        var isActive = ActiveId is not null
            ? string.Equals(space.Id, ActiveId, StringComparison.Ordinal)
            : space.IsActive;

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.Children.Add(RowAvatar(space));
        content.Children.Add(RowLabels(space));

        var button = new Button
        {
            Focusable = true,
            Content = content,
            Tag = space.Id,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        };
        button.Classes.Add("space-row");
        if (isActive)
        {
            button.Classes.Add("Selected");
        }

        ApplyAutomation(button, space, isActive);
        button.Click += (_, _) => SpaceSelected?.Invoke(this, new SpaceSelectedEventArgs(space.Id));
        return button;
    }

    private static AvatarView RowAvatar(SpaceRow space) => new()
    {
        DisplayName = space.Name,
        IconKey = space.IconKey,
        ColorKey = space.ColorKey ?? AvatarPalette.ColorKeyFor(space.Id),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static StackPanel RowLabels(SpaceRow space)
    {
        var name = new TextBlock
        {
            Text = space.Name,
            TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        name.Classes.Add("space-name");

        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(name);
        if (!string.IsNullOrWhiteSpace(space.WorkspaceName))
        {
            var workspace = new TextBlock
            {
                Text = space.WorkspaceName,
                TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            };
            workspace.Classes.Add("muted");
            workspace.Classes.Add("small");
            labels.Children.Add(workspace);
        }

        return labels;
    }

    private static void ApplyAutomation(Button button, SpaceRow space, bool isActive)
    {
        AutomationProperties.SetName(button, space.Name);
        if (isActive)
        {
            AutomationProperties.SetItemStatus(button, "Active space");
        }
    }
}
