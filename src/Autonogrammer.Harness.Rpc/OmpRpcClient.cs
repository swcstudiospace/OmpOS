using System.Diagnostics.CodeAnalysis;
using Autonogrammer.Harness.Abstractions;
using Autonogrammer.Harness.OmpLauncher;

namespace Autonogrammer.Harness.Rpc;

/// <summary>
/// Composition root for the omp RPC client. Each session start probes the installed version, warns past the
/// verified <c>19.1.x</c> line, spawns the engine, and completes the handshake. The handshake's
/// <c>negotiate_protocol</c> mismatch stays the hard version failure (SOTA-80-6). A failed start tears the process down.
/// </summary>
/// <remarks>
/// The pin moved 18.12.x → 19.1.x in Phase 80 on the Phase 79 ledger
/// (<c>docs/architecture/omp-19-reverification.md</c>, "Pin decision (D-03)", OQ-524 closed 2026-11-23):
/// R-READY/R-NEGOTIATE/R-CAPS are same-or-additive on 19.1.1 and the launch flags
/// (<c>--mode rpc --no-ui --cwd</c>) are observed-19.1.1. The 19.1.1 prompt path itself is still proven only
/// by replay of verified-18.12.6 capture shapes (OD-07: no live model turn), which is why RPC stays opt-in
/// in this phase while ACP remains the shipped default.
/// </remarks>
public sealed class OmpRpcClient
{
    private readonly OmpRpcClientOptions _options;

    /// <summary>Creates a client.</summary>
    /// <param name="options">The client options.</param>
    public OmpRpcClient(OmpRpcClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.Cwd))
        {
            throw new ArgumentException("The client working directory is required.", nameof(options));
        }

        ArgumentNullException.ThrowIfNull(options.ExtraArguments, nameof(options));
        foreach (var argument in options.ExtraArguments)
        {
            ArgumentNullException.ThrowIfNull(argument, nameof(options));
        }

        _options = options;
    }

    /// <summary>Probes the installed omp version without starting an RPC session.</summary>
    /// <param name="cancellationToken">Cancels the probe.</param>
    public async Task<OmpVersion> ProbeVersionAsync(CancellationToken cancellationToken)
    {
        string executable = ResolveOnPath(_options.OmpPath);
        OmpVersionProbeResult result = await OmpLauncher.OmpVersionProbe.ProbeAsync(executable, cancellationToken, argument: "--version").ConfigureAwait(false);
        return result switch
        {
            OmpVersionReported(var text) => OmpVersion.Parse(text),
            OmpVersionProbeFailed(var failure, _, var detail) => throw new ProcessStartHarnessException(
                $"Probing '{executable} --version' failed ({failure}): {detail}."),
            _ => throw new ProcessStartHarnessException($"Probing '{executable} --version' returned an unknown result."),
        };
    }

    private static string ResolveOnPath(string ompPath)
    {
        if (Path.IsPathRooted(ompPath))
        {
            return ompPath;
        }

        string? path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(path))
        {
            foreach (string directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Path.IsPathRooted(directory))
                {
                    continue;
                }

                string candidate = Path.Combine(directory, ompPath);
                if (!File.Exists(candidate))
                {
                    continue;
                }

                if (OperatingSystem.IsWindows() || (File.GetUnixFileMode(candidate) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != UnixFileMode.None)
                {
                    return candidate;
                }
            }
        }

        throw new ProcessStartHarnessException($"'{ompPath}' was not found on PATH and is not an absolute path.");
    }

    /// <summary>Starts omp in RPC mode, completes the v2 handshake, and returns a ready session.</summary>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <exception cref="ProcessStartHarnessException">The omp executable is missing, unreadable, or unparseable.</exception>
    public Task<IOmpSession> CreateSessionAsync(CancellationToken cancellationToken) =>
        OpenAsync(session => session.CreateAsync(cancellationToken), cancellationToken);

    /// <summary>Starts omp in RPC mode and switches it to an existing session file.</summary>
    /// <param name="sessionPath">The path of the session file to resume.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    public Task<IOmpSession> ResumeSessionAsync(string sessionPath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionPath);
        return OpenAsync(session => session.ResumeAsync(sessionPath, cancellationToken), cancellationToken);
    }

    private async Task<IOmpSession> OpenAsync(Func<OmpRpcSession, Task> start, CancellationToken cancellationToken)
    {
        OmpVersion version = await ProbeVersionAsync(cancellationToken).ConfigureAwait(false);
        if (version is not { Major: OmpVersion.PinnedMajor, Minor: OmpVersion.PinnedMinor })
        {
            _options.VersionWarning?.Invoke($"omp {version} is outside the verified {OmpVersion.PinnedMajor}.{OmpVersion.PinnedMinor}.x line; proceeding because only a negotiate_protocol mismatch is a hard failure.");
        }

        OmpRpcProcess process = OmpRpcProcess.Start(_options.OmpPath, _options.Cwd, _options.EnvironmentVariables, _options.ExtraArguments);
        var session = new OmpRpcSession(process, _options.HandshakeTimeout, _options.CommandTimeout);
        return await StartSessionAsync(session, start).ConfigureAwait(false);
    }

    /// <summary>
    /// Starts an owned session. A failed start tears the session down without letting a compensating-dispose
    /// failure mask the original start exception.
    /// </summary>
    /// <param name="session">The session to start; disposed when <paramref name="start"/> fails.</param>
    /// <param name="start">The handshake that makes the session ready.</param>
    /// <returns>The started session.</returns>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "MED-06: the compensating dispose must never mask the original start exception.")]
    internal static async Task<IOmpSession> StartSessionAsync(OmpRpcSession session, Func<OmpRpcSession, Task> start)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(start);
        try
        {
            await start(session).ConfigureAwait(false);
            return session;
        }
        catch (Exception)
        {
            try
            {
                await session.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The start failure is authoritative; a compensating-dispose failure must not mask it.
            }

            throw;
        }
    }
}
