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
/// <remarks>Not thread-safe: it runs on the UI context that owns the presentation models.</remarks>
public sealed class PlannerPanelModel : ObservableModel
{
    private PlannerSnapshot? _snapshot;
    private bool _isExpanded;
    private bool _userToggled;
    private string? _planId;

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

    /// <summary>Re-reads the plan from the folded tree after it changed.</summary>
    /// <param name="tree">The folded UI tree.</param>
    public void Update(UiTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var next = PlannerProjection.FromTree(tree);
        if (!SameSnapshot(_snapshot, next))
        {
            _snapshot = next;
            NotifyPropertyChanged(nameof(Snapshot));
            NotifyPropertyChanged(nameof(HasPlan));
            NotifyPropertyChanged(nameof(Rows));
            NotifyPropertyChanged(nameof(ProgressText));
            NotifyPropertyChanged(nameof(PlanBlockIndex));
        }

        if (next is null)
        {
            _planId = null;
            _userToggled = false;
            IsExpanded = false;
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

    /// <summary>Collapses the checklist to its progress count, or expands it again. The choice holds for the current plan.</summary>
    public void ToggleExpanded()
    {
        _userToggled = true;
        IsExpanded = !_isExpanded;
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
