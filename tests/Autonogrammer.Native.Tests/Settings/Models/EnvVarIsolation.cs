using System.Diagnostics.CodeAnalysis;
using Xunit;

namespace Autonogrammer.Native.Tests.Settings.Models;

/// <summary>Collection for tests that read or write real process environment variables for provider keys. Its tests never run in parallel with another collection.</summary>
[CollectionDefinition(EnvVarIsolation.Name, DisableParallelization = true)]
[SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "xUnit1027 requires collection definition classes to be public.")]
public static class EnvVarIsolation
{
    /// <summary>The collection name.</summary>
    public const string Name = "Settings.Models.EnvVars";
}
