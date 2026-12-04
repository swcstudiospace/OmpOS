using Autonogrammer.Harness.Terminal;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Autonogrammer.Native.Views.Terminal;

/// <summary>
/// The terminal panel (ADE-14, ADR-0006). A command is proposed with its arguments and working directory, and waits for
/// Approve or Decline. Only Approve runs it, through <see cref="TerminalGate"/>. The output control shows what approved
/// runs print. It is not attached to any process, so a key typed in it reaches no shell.
/// </summary>
internal partial class TerminalPanelView : UserControl
{
    private readonly TerminalGate _gate;
    private readonly PtyProcessRunner? _pty;
    private readonly string _workspaceRoot;
    private XTerm.Terminal? _hookedTerminal;
    private TerminalCommand? _pending;
    private CancellationTokenSource? _running;
    private readonly HashSet<string> _openedUrls = new(StringComparer.Ordinal);
    private bool _shellOpen;
    private DispatcherTimer? _urlTimer;
    private string _status = string.Empty;

    /// <summary>
    /// Creates a panel for one workspace.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root. It must exist. Commands run in it unless a proposal names a directory inside it.</param>
    /// <param name="settings">The terminal settings. Null means the defaults, which never run a command without approval.</param>
    /// <param name="runner">
    /// Runs approved commands. Null means a pseudo-terminal runner that streams output to this panel's output control.
    /// </param>
    /// <exception cref="System.IO.DirectoryNotFoundException">The workspace root does not exist.</exception>
    public TerminalPanelView(string workspaceRoot, TerminalSettings? settings = null, IProcessRunner? runner = null)
    {
        InitializeComponent();

        var processRunner = runner ?? new PtyProcessRunner(new OutputSink(this));
        _pty = processRunner as PtyProcessRunner;
        _gate = new TerminalGate(workspaceRoot, settings ?? new TerminalSettings(), processRunner);
        _workspaceRoot = _gate.WorkspaceRoot;

        ProposeButton.Click += OnProposeClick;
        ShellButton.Click += OnShellClick;
        ApproveButton.Click += OnApproveClick;
        DeclineButton.Click += OnDeclineClick;
        StopButton.Click += OnStopClick;
        // Shell mode is user-opened only: the control starts the user's shell when Process is set. Agent-proposed commands still
        // run only after Approve through the gate; the shell is the user's own terminal, not the agent's.
        Output.Process = string.Empty;
        ActualThemeVariantChanged += OnThemeVariantChanged;
        Refresh();
    }

    /// <summary>
    /// Handles a provider sign-in from Settings. Opens the shell and types the login command into it, so the user can see the
    /// command and press Enter. The Sign-In click itself is the consent; no propose/approve step runs. When the command prints a
    /// browser URL it is opened automatically; if that fails the URL stays visible for manual use.
    /// </summary>
    /// <param name="command">The login command text to run in the shell.</param>
    public void SuggestCommand(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        OpenShell();
        _status = $"Running sign-in in the shell: {command}";
        Observe(SendToShellAsync(command + "\n"));
    }

    private void OnShellClick(object? sender, RoutedEventArgs e)
    {
        if (_shellOpen)
        {
            CloseShell();
        }
        else
        {
            OpenShell();
        }
    }

    /// <summary>Starts the user's shell in the output control. Safe to call when already open.</summary>
    public void OpenShell()
    {
        if (_shellOpen)
        {
            return;
        }

        var shell = ShellResolver.ResolveShellPath();
        Output.ProcessArgs = [];
        Output.StartingDirectory = _workspaceRoot;
        Output.Process = shell;
        _shellOpen = true;
        _openedUrls.Clear();
        _urlTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _urlTimer.Tick += (_, _) => { if (_shellOpen) ScanVisibleLinesForBrowserUrl(); };
        _urlTimer.Start();
        _status = $"Shell open: {shell} (in {_workspaceRoot}). Type commands; Ctrl+C stops a command.";
        Refresh();
    }

    /// <summary>Closes the shell started by <see cref="OpenShell"/>.</summary>
    public void CloseShell()
    {
        if (!_shellOpen)
        {
            return;
        }

        try
        {
            Output.Kill();
        }
        catch (InvalidOperationException)
        {
            // The shell already exited; nothing is left to stop.
        }

        Output.Process = string.Empty;
        _urlTimer?.Stop();
        _shellOpen = false;
        _status = "Shell closed.";
        Refresh();
    }

    private async Task SendToShellAsync(string text)
    {
        try
        {
            await Output.SendInputAsync(text, CancellationToken.None).ConfigureAwait(true);
            ScanVisibleLinesForBrowserUrl();
        }
        catch (InvalidOperationException exception)
        {
            _status = $"Could not send to the shell: {exception.Message}";
            Refresh();
        }
    }

    private void ScanVisibleLinesForBrowserUrl()
    {
        var terminal = Output.Terminal;
        if (terminal is null)
        {
            return;
        }

        foreach (var line in terminal.GetVisibleLines())
        {
            var index = 0;
            while ((index = line.IndexOf("http", index, StringComparison.Ordinal)) >= 0)
            {
                var uri = ExtractUrl(line, index);
                var url = uri?.AbsoluteUri;
                if (uri is not null && url is not null && _openedUrls.Add(url))
                {
                    _status = BrowserLauncher.TryOpen(uri)
                        ? $"Opened in your browser: {url}"
                        : $"Open this link in your browser: {url}";
                }

                index = uri is null ? index + 4 : index + url!.Length;
            }
        }

        Refresh();
    }

    private static Uri? ExtractUrl(string line, int start)
    {
        if (!Uri.TryCreate(line[start..], UriKind.Absolute, out var uri)
            || (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var text = line[start..];
        var end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not ('"' or '\'' or '<' or '>' or ')' or ']' or '}'))
        {
            end++;
        }

        var cleaned = text[..end].TrimEnd('.', ',', ';', ':');
        return Uri.TryCreate(cleaned, UriKind.Absolute, out var cleanedUri) ? cleanedUri : null;
    }



    // The terminal control is not styled by the variant: its colours are values, so they are read again whenever the variant changes.
    private void OnThemeVariantChanged(object? sender, EventArgs e)
    {
        if (_hookedTerminal is not null)
        {
            TerminalPalette.Apply(this, Output);
        }
    }

    private void OnProposeClick(object? sender, RoutedEventArgs e)
    {
        if (_pending is not null || _running is not null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(CommandInput.Text))
        {
            _status = "Enter a command to propose.";
            Refresh();
            return;
        }

        Observe(ProposeAsync());
    }

    private async Task ProposeAsync()
    {
        try
        {
            var command = await _gate.ProposeAsync(BuildProposal(), CancellationToken.None).ConfigureAwait(true);
            if (command.Status == CommandStatus.Pending)
            {
                _pending = command;
                _status = "Waiting for approval. Nothing has run.";
            }
            else
            {
                ShowResult(command);
            }
        }
        catch (CommandProposalRejectedException exception)
        {
            _status = exception.Message;
        }

        Refresh();
    }

    private void OnApproveClick(object? sender, RoutedEventArgs e)
    {
        if (_pending is null || _running is not null)
        {
            return;
        }

        Observe(ApproveAsync(_pending));
    }

    private async Task ApproveAsync(TerminalCommand pending)
    {
        var cancellation = new CancellationTokenSource();
        _running = cancellation;
        _pending = null;
        _status = "Running the approved command.";
        try
        {
            EmulatorForRun();
            AppendOutput($"$ {Describe(pending)}\r\n");
            Refresh();

            var finished = await _gate.ApproveAsync(pending.Id, cancellation.Token).ConfigureAwait(true);
            ShowResult(finished);
        }
        catch (OperationCanceledException)
        {
            _status = "Stopped. The process was killed.";
        }
        finally
        {
            _running = null;
            cancellation.Dispose();
            Refresh();
        }
    }

    private void OnDeclineClick(object? sender, RoutedEventArgs e)
    {
        if (_pending is null || _running is not null)
        {
            return;
        }

        var declined = _gate.Decline(_pending.Id);
        _pending = null;
        ShowResult(declined);
        Refresh();
    }

    private void OnStopClick(object? sender, RoutedEventArgs e) => _running?.Cancel();

    /// <summary>Marshals a task's fault to the UI thread, where it is shown rather than lost.</summary>
    private void Observe(Task work)
    {
        _ = work.ContinueWith(
            faulted => Dispatcher.UIThread.Post(() => ReportFault(faulted.Exception)),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    private void ReportFault(AggregateException? exception)
    {
        _status = $"Could not finish: {exception?.GetBaseException().Message ?? "unknown error"}";
        Refresh();
    }

    private CommandProposal BuildProposal()
    {
        var arguments = (ArgumentsInput.Text ?? string.Empty)
            .Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .Where(line => line.Length > 0)
            .ToArray();

        return new CommandProposal(
            (CommandInput.Text ?? string.Empty).Trim(),
            arguments,
            (DirectoryInput.Text ?? string.Empty).Trim());
    }

    private void ShowResult(TerminalCommand command)
    {
        if (command.ExitCode is int exitCode)
        {
            AppendOutput($"[exit {exitCode}]\r\n");
        }

        _status = command.Status switch
        {
            CommandStatus.Completed => $"Completed with exit code {command.ExitCode}.",
            CommandStatus.Failed when command.ExitCode is not null => $"Failed with exit code {command.ExitCode}.",
            CommandStatus.Failed => $"Not run: {command.StandardError}",
            CommandStatus.Declined => "Declined. Nothing ran.",
            _ => "Waiting for approval. Nothing has run.",
        };
    }

    private void Refresh()
    {
        var idle = _running is null;
        var waiting = _pending is not null;
        var shell = _shellOpen;

        CommandInput.IsEnabled = idle && !waiting && !shell;
        ArgumentsInput.IsEnabled = idle && !waiting && !shell;
        DirectoryInput.IsEnabled = idle && !waiting && !shell;
        ProposeButton.IsEnabled = idle && !waiting && !shell;
        ApproveButton.IsEnabled = idle && waiting && !shell;
        DeclineButton.IsEnabled = idle && waiting && !shell;
        StopButton.IsEnabled = !idle;
        ShellButton.Content = shell ? "Close shell" : "Open shell";

        PendingText.Text = _pending is null
            ? "No command is waiting for approval."
            : $"Waiting for approval: {Describe(_pending)}, in {_pending.WorkingDirectory}";
        StatusText.Text = _status;
    }

    private void AppendOutput(string text) => _hookedTerminal?.Write(text);

    /// <summary>
    /// Returns the emulator that draws the output, and makes the pseudo-terminal match its grid. The control creates its emulator
    /// when its template is applied, so this is read when a run starts, never in the constructor. Resizing the grid resizes
    /// the pseudo-terminal of a run in progress.
    /// </summary>
    private XTerm.Terminal EmulatorForRun()
    {
        if (_hookedTerminal is null)
        {
            var terminal = Output.Terminal ?? throw new InvalidOperationException("The terminal control has no emulator to draw into.");
            terminal.Resized += (_, _) => SizePseudoTerminal(terminal);
            _hookedTerminal = terminal;
            TerminalPalette.Apply(this, Output);
        }

        SizePseudoTerminal(_hookedTerminal);
        return _hookedTerminal;
    }

    private void SizePseudoTerminal(XTerm.Terminal terminal)
    {
        if (_pty is not null && terminal is { Cols: >= 1, Rows: >= 1 })
        {
            _pty.Resize(terminal.Cols, terminal.Rows);
        }
    }

    private static string Describe(TerminalCommand command) =>
        string.Join(' ', new[] { command.Command }.Concat(command.Arguments.Select(Quote)));

    private static string Quote(string argument) =>
        argument.Length == 0 || argument.Any(char.IsWhiteSpace) ? $"'{argument}'" : argument;

    /// <summary>Receives streamed output from a background thread and hands it to the output control on the UI thread.</summary>
    private sealed class OutputSink(TerminalPanelView view) : IProcessOutputSink
    {
        /// <inheritdoc />
        public void Write(string text) => Dispatcher.UIThread.Post(() => view.AppendOutput(text));
    }
}
