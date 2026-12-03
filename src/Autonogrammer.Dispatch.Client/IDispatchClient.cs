using Autonogrammer.Contracts.Dispatch;

namespace Autonogrammer.Dispatch.Client;

/// <summary>
/// The controller side of the Dispatch API: pair a device, list devices, enqueue, list, read and cancel commands, and stream the
/// account event feed. Every non-success answer throws <see cref="DispatchClientException"/> carrying the API problem code.
/// </summary>
public interface IDispatchClient
{
    /// <summary>Pairs a device with <c>POST /dispatch/devices</c>.</summary>
    /// <param name="request">The pairing body, mirroring the API DTO.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The pairing reply, including the one-time device credential.</returns>
    Task<DispatchPairResponse> PairAsync(DispatchPairRequest request, CancellationToken cancellationToken = default);

    /// <summary>Lists the caller's devices with <c>GET /dispatch/devices</c>.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The caller's devices.</returns>
    Task<DispatchDeviceListResponse> ListDevicesAsync(CancellationToken cancellationToken = default);

    /// <summary>Enqueues a command with <c>POST /dispatch/devices/{deviceId}/commands</c>.</summary>
    /// <param name="deviceId">The target device identifier.</param>
    /// <param name="request">The enqueue body, mirroring the API DTO exactly.</param>
    /// <param name="idempotencyKey">Optional <c>Idempotency-Key</c> header value; a replay returns the original acceptance.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The acceptance, with the command identifier and sequence.</returns>
    Task<DispatchCommandAcceptedResponse> EnqueueCommandAsync(string deviceId, CreateDispatchCommandRequest request, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enqueues a code prompt for a device: a <c>code</c> / <c>code.prompt</c> command whose payload is the base64url of
    /// <c>{"text": prompt}</c>, the payload shape the desktop reads.
    /// </summary>
    /// <param name="deviceId">The target device identifier.</param>
    /// <param name="prompt">The prompt text.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The acceptance, with the command identifier and sequence.</returns>
    Task<DispatchCommandAcceptedResponse> EnqueueCommandAsync(string deviceId, string prompt, CancellationToken cancellationToken = default);

    /// <summary>Lists the caller's commands, newest first, with <c>GET /dispatch/commands</c>.</summary>
    /// <param name="deviceId">Optional device filter.</param>
    /// <param name="limit">Optional page size; the API accepts 1 to 100 and defaults to 50.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The caller's commands.</returns>
    Task<DispatchCommandListResponse> ListCommandsAsync(string? deviceId = null, int? limit = null, CancellationToken cancellationToken = default);

    /// <summary>Reads one command with <c>GET /dispatch/commands/{commandId}</c>.</summary>
    /// <param name="commandId">The command identifier.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The command.</returns>
    Task<DispatchCommandDto> GetCommandAsync(string commandId, CancellationToken cancellationToken = default);

    /// <summary>Cancels a command with <c>POST /dispatch/commands/{commandId}/cancel</c>.</summary>
    /// <param name="commandId">The command identifier.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The command after the cancellation.</returns>
    Task<DispatchCommandDto> CancelCommandAsync(string commandId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams the account feed from <c>GET /dispatch/events</c> as server-sent events. When <paramref name="since"/> is given it is
    /// sent both as the <c>Last-Event-ID</c> header and as <c>?since=</c>, matching the API resume contract.
    /// </summary>
    /// <param name="since">The last feed identifier already seen, or null to start at the retained history.</param>
    /// <param name="cancellationToken">Ends the stream.</param>
    /// <returns>The feed events, in order.</returns>
    IAsyncEnumerable<DispatchFeedEventDto> EventsAsync(long? since = null, CancellationToken cancellationToken = default);
}

