using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Autonogrammer.Contracts.Dispatch;

namespace Autonogrammer.Dispatch.Client;

/// <summary>
/// <see cref="IDispatchClient"/> over an <see cref="HttpClient"/> whose <see cref="HttpClient.BaseAddress"/> is the API origin.
/// The bearer is taken from the optional token provider on each request; when no provider is given the caller owns authentication
/// (a delegating handler or the client's default headers), as the web head's artifact client does. Response bodies are read bounded,
/// and every non-success answer throws <see cref="DispatchClientException"/> with the API problem code.
/// </summary>
public sealed class DispatchClient : IDispatchClient
{
    /// <summary>The largest success body accepted, in bytes.</summary>
    internal const long MaxResponseBytes = 1024 * 1024;

    /// <summary>The largest error body read for the problem code, in bytes.</summary>
    internal const long MaxErrorBytes = 64 * 1024;

    /// <summary>The largest SSE frame data accepted, in characters.</summary>
    internal const int MaxEventDataChars = 256 * 1024;

    private const string ProblemTypePrefix = "/problems/";

    private readonly HttpClient _httpClient;
    private readonly Func<Task<string?>>? _accessTokenProvider;

    /// <summary>Initializes a new instance of the <see cref="DispatchClient"/> class.</summary>
    /// <param name="httpClient">The HTTP client; its base address is the API origin. The caller keeps ownership of it.</param>
    /// <param name="accessTokenProvider">
    /// Optional bearer source, awaited before each request; a non-empty token is sent as <c>Authorization: Bearer</c>. When null,
    /// no authorization header is added and the caller authenticates the client itself.
    /// </param>
    public DispatchClient(HttpClient httpClient, Func<Task<string?>>? accessTokenProvider = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
        _accessTokenProvider = accessTokenProvider;
    }

    /// <inheritdoc />
    public async Task<DispatchPairResponse> PairAsync(DispatchPairRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var message = await CreateRequestAsync(HttpMethod.Post, "dispatch/devices").ConfigureAwait(false);
        message.Content = JsonContent(request, DispatchClientJsonContext.Default.DispatchPairRequest);
        return await SendJsonAsync(message, DispatchClientJsonContext.Default.DispatchPairResponse, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<DispatchDeviceListResponse> ListDevicesAsync(CancellationToken cancellationToken = default)
    {
        using var message = await CreateRequestAsync(HttpMethod.Get, "dispatch/devices").ConfigureAwait(false);
        return await SendJsonAsync(message, DispatchClientJsonContext.Default.DispatchDeviceListResponse, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<DispatchCommandAcceptedResponse> EnqueueCommandAsync(string deviceId, CreateDispatchCommandRequest request, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(request);
        var path = "dispatch/devices/" + Uri.EscapeDataString(deviceId) + "/commands";
        using var message = await CreateRequestAsync(HttpMethod.Post, path).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            message.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        message.Content = JsonContent(request, DispatchClientJsonContext.Default.CreateDispatchCommandRequest);
        return await SendJsonAsync(message, DispatchClientJsonContext.Default.DispatchCommandAcceptedResponse, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<DispatchCommandAcceptedResponse> EnqueueCommandAsync(string deviceId, string prompt, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(prompt);
        var payloadJson = JsonSerializer.Serialize(new DispatchPromptPayload(prompt), DispatchClientJsonContext.Default.DispatchPromptPayload);
        var request = new CreateDispatchCommandRequest
        {
            Capability = DispatchCapability.Code,
            Op = DispatchOp.CodePrompt,
            Payload = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payloadJson)),
        };
        return EnqueueCommandAsync(deviceId, request, idempotencyKey: null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<DispatchCommandListResponse> ListCommandsAsync(string? deviceId = null, int? limit = null, CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(deviceId))
        {
            query.Add("deviceId=" + Uri.EscapeDataString(deviceId));
        }

        if (limit is { } pageSize)
        {
            query.Add("limit=" + pageSize.ToString(CultureInfo.InvariantCulture));
        }

        var path = "dispatch/commands" + (query.Count > 0 ? "?" + string.Join("&", query) : "");

        using var message = await CreateRequestAsync(HttpMethod.Get, path).ConfigureAwait(false);
        return await SendJsonAsync(message, DispatchClientJsonContext.Default.DispatchCommandListResponse, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<DispatchCommandDto> GetCommandAsync(string commandId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandId);
        using var message = await CreateRequestAsync(HttpMethod.Get, "dispatch/commands/" + Uri.EscapeDataString(commandId)).ConfigureAwait(false);
        return await SendJsonAsync(message, DispatchClientJsonContext.Default.DispatchCommandDto, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<DispatchCommandDto> CancelCommandAsync(string commandId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandId);
        using var message = await CreateRequestAsync(HttpMethod.Post, "dispatch/commands/" + Uri.EscapeDataString(commandId) + "/cancel").ConfigureAwait(false);
        return await SendJsonAsync(message, DispatchClientJsonContext.Default.DispatchCommandDto, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<DispatchFeedEventDto> EventsAsync(long? since = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var path = since is { } resume
            ? "dispatch/events?since=" + resume.ToString(CultureInfo.InvariantCulture)
            : "dispatch/events";
        using var message = await CreateRequestAsync(HttpMethod.Get, path).ConfigureAwait(false);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (since is { } resumeId)
        {
            message.Headers.TryAddWithoutValidation("Last-Event-ID", resumeId.ToString(CultureInfo.InvariantCulture));
        }

        using var response = await _httpClient.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        await ThrowIfNotSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            var parser = SseParser.Create(stream);
            await foreach (var item in parser.EnumerateAsync(cancellationToken).ConfigureAwait(false))
            {
                if (item.Data.Length > MaxEventDataChars)
                {
                    throw new DispatchClientException(
                        HttpStatusCode.OK,
                        "event_too_large",
                        "Dispatch event too large.",
                        $"A feed event exceeded {MaxEventDataChars} characters.",
                        retryAfter: null);
                }

                if (item.Data.Length == 0)
                {
                    continue;
                }

                DispatchFeedEventDto? feedEvent;
                try
                {
                    feedEvent = JsonSerializer.Deserialize(item.Data, DispatchClientJsonContext.Default.DispatchFeedEventDto);
                }
                catch (JsonException exception)
                {
                    throw new DispatchClientException("A dispatch feed event was not valid JSON.", exception);
                }

                if (feedEvent is not null)
                {
                    yield return feedEvent;
                }
            }
        }
    }

    private async Task<HttpRequestMessage> CreateRequestAsync(HttpMethod method, string path)
    {
        var message = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (_accessTokenProvider is not null)
        {
            var token = await _accessTokenProvider().ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(token))
            {
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }

        return message;
    }
    private static StringContent JsonContent<T>(T value, JsonTypeInfo<T> typeInfo)
    {
        return new StringContent(JsonSerializer.Serialize(value, typeInfo), Encoding.UTF8, "application/json");
    }

    private async Task<T> SendJsonAsync<T>(HttpRequestMessage message, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
        where T : class
    {
        using var response = await _httpClient.SendAsync(message, cancellationToken).ConfigureAwait(false);
        await ThrowIfNotSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        var bytes = await ReadBoundedAsync(response.Content, MaxResponseBytes, cancellationToken).ConfigureAwait(false);
        T? value;
        try
        {
            value = JsonSerializer.Deserialize(bytes, typeInfo);
        }
        catch (JsonException exception)
        {
            throw new DispatchClientException("A dispatch response was not valid JSON.", exception);
        }

        return value ?? throw new DispatchClientException("A dispatch response was empty.", new JsonException("The response body was empty."));
    }

    private static async Task ThrowIfNotSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        DispatchProblemDetails? problem = null;
        try
        {
            var bytes = await ReadBoundedAsync(response.Content, MaxErrorBytes, cancellationToken).ConfigureAwait(false);
            problem = JsonSerializer.Deserialize(bytes, DispatchClientJsonContext.Default.DispatchProblemDetails);
        }
        catch (JsonException)
        {
            // Best-effort context on an already-failed call; the status alone still surfaces.
        }
        catch (DispatchClientException)
        {
            // An oversized error body is dropped for the same reason.
        }

        var title = string.IsNullOrWhiteSpace(problem?.Title)
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)response.StatusCode} {response.StatusCode}")
            : problem.Title;
        throw new DispatchClientException(response.StatusCode, ProblemCodeOf(problem?.Type), title, problem?.Detail, RetryAfterOf(response));
    }

    private static string? ProblemCodeOf(string? type)
    {
        if (type is null || !type.StartsWith(ProblemTypePrefix, StringComparison.Ordinal) || type.Length == ProblemTypePrefix.Length)
        {
            return null;
        }

        var code = type[ProblemTypePrefix.Length..];
        return code.Length <= 64 && code.All(static c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') ? code : null;
    }

    private static TimeSpan? RetryAfterOf(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta)
        {
            return delta;
        }

        return header?.Date is { } date ? date - DateTimeOffset.UtcNow : null;
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, long maxBytes, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is { } declared && declared > maxBytes)
        {
            throw new DispatchClientException(
                HttpStatusCode.OK,
                "response_too_large",
                "Dispatch response too large.",
                $"The declared body exceeded {maxBytes} bytes.",
                retryAfter: null);
        }

        var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            while (true)
            {
                var read = await stream.ReadAsync(chunk.AsMemory(), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    return buffer.ToArray();
                }

                if (buffer.Length + read > maxBytes)
                {
                    throw new DispatchClientException(
                        HttpStatusCode.OK,
                        "response_too_large",
                        "Dispatch response too large.",
                        $"The body exceeded {maxBytes} bytes.",
                        retryAfter: null);
                }

                await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
