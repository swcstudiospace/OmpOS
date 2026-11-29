using System.Text.Json;
using Autonogrammer.Accounts.Desktop;
using Autonogrammer.Presentation;
using Autonogrammer.Presentation.Settings;
using Autonogrammer.Presentation.Settings.BrowserUse;
using Autonogrammer.Presentation.Settings.Ignore;

namespace Autonogrammer.Native.Settings;

/// <summary>
/// The head's preferences: <c>settings.json</c> in the <c>config</c> folder of the state directory. It holds the motion setting and the runtime
/// windows, and never key material: the engine owns models, providers and credentials. A stored <c>terminal</c> section is kept as unread
/// data (parse-and-ignore): the terminal auto-run switch was removed (Phase 81), so it never takes effect.
/// </summary>
/// <remarks>
/// <para>
/// A write keeps every member this build does not know, so a newer build of the same major schema loses nothing. It goes to a
/// temporary file created with mode 0600 in the same folder, is flushed to disk and renamed over the file; the folder is created with
/// mode 0700. A file that is unreadable, not valid, from a newer major schema or holding an unusable value is an error state: every
/// read and every write then fails with a <see cref="SettingsSourceException"/> that says why, and the file is never overwritten.
/// </para>
/// </remarks>
internal sealed class FileSettingsStore
{
    /// <summary>The major version of the schema this build reads and writes.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>The largest settings file that is read, in bytes.</summary>
    public const int MaxFileBytes = 64 * 1024;

    /// <summary>The folder of the state directory that holds the file.</summary>
    public const string DirectoryName = "config";

    /// <summary>The name of the settings file.</summary>
    public const string FileName = "settings.json";

    private const UnixFileMode OwnerDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode OwnerFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const string MotionMember = "motion";
    private const string ThemeMember = "theme";
    private const string IdleStopMember = "runtime.idleStopHours";
    private const string RetentionMember = "runtime.retentionDays";
    private const string IgnorePatternsMember = "ignore.globalPatterns";
    private const string BrowserUsePolicyMember = "browserUse.policyMode";
    private const string BrowserUseDownloadMember = "browserUse.downloadMode";
    private const string BrowserUseSandboxMember = "browserUse.sandboxMode";
    private const string SurfaceMember = SettingsShellSection.SurfaceMember;

    private readonly System.Threading.Lock _gate = new();

    /// <summary>Initializes a new instance of the <see cref="FileSettingsStore"/> class.</summary>
    /// <param name="stateRoot">The state directory. The file is <c>config/settings.json</c> below it.</param>
    /// <exception cref="ArgumentException"><paramref name="stateRoot"/> is null, empty or white space.</exception>
    public FileSettingsStore(string stateRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateRoot);
        ConfigDirectory = Path.Combine(Path.GetFullPath(stateRoot), DirectoryName);
        FilePath = Path.Combine(ConfigDirectory, FileName);
    }

    /// <summary>Occurs after a change was written. A reader reads the values again.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the folder that holds the file.</summary>
    public string ConfigDirectory { get; }

    /// <summary>Gets the full path of the settings file.</summary>
    public string FilePath { get; }

    /// <summary>Reads the values. A file that does not exist gives the defaults.</summary>
    /// <returns>The values.</returns>
    /// <exception cref="SettingsSourceException">The file is unreadable, not valid, from a newer major schema or holds an unusable value.</exception>
    public StoredSettings Read()
    {
        lock (_gate)
        {
            return ToValues(ReadDocument());
        }
    }

    /// <summary>Saves the motion setting.</summary>
    /// <param name="motion">The setting.</param>
    /// <exception cref="SettingsSourceException">The file cannot be read or written; nothing is changed.</exception>
    public void SetMotion(MotionPreference motion) => Update(document => document.Motion = MotionText(motion));

    /// <summary>Saves the selected surface. The stored words come from <see cref="Autonogrammer.Presentation.Cowork.SurfaceSwitchModel"/>.</summary>
    /// <param name="surface">The surface to store.</param>
    /// <exception cref="SettingsSourceException">The file cannot be read or written; nothing is changed.</exception>
    public void SetSurface(Autonogrammer.Contracts.Sessions.SessionSurface surface) =>
        Update(document => document.Surface = Autonogrammer.Presentation.Cowork.SurfaceSwitchModel.Format(surface));

    /// <summary>Saves the theme setting.</summary>
    /// <param name="theme">The setting.</param>
    /// <exception cref="SettingsSourceException">The file cannot be read or written; nothing is changed.</exception>
    public void SetTheme(ThemePreference theme) => Update(document => document.Theme = ThemeText(theme));

    /// <summary>Saves the motion and theme settings in one write, so a reader never sees one without the other.</summary>
    /// <param name="motion">The motion setting.</param>
    /// <param name="theme">The theme setting.</param>
    /// <exception cref="SettingsSourceException">The file cannot be read or written; nothing is changed.</exception>
    public void SetGeneral(MotionPreference motion, ThemePreference theme) =>
        Update(document =>
        {
            document.Motion = MotionText(motion);
            document.Theme = ThemeText(theme);
        });


    /// <summary>Saves the runtime windows.</summary>
    /// <param name="values">The values, within <see cref="RuntimeSettingsLimits"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="values"/> is outside the limits.</exception>
    /// <exception cref="SettingsSourceException">The file cannot be read or written; nothing is changed.</exception>
    public void SetRuntime(RuntimeSettingsValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (!RuntimeSettingsLimits.AreInRange(values))
        {
            throw new ArgumentOutOfRangeException(nameof(values), "The runtime settings are outside their limits.");
        }

        Update(document =>
        {
            document.Runtime ??= new SettingsRuntimeSection();
            document.Runtime.IdleStopHours = values.IdleStopHours;
            document.Runtime.RetentionDays = values.RetentionDays;
        });
    }

    /// <summary>Reads the global ignore settings. A file that does not exist, or has no <c>ignore</c> object, gives the defaults.</summary>
    /// <returns>The values.</returns>
    /// <exception cref="SettingsSourceException">The file is unreadable, not valid, from a newer major schema or holds an unusable value.</exception>
    public IgnoreSettingsValues ReadIgnore()
    {
        lock (_gate)
        {
            var document = ReadDocument();
            _ = ToValues(document);
            return IgnoreOf(document, FilePath);
        }
    }

    /// <summary>Saves the global ignore settings (<c>ignore.globalPatterns</c>, <c>ignore.useDefaultList</c> and <c>ignore.hierarchical</c>) in one write.</summary>
    /// <param name="values">The values, within <see cref="IgnoreSettingsLimits"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
    /// <exception cref="SettingsSourceException">The values are outside the limits, or the file cannot be read or written; nothing is changed.</exception>
    public void SetIgnore(IgnoreSettingsValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (IgnoreSettingsLimits.ListProblem(values.GlobalPatterns) is { } problem)
        {
            throw new SettingsSourceException(problem);
        }

        Update(document =>
        {
            document.Ignore ??= new SettingsIgnoreSection();
            document.Ignore.GlobalPatterns = [.. values.GlobalPatterns];
            document.Ignore.UseDefaultList = values.UseDefaultList;
            document.Ignore.Hierarchical = values.HierarchicalIgnoreFiles;
        });
    }

    /// <summary>Reads the browser-use settings. A file that does not exist, or has no <c>browserUse</c> object, gives the defaults (disabled).</summary>
    /// <returns>The values.</returns>
    /// <exception cref="SettingsSourceException">The file is unreadable, not valid, from a newer major schema or holds an unusable value.</exception>
    public BrowserUseSettingsValues ReadBrowserUse()
    {
        lock (_gate)
        {
            var document = ReadDocument();
            _ = ToValues(document);
            return BrowserUseOf(document, FilePath);
        }
    }

    /// <summary>Saves the browser-use settings under <c>browserUse</c> in one write.</summary>
    /// <param name="values">The values to save.</param>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
    /// <exception cref="SettingsSourceException">The file cannot be read or written; nothing is changed.</exception>
    public void SetBrowserUse(BrowserUseSettingsValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Update(document =>
        {
            document.BrowserUse ??= new SettingsBrowserUseSection();
            document.BrowserUse.Enabled = values.Enabled;
            document.BrowserUse.ExecutablePath = values.ExecutablePath;
            document.BrowserUse.PolicyMode = values.PolicyMode.ToString();
            document.BrowserUse.AllowedHosts = [.. values.AllowedHosts];
            document.BrowserUse.DeniedHosts = [.. values.DeniedHosts];
            document.BrowserUse.DownloadMode = values.DownloadMode.ToString();
            document.BrowserUse.SandboxMode = values.SandboxMode.ToString();
            document.BrowserUse.PersistentProfile = values.PersistentProfile;
            document.BrowserUse.AllowDispatchSessions = values.AllowDispatchSessions;
            document.BrowserUse.LocalOriginsTrusted = values.LocalOriginsTrusted;
        });
    }

    /// <summary>Reads <see cref="AccountSettingsKeys.HasStoredSession"/>. Absent means false.</summary>
    /// <returns>True when a signed-in session is stored.</returns>
    public bool ReadHasStoredSession()
    {
        lock (_gate)
        {
            return ReadDocument().HasStoredSession == true;
        }
    }

    /// <summary>Reads <see cref="AccountSettingsKeys.AllowFileSecretStore"/>. Absent means false.</summary>
    /// <returns>True when the person consented to the file store.</returns>
    public bool ReadAllowFileSecretStore()
    {
        lock (_gate)
        {
            return ReadDocument().AllowFileSecretStore == true;
        }
    }

    /// <summary>Saves <see cref="AccountSettingsKeys.HasStoredSession"/>.</summary>
    /// <param name="value">The value.</param>
    public void SetHasStoredSession(bool value) => Update(document => document.HasStoredSession = value);

    /// <summary>Saves <see cref="AccountSettingsKeys.AllowFileSecretStore"/>.</summary>
    /// <param name="value">The value.</param>
    public void SetAllowFileSecretStore(bool value) => Update(document => document.AllowFileSecretStore = value);

    /// <summary>Reads <see cref="Models.ProviderKeysSettingsKeys.HasStoredKeys"/>. Absent means false.</summary>
    /// <returns>True when provider keys are stored.</returns>
    public bool ReadHasStoredProviderKeys()
    {
        lock (_gate)
        {
            return ReadDocument().HasStoredProviderKeys == true;
        }
    }

    /// <summary>Reads <see cref="Models.ProviderKeysSettingsKeys.AllowFileSecretStore"/>. Absent means false.</summary>
    /// <returns>True when the person consented to the file store for provider keys.</returns>
    public bool ReadAllowProviderKeyFileStore()
    {
        lock (_gate)
        {
            return ReadDocument().AllowProviderKeyFileStore == true;
        }
    }

    /// <summary>Saves <see cref="Models.ProviderKeysSettingsKeys.HasStoredKeys"/>.</summary>
    /// <param name="value">The value.</param>
    public void SetHasStoredProviderKeys(bool value) => Update(document => document.HasStoredProviderKeys = value);

    /// <summary>Saves <see cref="Models.ProviderKeysSettingsKeys.AllowFileSecretStore"/>.</summary>
    /// <param name="value">The value.</param>
    public void SetAllowProviderKeyFileStore(bool value) => Update(document => document.AllowProviderKeyFileStore = value);

    private static IgnoreSettingsValues IgnoreOf(SettingsDocument document, string path)
    {
        var section = document.Ignore;
        IReadOnlyList<string> patterns = section?.GlobalPatterns is { } stored ? [.. stored] : [];
        if (IgnoreSettingsLimits.ListProblem(patterns) is not null)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsBadMember(path, IgnorePatternsMember));
        }

        return new IgnoreSettingsValues(patterns, section?.UseDefaultList ?? true, section?.Hierarchical ?? false);
    }

    private static BrowserUseSettingsValues BrowserUseOf(SettingsDocument document, string path)
    {
        var section = document.BrowserUse;
        if (section is null)
        {
            return BrowserUseSettingsValues.Defaults;
        }

        var policy = ParseBrowserEnum<BrowserUsePolicyMode>(section.PolicyMode, BrowserUsePolicyMode.PromptOnNewOrigin, path, BrowserUsePolicyMember);
        var download = ParseBrowserEnum<BrowserUseDownloadMode>(section.DownloadMode, BrowserUseDownloadMode.Deny, path, BrowserUseDownloadMember);
        var sandbox = ParseBrowserEnum<BrowserUseSandboxMode>(section.SandboxMode, BrowserUseSandboxMode.Required, path, BrowserUseSandboxMember);
        return new BrowserUseSettingsValues(
            section.ExecutablePath ?? string.Empty,
            policy,
            section.AllowedHosts is { } allowed ? [.. allowed] : [],
            section.DeniedHosts is { } denied ? [.. denied] : [],
            download,
            sandbox,
            section.PersistentProfile ?? false,
            section.AllowDispatchSessions ?? false,
            section.LocalOriginsTrusted ?? false,
            section.Enabled ?? false);
    }

    private static T ParseBrowserEnum<T>(string? text, T fallback, string path, string member)
        where T : struct, Enum
    {
        if (text is null)
        {
            return fallback;
        }

        if (Enum.TryParse<T>(text, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        throw new SettingsSourceException(HeadSettingsCopy.SettingsBadMember(path, member));
    }

    private static string MotionText(MotionPreference motion) => motion switch
    {
        MotionPreference.Reduced => "reduced",
        MotionPreference.Full => "full",
        _ => "system",
    };

    private static string ThemeText(ThemePreference theme) => theme switch
    {
        ThemePreference.System => "system",
        ThemePreference.Light => "light",
        _ => "dark",
    };

    private static StoredSettings ToValues(SettingsDocument document, string path)
    {
        var motion = document.Motion switch
        {
            null => MotionPreference.System,
            { } text when string.Equals(text, "system", StringComparison.OrdinalIgnoreCase) => MotionPreference.System,
            { } text when string.Equals(text, "reduced", StringComparison.OrdinalIgnoreCase) => MotionPreference.Reduced,
            { } text when string.Equals(text, "full", StringComparison.OrdinalIgnoreCase) => MotionPreference.Full,
            _ => throw new SettingsSourceException(HeadSettingsCopy.SettingsBadMember(path, MotionMember)),
        };

        var theme = document.Theme switch
        {
            null => ThemePreference.Light,
            { } text when string.Equals(text, "system", StringComparison.OrdinalIgnoreCase) => ThemePreference.System,
            { } text when string.Equals(text, "light", StringComparison.OrdinalIgnoreCase) => ThemePreference.Light,
            { } text when string.Equals(text, "dark", StringComparison.OrdinalIgnoreCase) => ThemePreference.Dark,
            _ => throw new SettingsSourceException(HeadSettingsCopy.SettingsBadMember(path, ThemeMember)),
        };

        var idle = document.Runtime?.IdleStopHours ?? RuntimeSettingsLimits.DefaultIdleStopHours;
        if (idle is < RuntimeSettingsLimits.MinIdleStopHours or > RuntimeSettingsLimits.MaxIdleStopHours)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsBadMember(path, IdleStopMember));
        }

        var retention = document.Runtime?.RetentionDays ?? RuntimeSettingsLimits.DefaultRetentionDays;
        if (retention is < RuntimeSettingsLimits.MinRetentionDays or > RuntimeSettingsLimits.MaxRetentionDays)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsBadMember(path, RetentionMember));
        }

        // The ignore section is validated here too, so a bad value is reported on every read and write and is never overwritten.
        _ = IgnoreOf(document, path);
        if (document.Surface is not null && Autonogrammer.Presentation.Cowork.SurfaceSwitchModel.Parse(document.Surface) is null)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsBadMember(path, SurfaceMember));
        }

        return new StoredSettings(motion, theme, new RuntimeSettingsValues(idle, retention))
        {
            Surface = document.Surface,
        };
    }

    private StoredSettings ToValues(SettingsDocument document) => ToValues(document, FilePath);

    private SettingsDocument ReadDocument()
    {
        byte[] bytes;
        try
        {
            if (!File.Exists(FilePath))
            {
                return new SettingsDocument { SchemaVersion = CurrentSchemaVersion };
            }

            using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (stream.Length > MaxFileBytes)
            {
                throw new SettingsSourceException(HeadSettingsCopy.SettingsTooLarge(FilePath));
            }

            bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsUnreadable(FilePath), exception);
        }

        SettingsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(bytes, SettingsJsonContext.Default.SettingsDocument);
        }
        catch (JsonException exception)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsInvalid(FilePath), exception);
        }

        if (document is null)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsInvalid(FilePath));
        }

        var version = document.SchemaVersion ?? CurrentSchemaVersion;
        if (version > CurrentSchemaVersion)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsNewer(FilePath, version));
        }

        if (version < CurrentSchemaVersion)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsInvalid(FilePath));
        }

        return document;
    }

    private void Update(Action<SettingsDocument> change)
    {
        lock (_gate)
        {
            var document = ReadDocument();

            // A file with an unusable value is an error state: it is reported, never repaired by overwriting it.
            _ = ToValues(document);
            change(document);
            document.SchemaVersion = CurrentSchemaVersion;
            Write(document);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Write(SettingsDocument document)
    {
        var temporary = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var replaced = false;
        try
        {
            EnsureDirectory();
            var bytes = JsonSerializer.SerializeToUtf8Bytes(document, SettingsJsonContext.Default.SettingsDocument);
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                BufferSize = 4096,
            };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = OwnerFile;
            }

            using (var stream = new FileStream(temporary, options))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, FilePath, overwrite: true);
            replaced = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new SettingsSourceException(HeadSettingsCopy.SettingsNotWritten(FilePath), exception);
        }
        finally
        {
            if (!replaced)
            {
                TryDelete(temporary);
            }
        }
    }

    private void EnsureDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(ConfigDirectory);
            return;
        }

        var existed = Directory.Exists(ConfigDirectory);
        Directory.CreateDirectory(ConfigDirectory, OwnerDirectory);
        if (existed && new DirectoryInfo(ConfigDirectory).LinkTarget is null && File.GetUnixFileMode(ConfigDirectory) != OwnerDirectory)
        {
            File.SetUnixFileMode(ConfigDirectory, OwnerDirectory);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A leftover temporary file is harmless: it holds a copy of the settings and has mode 0600.
        }
    }
}
