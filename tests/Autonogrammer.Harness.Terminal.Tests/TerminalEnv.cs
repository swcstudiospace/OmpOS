using System.Diagnostics.CodeAnalysis;
using Xunit;

namespace Autonogrammer.Harness.Terminal.Tests;

/// <summary>Collection for tests that write process-wide PATH and SHELL. Its tests never run in parallel with another collection.</summary>
[CollectionDefinition(TerminalEnv.Name, DisableParallelization = true)]
[SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "xUnit1027 requires collection definition classes to be public.")]
public static class TerminalEnv
{
    /// <summary>The collection name.</summary>
    public const string Name = "Terminal.Env";
}
