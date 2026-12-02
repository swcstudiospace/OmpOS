using PuppeteerSharp;

namespace Autonogrammer.Harness.BrowserUse.Tools;

/// <summary>
/// Adapts one open <see cref="BrowserCoworkSession"/> to <see cref="IBrowserPageSource"/> for
/// <see cref="BrowserToolProvider"/>. Each open creates one page on the already-running, egress-guarded
/// browser; a closed session or a mismatched session id never opens a page.
/// </summary>
public sealed class BrowserSessionPageSource : IBrowserPageSource
{
    private readonly BrowserCoworkSession _session;
    private int _opens;

    /// <summary>Initializes the adapter over an open browser session.</summary>
    /// <param name="session">The open browser session.</param>
    public BrowserSessionPageSource(BrowserCoworkSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
    }

    /// <inheritdoc />
    public int Opens => Volatile.Read(ref _opens);

    /// <inheritdoc />
    public async ValueTask<ICDPSession> OpenAsync(string sessionId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        if (!string.Equals(sessionId, _session.SessionId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The browser session does not match the requested session.");
        }

        _session.EnsureOpen();
        var page = await _session.OpenPageSessionAsync(cancellationToken).ConfigureAwait(false);
        Interlocked.Increment(ref _opens);
        return page;
    }
}
