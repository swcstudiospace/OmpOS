#pragma warning disable MA0048 // Wire DTO records sit in one models file mirroring the Dispatch endpoint documents. The problem-details record sits with this context.
using System.Text.Json.Serialization;
using Autonogrammer.Contracts.Dispatch;

namespace Autonogrammer.Dispatch.Client;

/// <summary>
/// Source-generated JSON metadata for the Dispatch client wire types. Names are camel case, matching the API documents;
/// null members are omitted and enums travel as their wire strings. Reflection serialisation is off.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(DispatchPairRequest))]
[JsonSerializable(typeof(DispatchPairResponse))]
[JsonSerializable(typeof(DispatchDevicePublicKey))]
[JsonSerializable(typeof(DispatchVerificationKey))]
[JsonSerializable(typeof(DispatchLimits))]
[JsonSerializable(typeof(DispatchDeviceDto))]
[JsonSerializable(typeof(DispatchDeviceListResponse))]
[JsonSerializable(typeof(CreateDispatchCommandRequest))]
[JsonSerializable(typeof(DispatchCommandAcceptedResponse))]
[JsonSerializable(typeof(DispatchCommandDto))]
[JsonSerializable(typeof(DispatchCommandListResponse))]
[JsonSerializable(typeof(DispatchFeedEventDto))]
[JsonSerializable(typeof(DispatchPromptPayload))]
[JsonSerializable(typeof(DispatchProblemDetails))]
[JsonSerializable(typeof(DispatchCapabilitySnapshot))]
[JsonSerializable(typeof(IReadOnlyList<DispatchCapabilitySnapshot>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(IReadOnlyList<DispatchVerificationKey>))]
[JsonSerializable(typeof(IReadOnlyList<DispatchDeviceDto>))]
[JsonSerializable(typeof(IReadOnlyList<DispatchCommandDto>))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
[JsonSerializable(typeof(Dictionary<string, string>))]
public sealed partial class DispatchClientJsonContext : JsonSerializerContext
{
}

/// <summary>The RFC 9457 problem body the API answers on failure; only the members the client surfaces.</summary>
public sealed record DispatchProblemDetails
{
    /// <summary>Gets the problem type; the stable code is its last segment after <c>/problems/</c>.</summary>
    public string? Type { get; init; }

    /// <summary>Gets the problem title.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the problem detail.</summary>
    public string? Detail { get; init; }

    /// <summary>Gets the HTTP status the body restates.</summary>
    public int? Status { get; init; }
}
