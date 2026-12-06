using System.Text;
using System.Text.Json;

namespace Autonogrammer.Harness.Abstractions;

/// <summary>
/// The carried forms of a plan across the harness boundary: the stream form (a JSON array of
/// <c>{text, status, priority}</c> objects written into a plan payload's <c>steps</c> field, read back
/// by the engine host) and the markdown checklist form (one <c>- [x]</c> / <c>- [~]</c> / <c>- [ ]</c>
/// line per step) that engine paths carrying only the rendered plan use. Statuses and priorities travel
/// in the engine's wire vocabulary verbatim; interpreting them is the UI projection's work.
/// </summary>
public static class PlanWireFormat
{
    /// <summary>Writes the stream form of the plan entries.</summary>
    /// <param name="steps">The plan entries.</param>
    /// <returns>The JSON array text.</returns>
    public static string WriteSteps(IReadOnlyList<PlanStepData> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartArray();
            foreach (var step in steps)
            {
                writer.WriteStartObject();
                writer.WriteString("text", step.Text);
                writer.WriteString("status", step.Status);
                if (step.Priority is not null)
                {
                    writer.WriteString("priority", step.Priority);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Reads the stream form written by <see cref="WriteSteps"/>.</summary>
    /// <param name="json">The JSON array text.</param>
    /// <param name="steps">The entries read, when the form is well-formed.</param>
    /// <returns>True when the text is a JSON array of step objects.</returns>
    public static bool TryReadSteps(string json, out IReadOnlyList<PlanStepData> steps)
    {
        steps = [];
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var read = new List<PlanStepData>();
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

                read.Add(new PlanStepData(text, StringOf(entry, "status") ?? "pending", StringOf(entry, "priority")));
            }

            steps = read;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Renders plan entries as a markdown checklist: <c>[x]</c> done, <c>[~]</c> in progress, <c>[ ]</c> otherwise.</summary>
    /// <param name="steps">The plan entries.</param>
    /// <returns>One checklist line per entry.</returns>
    public static string RenderMarkdown(IReadOnlyList<PlanStepData> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        return string.Join('\n', steps.Select(static step => $"- {Box(step.Status)} {step.Text}"));
    }

    /// <summary>Reads the markdown checklist form: one step per non-empty line, in order.</summary>
    /// <param name="markdown">The plan as markdown.</param>
    /// <returns>The entries read.</returns>
    public static IReadOnlyList<PlanStepData> ParseMarkdown(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var steps = new List<PlanStepData>();
        foreach (var rawLine in markdown.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            steps.Add(ParseLine(line));
        }

        return steps;
    }

    private static PlanStepData ParseLine(string line)
    {
        var text = line;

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

        var status = "pending";
        if (text.Length > 3 && text[0] == '[' && text[2] == ']' && text[3] == ' ')
        {
            status = text[1] switch
            {
                'x' or 'X' => "completed",
                '~' => "in_progress",
                _ => status,
            };
            if (text[1] is 'x' or 'X' or '~' or ' ')
            {
                text = text[4..].TrimStart();
            }
        }

        return new PlanStepData(text, status, null);
    }

    private static string Box(string status) => status switch
    {
        "completed" => "[x]",
        "in_progress" => "[~]",
        _ => "[ ]",
    };

    private static string? StringOf(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
}
