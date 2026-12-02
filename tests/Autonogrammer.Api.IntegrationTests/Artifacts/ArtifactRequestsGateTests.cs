using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Autonogrammer.Api.Cowork.Artifacts;
using Autonogrammer.Cowork.Artifacts.Model;
using Autonogrammer.Cowork.Artifacts.Stores;
using Shouldly;
using Xunit;

namespace Autonogrammer.Api.IntegrationTests.Artifacts;

/// <summary>Rollout-gate proof for the <c>X-Artifact-Requests</c> header over real HTTP through the test host.</summary>
public sealed class ArtifactRequestsGateTests
{
    /// <summary>Verifies a PUT with a valid requests header persists and the owned version read returns the same origins and reasons.</summary>
    [Fact]
    public async Task PutWithValidRequestsHeaderPersistsAndGetVersionReturnsSameRequests()
    {
        using var factory = new ApiFactory(ArtifactTestConfig.Enabled(), JwtTestHost.InjectStaticMetadata);
        using var alice = Authorized(factory, "alice");
        var token = TestContext.Current.CancellationToken;
        var id = "gate-" + Guid.NewGuid().ToString("N");
        var requests = new[]
        {
            new ArtifactOriginRequest("https://docs.example", "needs docs"),
            new ArtifactOriginRequest("https://api.example.com", "fetch live data"),
        };
        using var body = WithRequests(ArtifactRequests.Body("hello", "Markdown"), requests);
        using var created = await alice.PutAsync(Version(id, 1), body, token).ConfigureAwait(true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        var version = await GetVersionAsync(alice, id, 1, token).ConfigureAwait(true);
        version.Requests.ShouldBe(requests);
        version.ContentSha256.ShouldBe(ArtifactWireContract.Hash("hello"u8.ToArray()));
    }

    /// <summary>Verifies an invalid requests header is refused with requests_rejected and stores nothing.</summary>
    [Fact]
    public async Task PutWithInvalidRequestsHeaderIsRejectedAndStoresNothing()
    {
        using var factory = new ApiFactory(ArtifactTestConfig.Enabled(), JwtTestHost.InjectStaticMetadata);
        using var alice = Authorized(factory, "alice");
        var token = TestContext.Current.CancellationToken;

        // A well-formed header naming a non-https origin the rules refuse.
        var disallowedId = "gate-bad-origin-" + Guid.NewGuid().ToString("N");
        using var disallowedBody = WithRequests(
            ArtifactRequests.Body("hello", "Markdown"),
            [new ArtifactOriginRequest("http://docs.example", "plain http")]);
        using var disallowed = await alice.PutAsync(Version(disallowedId, 1), disallowedBody, token).ConfigureAwait(true);
        disallowed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await disallowed.Content.ReadAsStringAsync(token).ConfigureAwait(true))
            .Contains("requests_rejected", StringComparison.Ordinal).ShouldBeTrue();
        using var disallowedStored = await alice.GetAsync(Version(disallowedId, 1), token).ConfigureAwait(true);
        disallowedStored.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // A header that is not Base64 JSON at all.
        var malformedId = "gate-malformed-" + Guid.NewGuid().ToString("N");
        using var malformedBody = ArtifactRequests.Body("hello", "Markdown");
        malformedBody.Headers.Add(ArtifactWireContract.RequestsHeader, "!!!not-base64!!!");
        using var malformed = await alice.PutAsync(Version(malformedId, 1), malformedBody, token).ConfigureAwait(true);
        malformed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await malformed.Content.ReadAsStringAsync(token).ConfigureAwait(true))
            .Contains("requests_rejected", StringComparison.Ordinal).ShouldBeTrue();
        using var malformedStored = await alice.GetAsync(Version(malformedId, 1), token).ConfigureAwait(true);
        malformedStored.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>Verifies another account reading the version gets the absent-id 404 without leaking its requests.</summary>
    [Fact]
    public async Task OtherAccountGetVersionIsNotFound()
    {
        using var factory = new ApiFactory(ArtifactTestConfig.Enabled(), JwtTestHost.InjectStaticMetadata);
        using var alice = Authorized(factory, "alice");
        using var bob = Authorized(factory, "bob");
        var token = TestContext.Current.CancellationToken;
        var id = "gate-" + Guid.NewGuid().ToString("N");
        using var body = WithRequests(
            ArtifactRequests.Body("hello", "Markdown"),
            [new ArtifactOriginRequest("https://docs.example", "needs docs")]);
        using var created = await alice.PutAsync(Version(id, 1), body, token).ConfigureAwait(true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var foreign = await bob.GetAsync(Version(id, 1), token).ConfigureAwait(true);
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var foreignBody = await foreign.Content.ReadAsStringAsync(token).ConfigureAwait(true);
        foreignBody.Contains("not_found", StringComparison.Ordinal).ShouldBeTrue();
        foreignBody.Contains("docs.example", StringComparison.Ordinal).ShouldBeFalse();
        foreignBody.Contains("needs docs", StringComparison.Ordinal).ShouldBeFalse();
    }

    /// <summary>Verifies a PUT without the header stores the new version with empty requests and leaves the prior version's requests unchanged.</summary>
    [Fact]
    public async Task PutWithoutHeaderStoresEmptyRequestsAndLeavesPriorVersionUnchanged()
    {
        using var factory = new ApiFactory(ArtifactTestConfig.Enabled(), JwtTestHost.InjectStaticMetadata);
        using var alice = Authorized(factory, "alice");
        var token = TestContext.Current.CancellationToken;
        var id = "gate-" + Guid.NewGuid().ToString("N");
        var requests = new[] { new ArtifactOriginRequest("https://docs.example", "needs docs") };
        using var firstBody = WithRequests(ArtifactRequests.Body("first", "Markdown"), requests);
        using var first = await alice.PutAsync(Version(id, 1), firstBody, token).ConfigureAwait(true);
        first.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var secondBody = ArtifactRequests.Body("second", "Markdown");
        using var second = await alice.PutAsync(Version(id, 2), secondBody, token).ConfigureAwait(true);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);

        var version2 = await GetVersionAsync(alice, id, 2, token).ConfigureAwait(true);
        version2.Requests.ShouldBeEmpty();
        var version1 = await GetVersionAsync(alice, id, 1, token).ConfigureAwait(true);
        version1.Requests.ShouldBe(requests);
    }

    private static HttpClient Authorized(ApiFactory factory, string account)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", JwtTestHost.IssueToken(account));
        return client;
    }

    private static ByteArrayContent WithRequests(ByteArrayContent body, IReadOnlyList<ArtifactOriginRequest> requests)
    {
        body.Headers.Add(ArtifactWireContract.RequestsHeader, ArtifactWireContract.SerializeRequests(requests));
        return body;
    }

    private static async Task<ArtifactSummaryDocument> GetVersionAsync(HttpClient client, string id, int number, CancellationToken token)
    {
        using var response = await client.GetAsync(Version(id, number), token).ConfigureAwait(true);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var version = await response.Content.ReadFromJsonAsync(ArtifactsJsonContext.Default.ArtifactSummaryDocument, token).ConfigureAwait(true);
        return version.ShouldNotBeNull();
    }

    private static Uri Version(string id, int number) => new(
        "/cowork/artifacts/" + id + "/versions/" + number.ToString(System.Globalization.CultureInfo.InvariantCulture),
        UriKind.Relative);
}
