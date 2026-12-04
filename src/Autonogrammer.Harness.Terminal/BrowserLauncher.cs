using System.ComponentModel;
using System.Diagnostics;

namespace Autonogrammer.Harness.Terminal;

/// <summary>
/// Opens a URL in the user's default browser. Failures are reported as <see langword="false"/> rather than thrown,
/// so callers can treat an unavailable browser as a no-op.
/// </summary>
public static class BrowserLauncher
{
    /// <summary>
    /// Attempts to open <paramref name="url"/> in the default browser.
    /// </summary>
    /// <param name="url">The URL to open. Only absolute <c>http</c> and <c>https</c> URLs are accepted.</param>
    /// <returns><see langword="true"/> when the browser process started; otherwise <see langword="false"/>.</returns>
    public static bool TryOpen(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        return TryOpen(uri);
    }

    /// <summary>
    /// Attempts to open <paramref name="uri"/> in the default browser.
    /// </summary>
    /// <param name="uri">The URL to open. Only <c>http</c> and <c>https</c> URIs are accepted.</param>
    /// <returns><see langword="true"/> when the browser process started; otherwise <see langword="false"/>.</returns>
    public static bool TryOpen(Uri? uri)
    {
        if (uri is null
            || !uri.IsAbsoluteUri
            || (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }


        try
        {
            if (OperatingSystem.IsWindows())
            {
                var startInfo = new ProcessStartInfo(uri.AbsoluteUri)
                {
                    UseShellExecute = true,
                    CreateNoWindow = true,
                };
                using var process = Process.Start(startInfo);
                return process is not null;
            }

            if (OperatingSystem.IsMacOS())
            {
                return TryStart("open", uri.AbsoluteUri);
            }

            if (OperatingSystem.IsLinux())
            {
                return TryStart("xdg-open", uri.AbsoluteUri) || TryStartGio(uri.AbsoluteUri);
            }

            return false;
        }
        catch (Win32Exception)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static bool TryStart(string fileName, string url)
    {
        try
        {
            var startInfo = new ProcessStartInfo(fileName, url)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var process = Process.Start(startInfo);
            return process is not null;
        }
        catch (Win32Exception)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static bool TryStartGio(string url)
    {
        try
        {
            var startInfo = new ProcessStartInfo("gio")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add("open");
            startInfo.ArgumentList.Add(url);
            using var process = Process.Start(startInfo);
            return process is not null;
        }
        catch (Win32Exception)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
