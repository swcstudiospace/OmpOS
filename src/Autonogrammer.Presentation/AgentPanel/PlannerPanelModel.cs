using System.ComponentModel;
using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Presentation.Observable;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// The Planner panel of one session: the session's latest plan as a checklist, fed by
/// <see cref="Update(UiTree)"/> whenever the folded tree changes. The panel is expanded while a plan
/// is active and collapses to its progress count when the plan completes; a collapse or expansion the
/// user chose for the current plan is remembered over automatic changes, and a new plan starts from
/// the automatic rule again. One model serves one session, so the choice is per-session by construction.
/// </summary>
/// <remarks>
/// <para>
/// The panel also hosts the session's plan-mode gate (<see cref="Gate"/>, Phase 99-04): its header bar
/// carries the plan-mode toggle, so the bar stays while the panel is hosted — the toggle must be
/// reachable before any plan exists — and while the gate holds a proposal the checklist gives way to
/// the proposal: the editable steps and the approve and reject actions. Approving raises
/// <see cref="ExecutionApproved"/> with the submission the gate built; the model itself sends nothing.
/// While an approval is bound (the gate's submitted steps not yet superseded by the engine's next plan
/// update), the checklist shows the submitted steps.
/// </para>
/// <para>Not thread-safe: it runs on the UI context that owns the presentation models.</para>
/// </remarks>
public sealed class PlannerPanelModel : ObservableModel
{
    private PlannerSnapshot? _snapshot;
    private bool _isExpanded;
    private bool _userToggled;
    private string? _planId;
    private UiTree _tree = UiTree.Empty;

    /// <summary>Creates the panel over its own gate.</summary>
    public PlannerPanelModel()
        : this(null)
    {
    }

    /// <summary>Creates the panel over the session's gate, so the panel and the session's send path share one gate.</summary>
    /// <param name="gate">The session's plan gate. Null gives the panel a gate of its own.</param>
    public PlannerPanelModel(PlanGateModel? gate)
    {
        Gate = gate ?? new PlanGateModel();
        Gate.PropertyChanged += OnGateChanged;
    }

    /// <summary>Raised when the user approves the held plan: the submission the gate built, for the host to send as the run.</summary>
    public event EventHandler<PlanExecutionApprovedEventArgs>? ExecutionApproved;

    /// <summary>Gets the session's plan-mode gate.</summary>
    public PlanGateModel Gate { get; }

    /// <summary>Gets whether the session has a plan to show.</summary>
    public bool HasPlan => _snapshot is not null;

    /// <summary>Gets the current reading of the latest plan, or null when there is none.</summary>
    public PlannerSnapshot? Snapshot => _snapshot;

    /// <summary>Gets the checklist rows of the current plan, or none when there is no plan.</summary>
    public IReadOnlyList<PlannerStepRow> Rows => _snapshot?.Rows ?? [];

    /// <summary>Gets the progress sentence of the current plan, or an empty string when there is no plan.</summary>
    public string ProgressText => _snapshot?.ProgressText ?? string.Empty;

    /// <summary>Gets the transcript index of the plan block a step click scrolls to, or -1 when there is no plan.</summary>
    public int PlanBlockIndex => _snapshot?.BlockIndex ?? -1;

    /// <summary>Gets whether the checklist is expanded. The progress count shows either way.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        private set => SetProperty(ref _isExpanded, value);
    }

    /// <summary>Gets whether plan mode is on for the session.</summary>
    public bool IsPlanModeArmed => Gate.IsArmed;

    /// <summary>Gets whether the gate holds a plan awaiting the user's decision.</summary>
    public bool HasProposal => Gate.HasProposal;

    /// <summary>Gets whether the held plan may be approved (see <see cref="PlanGateModel.CanApprove"/>).</summary>
    public bool CanApprovePlan => Gate.CanApprove;

    /// <summary>Gets the notice to show when the last planning turn produced no plan, or null.</summary>
    public string? NoticeText => Gate.PlanningMissed ? PlannerCopy.NoPlanProduced : null;

    /// <summary>Re-reads the plan from the folded tree after it changed.</summary>
    /// <param name="tree">The folded UI tree.</param>
    public void Update(UiTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        _tree = tree;
        Gate.ObserveTree(tree);
        Refresh();
    }

    /// <summary>Collapses the checklist to its progress count, or expands it again. The choice holds for the current plan.</summary>
    public void ToggleExpanded()
    {
        _userToggled = true;
        IsExpanded = !_isExpanded;
    }

    /// <summary>Arms or disarms the session's plan mode at the gate.</summary>
    /// <param name="armed">True to arm, false to disarm.</param>
    public void SetPlanMode(bool armed) => Gate.SetArmed(armed);

    /// <summary>Changes the text of one step of the held plan.</summary>
    /// <param name="stepId">The step to change.</param>
    /// <param name="text">The new text.</param>
    public void UpdateProposedStepText(string stepId, string text) => Gate.UpdateStepText(stepId, text);

    /// <summary>Adds a blank step to the held plan.</summary>
    public void AddProposedStep() => Gate.AddStep();

    /// <summary>Removes one step from the held plan.</summary>
    /// <param name="stepId">The step to remove.</param>
    public void RemoveProposedStep(string stepId) => Gate.RemoveStep(stepId);

    /// <summary>Moves one step of the held plan by <paramref name="offset"/> places (negative is up).</summary>
    /// <param name="stepId">The step to move.</param>
    /// <param name="offset">How far to move it.</param>
    public void MoveProposedStep(string stepId, int offset) => Gate.MoveStep(stepId, offset);

    /// <summary>
    /// Approves the held plan at the gate and raises <see cref="ExecutionApproved"/> with the submission.
    /// Without a submittable plan nothing is raised and nothing is sent.
    /// </summary>
    public void ApprovePlan()
    {
        if (Gate.Approve() is { } approval)
        {
            ExecutionApproved?.Invoke(this, new PlanExecutionApprovedEventArgs(approval.Prompt));
        }
    }

    /// <summary>Rejects the held plan at the gate: it is discarded and nothing is submitted.</summary>
    public void RejectPlan() => Gate.Reject();

    private void OnGateChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var next = ReadSnapshot();
        if (!SameSnapshot(_snapshot, next))
        {
            _snapshot = next;
            NotifyPropertyChanged(nameof(Snapshot));
            NotifyPropertyChanged(nameof(HasPlan));
            NotifyPropertyChanged(nameof(Rows));
            NotifyPropertyChanged(nameof(ProgressText));
            NotifyPropertyChanged(nameof(PlanBlockIndex));
        }

        NotifyPropertyChanged(nameof(IsPlanModeArmed));
        NotifyPropertyChanged(nameof(HasProposal));
        NotifyPropertyChanged(nameof(CanApprovePlan));
        NotifyPropertyChanged(nameof(NoticeText));

        if (next is null)
        {
            _planId = null;
            _userToggled = false;
            IsExpanded = false;
            return;
        }

        if (Gate.HasProposal)
        {
            // A held plan is a decision the user owes: the checklist stays open while it waits.
            _planId = next.Plan.Id;
            IsExpanded = true;
            return;
        }

        if (!string.Equals(next.Plan.Id, _planId, StringComparison.Ordinal))
        {
            _planId = next.Plan.Id;
            _userToggled = false;
            IsExpanded = next.IsActive;
        }
        else if (!_userToggled)
        {
            IsExpanded = next.IsActive;
        }
    }

    private PlannerSnapshot? ReadSnapshot()
    {
        if (Gate.HasProposal)
        {
            var steps = new PlanStep[Gate.ProposedSteps.Count];
            for (var i = 0; i < steps.Length; i++)
            {
                var step = Gate.ProposedSteps[i];
                steps[i] = new PlanStep { Id = step.Id, Text = step.Text, Priority = step.Priority };
            }

            var plan = new PlanBlock { Id = Gate.ProposalBlockId ?? "gate-proposal", Steps = steps };
            return new PlannerSnapshot
            {
                Plan = plan,
                BlockIndex = IndexOfBlock(plan.Id),
                Rows = PlannerProjection.RowsOf(plan),
                CompletedCount = 0,
                ProgressText = PlannerCopy.AwaitingApproval,
            };
        }

        if (Gate.SubmittedSteps is { } submitted)
        {
            var plan = new PlanBlock { Id = Gate.SubmittedSourceBlockId ?? "gate-submitted", Steps = submitted };
            return new PlannerSnapshot
            {
                Plan = plan,
                BlockIndex = IndexOfBlock(plan.Id),
                Rows = PlannerProjection.RowsOf(plan),
                CompletedCount = 0,
                ProgressText = PlannerCopy.Progress(0, submitted.Count),
            };
        }

        return PlannerProjection.FromTree(_tree);
    }

    private int IndexOfBlock(string blockId)
    {
        for (var i = 0; i < _tree.Blocks.Count; i++)
        {
            if (string.Equals(_tree.Blocks[i].Id, blockId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool SameSnapshot(PlannerSnapshot? current, PlannerSnapshot? next)
    {
        if (current is null || next is null)
        {
            return current is null && next is null;
        }

        return ReferenceEquals(current.Plan, next.Plan) && current.BlockIndex == next.BlockIndex;
    }
}
