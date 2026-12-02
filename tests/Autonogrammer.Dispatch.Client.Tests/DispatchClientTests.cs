// This file owns the HttpResponseMessage and HttpClient instances it creates and transfers them to the HttpClient and the client under test, which dispose the handler and responses; test assertions use the caller context.
#pragma warning disable CA2000
using System.Buffers.Text;
using System.Net;
using System.Text;
using System.Text.Json;
using Autonogrammer.Contracts.Dispatch;
using Shouldly;
using Xunit;

namespace Autonogrammer.Dispatch.Client.Tests;

/// <summary>
/// Fake-handler tests for <see cref="DispatchClient"/>: method, route and body of pair/enqueue/cancel, DTO round-trip,
/// problem-code surfacing, and one parsed SSE frame. This project is the dedicated <c>Autonogrammer.Dispatch.Client.Tests</c>
/// project (it already references the client and is its <c>InternalsVisibleTo</c> target), so no API integration host is needed.
/// </summary>
public sealed class DispatchClientTests
{
    private const string DeviceJson = """{"deviceId":"dev-1","name":"Desk","revokedAt":null,"lastSeenAt":1700000000,"capabilities":[{"id":"code","version":1,"enabled":true}],"pairedSessionId":"sess-1","presence":"online"}""";
    private const string CommandJson = """{"commandId":"cmd-1","deviceId":"dev-1","seq":3,"state":"queued","capability":"code","op":"code.prompt","issuedAt":1700000000,"expiresAt":1700003600,"reason":null,"resultText":null}""";

    /// <summary>Pair posts the exact pairing body and parses the exact pairing reply.</summary>
    [Fact]
    public async Task PairAsync_PostsPairingBody_AndParsesReply()
    {
        var handler = new FakeHttpMessageHandler(_ => Json(HttpStatusCode.Created, """{"deviceId":"dev-1","credential":"cred-1","credentialExpiresAt":1700003600,"hubOrigin":"https://hub.example","verificationKeys":[{"kid":"k1","jwk":{"kty":"EC","crv":"P-256","x":"ax","y":"ay"},"notBefore":1700000000,"expires":1700003600}],"limits":{"maxQueuedPerDevice":10,"devicesPerAccount":5,"maxPayloadBytes":65536,"queueTtlSeconds":3600},"capabilities":[{"id":"code","version":1,"enabled":true}]}"""));
        var client = CreateClient(handler);

        var reply = await client.PairAsync(new DispatchPairRequest
        {
            Name = "Desk",
            Platform = "linux",
            AppVersion = "1.2.3",
            ProtocolVersions = ["1"],
            Capabilities = [new DispatchCapabilitySnapshot(DispatchCapability.Code, 1, true)],
            PublicKey = new DispatchDevicePublicKey { Kty = "EC", Crv = "P-256", X = "ax", Y = "ay" },
        }, TestContext.Current.CancellationToken);

        reply.DeviceId.ShouldBe("dev-1");
        reply.Credential.ShouldBe("cred-1");
        reply.CredentialExpiresAt.ShouldBe(1700003600);
        reply.HubOrigin.ShouldBe("https://hub.example");
        reply.VerificationKeys[0].Kid.ShouldBe("k1");
        reply.VerificationKeys[0].Jwk["crv"].ShouldBe("P-256");
        reply.Limits.MaxPayloadBytes.ShouldBe(65536);
        reply.Capabilities[0].Id.ShouldBe(DispatchCapability.Code);

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.PathAndQuery.ShouldBe("/dispatch/devices");
        request.Authorization.ShouldBe("Bearer token-123");
        using var body = JsonDocument.Parse(request.Body!);
        body.RootElement.GetProperty("name").GetString().ShouldBe("Desk");
        body.RootElement.GetProperty("platform").GetString().ShouldBe("linux");
        body.RootElement.GetProperty("publicKey").GetProperty("x").GetString().ShouldBe("ax");
        body.RootElement.GetProperty("capabilities")[0].GetProperty("id").GetString().ShouldBe("code");
    }

    /// <summary>List devices reads the device list DTO.</summary>
    [Fact]
    public async Task ListDevicesAsync_GetsDeviceList()
    {
        var handler = new FakeHttpMessageHandler(_ => Json(HttpStatusCode.OK, $$"""{"devices":[{{DeviceJson}}]}"""));
        var client = CreateClient(handler);

        var list = await client.ListDevicesAsync(TestContext.Current.CancellationToken);

        list.Devices.ShouldHaveSingleItem().DeviceId.ShouldBe("dev-1");
        list.Devices[0].Presence.ShouldBe("online");
        handler.Requests.ShouldHaveSingleItem().PathAndQuery.ShouldBe("/dispatch/devices");
        handler.Requests[0].Method.ShouldBe(HttpMethod.Get);
    }

    /// <summary>Enqueue posts the exact enqueue DTO to the device commands route with the idempotency key.</summary>
    [Fact]
    public async Task EnqueueCommandAsync_PostsExactDto_WithIdempotencyKey()
    {
        var handler = new FakeHttpMessageHandler(_ => Json(HttpStatusCode.Accepted, """{"commandId":"cmd-1","seq":3,"state":"queued"}"""));
        var client = CreateClient(handler);

        var accepted = await client.EnqueueCommandAsync(
            "dev-1",
            new CreateDispatchCommandRequest { Capability = DispatchCapability.Code, Op = DispatchOp.CodePrompt, Payload = "eyJ0ZXh0IjoiaGkifQ", QueueIfOffline = false },
            idempotencyKey: "key-1",
            TestContext.Current.CancellationToken);

        accepted.CommandId.ShouldBe("cmd-1");
        accepted.Seq.ShouldBe(3);
        accepted.State.ShouldBe("queued");

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.PathAndQuery.ShouldBe("/dispatch/devices/dev-1/commands");
        request.IdempotencyKey.ShouldBe("key-1");
        request.Authorization.ShouldBe("Bearer token-123");
        using var body = JsonDocument.Parse(request.Body!);
        body.RootElement.GetProperty("capability").GetString().ShouldBe("code");
        body.RootElement.GetProperty("op").GetString().ShouldBe("code.prompt");
        body.RootElement.GetProperty("payload").GetString().ShouldBe("eyJ0ZXh0IjoiaGkifQ");
        body.RootElement.GetProperty("queueIfOffline").GetBoolean().ShouldBeFalse();
    }

    /// <summary>The prompt overload builds a code.prompt payload whose base64url decodes to the desktop's text payload.</summary>
    [Fact]
    public async Task EnqueueCommandAsync_Prompt_BuildsCodePromptPayload()
    {
        var handler = new FakeHttpMessageHandler(_ => Json(HttpStatusCode.Accepted, """{"commandId":"cmd-2","seq":4,"state":"queued"}"""));
        var client = CreateClient(handler);

        var accepted = await client.EnqueueCommandAsync("dev-1", "fix the build", TestContext.Current.CancellationToken);

        accepted.CommandId.ShouldBe("cmd-2");
        var request = handler.Requests.ShouldHaveSingleItem();
        request.PathAndQuery.ShouldBe("/dispatch/devices/dev-1/commands");
        using var body = JsonDocument.Parse(request.Body!);
        body.RootElement.GetProperty("capability").GetString().ShouldBe("code");
        body.RootElement.GetProperty("op").GetString().ShouldBe("code.prompt");
        var payloadJson = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(body.RootElement.GetProperty("payload").GetString()));
        using var payload = JsonDocument.Parse(payloadJson);
        payload.RootElement.GetProperty("text").GetString().ShouldBe("fix the build");
    }

    /// <summary>List, get and cancel commands hit their routes and parse command DTOs.</summary>
    [Fact]
    public async Task ListGetAndCancelCommands_HitRoutes()
    {
        var handler = new FakeHttpMessageHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/dispatch/commands" => Json(HttpStatusCode.OK, $$"""{"commands":[{{CommandJson}}]}"""),
            "/dispatch/commands/cmd-1/cancel" => Json(HttpStatusCode.OK, CommandJson),
            _ => Json(HttpStatusCode.OK, CommandJson),
        });
        var client = CreateClient(handler);
        var cancellationToken = TestContext.Current.CancellationToken;

        var list = await client.ListCommandsAsync("dev-1", 10, cancellationToken);
        var command = await client.GetCommandAsync("cmd-1", cancellationToken);
        var cancelled = await client.CancelCommandAsync("cmd-1", cancellationToken);

        list.Commands.ShouldHaveSingleItem().State.ShouldBe(DispatchCommandState.Queued);
        command.Op.ShouldBe(DispatchOp.CodePrompt);
        cancelled.CommandId.ShouldBe("cmd-1");
        handler.Requests.Count.ShouldBe(3);
        handler.Requests[0].PathAndQuery.ShouldBe("/dispatch/commands?deviceId=dev-1&limit=10");
        handler.Requests[1].ShouldSatisfyAllConditions(
            r => r.Method.ShouldBe(HttpMethod.Get),
            r => r.PathAndQuery.ShouldBe("/dispatch/commands/cmd-1"));
        handler.Requests[2].ShouldSatisfyAllConditions(
            r => r.Method.ShouldBe(HttpMethod.Post),
            r => r.PathAndQuery.ShouldBe("/dispatch/commands/cmd-1/cancel"),
            r => r.Body.ShouldBeNull());
    }

    /// <summary>A problem answer throws with its stable problem code.</summary>
    [Fact]
    public async Task GetCommandAsync_ProblemAnswer_ThrowsWithProblemCode()
    {
        var handler = new FakeHttpMessageHandler(_ => Json(HttpStatusCode.NotFound, """{"type":"/problems/command_not_found","title":"Command not found.","detail":"No command with that identifier exists for this account.","status":404}"""));
        var client = CreateClient(handler);

        var exception = await Should.ThrowAsync<DispatchClientException>(() => client.GetCommandAsync("missing", TestContext.Current.CancellationToken));

        exception.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        exception.ProblemCode.ShouldBe("command_not_found");
        exception.Title.ShouldBe("Command not found.");
    }

    /// <summary>The events stream sends the resume position and parses one SSE frame.</summary>
    [Fact]
    public async Task EventsAsync_ParsesOneFrame()
    {
        const string frame = "id: 7\nevent: command.updated\ndata: {\"id\":7,\"kind\":\"command.updated\",\"at\":1700000000,\"payload\":\"{\\\"commandId\\\":\\\"cmd-1\\\"}\"}\n\n";
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(frame, Encoding.UTF8, "text/event-stream"),
        });
        var client = CreateClient(handler);

        var events = new List<DispatchFeedEventDto>();
        await foreach (var feedEvent in client.EventsAsync(6, TestContext.Current.CancellationToken))
        {
            events.Add(feedEvent);
        }

        var parsed = events.ShouldHaveSingleItem();
        parsed.Id.ShouldBe(7);
        parsed.Kind.ShouldBe("command.updated");
        parsed.At.ShouldBe(1700000000);
        parsed.Payload.ShouldNotBeNull();
        parsed.Payload.ShouldContain("cmd-1");
        var request = handler.Requests.ShouldHaveSingleItem();
        request.PathAndQuery.ShouldBe("/dispatch/events?since=6");
        request.LastEventId.ShouldBe("6");
        request.Accept.ShouldNotBeNull();
        request.Accept.ShouldContain("text/event-stream");
    }

    /// <summary>DTOs round-trip through the source-generated context with wire enum names.</summary>
    [Fact]
    public void CommandDto_RoundTripsThroughClientJsonContext()
    {
        var original = new DispatchCommandDto
        {
            CommandId = "cmd-1",
            DeviceId = "dev-1",
            Seq = 3,
            State = DispatchCommandState.Running,
            Capability = DispatchCapability.Cowork,
            Op = DispatchOp.CoworkTask,
            IssuedAt = 1700000000,
            ExpiresAt = 1700003600,
            ResultText = "done",
        };

        var json = JsonSerializer.Serialize(original, DispatchClientJsonContext.Default.DispatchCommandDto);
        var roundTripped = JsonSerializer.Deserialize(json, DispatchClientJsonContext.Default.DispatchCommandDto);

        json.ShouldContain("\"state\":\"running\"");
        json.ShouldContain("\"capability\":\"cowork\"");
        json.ShouldContain("\"op\":\"cowork.task\"");
        roundTripped.ShouldBe(original);
    }

    private static DispatchClient CreateClient(FakeHttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://dispatch.test/") }, () => Task.FromResult<string?>("token-123"));

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed record RecordedRequest(HttpMethod Method, string PathAndQuery, string? Body, string? Authorization, string? IdempotencyKey, string? Accept, string? LastEventId);

    private sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            Requests.Add(new RecordedRequest(
                request.Method,
                request.RequestUri!.PathAndQuery,
                body,
                request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("Idempotency-Key", out var keys) ? string.Join(",", keys) : null,
                request.Headers.Accept.ToString(),
                request.Headers.TryGetValues("Last-Event-ID", out var ids) ? string.Join(",", ids) : null));
            return responder(request);
        }
    }
}
