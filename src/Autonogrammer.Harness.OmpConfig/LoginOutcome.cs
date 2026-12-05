namespace Autonogrammer.Harness.OmpConfig;

/// <summary>The outcome of one <c>omp login</c> run.</summary>
/// <param name="ExitCode">The exit code, or -1 when omp did not start.</param>
/// <param name="AuthorizeUrl">The first authorize URL found in the output, or null when none appeared.</param>
/// <param name="OutputTail">The last 500 characters of output, with a callback or start failure message appended when one occurred.</param>
public record LoginOutcome(int ExitCode, Uri? AuthorizeUrl, string OutputTail);
