using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Autonogrammer.Harness.OmpConfig;

/// <summary>
/// Runs <c>omp login &lt;provider&gt;</c> and watches its streamed output for the provider's authorize URL, so a caller can
/// open the browser on it while the login is still waiting. The omp invocation itself goes through the streaming variant of
/// <see cref="OmpCommandRunner"/>: nothing goes through a shell and the captured output stays bounded there, while this class
/// keeps only a bounded pending line and the bounded output tail it returns.
/// </summary>
/// <param name="runner">Runs the omp invocation.</param>
public sealed class ProviderLoginRunner(OmpCommandRunner runner)
{
    private const int ProgressLineMaxChars = 300;
    private const int OutputTailMaxChars = 500;
    private const int PendingLineMaxChars = 4096;

    private readonly OmpCommandRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));

    /// <summary>
    /// Runs <c>omp login</c> for one provider, reporting each output line and the first authorize URL found in it.
    /// </summary>
    /// <param name="ompProviderId">The omp provider id passed to <c>omp login</c>.</param>
    /// <param name="onProgressLine">Receives each output line, truncated to 300 characters, as it arrives.</param>
    /// <param name="onAuthorizeUrl">Receives the first authorize URL found, once. A callback that throws is swallowed and
    /// its message is carried in the outcome instead of failing the login.</param>
    /// <param name="ct">Cancels the login. The process tree is killed and the cancellation is thrown.</param>
    /// <returns>The exit code, the first authorize URL found (if any) and the last 500 characters of output.</returns>
    /// <exception cref="ArgumentException"><paramref name="ompProviderId"/> is null or whitespace.</exception>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> was cancelled.</exception>
    public async Task<LoginOutcome> RunAsync(
        string ompProviderId,
        Action<string> onProgressLine,
        Action<Uri> onAuthorizeUrl,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ompProviderId);
        ArgumentNullException.ThrowIfNull(onProgressLine);
        ArgumentNullException.ThrowIfNull(onAuthorizeUrl);

        var state = new StreamState(onProgressLine, onAuthorizeUrl);
        var result = await _runner
            .RunStreamingAsync(new OmpCommandRequest(["login", ompProviderId]), state.HandleChunk, ct)
            .ConfigureAwait(false);

        state.Finish(result.StartFailure);
        return new LoginOutcome(result.ExitCode, state.AuthorizeUrl, state.OutputTail);
    }

    private static Uri? FindAuthorizeUrl(string line)
    {
        var searchFrom = 0;
        while (searchFrom < line.Length)
        {
            var start = FirstSchemeStart(line, searchFrom);
            if (start < 0)
            {
                return null;
            }

            var end = start;
            while (end < line.Length && !char.IsWhiteSpace(line[end]) && line[end] is not ('"' or '\'' or '<' or '>' or '`'))
            {
                end++;
            }

            var token = line.Substring(start, end - start).TrimEnd('.', ',', ';', ')', ']');
            if (Uri.TryCreate(token, UriKind.Absolute, out var uri)
                && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
                    || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)))
            {
                return uri;
            }

            searchFrom = end;
        }

        return null;
    }

    private static int FirstSchemeStart(string line, int searchFrom)
    {
        var http = line.IndexOf("http://", searchFrom, StringComparison.OrdinalIgnoreCase);
        var https = line.IndexOf("https://", searchFrom, StringComparison.OrdinalIgnoreCase);
        return http < 0 ? https : https < 0 ? http : Math.Min(http, https);
    }

    private sealed class StreamState(Action<string> onProgressLine, Action<Uri> onAuthorizeUrl)
    {
        private readonly StringBuilder _pending = new();
        private readonly StringBuilder _tail = new();
        private string? _failureText;

        public Uri? AuthorizeUrl { get; private set; }

        public string OutputTail => _tail.ToString();

        private void AppendTail(string text)
        {
            _tail.Append(text);
            if (_tail.Length > OutputTailMaxChars)
            {
                _tail.Remove(0, _tail.Length - OutputTailMaxChars);
            }
        }

        private void AppendFailure(string text)
        {
            if (_failureText is not null)
            {
                return;
            }

            _failureText = text;
            if (_tail.Length > 0)
            {
                _tail.Append('\n');
            }

            _tail.Append(text);
            if (_tail.Length > OutputTailMaxChars)
            {
                _tail.Remove(0, _tail.Length - OutputTailMaxChars);
            }
        }

        [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "SUP-919: callback boundary of ProviderLoginRunner; failure carried in the outcome tail.")]
        private void ReportProgress(string line)
        {
            var shown = line.Length > ProgressLineMaxChars ? line.Substring(0, ProgressLineMaxChars) : line;
            try
            {
                onProgressLine(shown);
            }
            catch (Exception exception)
            {
                AppendFailure(exception.Message);
            }
        }

        [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "SUP-919: callback boundary of ProviderLoginRunner; failure carried in the outcome tail.")]
        private void EmitAuthorizeUrl(Uri url)
        {
            try
            {
                onAuthorizeUrl(url);
            }
            catch (Exception exception)
            {
                AppendFailure(exception.Message);
            }
        }

        private void EmitLine(string line)
        {
            ReportProgress(line);
            if (AuthorizeUrl is null)
            {
                var found = FindAuthorizeUrl(line);
                if (found is not null)
                {
                    AuthorizeUrl = found;
                    EmitAuthorizeUrl(found);
                }
            }
        }

        public void HandleChunk(string chunk)
        {
            AppendTail(chunk);
            var start = 0;
            while (start < chunk.Length)
            {
                var newline = chunk.IndexOf('\n', start);
                var end = newline < 0 ? chunk.Length : newline;
                if (end > start)
                {
                    _pending.Append(chunk, start, end - start);
                    if (_pending.Length >= PendingLineMaxChars)
                    {
                        EmitLine(_pending.ToString());
                        _pending.Clear();
                    }
                }

                if (newline < 0)
                {
                    break;
                }

                EmitLine(_pending.ToString().TrimEnd('\r'));
                _pending.Clear();
                start = newline + 1;
            }
        }

        public void Finish(string? startFailure)
        {
            if (_pending.Length > 0)
            {
                EmitLine(_pending.ToString().TrimEnd('\r'));
                _pending.Clear();
            }

            if (startFailure is not null && _failureText is null)
            {
                AppendFailure(startFailure);
            }
        }
    }
}
