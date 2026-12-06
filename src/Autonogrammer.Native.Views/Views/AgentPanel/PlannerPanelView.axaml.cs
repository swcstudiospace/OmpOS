using Autonogrammer.Presentation.AgentPanel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace Autonogrammer.Native.Views.AgentPanel;

/// <summary>
/// The Planner panel: the session's latest plan as a checklist pinned above the composer. It redraws when
/// its <see cref="PlannerPanelModel"/> changes: the header's progress count always shows, the step rows
/// show while the model is expanded, and each row is a button that raises <see cref="StepActivated"/> so
/// the shell can scroll the transcript to the plan block. The glyphs are decorative; every row's status
/// is words beside the glyph and in the row's accessible name.
/// </summary>
internal partial class PlannerPanelView : UserControl
{
    private readonly ModelWatcher<PlannerPanelModel> _watch;

    /// <summary>Creates the panel with no model.</summary>
    public PlannerPanelView()
    {
        InitializeComponent();
        _watch = new ModelWatcher<PlannerPanelModel>(Render);
    }

    /// <summary>Raised when the user activates a step row: the shell scrolls the transcript to the plan block.</summary>
    public event EventHandler<PlannerStepActivatedEventArgs>? StepActivated;

    /// <summary>Gets the toggle button of the header.</summary>
    internal Button Toggle => ToggleButton;

    /// <summary>Gets the panel's step rows, in plan order.</summary>
    internal IReadOnlyList<Button> StepRows => StepsPanel.Children.OfType<Button>().ToArray();

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _watch.Set(DataContext as PlannerPanelModel);
        Render();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _watch.Set(DataContext as PlannerPanelModel);
        Render();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _watch.Set(null);
    }

    private void OnToggleClick(object? sender, RoutedEventArgs e) => _watch.Model?.ToggleExpanded();

    private void OnStepClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string stepId })
        {
            StepActivated?.Invoke(this, new PlannerStepActivatedEventArgs(stepId));
        }
    }

    private void Render()
    {
        var model = _watch.Model;
        ToggleButton.Content = model?.IsExpanded == true ? PlannerCopy.Collapse : PlannerCopy.Expand;
        AutomationProperties.SetName(
            ToggleButton,
            model?.IsExpanded == true ? PlannerCopy.CollapseName : PlannerCopy.ExpandName);

        StepsPanel.Children.Clear();
        if (model is null || !model.IsExpanded)
        {
            StepsPanel.IsVisible = false;
            return;
        }

        StepsPanel.IsVisible = true;
        foreach (var row in model.Rows)
        {
            StepsPanel.Children.Add(StepRow(row));
        }
    }

    private Button StepRow(PlannerStepRow row)
    {
        var icon = new StageIcon
        {
            IconKey = row.IconKey,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(icon, 0);

        var text = new TextBlock
        {
            Text = row.Text,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        text.Classes.Add("plan-step");
        Grid.SetColumn(text, 1);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
            ColumnSpacing = 8,
        };
        grid.Children.Add(icon);
        grid.Children.Add(text);

        if (row.PriorityText is not null)
        {
            var priority = MutedText(row.PriorityText);
            Grid.SetColumn(priority, 2);
            grid.Children.Add(priority);
        }

        var status = MutedText(row.StatusText);
        Grid.SetColumn(status, 3);
        grid.Children.Add(status);

        var button = new Button
        {
            Content = grid,
            Tag = row.StepId,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        button.Classes.Add("ghost");
        button.Classes.Add("plan-step-row");
        AutomationProperties.SetName(button, row.AccessibleName);
        button.Click += OnStepClick;
        return button;
    }

    private static TextBlock MutedText(string text)
    {
        var block = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        block.Classes.Add("muted");
        return block;
    }
}
