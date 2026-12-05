using System.Diagnostics;
using Autonogrammer.Harness.OmpConfig;
using Autonogrammer.Harness.OmpLauncher;
using Autonogrammer.Harness.Terminal;
using Autonogrammer.Native.Agents;
using Autonogrammer.Native.Composition.Connectors;
using Autonogrammer.Native.Views.Shell;
using Autonogrammer.Presentation;
using Autonogrammer.Presentation.Cloud;
using Autonogrammer.Presentation.Settings;
using Autonogrammer.Presentation.Settings.Models;
using Autonogrammer.Workspace;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Autonogrammer.Native.Settings;

/// <summary>
/// The head's side of the Settings window. It owns the settings file, the one Settings window and the sweeper that puts the Runtime
/// settings in force, and it connects the main window to them: the rail's Settings button and Ctrl+, open the window, the saved terminal
/// auto-run choice is what the Terminal tool reads, and a saved motion choice is applied to the shell at once. Every value comes from the
/// settings file; nothing here holds key material.
/// </summary>
internal sealed class HeadSettings : IAsyncDisposable
{
    private readonly SettingsWindowHost _host;
    private readonly SessionLifecycleSweeper? _sweeper;
    private readonly TimeSpan? _sweepInterval;
    private readonly IDisposable? _owned;
    private readonly SettingsWindowOptions _windowOptions;
    private readonly HeadSettingsLinks _links;
    private readonly IDisposable? _consent;
    private readonly CancellationTokenSource _lifetime = new();
    private StoredSettings _applied;
    private MainView? _main;
    private Window? _owner;
    private int _disposed;
    private CancellationTokenSource? _signInCancellation;

    private HeadSettings(
        FileSettingsStore store,
        SettingsWindowHost host,
        SessionLifecycleSweeper? sweeper,
        TimeSpan? sweepInterval,
        IDisposable? owned,
        StoredSettings applied,
        SettingsWindowOptions windowOptions,
        HeadSettingsLinks links,
        IDisposable? consent)
    {
        Store = store;
        _host = host;
        _sweeper = sweeper;
        _sweepInterval = sweepInterval;
        _owned = owned;
        _applied = applied;
        _windowOptions = windowOptions;
        _links = links;
        _consent = consent;
        _links.CloudAgentOpenRequested += OnCloudAgentOpenRequested;
    }

    /// <summary>Occurs when the Cloud page asks to open the session of a cloud agent. The head that owns the sessions attaches it and selects its row.</summary>
    public event EventHandler<CloudAgentOpenEventArgs>? CloudAgentOpenRequested;

    /// <summary>Gets the settings file.</summary>
    public FileSettingsStore Store { get; }

    /// <summary>Gets the window host. It keeps the one Settings window.</summary>
    public SettingsWindowHost Host => _host;

    /// <summary>Gets the sweeper that puts the Runtime settings in force, or null when the head runs none.</summary>
    public SessionLifecycleSweeper? Sweeper => _sweeper;

    /// <summary>Gets the motion setting that was saved when the settings were created. A file that cannot be used gives <see cref="MotionPreference.System"/>.</summary>
    public MotionPreference Motion { get; private init; }

    /// <summary>Gets the theme setting that was saved when the settings were created. A file that cannot be used gives <see cref="ThemePreference.Light"/>.</summary>
    public ThemePreference Theme { get; private init; }

    /// <summary>Maps a theme preference to the Avalonia theme variant the application requests. System is the platform's own variant.</summary>
    /// <param name="theme">The preference.</param>
    /// <returns>The variant.</returns>
    public static ThemeVariant VariantOf(ThemePreference theme) => theme switch
    {
        ThemePreference.System => ThemeVariant.Default,
        ThemePreference.Light => ThemeVariant.Light,
        _ => ThemeVariant.Dark,
    };

    /// <summary>Reads the stored values, or the defaults when the file cannot be used.</summary>
    /// <param name="store">The settings file.</param>
    /// <returns>The values.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is null.</exception>
    public static StoredSettings ReadOrDefaults(FileSettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        try
        {
            return store.Read();
        }
        catch (SettingsSourceException)
        {
            return StoredSettings.Defaults;
        }
    }

    /// <summary>Creates the head's settings over the engines and the settings file.</summary>
    /// <param name="engines">The engines and the registry the Runtime settings apply to.</param>
    /// <param name="store">The settings file.</param>
    /// <param name="clock">The clock the Runtime windows are measured on.</param>
    /// <param name="dispatch">Runs work on the context that owns the models, or null to run it inline.</param>
    /// <param name="options">The seams and what the head owns for the Models page.</param>
    /// <returns>The settings. The sweeper starts with <see cref="Start"/>; the window is connected with <see cref="Attach"/>.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static HeadSettings Create(SessionEngineSet engines, FileSettingsStore store, TimeProvider clock, Action<Action>? dispatch, HeadSettingsOptions options)
    {
        ArgumentNullException.ThrowIfNull(engines);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(options);

        var stored = ReadOrDefaults(store);
        var sweeper = options.SweepInterval is null ? null : new SessionLifecycleSweeper(engines, stored.Runtime, clock, dispatch);
        var services = options.Services;
        var links = new HeadSettingsLinks();
        var consent = services is null ? null : new FileSetupConsentStore(FileSetupConsentStore.DefaultPath());
        var windowOptions = new SettingsWindowOptions
        {
            Store = store,
            WorkspaceRoot = engines.Loop.WorkspaceRoot,
            PluginsRoot = engines.Loop.PluginsRoot,
            ModelsPageFactory = options.ModelsPageFactory,
            NetworkSource = options.NetworkSource,
            GetVariable = options.GetVariable,
            Commands = options.Commands,
            ApplyRuntime = values => sweeper?.Apply(values),
            RuntimeSaveFailed = static (_, failure) => Trace.TraceWarning($"A Runtime setting could not be saved. {failure.Failure.Message}"),
            Hooks = services?.Hooks,
            Mcp = services?.Mcp,
            RunModes = services?.RunModes,
            Display = services?.Display,
            WorkspaceSets = services?.WorkspaceSets,
            RemoteEnvironments = services?.RemoteEnvironments,
            RemoteEnvironmentsModel = services?.RemoteEnvironmentsModel,
            RuntimeEnvironmentsModel = services?.RuntimeEnvironmentsModel,
            Cloud = services?.Cloud,
            Connectors = services is null ? null : ConnectorsSettingsPageFactory.Create(services, engines.Loop.WorkspaceRoot),
            ContainerEnvironments = services?.ContainerEnvironments,
            ContainerLister = services?.ContainerLister,
            Automations = services?.Automations.Manager,
            WorktreeConsent = consent,
            OpenAbout = services is null ? null : () => services.About.Show(links.Owner),
            UrlLauncher = services?.UrlLauncher,
            Dispatch = dispatch,
            OpenCloudAgent = links.RaiseCloudAgentOpen,
            ComputerUse = options.ComputerUse,
            BrowserUse = options.BrowserUse,
        };
        var host = new SettingsWindowHost(
            () => SettingsWindowFactory.CreateModel(windowOptions),
            options.WindowFactory ?? (static model => new AvaloniaSettingsWindow(model)));
        return new HeadSettings(store, host, sweeper, options.SweepInterval, options.Owned, stored, windowOptions, links, consent)
        {
            Motion = stored.Motion,
            Theme = stored.Theme,
        };
    }

    /// <summary>Starts the sweeper, which makes a first pass over the sessions the registry holds. Call it after the registry is loaded. It does nothing when the head runs no sweeper.</summary>
    public void Start() => _sweeper?.Start(_sweepInterval ?? SessionLifecycleSweeper.DefaultInterval);

    /// <summary>
    /// Connects the main window: the Settings button and Ctrl+, of its main view open the window over it, the Terminal tool reads the saved
    /// auto-run choice, a saved motion choice is applied to the shell, and the Settings window closes with the main window.
    /// </summary>
    /// <param name="owner">The main window. Its content is the <see cref="MainView"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is null.</exception>
    /// <exception cref="ArgumentException">The window's content is not a main view.</exception>
    /// <exception cref="InvalidOperationException">The settings are already attached to a window.</exception>
    public void Attach(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (MainOf(owner) is not { } main)
        {
            throw new ArgumentException("The window does not show a main view.", nameof(owner));
        }

        if (_main is not null)
        {
            throw new InvalidOperationException("The settings are already attached to a window.");
        }

        _main = main;
        _windowOptions.ModelsPageFactory = WithSignInForwarding(_windowOptions.ModelsPageFactory, OnModelsSignInRequested);
        _owner = owner;
        _links.Owner = owner;
        main.TerminalSettingsProvider = () => AgentsSettingsSource.ToTerminalSettings(Store);
        main.SettingsRequested += OnSettingsRequested;
        Store.Changed += OnStoreChanged;
        owner.Closing += OnOwnerClosing;
        owner.Closed += OnOwnerClosed;
    }

    private static MainView? MainOf(Window owner) => owner.Content switch
    {
        MainView view => view,
        SurfaceHost host => host.Code,
        _ => null,
    };

    /// <summary>Opens the Settings window over the main window, or brings the open one forward.</summary>
    /// <param name="section">The page to show, or null for the window's own choice. A section the window has no page for is ignored.</param>
    /// <returns>A task that completes when the pages of a new window have loaded. It never faults: a failure is traced.</returns>
    public async Task OpenAsync(SettingsSection? section = null)
    {
        try
        {
            await _host.ShowAsync(_owner, _lifetime.Token, section).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // The head is closing.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Trace.TraceWarning($"Opening the Settings window failed ({exception.GetType().Name}).");
        }
    }

    /// <summary>Closes the Settings window, stops the sweeper and releases what the head owns for the Models page.</summary>
    /// <returns>A task that completes when the sweeper is stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Detach();
        await _lifetime.CancelAsync().ConfigureAwait(true);
        var signIn = Interlocked.Exchange(ref _signInCancellation, null);
        if (signIn is not null)
        {
            await signIn.CancelAsync().ConfigureAwait(true);
            signIn.Dispose();
        }
        _host.CloseForShutdown();
        if (_sweeper is not null)
        {
            await _sweeper.DisposeAsync().ConfigureAwait(true);
        }

        _owned?.Dispose();
        _windowOptions.CloudAgentsModel?.Dispose();
        _links.CloudAgentOpenRequested -= OnCloudAgentOpenRequested;
        _consent?.Dispose();
        _lifetime.Dispose();
    }

    private void OnSettingsRequested(object? sender, EventArgs e) => _ = OpenAsync((e as SettingsRequestedEventArgs)?.Section);

    /// <summary>Wraps the Models page factory so sign-in requests run the head's async login flow.
    /// The wrapper is static so page creation stays independent of head lifetime; the handler runs on the head.</summary>
    private static Func<Autonogrammer.Presentation.Settings.ISettingsPage>? WithSignInForwarding(
        Func<Autonogrammer.Presentation.Settings.ISettingsPage>? factory,
        EventHandler<SignInRequestedEventArgs> onSignInRequested)
    {
        ArgumentNullException.ThrowIfNull(onSignInRequested);
        if (factory is null)
        {
            return null;
        }

        return () =>
        {
            var page = factory();
            if (page is ModelsSettingsPage models)
            {
                models.SignInRequested += onSignInRequested;
            }

            return page;
        };
    }

    private void OnModelsSignInRequested(object? sender, SignInRequestedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        // A second sign-in cancels the first: its omp process tree is killed with the cancellation.
        var next = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        var previous = Interlocked.Exchange(ref _signInCancellation, next);
        _ = previous?.CancelAsync();
        previous?.Dispose();
        _ = RunSignInAsync(e, next);
    }

    private async Task RunSignInAsync(SignInRequestedEventArgs e, CancellationTokenSource owner)
    {
        var card = e.Card;
        var token = owner.Token;
        try
        {
            var ompProviderId = OmpProviderIdFor(e);
            if (ompProviderId is null)
            {
                Post(() => card?.ReportSignInResult(false, $"Could not tell which provider to sign in to from '{e.LoginCommand}'."));
                return;
            }

            Post(() => card?.ReportSignInProgress($"Signing in to {e.DisplayName}…"));
            // Same options path the credential store uses (ModelsSettingsComposition): environment location, default timeout.
            var options = new OmpConfigOptions
            {
                Locator = OmpLocatorOptions.FromEnvironment(null),
                CommandTimeout = OmpConfigOptions.DefaultCommandTimeout,
            };
            var login = new ProviderLoginRunner(new OmpCommandRunner(options));
            var outcome = await login.RunAsync(
                ompProviderId,
                line => Post(() => card?.ReportSignInProgress(line)),
                url => Post(() => OpenAuthorizeUrl(card, url)),
                token).ConfigureAwait(true);
            if (outcome.ExitCode == 0)
            {
                card?.ReportSignInResult(true, null);
            }
            else
            {
                card?.ReportSignInResult(false, SignInFailure(outcome));
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            card?.ReportSignInResult(false, "Sign-in cancelled.");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            card?.ReportSignInResult(false, $"Sign-in failed ({exception.GetType().Name}).");
        }
        finally
        {
            if (ReferenceEquals(Interlocked.Exchange(ref _signInCancellation, null), owner))
            {
                owner.Dispose();
            }
        }
    }
    private static void Post(Action run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            run();
        }
        else
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(run);
        }
    }

    private static void OpenAuthorizeUrl(ProviderListingCardModel? card, Uri url)
    {
        bool opened = false;
        try
        {
            opened = BrowserLauncher.TryOpen(url);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            opened = false;
        }

        card?.ReportSignInProgress(opened
            ? "Opened the sign-in page in your browser; finish there to complete sign-in."
            : $"Open this address in your browser to finish signing in: {url.AbsoluteUri}");
    }

    private static string? OmpProviderIdFor(SignInRequestedEventArgs e)
    {
        var parts = e.LoginCommand.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2
            && (string.Equals(parts[0], "/login", StringComparison.OrdinalIgnoreCase)
                || string.Equals(parts[0], "login", StringComparison.OrdinalIgnoreCase)))
        {
            return parts[1];
        }

        return null;
    }

    private static string SignInFailure(LoginOutcome outcome)
    {
        var tail = outcome.OutputTail.Trim();
        return string.IsNullOrEmpty(tail)
            ? $"Sign-in failed (omp exited with code {outcome.ExitCode})."
            : $"Sign-in failed (omp exited with code {outcome.ExitCode}). {tail}";
    }

    private void OnCloudAgentOpenRequested(object? sender, CloudAgentOpenEventArgs e) => CloudAgentOpenRequested?.Invoke(this, e);

    private void OnOwnerClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!e.Cancel)
        {
            _host.CloseForShutdown();
        }
    }

    private void OnOwnerClosed(object? sender, EventArgs e) => Detach();

    private void Detach()
    {
        Interlocked.Exchange(ref _signInCancellation, null)?.Cancel();
        if (_main is { } main)
        {
            main.SettingsRequested -= OnSettingsRequested;
            main.TerminalSettingsProvider = null;
            _main = null;
        }

        Store.Changed -= OnStoreChanged;
        if (_owner is { } owner)
        {
            owner.Closing -= OnOwnerClosing;
            owner.Closed -= OnOwnerClosed;
            _owner = null;
            _links.Owner = null;
        }
    }

    // A change was written: whatever differs from what is in force is put in force now.
    private void OnStoreChanged(object? sender, EventArgs e)
    {
        var now = ReadOrDefaults(Store);
        var before = _applied;
        _applied = now;
        if (now.Motion != before.Motion)
        {
            _main?.ApplyMotion(now.Motion);
            _owner?.Classes.Set(MainView.ReducedMotionClass, now.Motion == MotionPreference.Reduced);
        }

        if (now.Theme != before.Theme && Application.Current is { } application)
        {
            application.RequestedThemeVariant = VariantOf(now.Theme);
        }


        if (now.Runtime != before.Runtime)
        {
            _sweeper?.Apply(now.Runtime);
        }
    }
}
