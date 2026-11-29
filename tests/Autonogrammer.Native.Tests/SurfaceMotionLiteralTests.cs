using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests;

/// <summary>
/// Phase 83-03's literal scan (SOTA-83-1): on the migrated surfaces - Kanban, the composer and the Agent Panel - no markup names a
/// duration, a delay or an easing as a literal, and no code-behind builds one from a <see cref="TimeSpan"/> literal. Every timing on
/// these surfaces comes from the <c>Autonogrammer.Motion.*</c> tokens, through the catalogue classes or the token-referencing styles
/// of the surface sheets.
/// </summary>
public sealed class SurfaceMotionLiteralTests
{
    private static readonly Regex TimingAttribute = new(
        "\\b(?:Duration|Delay|Easing)=\"[^\"]*\"",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);

    private static readonly Regex LiteralTimeSpan = new(
        "\\bTimeSpan\\.(?:From|Parse)|new\\s+TimeSpan\\s*\\(",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);

    private static readonly string[] MarkupFiles =
    [
        .. Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "Kanban"), "*.axaml"),
        .. Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "AgentPanel"), "*.axaml"),
        Path.Combine(RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "ComposerView.axaml"),
        Path.Combine(RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "ComposerStyles.axaml"),
    ];

    private static readonly string[] CodeFiles =
    [
        .. Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "Kanban"), "*.cs"),
        .. Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "AgentPanel"), "*.cs"),
        Path.Combine(RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "ComposerView.axaml.cs"),
        Path.Combine(RepoRoot(), "src", "Autonogrammer.Native.Views", "Views", "ComposerView.Attachments.cs"),
    ];

    /// <summary>No migrated surface writes a duration, delay or easing as a markup literal.</summary>
    [Fact]
    public void NoMigratedSurfaceMarkupHoldsALiteralTiming()
    {
        var literals = MarkupFiles
            .SelectMany(file => TimingAttribute.Matches(File.ReadAllText(file))
                .Where(static match => !match.Value.Contains("=\"{", StringComparison.Ordinal))
                .Select(match => $"{Path.GetFileName(file)}: {match.Value}"))
            .ToList();

        literals.ShouldBeEmpty("every timing on the migrated surfaces must come from the motion tokens");
    }

    /// <summary>No migrated surface builds a timing from a TimeSpan literal in code.</summary>
    [Fact]
    public void NoMigratedSurfaceCodeBuildsATimingFromALiteral()
    {
        var literals = CodeFiles
            .SelectMany(file => LiteralTimeSpan.Matches(File.ReadAllText(file)).Select(match => $"{Path.GetFileName(file)}: {match.Value}"))
            .ToList();

        literals.ShouldBeEmpty("every timing on the migrated surfaces must come from the motion tokens");
    }

    private static string RepoRoot() => ShellHarness.RepoRoot();
}
