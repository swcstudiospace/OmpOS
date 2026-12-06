using System.Globalization;
using System.Text;
using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Presentation.Observable;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// The plan-mode gate of one session (Phase 99-04): while armed, a send becomes a planning request, the
/// plan the engine returns is held as a proposal, and only an explicit approve submits a run — with the
/// steps exactly as the user left them, edits included. Rejecting, disarming or dismissing the gate
/// discards the proposal and never submits anything.
/// </summary>
/// <remarks>
/// <para>
/// The gate is app-side by evidence, not preference. The engine's one plan-approval hook on the ACP wire
/// (omp 19.4.5, <c>elicitation/create</c> from its plan-proposal handler) fires only for a client that
/// advertises elicitation, which this app does not, and its answer is a single choice —
/// <c>Approve and execute</c> or <c>Refine plan</c> — over a preview of the plan's first twelve lines:
/// edited entries cannot travel back over it. So the approved plan is submitted as the run's instruction
/// over the ordinary prompt path, and the checklist binds to the submitted steps until the engine's next
/// plan update supersedes them.
/// </para>
/// <para>
/// No silent approval, by construction: the gate holds no timer and no clock, so nothing approves with
/// time; it is created per session runtime in the <see cref="PlanGateState.Off"/> state, so a reconnected
/// or restored session starts unarmed with nothing held; editing a step changes only its text; and the
/// one producer of a <see cref="PlanApproval"/> is <see cref="Approve"/>, which a view calls only from
/// the user's approve action.
/// </para>
/// <para>Not thread-safe: it runs on the UI context that owns the presentation models.</para>
/// </remarks>
public sealed class PlanGateModel : ObservableModel
{
    private readonly List<PlanGateStep> _proposedSteps = [];
    private PlanGateState _state = PlanGateState.Off;
    private string? _request;
    private string? _planBlockIdWhenPlanningBegan;
    private string? _proposalBlockId;
    private IReadOnlyList<PlanStep>? _submittedSteps;
    private string? _submittedSourceBlockId;
    private bool _planningMissed;
    private int _addedSteps;

    /// <summary>Gets the gate's state.</summary>
    public PlanGateState State => _state;

    /// <summary>Gets whether plan mode is on for the session, in any state past <see cref="PlanGateState.Off"/>.</summary>
    public bool IsArmed => _state != PlanGateState.Off;

    /// <summary>Gets whether a plan is held awaiting the user's decision.</summary>
    public bool HasProposal => _state == PlanGateState.Proposed;

    /// <summary>Gets the request the held or in-flight plan belongs to, or null while nothing is gated.</summary>
    public string? Request => _request;

    /// <summary>Gets the editable steps of the held plan, in order. Empty unless a plan is proposed.</summary>
    public IReadOnlyList<PlanGateStep> ProposedSteps => _proposedSteps;

    /// <summary>Gets the identifier of the plan block the proposal was captured from, or null.</summary>
    public string? ProposalBlockId => _proposalBlockId;

    /// <summary>
    /// Gets whether the plan may be approved: a plan is held, it has at least one step, and no step is
    /// blank. A blank step blocks approval instead of being dropped silently.
    /// </summary>
    public bool CanApprove =>
        _state == PlanGateState.Proposed
        && _proposedSteps.Count > 0
        && _proposedSteps.All(static step => !string.IsNullOrWhiteSpace(step.Text));

    /// <summary>Gets whether the last planning turn ended without a plan to hold, so the panel can say so.</summary>
    public bool PlanningMissed => _planningMissed;

    /// <summary>
    /// Gets the steps of the last approved plan while the checklist still binds to them: from the approval
    /// until the tree's latest plan block is a different one (the engine's execution plan supersedes).
    /// Null when no approval is bound.
    /// </summary>
    public IReadOnlyList<PlanStep>? SubmittedSteps => _submittedSteps;

    /// <summary>Gets the identifier of the plan block the bound approval was captured from, or null.</summary>
    public string? SubmittedSourceBlockId => _submittedSourceBlockId;

    /// <summary>
    /// Arms or disarms plan mode for the session. Arming is allowed only from <see cref="PlanGateState.Off"/>;
    /// disarming discards any held proposal — it never approves it — and a planning turn already running
    /// simply ends uncaptured.
    /// </summary>
    /// <param name="armed">True to arm, false to disarm.</param>
    public void SetArmed(bool armed)
    {
        if (armed)
        {
            if (_state == PlanGateState.Off)
            {
                SetState(PlanGateState.Armed);
            }

            return;
        }

        if (_state == PlanGateState.Off)
        {
            return;
        }

        ClearProposal();
        _request = null;
        SetPlanningMissed(false);
        SetState(PlanGateState.Off);
    }

    /// <summary>
    /// Begins gating a send: records the request and the plan block the tree currently ends with, so the
    /// planning turn's own plan can be told apart from an older one. The caller sends
    /// <see cref="PlanningPrompt"/> in place of the request.
    /// </summary>
    /// <param name="request">The text the user sent.</param>
    /// <param name="currentTree">The session's folded tree before the send.</param>
    /// <returns>True when the send is gated and the planning prompt must go out; false when the gate is not armed and the send flows as usual.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> or <paramref name="currentTree"/> is null.</exception>
    public bool TryBeginPlanning(string request, UiTree currentTree)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(currentTree);
        if (_state != PlanGateState.Armed)
        {
            return false;
        }

        _request = request;
        _planBlockIdWhenPlanningBegan = PlannerProjection.FromTree(currentTree)?.Plan.Id;
        SetPlanningMissed(false);
        SetState(PlanGateState.Planning);
        return true;
    }

    /// <summary>
    /// Ends a planning turn: captures the turn's plan as the held proposal when the turn produced one —
    /// the plan block of the current turn, and not the block that was already latest when planning began —
    /// and returns to armed either way, remembering the miss so the panel can say the agent produced no plan.
    /// </summary>
    /// <param name="tree">The session's folded tree after the turn.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is null.</exception>
    public void CompletePlanning(UiTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (_state != PlanGateState.Planning)
        {
            return;
        }

        var target = PlanBlockFold.FindFoldTarget(tree.Blocks);
        var plan = target >= 0 ? tree.Blocks[target] as PlanBlock : null;
        if (plan is null
            || plan.Steps.Count == 0
            || string.Equals(plan.Id, _planBlockIdWhenPlanningBegan, StringComparison.Ordinal))
        {
            ClearProposal();
            SetPlanningMissed(true);
            SetState(PlanGateState.Armed);
            return;
        }

        _proposedSteps.Clear();
        foreach (var step in plan.Steps)
        {
            _proposedSteps.Add(new PlanGateStep(step.Id, step.Text, step.Priority));
        }

        _proposalBlockId = plan.Id;
        NotifyPropertyChanged(nameof(ProposedSteps));
        NotifyPropertyChanged(nameof(ProposalBlockId));
        NotifyPropertyChanged(nameof(CanApprove));
        SetState(PlanGateState.Proposed);
    }

    /// <summary>
    /// Takes back a planning begin whose send never went out (the host refused it): the gate returns to
    /// armed with nothing held and no miss remembered — no turn ran, so nothing was produced or lost.
    /// </summary>
    public void CancelPlanning()
    {
        if (_state != PlanGateState.Planning)
        {
            return;
        }

        ClearProposal();
        _request = null;
        SetState(PlanGateState.Armed);
    }

    /// <summary>
    /// Ends a planning turn that stopped or faulted: nothing is captured, however much of a plan had
    /// streamed, and the gate returns to armed with the miss remembered.
    /// </summary>
    public void AbandonPlanning()
    {
        if (_state != PlanGateState.Planning)
        {
            return;
        }

        ClearProposal();
        SetPlanningMissed(true);
        SetState(PlanGateState.Armed);
    }

    /// <summary>Changes the text of one held step. Editing never approves: the gate stays proposed and nothing is submitted.</summary>
    /// <param name="stepId">The step to change.</param>
    /// <param name="text">The new text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stepId"/> or <paramref name="text"/> is null.</exception>
    public void UpdateStepText(string stepId, string text)
    {
        ArgumentNullException.ThrowIfNull(stepId);
        ArgumentNullException.ThrowIfNull(text);
        if (_state != PlanGateState.Proposed || FindStep(stepId) is not { } step)
        {
            return;
        }

        step.Text = text;
        NotifyPropertyChanged(nameof(CanApprove));
    }

    /// <summary>Adds a blank step at the end of the held plan. Approval stays blocked until it has text.</summary>
    /// <returns>The added step, or null when no plan is held.</returns>
    public PlanGateStep? AddStep()
    {
        if (_state != PlanGateState.Proposed)
        {
            return null;
        }

        _addedSteps++;
        var step = new PlanGateStep($"added-{_addedSteps}", string.Empty, null);
        _proposedSteps.Add(step);
        NotifyPropertyChanged(nameof(ProposedSteps));
        NotifyPropertyChanged(nameof(CanApprove));
        return step;
    }

    /// <summary>Removes one step from the held plan.</summary>
    /// <param name="stepId">The step to remove.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stepId"/> is null.</exception>
    public void RemoveStep(string stepId)
    {
        ArgumentNullException.ThrowIfNull(stepId);
        if (_state != PlanGateState.Proposed || FindStep(stepId) is not { } step)
        {
            return;
        }

        _proposedSteps.Remove(step);
        NotifyPropertyChanged(nameof(ProposedSteps));
        NotifyPropertyChanged(nameof(CanApprove));
    }

    /// <summary>Moves one step of the held plan by <paramref name="offset"/> places (negative is up), clamped to the plan.</summary>
    /// <param name="stepId">The step to move.</param>
    /// <param name="offset">How far to move it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stepId"/> is null.</exception>
    public void MoveStep(string stepId, int offset)
    {
        ArgumentNullException.ThrowIfNull(stepId);
        if (_state != PlanGateState.Proposed || FindStep(stepId) is not { } step)
        {
            return;
        }

        var from = _proposedSteps.IndexOf(step);
        var to = Math.Clamp(from + offset, 0, _proposedSteps.Count - 1);
        if (to == from)
        {
            return;
        }

        _proposedSteps.RemoveAt(from);
        _proposedSteps.Insert(to, step);
        NotifyPropertyChanged(nameof(ProposedSteps));
    }

    /// <summary>
    /// Approves the held plan: builds the submission from the request and the steps exactly as the user
    /// left them, binds the checklist to the submitted steps, and returns to armed. This is the gate's
    /// only approval producer, and it runs only on the user's explicit approve action.
    /// </summary>
    /// <returns>The approval to submit, or null when the plan may not be approved (see <see cref="CanApprove"/>).</returns>
    public PlanApproval? Approve()
    {
        if (!CanApprove || _request is null)
        {
            return null;
        }

        var steps = new PlanStep[_proposedSteps.Count];
        for (var i = 0; i < _proposedSteps.Count; i++)
        {
            var step = _proposedSteps[i];
            steps[i] = new PlanStep { Id = step.Id, Text = step.Text, Priority = step.Priority };
        }

        var approval = new PlanApproval(ExecutionPrompt(_request, steps), steps);
        _submittedSteps = steps;
        _submittedSourceBlockId = _proposalBlockId;
        _request = null;
        ClearProposal();
        NotifyPropertyChanged(nameof(SubmittedSteps));
        NotifyPropertyChanged(nameof(SubmittedSourceBlockId));
        SetState(PlanGateState.Armed);
        return approval;
    }

    /// <summary>Rejects the held plan: it is discarded, nothing is submitted, and the session is free to chat without a plan.</summary>
    public void Reject()
    {
        if (_state != PlanGateState.Proposed)
        {
            return;
        }

        ClearProposal();
        _request = null;
        SetState(PlanGateState.Armed);
    }

    /// <summary>
    /// Watches the tree for the engine's next plan: once the tree's latest plan block is a different one
    /// than the bound approval was captured from — or there is no plan at all — the submitted binding ends
    /// and the checklist follows the tree again.
    /// </summary>
    /// <param name="tree">The session's folded tree.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is null.</exception>
    public void ObserveTree(UiTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (_submittedSteps is null)
        {
            return;
        }

        var latest = PlannerProjection.FromTree(tree);
        if (latest is not null && string.Equals(latest.Plan.Id, _submittedSourceBlockId, StringComparison.Ordinal))
        {
            return;
        }

        _submittedSteps = null;
        _submittedSourceBlockId = null;
        NotifyPropertyChanged(nameof(SubmittedSteps));
        NotifyPropertyChanged(nameof(SubmittedSourceBlockId));
    }

    /// <summary>
    /// The prompt a gated send puts in front of the engine: the request, wrapped in the instruction to
    /// plan it as structured plan entries and stop — execute nothing — until the plan is approved.
    /// </summary>
    /// <param name="request">The text the user sent.</param>
    /// <returns>The planning prompt.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
    public static string PlanningPrompt(string request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return string.Concat(
            "Plan mode is on. Before doing any of the work in the request below, work out a step-by-step plan and record it as your plan (your todo list), one entry per step. ",
            "Then stop: do not execute any step, do not change any files, and end your turn with the plan ready for review. ",
            "The plan will be shown to the user for approval; only the approved plan will be sent back to you as the instruction to execute.\n\n",
            request);
    }

    /// <summary>
    /// The prompt an approval submits: the original request and the approved steps, in order, as the
    /// run's instruction. What the user approved is exactly what this carries — no step added, dropped,
    /// reworded or reordered on the way.
    /// </summary>
    /// <param name="request">The original request the plan belongs to.</param>
    /// <param name="steps">The approved steps, in order.</param>
    /// <returns>The execution prompt.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> or <paramref name="steps"/> is null.</exception>
    public static string ExecutionPrompt(string request, IReadOnlyList<PlanStep> steps)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(steps);
        var builder = new StringBuilder();
        builder.Append(request);
        builder.Append("\n\nApproved plan — execute exactly these steps, in order, keeping your plan (todo list) updated as you complete each one:");
        for (var i = 0; i < steps.Count; i++)
        {
            builder.Append('\n').Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(". ").Append(steps[i].Text);
        }

        return builder.ToString();
    }

    private PlanGateStep? FindStep(string stepId) =>
        _proposedSteps.FirstOrDefault(step => string.Equals(step.Id, stepId, StringComparison.Ordinal));

    private void ClearProposal()
    {
        if (_proposedSteps.Count > 0)
        {
            _proposedSteps.Clear();
            NotifyPropertyChanged(nameof(ProposedSteps));
        }

        if (_proposalBlockId is not null)
        {
            _proposalBlockId = null;
            NotifyPropertyChanged(nameof(ProposalBlockId));
        }

        NotifyPropertyChanged(nameof(CanApprove));
    }

    private void SetPlanningMissed(bool missed)
    {
        if (_planningMissed == missed)
        {
            return;
        }

        _planningMissed = missed;
        NotifyPropertyChanged(nameof(PlanningMissed));
    }

    private void SetState(PlanGateState state)
    {
        if (_state == state)
        {
            return;
        }

        _state = state;
        NotifyPropertyChanged(nameof(State));
        NotifyPropertyChanged(nameof(IsArmed));
        NotifyPropertyChanged(nameof(HasProposal));
        NotifyPropertyChanged(nameof(Request));
        NotifyPropertyChanged(nameof(CanApprove));
    }
}
