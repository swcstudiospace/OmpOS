namespace Autonogrammer.Harness.Abstractions;

/// <summary>The engine published or updated its plan: a full snapshot of the plan's current entries.</summary>
/// <param name="Steps">The plan entries, in order.</param>
public sealed record PlanEvent(IReadOnlyList<PlanStepData> Steps) : HarnessEvent
{
    /// <summary>
    /// Reads a plan from its markdown checklist form (the shape an engine path that carries only the
    /// rendered plan produces): one step per non-empty line, a leading bullet or number is punctuation,
    /// and a leading checkbox (<c>[x]</c>, <c>[~]</c>, <c>[ ]</c>) is the step's status.
    /// </summary>
    /// <param name="markdown">The plan as markdown.</param>
    /// <returns>The plan event the markdown describes.</returns>
    public static PlanEvent FromMarkdown(string markdown) => new(PlanWireFormat.ParseMarkdown(markdown));

    /// <summary>Renders the plan as a markdown checklist, the inverse of <see cref="FromMarkdown"/>.</summary>
    /// <returns>One checklist line per step.</returns>
    public string ToMarkdown() => PlanWireFormat.RenderMarkdown(Steps);
}
