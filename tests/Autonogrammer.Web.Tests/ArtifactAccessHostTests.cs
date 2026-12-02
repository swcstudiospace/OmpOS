// This file owns the HttpResponseMessage and HttpClient instances it creates and transfers them to the fake handler and the client under test, which dispose them; test assertions use the caller context.
#pragma warning disable CA2000
#pragma warning disable CA2007
#pragma warning disable MA0004
using System.Net;
using System.Text;
using System.Text.Json;
using Autonogrammer.Web.Services;
using Autonogrammer.Web.Services.Artifacts;
using Shouldly;
using Xunit;

namespace Autonogrammer.Web.Tests;

/// <summary>
/// The version and grant calls of the web artifact client over a fake handler: the version DTO carries its declared requests, and
/// the grant calls use exactly the routes, methods, headers and body the API's PUT grants route binds or revokes with.
/// </summary>
public sealed class ArtifactAccessHostTests
{
    private const string ApiOrigin = "https://api.example.invalid/";
    private const string ArtifactId = "artifact-1";
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private static readonly DateTimeOffset GrantedAt = new(2026, 12, 2, 9, 30, 0, TimeSpan.Zero);

    /// <summary>The version answer round-trips through the source-generated DTO with its declared requests intact.</summary>
    [Fact]
    public async Task VersionDtoRoundTripsIncludingRequests()
    {
        var ct = TestContext.Current.CancellationToken;
        using var handler = new CapturingHandler();
        handler.Enqueue(Json(
            "{\"id\":\"" + ArtifactId + "\",\"title\":\"Notes\",\"kind\":\"Markdown\",\"version\":2,\"contentSha256\":\"" + Hash + "\"," +
            "\"requests\":[{\"origin\":\"https://docs.example\",\"reason\":\"Read the cited docs\"},{\"origin\":\"https://api.example\",\"reason\":\"\"}]}"));
        var client = Client(handler);

        var call = await client.GetVersionAsync(ArtifactId, 2, ct);

        call.State.ShouldBe(ArtifactCallState.Ok);
        var version = call.Value.ShouldNotBeNull();
        version.Id.ShouldBe(ArtifactId);
        version.Title.ShouldBe("Notes");
        version.Kind.ShouldBe("Markdown");
        version.Version.ShouldBe(2);
        version.ContentSha256.ShouldBe(Hash);
        version.Requests.Count.ShouldBe(2);
        version.Requests[0].Origin.ShouldBe("https://docs.example");
        version.Requests[0].Reason.ShouldBe("Read the cited docs");
        version.Requests[1].Origin.ShouldBe("https://api.example");
        version.Requests[1].Reason.ShouldBe(string.Empty);

        var roundTripped = JsonSerializer.Deserialize(
            JsonSerializer.Serialize(version, ArtifactWebJsonContext.Default.ArtifactVersionRecord),
            ArtifactWebJsonContext.Default.ArtifactVersionRecord).ShouldNotBeNull();
        roundTripped.Id.ShouldBe(version.Id);
        roundTripped.ContentSha256.ShouldBe(version.ContentSha256);
        roundTripped.Requests.Select(static request => request.Origin).ShouldBe(version.Requests.Select(static request => request.Origin));
        roundTripped.Requests.Select(static request => request.Reason).ShouldBe(version.Requests.Select(static request => request.Reason));

        var sent = handler.Requests.Single();
        sent.Method.ShouldBe(HttpMethod.Get);
        sent.Path.ShouldBe("/cowork/artifacts/artifact-1/versions/2");
    }

    /// <summary>The grants of a version are listed from the grants route with every document field.</summary>
    [Fact]
    public async Task GrantsAreListedFromTheVersionGrantsRoute()
    {
        var ct = TestContext.Current.CancellationToken;
        using var handler = new CapturingHandler();
        handler.Enqueue(Json("[" + GrantJson() + "]"));
        var client = Client(handler);

        var call = await client.ListGrantsAsync(ArtifactId, 2, ct);

        call.State.ShouldBe(ArtifactCallState.Ok);
        var grant = call.Value.ShouldNotBeNull().Single();
        grant.ArtifactId.ShouldBe(ArtifactId);
        grant.Number.ShouldBe(2);
        grant.ContentSha256.ShouldBe(Hash);
        grant.Origins.ShouldBe(["https://docs.example"]);
        grant.Scope.ShouldBe("version");
        grant.Device.ShouldBe("web");
        grant.GrantedAt.ShouldBe(GrantedAt);

        var sent = handler.Requests.Single();
        sent.Method.ShouldBe(HttpMethod.Get);
        sent.Path.ShouldBe("/cowork/artifacts/artifact-1/versions/2/grants");
        sent.Body.ShouldBe(string.Empty);
    }

    /// <summary>Putting a grant sends exactly the grant document fields to the PUT grants route and returns the bound grant.</summary>
    [Fact]
    public async Task PutGrantSendsTheGrantDocumentToThePutGrantsRoute()
    {
        var ct = TestContext.Current.CancellationToken;
        using var handler = new CapturingHandler();
        handler.Enqueue(Json(GrantJson()));
        var client = Client(handler);
        var grant = new ArtifactGrantRecord(ArtifactId, 2, Hash, ["https://docs.example"], "version", "web", GrantedAt);

        var call = await client.PutGrantAsync(ArtifactId, 2, grant, ct);

        call.State.ShouldBe(ArtifactCallState.Ok);
        call.Value.ShouldNotBeNull().GrantedAt.ShouldBe(GrantedAt);

        var sent = handler.Requests.Single();
        sent.Method.ShouldBe(HttpMethod.Put);
        sent.Path.ShouldBe("/cowork/artifacts/artifact-1/versions/2/grants");
        sent.GrantHeader.ShouldBeNull();
        using var body = JsonDocument.Parse(sent.Body);
        var properties = body.RootElement.EnumerateObject().Select(static property => property.Name).OrderBy(static name => name, StringComparer.Ordinal).ToList();
        properties.ShouldBe(["artifactId", "contentSha256", "device", "grantedAt", "number", "origins", "scope"]);
        body.RootElement.GetProperty("artifactId").GetString().ShouldBe(ArtifactId);
        body.RootElement.GetProperty("number").GetInt32().ShouldBe(2);
        body.RootElement.GetProperty("contentSha256").GetString().ShouldBe(Hash);
        body.RootElement.GetProperty("origins")[0].GetString().ShouldBe("https://docs.example");
        body.RootElement.GetProperty("scope").GetString().ShouldBe("version");
        body.RootElement.GetProperty("device").GetString().ShouldBe("web");
        body.RootElement.GetProperty("grantedAt").GetDateTimeOffset().ShouldBe(GrantedAt);
    }

    /// <summary>Deleting a grant is the PUT grants route with the revoke and scope headers and no body, as the API defines it.</summary>
    [Fact]
    public async Task DeleteGrantRevokesThroughThePutGrantsRoute()
    {
        var ct = TestContext.Current.CancellationToken;
        using var handler = new CapturingHandler();
        handler.Enqueue(new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = Client(handler);

        var call = await client.DeleteGrantAsync(ArtifactId, 2, "version", ct);

        call.State.ShouldBe(ArtifactCallState.Ok);
        call.Value.ShouldBeTrue();

        var sent = handler.Requests.Single();
        sent.Method.ShouldBe(HttpMethod.Put);
        sent.Path.ShouldBe("/cowork/artifacts/artifact-1/versions/2/grants");
        sent.Body.ShouldBe(string.Empty);
        sent.GrantHeader.ShouldBe("revoke");
        sent.ScopeHeader.ShouldBe("version");
    }

    /// <summary>A version or grant of another account answers 404, which every new call names as not found instead of throwing.</summary>
    [Fact]
    public async Task CrossAccountAnswersAreNotFoundAndNeverThrow()
    {
        var ct = TestContext.Current.CancellationToken;
        var grant = new ArtifactGrantRecord(ArtifactId, 2, Hash, ["https://docs.example"], "version", "web", GrantedAt);

        using var versionHandler = NotFoundHandler();
        (await Client(versionHandler).GetVersionAsync(ArtifactId, 2, ct)).State.ShouldBe(ArtifactCallState.NotFound);

        using var listHandler = NotFoundHandler();
        (await Client(listHandler).ListGrantsAsync(ArtifactId, 2, ct)).State.ShouldBe(ArtifactCallState.NotFound);

        using var putHandler = NotFoundHandler();
        (await Client(putHandler).PutGrantAsync(ArtifactId, 2, grant, ct)).State.ShouldBe(ArtifactCallState.NotFound);

        using var deleteHandler = NotFoundHandler();
        var deleted = await Client(deleteHandler).DeleteGrantAsync(ArtifactId, 2, ct);
        deleted.State.ShouldBe(ArtifactCallState.NotFound);
        deleted.Value.ShouldBeFalse();
    }

    private static CapturingHandler NotFoundHandler()
    {
        var handler = new CapturingHandler();
        handler.Enqueue(new HttpResponseMessage(HttpStatusCode.NotFound));
        return handler;
    }

    private static string GrantJson() =>
        "{\"artifactId\":\"" + ArtifactId + "\",\"number\":2,\"contentSha256\":\"" + Hash + "\"," +
        "\"origins\":[\"https://docs.example\"],\"scope\":\"version\",\"device\":\"web\",\"grantedAt\":\"2026-12-02T09:30:00+00:00\"}";

    private static ArtifactWebClient Client(CapturingHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri(ApiOrigin, UriKind.Absolute) };
        return new ArtifactWebClient(new ApiHttp(http), new ManualTimeProvider());
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed record CapturedRequest(HttpMethod Method, string Path, string Body, string? GrantHeader, string? ScopeHeader);

    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new();

        internal List<CapturedRequest> Requests { get; } = [];

        internal void Enqueue(HttpResponseMessage response) => _responses.Enqueue(response);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new CapturedRequest(
                request.Method,
                request.RequestUri!.AbsolutePath,
                body,
                Header(request, "X-Artifact-Grant"),
                Header(request, "X-Artifact-Scope")));
            return _responses.Dequeue();
        }

        private static string? Header(HttpRequestMessage request, string name) =>
            request.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;
    }
}
