using System.Diagnostics.CodeAnalysis;
using Avalonia.iOS;

namespace Autonogrammer.iOS;

/// <summary>
/// The iOS application entry. iOS creates it before any view under the registered name <c>AppDelegate</c> — the
/// <see cref="RegisterAttribute"/> name is unchanged, so renaming the C# type does not change the name iOS looks up —
/// and it builds the Avalonia application with the iOS platform, so the application can host the shared main view in
/// a single-view lifetime.
/// </summary>
[Register("AppDelegate")]
[SuppressMessage("Performance", "CA1812", Justification = "Instantiated by the Avalonia/iOS runtime via reflection; no direct constructor call exists in code.")]
internal sealed partial class IosApplicationEntry : AvaloniaAppDelegate<AutonogrammeriOSApp>
{
}
