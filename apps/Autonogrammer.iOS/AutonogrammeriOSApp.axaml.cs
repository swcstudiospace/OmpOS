using System.Diagnostics.CodeAnalysis;
using Autonogrammer.Native;
using Autonogrammer.Native.Engine;
using Autonogrammer.Native.Views.Sessions;
using Autonogrammer.Presentation.AgentPanel;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Autonogrammer.iOS;

/// <summary>
/// The Avalonia application of the iOS head. It loads the application XAML, which merges the token dictionary and the shared
/// control styles, and shows the shared main view in the single-view lifetime of the application delegate. No engine and no
/// approval service are connected in this build, so every decision fails visibly and nothing is allowed. Sending is refused.
/// </summary>
[SuppressMessage("Performance", "CA1812", Justification = "Instantiated by the Avalonia/iOS runtime via reflection; no direct constructor call exists in code.")]
internal sealed partial class AutonogrammeriOSApp : Avalonia.Application
{
    // The unconnected panel is owned by the application for the delegate's lifetime. The single-view lifetime has no shutdown
    // hook, and the panel holds no engine, so the process releases it.
    private AgentPanelViewModel? _panel;

    /// <summary>Loads the application XAML.</summary>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>
    /// Shows the main view once the single-view lifetime is available. The workspace is the app's private documents folder,
    /// which is created before the view is built. The view is not rooted in the current directory, which is not an iOS folder.
    /// The view is built with the motion preference read from the iOS "Reduce Motion" setting, so the application
    /// styles can remove the shared transitions. The saved theme preference is applied to the application before the view
    /// is built, so the first frame already carries it; the markup's Light request is only the pre-settings default (OQ-94).
    /// </summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            var workspaceRoot = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            Directory.CreateDirectory(workspaceRoot);
            RequestedThemeVariant = iOSTheme.VariantOf(iOSTheme.Read(workspaceRoot));
            var motion = iOSMotion.Read();
            _panel = UnconnectedAgentPanel.Create(new UnconnectedToolApprovalBridge(), workspaceRoot, motion);
            singleView.MainView = new MainView(_panel, workspaceRoot, motion);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
