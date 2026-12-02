namespace Autonogrammer.iOS;

/// <summary>
/// The entry point of the iOS head. iOS creates the application delegate, which builds the Avalonia application with the
/// iOS platform, so the delegate can host the shared main view in a single-view lifetime.
/// </summary>
internal static class Program
{
    /// <summary>Starts the iOS application with <see cref="IosApplicationEntry"/> as its delegate.</summary>
    /// <param name="args">Command-line arguments passed by the operating system.</param>
    public static void Main(string[] args) => UIApplication.Main(args, null, typeof(IosApplicationEntry));
}
