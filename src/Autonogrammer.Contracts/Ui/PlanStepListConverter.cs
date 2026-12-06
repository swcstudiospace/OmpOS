using System.Text.Json;
using System.Text.Json.Serialization;

namespace Autonogrammer.Contracts.Ui;

/// <summary>
/// The JSON form of a plan block's steps. The current form is an array of objects
/// (<c>{id, text, status, priority}</c>, statuses and priorities in the engine's wire vocabulary).
/// The pre-structure form — an array of plain strings, the markdown checklist lines the old
/// <see cref="PlanBlock"/> carried — still reads: each string becomes a step through
/// <see cref="PlanStepParsing.ParseLine"/>, so a plan block persisted before steps had structure
/// loads with the statuses its checkboxes carried.
/// </summary>
public sealed class PlanStepListConverter : JsonConverter<IReadOnlyList<PlanStep>>
{
    /// <inheritdoc />
    public override IReadOnlyList<PlanStep> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("A plan block's steps must be a JSON array.");
        }

        var steps = new List<PlanStep>();
        var index = 0;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return steps;
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                steps.Add(PlanStepParsing.ParseLine(reader.GetString() ?? string.Empty, $"step-{index}"));
            }
            else if (reader.TokenType == JsonTokenType.StartObject)
            {
                using var doc = JsonDocument.ParseValue(ref reader);
                var entry = doc.RootElement;
                steps.Add(new PlanStep
                {
                    Id = StringOf(entry, "id") ?? $"step-{index}",
                    Text = StringOf(entry, "text") ?? string.Empty,
                    Status = PlanStepParsing.StatusFromWire(StringOf(entry, "status")),
                    Priority = PlanStepParsing.PriorityFromWire(StringOf(entry, "priority")),
                });
            }
            else
            {
                reader.Skip();
            }

            index++;
        }

        throw new JsonException("A plan block's steps array is unterminated.");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, IReadOnlyList<PlanStep> value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        writer.WriteStartArray();
        foreach (var step in value)
        {
            writer.WriteStartObject();
            writer.WriteString("id", step.Id);
            writer.WriteString("text", step.Text);
            writer.WriteString("status", PlanStepParsing.StatusToWire(step.Status));
            if (step.Priority is { } priority)
            {
                writer.WriteString("priority", PlanStepParsing.PriorityToWire(priority));
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static string? StringOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var element)
        && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
}
