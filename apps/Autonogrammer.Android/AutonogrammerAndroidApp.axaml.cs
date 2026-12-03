using Autonogrammer.Dispatch.Client;
using Autonogrammer.Native;
using Autonogrammer.Native.Engine;
using Autonogrammer.Native.Views.Sessions;
using Autonogrammer.Presentation.AgentPanel;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
namespace Autonogrammer.Android;

/// <summary>
/// The Avalonia application of the Android head. It loads the application XAML, which merges the token dictionary and the shared
/// control styles, and shows the shared main view in the single-view lifetime of the activity. When a dispatch pairing and its
/// token are saved in the app's files folder the panel sends to the paired device through the dispatch hub; otherwise no engine
/// and no approval service are connected, so every decision fails visibly and sending is refused.
/// </summary>
public sealed partial class AutonogrammerAndroidApp : Avalonia.Application
{
    // The panel is owned by the application for the activity's lifetime. The single-view lifetime has no shutdown
    // hook, and the process releases the panel and, through its dispatch client, the dispatch HTTP client with it.
    private AgentPanelViewModel? _panel;

    /// <summary>Loads the application XAML.</summary>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>
    /// Shows the main view once the single-view lifetime is available. The workspace is the app's private files folder, which
    /// is created before the view is built. The view is not rooted in the current directory, which is not an Android folder.
    /// The view is built with the motion preference read from the Android "Remove animations" setting, so the application
    /// styles can remove the shared transitions. The saved theme preference is applied to the application before the view
    /// is built, so the first frame already carries it; the markup's Light request is only the pre-settings default (OQ-94).
    /// When <see cref="AndroidDispatch.Read"/> finds a pairing and <see cref="AndroidDispatch.ReadToken"/> finds its token in
    /// the app's files folder the panel sends to the paired device through the dispatch hub; otherwise no engine and no
    /// approval service are connected, so every decision fails visibly and sending is refused. The dispatch client is built
    /// as <c>DispatchClient(HttpClient, Func&lt;Task&lt;string?&gt;&gt;)</c>, with the pairing's base URL as the HTTP client's
    /// base address and the saved token supplied by the token provider.
    /// </summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            var workspaceRoot = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            Directory.CreateDirectory(workspaceRoot);
            RequestedThemeVariant = AndroidTheme.VariantOf(AndroidTheme.Read(workspaceRoot));
            var motion = AndroidMotion.Read();
            var approvals = new UnconnectedToolApprovalBridge();
            if (AndroidDispatch.Read(workspaceRoot) is { } dispatch && AndroidDispatch.ReadToken(workspaceRoot) is { } token)
            {
#pragma warning disable CA2000 // Process-lifetime client owned by the dispatch panel for the activity lifetime; the process releases it (same lifetime as _panel).
                var dispatchHttp = new HttpClient { BaseAddress = dispatch.BaseUrl };
#pragma warning restore CA2000
                IDispatchClient client = new DispatchClient(dispatchHttp, () => Task.FromResult<string?>(token));
                _panel = DispatchAgentPanel.Create(client, dispatch.DeviceId, approvals, workspaceRoot, motion);
            }
            else
            {
                _panel = UnconnectedAgentPanel.Create(approvals, workspaceRoot, motion);
            }

            singleView.MainView = new MainView(_panel, workspaceRoot, motion);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
