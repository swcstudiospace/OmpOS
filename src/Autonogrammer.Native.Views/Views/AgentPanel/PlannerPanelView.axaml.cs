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
/// <remarks>
/// The header also carries the plan-mode toggle of the session's gate (Phase 99-04). While the gate holds
/// a plan, the rows are editors — a text box per step, with move and remove beside it — and the gate
/// actions (add a step, approve, reject) show under them. Editor rows are rebuilt only when the held
/// plan's shape changes, never on a text edit, so typing in a step never loses the caret. Approving calls
/// the model's approve, which raises the model's <see cref="PlannerPanelModel.ExecutionApproved"/> for
/// the host to send; the view itself sends nothing.
/// </remarks>
internal partial class PlannerPanelView : UserControl
{
    private readonly ModelWatcher<PlannerPanelModel> _watch;
    private string? _stepsSignature;
    private bool _renderingSteps;

    /// <summary>Creates the panel with no model.</summary>
    public PlannerPanelView()
    {
        InitializeComponent();
        _watch = new ModelWatcher<PlannerPanelModel>(Render);
    }

    /// <summary>Raised when the user activates a step row: the shell scrolls the transcript to the plan block.</summary>
    public event EventHandler<PlannerStepActivatedEventArgs>? StepActivated;

    /// <summary>
    /// Gets or sets whether an approval may be submitted from this surface. A host without a send channel
    /// for the gate (Cowork without one) sets it false: the held plan still shows, with its approve action
    /// disabled rather than faked. It starts true.
    /// </summary>
    public bool GateSubmissionEnabled { get; set; } = true;

    /// <summary>Gets the toggle button of the header.</summary>
    internal Button Toggle => ToggleButton;

    /// <summary>Gets the plan-mode toggle button of the header.</summary>
    internal Button PlanModeToggle => PlanModeButton;

    /// <summary>Gets the approve button of the gate actions.</summary>
    internal Button ApproveGate => ApproveButton;

    /// <summary>Gets the panel's step rows, in plan order.</summary>
    internal IReadOnlyList<Button> StepRows => StepsPanel.Children.OfType<Button>().ToArray();

    /// <summary>Gets the panel's step editors while a plan is held, in plan order.</summary>
    internal IReadOnlyList<TextBox> StepEditors => StepsPanel.Children.OfType<Grid>()
        .Select(static row => row.Children.OfType<TextBox>().First())
        .ToArray();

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

    private void OnPlanModeClick(object? sender, RoutedEventArgs e)
    {
        if (_watch.Model is { } model)
        {
            model.SetPlanMode(!model.IsPlanModeArmed);
        }
    }

    private void OnAddStepClick(object? sender, RoutedEventArgs e) => _watch.Model?.AddProposedStep();

    private void OnApproveClick(object? sender, RoutedEventArgs e) => _watch.Model?.ApprovePlan();

    private void OnRejectClick(object? sender, RoutedEventArgs e) => _watch.Model?.RejectPlan();

    private void OnStepClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string stepId })
        {
            StepActivated?.Invoke(this, new PlannerStepActivatedEventArgs(stepId));
        }
    }

    private void OnStepTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_renderingSteps || sender is not TextBox { Tag: string stepId } editor)
        {
            return;
        }

        _watch.Model?.UpdateProposedStepText(stepId, editor.Text ?? string.Empty);
    }

    private void OnMoveStepClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: (string stepId, int offset) })
        {
            _watch.Model?.MoveProposedStep(stepId, offset);
        }
    }

    private void OnRemoveStepClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string stepId })
        {
            _watch.Model?.RemoveProposedStep(stepId);
        }
    }

    private void Render()
    {
        var model = _watch.Model;
        ToggleButton.Content = model?.IsExpanded == true ? PlannerCopy.Collapse : PlannerCopy.Expand;
        AutomationProperties.SetName(
            ToggleButton,
            model?.IsExpanded == true ? PlannerCopy.CollapseName : PlannerCopy.ExpandName);
        ToggleButton.IsVisible = model?.HasPlan == true && model?.HasProposal != true;

        PlanModeButton.Content = model?.IsPlanModeArmed == true ? PlannerCopy.PlanModeOn : PlannerCopy.PlanModeOff;
        AutomationProperties.SetName(PlanModeButton, PlannerCopy.PlanModeName(model?.IsPlanModeArmed == true));

        NoticeLine.Text = model?.NoticeText ?? string.Empty;
        NoticeLine.IsVisible = model?.NoticeText is not null;

        ApproveButton.IsEnabled = model?.CanApprovePlan == true && GateSubmissionEnabled;
        GateActions.IsVisible = model?.HasProposal == true;

        var signature = StepsSignature(model);
        if (string.Equals(signature, _stepsSignature, StringComparison.Ordinal))
        {
            return;
        }

        _stepsSignature = signature;
        _renderingSteps = true;
        try
        {
            StepsPanel.Children.Clear();
            if (model is null || !model.IsExpanded)
            {
                StepsPanel.IsVisible = false;
                return;
            }

            StepsPanel.IsVisible = true;
            if (model.HasProposal)
            {
                foreach (var step in model.Gate.ProposedSteps)
                {
                    StepsPanel.Children.Add(StepEditor(step));
                }
            }
            else
            {
                foreach (var row in model.Rows)
                {
                    StepsPanel.Children.Add(StepRow(row));
                }
            }
        }
        finally
        {
            _renderingSteps = false;
        }
    }

    private static string StepsSignature(PlannerPanelModel? model)
    {
        if (model is null)
        {
            return "none";
        }

        var steps = model.HasProposal
            ? string.Join(",", model.Gate.ProposedSteps.Select(static step => step.Id))
            : string.Join(",", model.Rows.Select(static row => row.StepId));
        return $"{model.HasProposal}|{model.IsExpanded}|{model.Snapshot?.Plan.Id}|{steps}";
    }

    private Grid StepEditor(PlanGateStep step)
    {
        var editor = new TextBox
        {
            Text = step.Text,
            Tag = step.Id,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(editor, PlannerCopy.StepTextName);
        editor.TextChanged += OnStepTextChanged;
        Grid.SetColumn(editor, 0);

        var up = EditorButton("▲", PlannerCopy.MoveStepUpName, (step.Id, -1));
        up.Click += OnMoveStepClick;
        Grid.SetColumn(up, 1);

        var down = EditorButton("▼", PlannerCopy.MoveStepDownName, (step.Id, 1));
        down.Click += OnMoveStepClick;
        Grid.SetColumn(down, 2);

        var remove = EditorButton("✕", PlannerCopy.RemoveStepName, step.Id);
        remove.Click += OnRemoveStepClick;
        Grid.SetColumn(remove, 3);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"),
            ColumnSpacing = 8,
        };
        grid.Children.Add(editor);
        grid.Children.Add(up);
        grid.Children.Add(down);
        grid.Children.Add(remove);
        return grid;
    }

    private static Button EditorButton(string glyph, string name, object tag)
    {
        var button = new Button { Content = glyph, Tag = tag };
        button.Classes.Add("ghost");
        AutomationProperties.SetName(button, name);
        return button;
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
