using System.Collections.Concurrent;
using Autonogrammer.Harness.BrowserUse.Chromium;
using Autonogrammer.Harness.BrowserUse.Egress;
using Autonogrammer.Harness.BrowserUse.Options;
using Autonogrammer.Harness.BrowserUse.Policy;

namespace Autonogrammer.Harness.BrowserUse;

/// <summary>
/// Owns one Chromium process per Cowork session, enforces the lifetime bounds, and wipes the profile on close.
/// Close is CDP, then the process tree, then the directory.
/// </summary>
public sealed class BrowserSessionHost : IAsyncDisposable
{
    private const string AllowedPathChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789._/\\:-";

    private readonly IChromiumLauncher _launcher;
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly IHostResolver _resolver;
    private readonly ITcpConnector? _connector;
    private readonly string? _profilesRoot;
    private readonly Func<BrowserUseOptions, OriginGrants, IHostResolver, ITcpConnector?, EgressGuardProxy>? _guardFactory;
    private readonly ConcurrentDictionary<BrowserCoworkSession, byte> _open = new();

    /// <summary>Initializes a host.</summary>
    /// <param name="launcher">The process launcher.</param>
    /// <param name="options">The validated options.</param>
    /// <param name="utcNow">The clock. Null uses <see cref="TimeProvider.System"/>.</param>
    public BrowserSessionHost(IChromiumLauncher launcher, BrowserUseOptions options, Func<DateTimeOffset>? utcNow = null)
        : this(launcher, options, utcNow, resolver: null, connector: null, profilesRoot: null, guardFactory: null)
    {
    }

    internal BrowserSessionHost(
        IChromiumLauncher launcher,
        BrowserUseOptions options,
        Func<DateTimeOffset>? utcNow,
        IHostResolver? resolver,
        ITcpConnector? connector,
        string? profilesRoot,
        Func<BrowserUseOptions, OriginGrants, IHostResolver, ITcpConnector?, EgressGuardProxy>? guardFactory)
    {
        ArgumentNullException.ThrowIfNull(launcher);
        ArgumentNullException.ThrowIfNull(options);
        _launcher = launcher;
        Options = options;
        _utcNow = utcNow ?? (() => TimeProvider.System.GetUtcNow());
        _resolver = resolver ?? new SystemHostResolver();
        _connector = connector;
        _profilesRoot = profilesRoot;
        _guardFactory = guardFactory;
    }

    /// <summary>Gets the options the bounds are read from.</summary>
    public BrowserUseOptions Options { get; }

    /// <summary>Gets the number of browsers this head still holds.</summary>
    public int OpenCount => _open.Count;

    internal DateTimeOffset UtcNow() => _utcNow();

    /// <summary>
    /// Starts one browser for a Cowork session. A session-owned egress guard is started before Chromium and its
    /// loopback port is passed to the launcher; when the guard cannot start, Chromium is never launched.
    /// </summary>
    /// <param name="executablePath">The located binary.</param>
    /// <param name="proxyPort">Ignored. The guard port is owned by the session, never supplied by the caller.</param>
    /// <param name="parentEnvironment">The parent environment to filter.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The session.</returns>
    public Task<BrowserCoworkSession> OpenAsync(
        string executablePath,
        int proxyPort,
        IEnumerable<KeyValuePair<string, string?>> parentEnvironment,
        CancellationToken cancellationToken)
    {
        _ = proxyPort;
        return OpenCoreAsync(executablePath, sessionId: null, parentEnvironment, cancellationToken);
    }

    /// <summary>
    /// Starts one browser for a named Cowork session. The profile is persistent only when
    /// <see cref="BrowserUseOptions.PersistentProfile"/> is set and <paramref name="sessionId"/> is a safe name;
    /// otherwise a fresh owner-only temporary profile is created and deleted on close.
    /// </summary>
    /// <param name="executablePath">The located binary.</param>
    /// <param name="sessionId">The named session id, or null for an unnamed temporary session.</param>
    /// <param name="parentEnvironment">The parent environment to filter.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The session.</returns>
    public Task<BrowserCoworkSession> OpenAsync(
        string executablePath,
        string? sessionId,
        IEnumerable<KeyValuePair<string, string?>> parentEnvironment,
        CancellationToken cancellationToken)
    {
        return OpenCoreAsync(executablePath, sessionId, parentEnvironment, cancellationToken);
    }

    private async Task<BrowserCoworkSession> OpenCoreAsync(
        string executablePath,
        string? sessionId,
        IEnumerable<KeyValuePair<string, string?>> parentEnvironment,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(executablePath);
        ArgumentNullException.ThrowIfNull(parentEnvironment);
        if (sessionId is not null)
        {
            ValidateSessionId(sessionId);
        }

        if (_open.Count >= Options.MaxConcurrentBrowsers)
        {
            throw new BrowserSessionLimitException(BrowserSessionLimit.ConcurrentBrowsers);
        }

        var persistent = Options.PersistentProfile && sessionId is not null;
        var guard = await StartGuardAsync(new OriginGrants(), cancellationToken).ConfigureAwait(false);
        var (profile, mode) = await CreateProfileAsync(persistent, sessionId, guard).ConfigureAwait(false);
        return await LaunchAndTrackAsync(
            executablePath, parentEnvironment, profile, mode, persistent, sessionId, guard, cancellationToken)
            .ConfigureAwait(false);
    }

#pragma warning disable CA2000 // Ownership of the started guard transfers to the caller/BrowserCoworkSession, which disposes it; every start-failure path in this method disposes it.
    private async Task<EgressGuardProxy> StartGuardAsync(OriginGrants grants, CancellationToken cancellationToken)
    {
        var guard = _guardFactory is not null
            ? _guardFactory(Options, grants, _resolver, _connector)
            : new EgressGuardProxy(Options, grants, _resolver, _connector);
        try
        {
            await guard.StartAsync(cancellationToken).ConfigureAwait(false);
            return guard;
        }
        catch (EgressGuardUnavailableException)
        {
            await guard.DisposeAsync().ConfigureAwait(false);
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await guard.DisposeAsync().ConfigureAwait(false);
            throw new EgressGuardUnavailableException(EgressGuardUnavailableException.Token, exception);
        }
        catch
        {
            await guard.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
#pragma warning restore CA2000

    private async Task<(string Profile, UnixFileMode Mode)> CreateProfileAsync(
        bool persistent,
        string? sessionId,
        EgressGuardProxy guard)
    {
        string? profile = null;
        try
        {
            profile = persistent ? CreatePersistentProfile(sessionId!) : Directory.CreateTempSubdirectory("ag-browser-").FullName;
            if (!IsSafePath(profile))
            {
                throw new BrowserSessionLimitException(BrowserSessionLimit.ProfilePathUnsafe);
            }

            return (profile, ApplyOwnerOnly(profile));
        }
        catch
        {
            await guard.DisposeAsync().ConfigureAwait(false);
            if (!persistent && profile is not null && Directory.Exists(profile))
            {
                Directory.Delete(profile, recursive: true);
            }

            throw;
        }
    }

    private async Task<BrowserCoworkSession> LaunchAndTrackAsync(
        string executablePath,
        IEnumerable<KeyValuePair<string, string?>> parentEnvironment,
        string profile,
        UnixFileMode mode,
        bool persistent,
        string? sessionId,
        EgressGuardProxy guard,
        CancellationToken cancellationToken)
    {
        var arguments = ChromiumLaunchPlan.Build(guard.Port, Options.ViewportWidth, Options.ViewportHeight, profile);
        var environment = BrowserEnvironment.Build(parentEnvironment);
        IChromiumSession? session = null;
        BrowserCoworkSession? cowork = null;
        try
        {
            session = await _launcher.LaunchAsync(
                new ChromiumLaunchRequest(executablePath, arguments, environment, profile),
                cancellationToken).ConfigureAwait(false);
            cowork = new BrowserCoworkSession(
                this,
                session,
                profile,
                _utcNow(),
                guard,
                deleteProfileOnClose: !persistent,
                sessionId ?? Guid.NewGuid().ToString("N", System.Globalization.CultureInfo.InvariantCulture))
            {
                ProfileMode = mode,
            };
            if (!_open.TryAdd(cowork, 0))
            {
                throw new InvalidOperationException("The session was already tracked.");
            }

            if (_open.Count > Options.MaxConcurrentBrowsers)
            {
                await ReleaseAsync(cowork).ConfigureAwait(false);
                throw new BrowserSessionLimitException(BrowserSessionLimit.ConcurrentBrowsers);
            }

            return cowork;
        }
        catch
        {
            await CleanupFailedLaunchAsync(cowork, session, guard, profile, persistent).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task CleanupFailedLaunchAsync(
        BrowserCoworkSession? cowork,
        IChromiumSession? session,
        EgressGuardProxy guard,
        string profile,
        bool persistent)
    {
        if (cowork is not null)
        {
            await cowork.CloseAsync(CancellationToken.None).ConfigureAwait(false);
            return;
        }

        if (session is not null)
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }

        await guard.DisposeAsync().ConfigureAwait(false);
        if (!persistent && Directory.Exists(profile))
        {
            Directory.Delete(profile, recursive: true);
        }
    }

    private string CreatePersistentProfile(string sessionId)
    {
        var root = Path.GetFullPath(_profilesRoot ?? Path.Combine(Path.GetTempPath(), "autonogrammer-browser-profiles"));
        Directory.CreateDirectory(root);
        _ = ApplyOwnerOnly(root);
        var profile = Path.GetFullPath(Path.Combine(root, sessionId));
        if (!profile.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !profile.StartsWith(root + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new BrowserSessionLimitException(BrowserSessionLimit.ProfilePathUnsafe);
        }

        Directory.CreateDirectory(profile);
        return profile;
    }

    private static void ValidateSessionId(string sessionId)
    {
        if (sessionId.Length is 0 or > 64
            || string.Equals(sessionId, ".", StringComparison.Ordinal)
            || string.Equals(sessionId, "..", StringComparison.Ordinal)
            || sessionId.Contains("..", StringComparison.Ordinal))
        {
            throw new BrowserSessionLimitException(BrowserSessionLimit.ProfilePathUnsafe);
        }

        foreach (var character in sessionId)
        {
            var safe = character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-';
            if (!safe)
            {
                throw new BrowserSessionLimitException(BrowserSessionLimit.ProfilePathUnsafe);
            }
        }
    }

    internal void EnsureOpen(BrowserCoworkSession session)
    {
        if (!_open.ContainsKey(session))
        {
            throw new InvalidOperationException("The browser session is closed.");
        }
    }

    internal async Task EnforceBoundsAsync(BrowserCoworkSession session, CancellationToken cancellationToken)
    {
        if (session.Exceeds(_utcNow(), out var limit))
        {
            await ReleaseAsync(session).ConfigureAwait(false);
            throw new BrowserSessionLimitException(limit);
        }

        await Task.CompletedTask.ConfigureAwait(false);
        _ = cancellationToken;
    }

    /// <summary>Closes every session whose idle, wall or memory bound has elapsed.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number closed.</returns>
    public async Task<int> EnforceBoundsAsync(CancellationToken cancellationToken)
    {
        var closed = 0;
        foreach (var session in _open.Keys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!session.Exceeds(_utcNow(), out _))
            {
                continue;
            }

            await ReleaseAsync(session).ConfigureAwait(false);
            closed++;
        }

        return closed;
    }

    internal async Task ReleaseAsync(BrowserCoworkSession session)
    {
        if (_open.TryRemove(session, out _))
        {
            await session.CloseAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        foreach (var session in _open.Keys.ToArray())
        {
            await ReleaseAsync(session).ConfigureAwait(false);
        }
    }

    private static bool IsSafePath(string path)
    {
        foreach (var character in path)
        {
            if (!AllowedPathChars.Contains(character, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static UnixFileMode ApplyOwnerOnly(string path)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            return UnixFileMode.None;
        }

        const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        File.SetUnixFileMode(path, mode);
        return File.GetUnixFileMode(path);
    }
}
