using Autonogrammer.Presentation.Settings.Models;
using Shouldly;
using Xunit;

namespace Autonogrammer.Presentation.Tests.Settings.Models;

/// <summary>
/// The engine sign-in flow: a sign-in-only listing card offers sign-in and asks the host to start the engine command in a
/// terminal; any other card offers nothing and asks for nothing. The page carries the request as an event so each head
/// opens its own terminal.
/// </summary>
public sealed class SignInFlowTests
{
    private static async Task<(ModelsSettingsPage Page, ProviderListingCardModel Card)> OpenCardAsync(string id)
    {
        var source = new ListingModelsSource(ListingTestData.All());
        var page = new ModelsSettingsPage(source);
        await page.LoadAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        return (page, page.Directory.Find(id).ShouldNotBeNull());
    }

    [Fact]
    public async Task ASignInCardOffersSignInAndAsksTheHostToStartTheLoginCommand()
    {
        var (page, card) = await OpenCardAsync("anthropic-subscription").ConfigureAwait(true);

        card.CanSignIn.ShouldBeTrue();
        SignInRequestedEventArgs? asked = null;
        page.SignInRequested += (_, request) => asked = request;
        card.BeginSignIn();

        asked.ShouldNotBeNull();
        asked.LoginCommand.ShouldBe("/login anthropic");
        asked.ProviderId.ShouldBe("anthropic-subscription");
        asked.DisplayName.ShouldBe(card.DisplayName);
    }

    [Fact]
    public async Task AKeyCardOffersNoSignInAndAsksForNothing()
    {
        var (page, card) = await OpenCardAsync("mistral").ConfigureAwait(true);

        card.CanSignIn.ShouldBeFalse();
        var asked = 0;
        page.SignInRequested += (_, _) => asked++;
        card.BeginSignIn();

        asked.ShouldBe(0);
    }

    [Fact]
    public async Task SignInWithoutASubscriberIsSilent()
    {
        var (_, card) = await OpenCardAsync("anthropic-subscription").ConfigureAwait(true);

        var exception = Record.Exception(() => card.BeginSignIn());
        exception.ShouldBeNull();
    }

    [Fact]
    public async Task SignInCopyNamesTheTerminalAndTheProvider()
    {
        var (_, card) = await OpenCardAsync("anthropic-subscription").ConfigureAwait(true);

        card.SignInText.ShouldNotBeNull().ShouldContain("embedded terminal", Case.Sensitive);
        ProviderListingCopy.SignInActionName("Muse Code").ShouldBe("Sign in to Muse Code in a terminal");
    }
}
