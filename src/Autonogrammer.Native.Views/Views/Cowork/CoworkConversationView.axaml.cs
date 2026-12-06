using System.ComponentModel;
using Autonogrammer.Contracts.Ui;
using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.Presentation.Cowork;
using Autonogrammer.Presentation.State;
using Avalonia.Controls;

namespace Autonogrammer.Native.Views.Cowork;

/// <summary>
/// The Cowork conversation: transcript, composer, then approvals. Image blocks go through <see cref="ViewMapping.CreateBlock"/>,
/// which draws them with the image block view. The transcript and the approvals follow their models as they change.
/// </summary>
public partial class CoworkConversationView : UserControl
{
    /// <summary>The class set when motion is reduced.</summary>
    public const string ReducedMotionClass = "reduced-motion";

    private CoworkConversationModel? _model;
    private PlannerPanelModel? _planner;
    private PropertyChangedEventHandler? _sessionChanged;
    private PropertyChangedEventHandler? _approvalsChanged;
    private IReadOnlyList<UiBlock>? _renderedBlocks;

    /// <summary>Creates the view.</summary>
    public CoworkConversationView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Bind(DataContext as CoworkConversationModel);
        Planner.StepActivated += (_, _) => JumpToPlan();
    }

    /// <summary>Gets the transcript region.</summary>
    public Border TranscriptRegion => Transcript;

    /// <summary>Gets the composer view.</summary>
    public CoworkComposerView ComposerView => Composer;

    /// <summary>Gets the approvals region.</summary>
    public StackPanel ApprovalsRegion => Approvals;

    private void Bind(CoworkConversationModel? model)
    {
        Unsubscribe();
        _model = model;
        _renderedBlocks = null;
        Classes.Set(ReducedMotionClass, model?.ReducedMotion == true);
        if (model is null)
        {
            TranscriptBlocks.Children.Clear();
            Approvals.Children.Clear();
            Composer.DataContext = null;
            _planner = null;
            Planner.DataContext = null;
            RefreshStatus();
            return;
        }

        Composer.DataContext = model.ComposerSurface;
        _planner = new PlannerPanelModel(model.PlanGate);
        Planner.DataContext = _planner;
        Planner.GateSubmissionEnabled = model.CanSendGatePrompts;

        // An approval at the gate (Phase 99-04) is submitted on the conversation's gate channel: the gate
        // built the prompt from the steps as the user left them. Without a channel the panel's approve
        // action is disabled (GateSubmissionEnabled), so this fires only when a submission can go out.
        _planner.ExecutionApproved += (_, e) =>
        {
            if (ReferenceEquals(_model, model))
            {
                _ = model.SendGatePromptAsync(e.Prompt);
            }
        };
        _planner.Update(model.Session.Tree);
        _sessionChanged = OnSessionChanged;
        _approvalsChanged = OnApprovalsChanged;
        model.Session.PropertyChanged += _sessionChanged;
        model.Approvals.PropertyChanged += _approvalsChanged;
        RenderTranscript();
        RenderApprovals();
        RefreshStatus();
    }

    private void Unsubscribe()
    {
        if (_model is null)
        {
            return;
        }

        if (_sessionChanged is not null)
        {
            _model.Session.PropertyChanged -= _sessionChanged;
        }

        if (_approvalsChanged is not null)
        {
            _model.Approvals.PropertyChanged -= _approvalsChanged;
        }
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(SessionViewModel.Tree), StringComparison.Ordinal))
        {
            CoworkUiThread.Run(RenderTranscript);
        }

        if (string.Equals(e.PropertyName, nameof(SessionViewModel.State), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(SessionViewModel.Announcement), StringComparison.Ordinal))
        {
            CoworkUiThread.Run(RefreshStatus);
        }
    }

    private void OnApprovalsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(CoworkApprovalQueue.Cards), StringComparison.Ordinal))
        {
            CoworkUiThread.Run(RenderApprovals);
            CoworkUiThread.Run(RefreshStatus);
        }
    }

    // The status row (Phase 99-02): the working mark follows the session - pulsing while a turn streams, steady
    // while an approval waits on the user, hidden while idle - and the announcement words beside it are the polite
    // live region it is paired with. The row shows while either has something to say.
    private void RefreshStatus()
    {
        if (_model is null)
        {
            WorkingMarkView.Mode = WorkingMarkMode.Hidden;
            StatusLine.Text = string.Empty;
            StatusRow.IsVisible = false;
            return;
        }

        WorkingMarkView.Mode = WorkingMarkClassifier.Classify(
            _model.Session.State,
            waitingOnUser: _model.Approvals.Cards.Count > 0,
            working: false);
        StatusLine.Text = _model.Session.Announcement ?? string.Empty;
        StatusRow.IsVisible = WorkingMarkView.Mode != WorkingMarkMode.Hidden || StatusLine.Text.Length > 0;
    }

    /// <summary>Rebuilds the transcript when the block list changed. Streamed text that does not change the blocks does not rebuild it.</summary>
    private void RenderTranscript()
    {
        if (_model is null)
        {
            return;
        }

        var blocks = _model.Session.Tree.Blocks;
        if (ReferenceEquals(blocks, _renderedBlocks))
        {
            return;
        }

        _renderedBlocks = blocks;
        TranscriptBlocks.Children.Clear();
        foreach (var block in blocks)
        {
            TranscriptBlocks.Children.Add(ViewMapping.CreateBlock(block));
        }

        _planner?.Update(_model.Session.Tree);
    }

    /// <summary>Scrolls the transcript to the plan block the Planner panel reads, when a step is activated.</summary>
    private void JumpToPlan()
    {
        if (_planner is null)
        {
            return;
        }

        var index = _planner.PlanBlockIndex;
        if (index >= 0 && index < TranscriptBlocks.Children.Count)
        {
            TranscriptBlocks.Children[index].BringIntoView();
        }
    }

    private void RenderApprovals()
    {
        if (_model is null)
        {
            return;
        }

        Approvals.Children.Clear();
        foreach (var card in _model.Approvals.Cards)
        {
            Approvals.Children.Add(new CoworkApprovalCard { DataContext = card });
        }
    }
}
