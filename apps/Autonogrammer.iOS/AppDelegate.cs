using Avalonia.iOS;
using Foundation;

namespace Autonogrammer.iOS;

/// <summary>
/// The iOS application delegate. iOS creates it before any view; it builds the Avalonia application with the iOS
/// platform, so the application can host the shared main view in a single-view lifetime.
/// </summary>
[Register("AppDelegate")]
public sealed partial class AppDelegate : AvaloniaAppDelegate<AutonogrammeriOSApp>
{
}
