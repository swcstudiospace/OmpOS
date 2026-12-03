using System.Text.Json;

namespace Autonogrammer.Android;

/// <summary>
/// The dispatch pairing saved for the Android head: <c>dispatch.json</c> in the app's private files folder, holding the
/// hub's <c>baseUrl</c> and the paired <c>deviceId</c>, with the access token beside it in <c>dispatch.token</c>. Both
/// files are placed there out of band (there is no pairing flow in this head yet); a file that is absent, too large or
/// unusable reads as no pairing, and the head keeps its unconnected panel.
/// </summary>
/// <param name="BaseUrl">The absolute http or https address of the dispatch hub.</param>
/// <param name="DeviceId">The paired device that receives the prompts.</param>
internal sealed record AndroidDispatch(Uri BaseUrl, string DeviceId)
{
    /// <summary>The largest dispatch settings or token file that is read, in bytes.</summary>
    private const int MaxFileBytes = 16 * 1024;

    private const string SettingsFileName = "dispatch.json";
    private const string TokenFileName = "dispatch.token";
    private const string BaseUrlMember = "baseUrl";
    private const string DeviceIdMember = "deviceId";

    /// <summary>Reads the saved dispatch pairing from the app's files folder.</summary>
    /// <param name="filesDir">The app's private files folder. The file is <c>dispatch.json</c> in it.</param>
    /// <returns>The pairing, or null when no usable pairing is saved.</returns>
    public static AndroidDispatch? Read(string filesDir)
    {
        try
        {
            var path = Path.Combine(filesDir, SettingsFileName);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxFileBytes)
            {
                return null;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(BaseUrlMember, out var baseUrlMember)
                || baseUrlMember.ValueKind != JsonValueKind.String
                || !root.TryGetProperty(DeviceIdMember, out var deviceIdMember)
                || deviceIdMember.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var deviceId = deviceIdMember.GetString();
            if (string.IsNullOrWhiteSpace(deviceId)
                || !Uri.TryCreate(baseUrlMember.GetString(), UriKind.Absolute, out var baseUrl)
                || (!string.Equals(baseUrl.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal) && !string.Equals(baseUrl.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)))
            {
                return null;
            }

            return new AndroidDispatch(baseUrl, deviceId.Trim());
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Reads the dispatch access token saved beside the pairing.</summary>
    /// <param name="filesDir">The app's private files folder. The file is <c>dispatch.token</c> in it.</param>
    /// <returns>The trimmed token, or null when no usable token is saved.</returns>
    public static string? ReadToken(string filesDir)
    {
        try
        {
            var path = Path.Combine(filesDir, TokenFileName);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxFileBytes)
            {
                return null;
            }

            var token = File.ReadAllText(path).Trim();
            return token.Length == 0 ? null : token;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }
}
