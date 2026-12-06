using System.Globalization;
using System.Text.Json;

namespace Autonogrammer.Contracts.Ui;

/// <summary>
/// The one fold of a plan update into a block list, shared by every projection (the Sessions harness
/// projection and the GenUi folder fold identically because both call this). A plan update is a full
/// snapshot of the engine's current plan for the turn: it folds <em>in place</em> into the session's
/// current plan block — the last <see cref="PlanBlock"/> with no user message after it — instead of
/// appending a second card, and a plan update that opens a turn creates the block. The wire entries
/// carry no identifiers, so step identity across updates is matched by index first, then by text:
/// a step keeps its identifier while its text or status changes around it.
/// </summary>
public static class PlanBlockFold
{
    /// <summary>
    /// Reads the step drafts a plan payload carries: the structured <c>steps</c> field when it is
    /// present and well-formed, otherwise the legacy <c>markdown</c> field.
    /// </summary>
    /// <param name="raw">The plan payload object.</param>
    /// <param name="drafts">The steps read, with empty identifiers, when the payload carries a plan.</param>
    /// <returns>True when the payload carries a plan in either form.</returns>
    public static bool TryReadDrafts(JsonElement raw, out IReadOnlyList<PlanStep> drafts)
    {
        drafts = [];
        if (raw.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (raw.TryGetProperty("steps", out var stepsElement)
            && stepsElement.ValueKind == JsonValueKind.String
            && PlanStepParsing.TryFromStreamJson(stepsElement.GetString() ?? string.Empty, out drafts))
        {
            return true;
        }

        if (raw.TryGetProperty("markdown", out var markdownElement)
            && markdownElement.ValueKind == JsonValueKind.String)
        {
            drafts = PlanStepParsing.FromMarkdown(markdownElement.GetString() ?? string.Empty);
            return true;
        }

        drafts = [];
        return false;
    }

    /// <summary>
    /// Finds the block a plan update folds into: the index of the last <see cref="PlanBlock"/> with no
    /// <see cref="UserMessageBlock"/> after it (a user message opens a new turn, and a new turn's plan
    /// is a new block), or -1 when the update opens the session's first or a new turn's plan block.
    /// </summary>
    /// <param name="blocks">The folded blocks so far.</param>
    /// <returns>The index of the fold target, or -1.</returns>
    public static int FindFoldTarget(IReadOnlyList<UiBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        for (var i = blocks.Count - 1; i >= 0; i--)
        {
            if (blocks[i] is UserMessageBlock)
            {
                return -1;
            }

            if (blocks[i] is PlanBlock)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Builds a new plan block from drafts, assigning each step an identifier within the block.</summary>
    /// <param name="blockId">The new block's identifier.</param>
    /// <param name="drafts">The steps read from the update, with empty identifiers.</param>
    /// <returns>The new plan block.</returns>
    public static PlanBlock Create(string blockId, IReadOnlyList<PlanStep> drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        var steps = new PlanStep[drafts.Count];
        for (var i = 0; i < drafts.Count; i++)
        {
            steps[i] = drafts[i] with { Id = $"{blockId}-step-{i}" };
        }

        return new PlanBlock { Id = blockId, Steps = steps };
    }

    /// <summary>
    /// Folds an update's drafts into the current plan block: the block keeps its identifier, and each
    /// incoming step takes the identifier of the step it continues — the unmatched step at the same
    /// index with the same text first, then any unmatched step with the same text, then the unmatched
    /// step at the same index (a step edited in place). A step that continues nothing gets a fresh
    /// identifier above every suffix the block has used.
    /// </summary>
    /// <param name="target">The current plan block.</param>
    /// <param name="drafts">The steps read from the update, with empty identifiers.</param>
    /// <returns>The target block with the update's steps.</returns>
    public static PlanBlock Merge(PlanBlock target, IReadOnlyList<PlanStep> drafts)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(drafts);
        var old = target.Steps;
        var used = new bool[old.Count];
        var nextSuffix = NextSuffix(target);
        var steps = new PlanStep[drafts.Count];
        for (var i = 0; i < drafts.Count; i++)
        {
            var draft = drafts[i];
            string? id = null;
            if (i < old.Count && !used[i] && string.Equals(old[i].Text, draft.Text, StringComparison.Ordinal))
            {
                id = old[i].Id;
                used[i] = true;
            }
            else
            {
                for (var j = 0; j < old.Count; j++)
                {
                    if (!used[j] && string.Equals(old[j].Text, draft.Text, StringComparison.Ordinal))
                    {
                        id = old[j].Id;
                        used[j] = true;
                        break;
                    }
                }
            }

            if (id is null && i < old.Count && !used[i])
            {
                id = old[i].Id;
                used[i] = true;
            }

            steps[i] = draft with { Id = id ?? $"{target.Id}-step-{nextSuffix++}" };
        }

        return target with { Steps = steps };
    }

    private static int NextSuffix(PlanBlock block)
    {
        var prefix = $"{block.Id}-step-";
        var next = block.Steps.Count;
        foreach (var step in block.Steps)
        {
            if (step.Id.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(step.Id.AsSpan(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var suffix)
                && suffix >= next)
            {
                next = suffix + 1;
            }
        }

        return next;
    }
}
