namespace Autonogrammer.Presentation.Kanban;

/// <summary>
/// The state of one Kanban card. <see cref="Status"/>, <see cref="IsStale"/> and <see cref="IsUnsupportedContract"/> are independent:
/// a runtime signal changes only the status, a heartbeat change changes only the stale flag, and a contract check changes only the contract flag.
/// </summary>
/// <param name="Status">The runtime status, set from a runtime signal.</param>
/// <param name="IsStale">True when the card's last heartbeat is overdue. Independent of <paramref name="Status"/>.</param>
/// <param name="IsUnsupportedContract">True when the card's state file uses a contract version this build cannot read. Independent of <paramref name="Status"/>.</param>
public sealed record KanbanCardState(RuntimeStatus Status, bool IsStale, bool IsUnsupportedContract = false)
{
    /// <summary>Applies a runtime signal, which sets the status and leaves the stale flag unchanged.</summary>
    /// <param name="signal">The runtime signal to apply.</param>
    /// <returns>The card with the status the signal maps to.</returns>
    /// <exception cref="UnmappedRuntimeSignalException">The signal's kind has no status mapping; the card is not changed.</exception>
    public KanbanCardState ApplySignal(RuntimeSignal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);

        if (!Enum.IsDefined(signal.Kind))
        {
            throw new UnmappedRuntimeSignalException(signal.Kind, nameof(signal));
        }

        return this with { Status = RuntimeStatusMap.StatusOf(signal.Kind) };
    }


    /// <summary>Sets the stale flag, which leaves the status unchanged.</summary>
    /// <param name="isStale">True when the card's heartbeat is overdue.</param>
    /// <returns>The card with the given stale flag.</returns>
    public KanbanCardState WithStale(bool isStale) => this with { IsStale = isStale };

    /// <summary>Marks the contract unsupported, which leaves the status unchanged.</summary>
    /// <returns>The card with the contract flag set.</returns>
    public KanbanCardState WithUnsupportedContract() => this with { IsUnsupportedContract = true };
}
