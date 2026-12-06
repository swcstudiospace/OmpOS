using System.Text.Json;

namespace Autonogrammer.Contracts.Ui;

/// <summary>
/// The readings of plan steps from every shape they arrive in: the wire vocabulary of the engine's plan
/// entries (<c>pending</c> / <c>in_progress</c> / <c>completed</c>, priority <c>high</c> / <c>medium</c> /
/// <c>low</c>), the structured stream form the projections write (a JSON array of
/// <c>{text, status, priority}</c> objects), and the legacy markdown checklist form that pre-structure
/// plans and persisted logs still carry. Steps read here are drafts: their <see cref="PlanStep.Id"/> is
/// empty until the fold assigns one (see <see cref="PlanBlockFold"/>).
/// </summary>
public static class PlanStepParsing
{
    /// <summary>Maps a wire status to the contract status. Anything unrecognised is <see cref="PlanStepStatus.Pending"/>.</summary>
    /// <param name="wire">The wire status, or null.</param>
    /// <returns>The contract status.</returns>
    public static PlanStepStatus StatusFromWire(string? wire) => wire switch
    {
        "completed" => PlanStepStatus.Completed,
        "in_progress" or "inProgress" => PlanStepStatus.InProgress,
        _ => PlanStepStatus.Pending,
    };

    /// <summary>Maps a contract status to the wire vocabulary the engine uses.</summary>
    /// <param name="status">The contract status.</param>
    /// <returns>The wire status.</returns>
    public static string StatusToWire(PlanStepStatus status) => status switch
    {
        PlanStepStatus.Completed => "completed",
        PlanStepStatus.InProgress => "in_progress",
        _ => "pending",
    };

    /// <summary>Maps a wire priority to the contract priority. Anything unrecognised is no priority.</summary>
    /// <param name="wire">The wire priority, or null.</param>
    /// <returns>The contract priority, or null.</returns>
    public static PlanStepPriority? PriorityFromWire(string? wire) => wire switch
    {
        "high" => PlanStepPriority.High,
        "medium" => PlanStepPriority.Medium,
        "low" => PlanStepPriority.Low,
        _ => null,
    };

    /// <summary>Maps a contract priority to the wire vocabulary the engine uses.</summary>
    /// <param name="priority">The contract priority.</param>
    /// <returns>The wire priority.</returns>
    public static string PriorityToWire(PlanStepPriority priority) => priority switch
    {
        PlanStepPriority.High => "high",
        PlanStepPriority.Low => "low",
        _ => "medium",
    };

    /// <summary>
    /// Reads the structured stream form: a JSON array of objects with <c>text</c>, <c>status</c> and
    /// optional <c>priority</c> members, as the projections write it into a plan payload's <c>steps</c> field.
    /// </summary>
    /// <param name="json">The JSON array text.</param>
    /// <param name="drafts">The steps read, with empty identifiers, when the form is well-formed.</param>
    /// <returns>True when the text is a JSON array; false when it is not usable at all.</returns>
    public static bool TryFromStreamJson(string json, out IReadOnlyList<PlanStep> drafts)
    {
        drafts = [];
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var steps = new List<PlanStep>();
            foreach (var entry in doc.RootElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || !entry.TryGetProperty("text", out var textElement)
                    || textElement.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var text = textElement.GetString() ?? string.Empty;
                if (text.Length == 0)
                {
                    continue;
                }

                steps.Add(new PlanStep
                {
                    Id = string.Empty,
                    Text = text,
                    Status = StatusFromWire(StringOf(entry, "status")),
                    Priority = PriorityFromWire(StringOf(entry, "priority")),
                });
            }

            drafts = steps;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Reads the legacy markdown form: one step per non-empty line, in order. A leading bullet or number
    /// is punctuation, not text; a leading checkbox (<c>[x]</c>, <c>[~]</c>, <c>[ ]</c>) is the status the
    /// old markdown rendering carried, and a line without one is a pending step.
    /// </summary>
    /// <param name="markdown">The plan as markdown.</param>
    /// <returns>The steps read, with empty identifiers.</returns>
    public static IReadOnlyList<PlanStep> FromMarkdown(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var steps = new List<PlanStep>();
        foreach (var rawLine in markdown.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            steps.Add(ParseLine(line, string.Empty));
        }

        return steps;
    }

    /// <summary>
    /// Reads one legacy line (a markdown step, or one entry of a persisted string step list) as a step
    /// with the given identifier.
    /// </summary>
    /// <param name="line">The line to read.</param>
    /// <param name="id">The identifier the step carries.</param>
    /// <returns>The step read.</returns>
    public static PlanStep ParseLine(string line, string id)
    {
        ArgumentNullException.ThrowIfNull(line);
        var text = line.Trim();

        // A bullet or a list number is punctuation, not step text.
        if (text.Length > 2 && (text[0] is '-' or '*' or '+') && text[1] == ' ')
        {
            text = text[2..].TrimStart();
        }
        else
        {
            var digits = 0;
            while (digits < text.Length && char.IsDigit(text[digits]))
            {
                digits++;
            }

            if (digits > 0 && digits + 1 < text.Length && (text[digits] is '.' or ')') && text[digits + 1] == ' ')
            {
                text = text[(digits + 2)..].TrimStart();
            }
        }

        var status = PlanStepStatus.Pending;
        if (text.Length > 3 && text[0] == '[' && text[2] == ']' && text[3] == ' ')
        {
            status = text[1] switch
            {
                'x' or 'X' => PlanStepStatus.Completed,
                '~' => PlanStepStatus.InProgress,
                _ => status,
            };
            if (text[1] is 'x' or 'X' or '~' or ' ')
            {
                text = text[4..].TrimStart();
            }
        }

        return new PlanStep { Id = id, Text = text, Status = status };
    }

    private static string? StringOf(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
}
