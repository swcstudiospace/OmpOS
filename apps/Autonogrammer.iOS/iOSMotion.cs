using Autonogrammer.Presentation;
using UIKit;

namespace Autonogrammer.iOS;

/// <summary>
/// Reads the iOS "Reduce Motion" setting. Avalonia 12.1.4 exposes no reduced-motion reader (OQ-34), but iOS keeps one
/// switch the user controls: <see cref="UIAccessibility.IsReduceMotionEnabled"/>.
/// </summary>
internal static class iOSMotion
{
    /// <summary>Reads the system setting and resolves it to the motion preference the shared view applies.</summary>
    /// <returns><see cref="MotionPreference.Reduced"/> when the user reduced motion, otherwise <see cref="MotionPreference.Full"/>.</returns>
    public static MotionPreference Read() =>
        UIAccessibility.IsReduceMotionEnabled ? MotionPreference.Reduced : MotionPreference.Full;
}
