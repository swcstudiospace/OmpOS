namespace Autonogrammer.Native.Tests.Settings.Models;

/// <summary>Sets process environment variables and restores them on dispose.</summary>
internal static class EnvVarScope
{
    /// <summary>Sets the variables, remembering the previous values (which may be absent).</summary>
    /// <param name="vars">The variables to set.</param>
    /// <returns>Restores the previous values when disposed.</returns>
    internal static IDisposable Set(params (string Name, string? Value)[] vars)
    {
        var saved = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (name, value) in vars)
        {
            saved[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        return new Restorer(saved);
    }

    private sealed class Restorer(Dictionary<string, string?> saved) : IDisposable
    {
        public void Dispose()
        {
            foreach (var (name, value) in saved)
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }
    }
}
