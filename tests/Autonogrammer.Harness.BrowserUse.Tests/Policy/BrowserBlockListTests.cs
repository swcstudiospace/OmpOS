using Autonogrammer.Harness.BrowserUse.Chromium;
using Autonogrammer.Harness.BrowserUse.Policy;
using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.BrowserUse.Tests.Policy;

/// <summary>D-12 BlockList: the exact scheme patterns Chromium enforces independently of NavigationGate.</summary>
public sealed class BrowserBlockListTests
{
    [Fact]
    public void Patterns_cover_exactly_the_disallowed_schemes()
    {
        BrowserBlockList.Patterns.ShouldBe([
            "file:*",
            "chrome:*",
            "chrome-extension:*",
            "devtools:*",
            "view-source:*",
            "javascript:*",
            "data:*",
            "blob:*",
        ]);
    }

    [Fact]
    public void Connect_options_carry_the_block_list()
    {
        var options = ChromiumProcessLauncher.CreateConnectOptions(static (_, _, _) =>
            Task.FromResult<PuppeteerSharp.Transport.IConnectionTransport>(null!));

        options.BrowserWSEndpoint.ShouldBe("ws://127.0.0.1/devtools/browser/pipe");
        options.BlockList.ShouldBe(BrowserBlockList.Patterns);
    }
}
