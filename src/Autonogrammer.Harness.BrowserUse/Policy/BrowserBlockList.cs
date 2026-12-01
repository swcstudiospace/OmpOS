namespace Autonogrammer.Harness.BrowserUse.Policy;

/// <summary>
/// D-12 second layer: URL patterns blocked by Chromium itself, independent of <see cref="NavigationGate"/>'s
/// request-by-request decisions. Only <c>http</c>, <c>https</c> and <c>about:blank</c> top-level navigations are
/// allowed; the patterns below refuse the rest before any request leaves.
/// Verified 2026-12-01 against Chrome 153 headless: <c>file:</c>, <c>chrome:</c> and <c>data:</c> top-level
/// navigations throw a blocklist NavigationException, <c>about:blank</c> loads, and in-page <c>data:</c>-URI
/// images and <c>blob:</c> workers are unaffected (the block applies to top-level navigations, not subresources).
/// Strict Allowlist (D-13) is descoped by owner decision 2026-12-01: the pinned PuppeteerSharp 25.15.0 documents
/// BlockList and Allowlist as mutually exclusive, and the owner kept BlockList.
/// </summary>
public static class BrowserBlockList
{
    /// <summary>Gets the URL patterns passed to Chromium, in scheme order.</summary>
    public static IReadOnlyList<string> Patterns { get; } =
    [
        "file:*",
        "chrome:*",
        "chrome-extension:*",
        "devtools:*",
        "view-source:*",
        "javascript:*",
        "data:*",
        "blob:*",
    ];
}
