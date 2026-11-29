using Autonogrammer.Accounts.Tests.Support;
using Autonogrammer.Contracts.Accounts;
using Autonogrammer.Harness.Secrets;
using Shouldly;
using Xunit;

namespace Autonogrammer.Accounts.Tests;

/// <summary>
/// The unified auth surface: wallet sign-in through the coordinator, switching accounts with a second sign-in, offline attempts that keep
/// non-secret state for the retry, permission-denied stores that still sign in in memory, and a blocked account that ends the session.
/// </summary>
public sealed class UnifiedAuthTests
{
    private const string Email = "unified.person@example.org";
    private const string OtherEmail = "unified.other@example.org";
    private const string WalletAddress = "0xf39Fd6e51aad88F6F4ce6aB8827279cffFb92266";
    private const string WalletSignature = "0x5b73ec24f8d19da1a2d1ed6a30f5f56f2a5d3e4f6a7b8c9d0e1f2a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c1c";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string WalletMessage() => SiweMessage.Build(new SiweFields(
        "example.com",
        WalletAddress,
        new Uri("https://example.com/login"),
        "1",
        "abcdefgh",
        new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero),
        Statement: null));

    [Fact]
    public async Task WalletSignInEstablishesASessionViaTheCoordinator()
    {
        using AccountsHarness harness = AccountsHarness.Create();
        string message = WalletMessage();

        AuthResult<AuthUnit> signedIn = await harness.Coordinator.SignInWithWalletAsync(message, WalletSignature, null, Token).ConfigureAwait(true);

        signedIn.IsSuccess.ShouldBeTrue();
        harness.Manager.State.Phase.ShouldBe(AuthPhase.SignedIn);
        harness.Manager.State.Identity.ShouldNotBeNull();
        harness.Manager.State.Identity.UserId.ShouldBe("wallet-" + WalletAddress.ToUpperInvariant());
        harness.Manager.State.Identity.Email.ShouldBeNull();
        harness.Handler.Count("token:web3").ShouldBe(1);
        RecordedRequest request = harness.Handler.Requests.Single(seen => seen.PathIs("token"));
        request.ApiKey.ShouldBe(FakeGoTrueHandler.PublishableKey);
        request.Bearer.ShouldBeNull();
        string? stored = await harness.Store.ReadSessionJsonAsync().ConfigureAwait(true);
        stored.ShouldNotBeNull();
        stored.ShouldContain(harness.Manager.State.Identity.UserId);
        stored.ShouldNotContain("access-");
    }

    [Fact]
    public async Task WalletSignInWithAMalformedSignatureIsRefusedWithoutASession()
    {
        using AccountsHarness harness = AccountsHarness.Create();

        AuthResult<AuthUnit> refused = await harness.Coordinator.SignInWithWalletAsync(WalletMessage(), "not-a-signature", null, Token).ConfigureAwait(true);

        refused.IsSuccess.ShouldBeFalse();
        harness.Manager.State.Phase.ShouldBe(AuthPhase.SignedOut);
        harness.Manager.State.Identity.ShouldBeNull();
        (await harness.Store.ReadSessionJsonAsync().ConfigureAwait(true)).ShouldBeNull();
        harness.Store.Events.Any(entry => string.Equals(entry, "set:" + AccountSessionManager.SecretName, StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Fact]
    public async Task WalletSignInWhileOfflineIsNetworkUnavailableAndLeavesNoSession()
    {
        using AccountsHarness harness = AccountsHarness.Create();
        harness.Handler.ScriptTransportFailure("token:web3");

        AuthResult<AuthUnit> offline = await harness.Coordinator.SignInWithWalletAsync(WalletMessage(), WalletSignature, null, Token).ConfigureAwait(true);

        offline.IsSuccess.ShouldBeFalse();
        offline.Failure.Kind.ShouldBe(AuthErrorKind.NetworkUnavailable);
        harness.Manager.State.Phase.ShouldBe(AuthPhase.SignedOut);
        (await harness.Store.ReadSessionJsonAsync().ConfigureAwait(true)).ShouldBeNull();
    }

    [Fact]
    public async Task WalletSignInWithoutAClientIsConfigUnavailable()
    {
        using AccountsHarness harness = AccountsHarness.Create(configured: false);

        AuthResult<AuthUnit> missing = await harness.Coordinator.SignInWithWalletAsync(WalletMessage(), WalletSignature, null, Token).ConfigureAwait(true);

        missing.IsSuccess.ShouldBeFalse();
        missing.Failure.Kind.ShouldBe(AuthErrorKind.ConfigUnavailable);
        harness.Handler.Requests.Count.ShouldBe(0);
    }

    [Fact]
    public async Task WalletSignInWithNothingSignedIsAProgrammingError()
    {
        using AccountsHarness harness = AccountsHarness.Create();

        await Should.ThrowAsync<ArgumentException>(() => harness.Coordinator.SignInWithWalletAsync("  ", WalletSignature, null, Token)).ConfigureAwait(true);
        harness.Handler.Requests.Count.ShouldBe(0);
    }

    [Fact]
    public async Task WalletSignInLogsNoMessageSignatureOrToken()
    {
        using AccountsHarness harness = AccountsHarness.Create();
        string message = WalletMessage();
        _ = await harness.Coordinator.SignInWithWalletAsync(message, "not-a-signature", null, Token).ConfigureAwait(true);
        AuthResult<AuthUnit> signedIn = await harness.Coordinator.SignInWithWalletAsync(message, WalletSignature, null, Token).ConfigureAwait(true);
        signedIn.IsSuccess.ShouldBeTrue();
        string? stored = await harness.Store.ReadSessionJsonAsync().ConfigureAwait(true);
        stored.ShouldNotBeNull();

        string[] secrets = [message, WalletAddress, WalletSignature, "SERVER-MESSAGE-TEXT-MUST-NEVER-LEAK"];
        foreach (string line in harness.Sink.Lines)
        {
            foreach (string secret in secrets)
            {
                line.ShouldNotContain(secret);
            }

            line.ShouldNotContain("0xf39F", Case.Insensitive);
        }

        harness.Sink.Lines.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task SigningInAsADifferentAccountSwitchesIdentityAndStore()
    {
        using AccountsHarness harness = AccountsHarness.Create();
        GoTrueSession first = harness.Handler.IssueSession(Email);
        await harness.Manager.SignInAsync(first, harness.Options.Issuer, Token).ConfigureAwait(true);
        GoTrueSession second = harness.Handler.IssueSession(OtherEmail);

        await harness.Manager.SignInAsync(second, harness.Options.Issuer, Token).ConfigureAwait(true);

        harness.Manager.State.Phase.ShouldBe(AuthPhase.SignedIn);
        harness.Manager.State.Identity.ShouldNotBeNull();
        harness.Manager.State.Identity.UserId.ShouldBe(second.UserId);
        harness.Manager.State.Identity.Email.ShouldBe(OtherEmail);
        string? stored = await harness.Store.ReadSessionJsonAsync().ConfigureAwait(true);
        stored.ShouldNotBeNull();
        stored.ShouldContain(second.RefreshToken.Reveal());
        stored.ShouldNotContain(first.RefreshToken.Reveal());
        stored.ShouldNotContain(second.AccessToken.Reveal());
        AuthResult<SecretString> token = await harness.Manager.GetAccessTokenAsync(Token).ConfigureAwait(true);
        token.IsSuccess.ShouldBeTrue();
        harness.Handler.IsAccessTokenLive(token.Value.Reveal()).ShouldBeTrue();
    }

    [Fact]
    public async Task OfflineCodeRequestIsNetworkUnavailableAndKeepsTheManagerSignedOut()
    {
        using AccountsHarness harness = AccountsHarness.Create();
        harness.Handler.ScriptTransportFailure("otp");

        AuthResult<SignInChallenge> offline = await harness.Coordinator.SendCodeAsync(Email, linkRedirect: null, Token).ConfigureAwait(true);

        offline.IsSuccess.ShouldBeFalse();
        offline.Failure.Kind.ShouldBe(AuthErrorKind.NetworkUnavailable);
        harness.Manager.State.Phase.ShouldBe(AuthPhase.SignedOut);
    }

    [Fact]
    public async Task AFailedOnlineVerificationKeepsTheAttemptSoARetryPreservesTheAddress()
    {
        using AccountsHarness harness = AccountsHarness.Create();
        harness.Handler.ConfirmSignup(Email);
        AuthResult<SignInChallenge> challenge = await harness.Coordinator.SendCodeAsync(Email, linkRedirect: null, Token).ConfigureAwait(true);
        challenge.IsSuccess.ShouldBeTrue();
        harness.Handler.ScriptTransportFailure("verify");
        string code = harness.Handler.LastCode(Email);

        AuthResult<AuthUnit> offline = await harness.Coordinator.VerifyCodeAsync(code, Token).ConfigureAwait(true);

        offline.IsSuccess.ShouldBeFalse();
        offline.Failure.Kind.ShouldBe(AuthErrorKind.NetworkUnavailable);
        harness.Coordinator.RemainingAttempts.ShouldBe(SignInCoordinator.MaxWrongCodes);
        harness.Coordinator.Current.ShouldNotBeNull();
        harness.Coordinator.Current.Email.ShouldBe(Email);

        AuthResult<AuthUnit> signedIn = await harness.Coordinator.VerifyCodeAsync(code, Token).ConfigureAwait(true);

        signedIn.IsSuccess.ShouldBeTrue();
        harness.Manager.State.Phase.ShouldBe(AuthPhase.SignedIn);
        harness.Manager.State.Identity.ShouldNotBeNull();
        harness.Manager.State.Identity.Email.ShouldBe(Email);
    }

    [Theory]
    [InlineData(SecretStoreFailure.Locked)]
    [InlineData(SecretStoreFailure.Denied)]
    public async Task ALockedOrDeniedStoreStillSignsInMemoryWithANotice(SecretStoreFailure failure)
    {
        using AccountsHarness harness = AccountsHarness.Create();
        harness.Store.FailSetWith = new SecretStoreException("The test store is " + failure.ToString().ToUpperInvariant() + ".", failure);
        GoTrueSession issued = harness.Handler.IssueSession(Email);

        await harness.Manager.SignInAsync(issued, harness.Options.Issuer, Token).ConfigureAwait(true);

        harness.Manager.State.Phase.ShouldBe(AuthPhase.SignedIn);
        harness.Manager.State.Notices.ShouldBe(AccountNotices.SessionNotRemembered);
        AuthResult<SecretString> token = await harness.Manager.GetAccessTokenAsync(Token).ConfigureAwait(true);
        token.IsSuccess.ShouldBeTrue();
        token.Value.Reveal().ShouldBe(issued.AccessToken.Reveal());
    }

    [Fact]
    public async Task ABlockedAccountEndsTheSessionAsSignedOut()
    {
        using AccountsHarness harness = AccountsHarness.Create();
        GoTrueSession issued = harness.Handler.IssueSession(Email);
        await harness.Manager.SignInAsync(issued, harness.Options.Issuer, Token).ConfigureAwait(true);
        harness.Handler.ScriptError("token:refresh", 403, "user_banned");
        harness.Time.Advance(TimeSpan.FromMinutes(50));

        AuthResult<SecretString> ended = await harness.Manager.GetAccessTokenAsync(Token).ConfigureAwait(true);

        ended.IsSuccess.ShouldBeFalse();
        ended.Failure.Kind.ShouldBe(AuthErrorKind.SessionEnded);
        ended.Failure.ToString().ShouldNotContain(FakeGoTrueHandler.ServerMessageText);
        harness.Manager.State.Phase.ShouldBe(AuthPhase.SignedOut);
        harness.Manager.State.Notices.ShouldBe(AccountNotices.SessionEnded);
    }
}
