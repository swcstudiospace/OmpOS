#pragma warning disable MA0048 // Wire DTO records sit in one models file mirroring the Dispatch endpoint documents.
using Autonogrammer.Contracts.Dispatch;

namespace Autonogrammer.Dispatch.Client;

/// <summary>Body of <c>POST /dispatch/devices</c>, mirroring the API pairing body exactly (name, platform, public key, capabilities).</summary>
public sealed record DispatchPairRequest
{
    /// <summary>Gets the display name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the desktop platform.</summary>
    public required string Platform { get; init; }

    /// <summary>Gets the desktop application version.</summary>
    public string? AppVersion { get; init; }

    /// <summary>Gets the relay protocol versions the desktop speaks.</summary>
    public IReadOnlyList<string>? ProtocolVersions { get; init; }

    /// <summary>Gets the capability snapshot.</summary>
    public required IReadOnlyList<DispatchCapabilitySnapshot> Capabilities { get; init; }

    /// <summary>Gets the device public key.</summary>
    public required DispatchDevicePublicKey PublicKey { get; init; }
}

/// <summary>An EC public JWK, mirroring the API pairing body's public key.</summary>
public sealed record DispatchDevicePublicKey
{
    /// <summary>Gets the key type.</summary>
    public required string Kty { get; init; }

    /// <summary>Gets the curve.</summary>
    public required string Crv { get; init; }

    /// <summary>Gets the X coordinate.</summary>
    public required string X { get; init; }

    /// <summary>Gets the Y coordinate.</summary>
    public required string Y { get; init; }
}

/// <summary>201 body of a successful pairing, mirroring the API pairing reply exactly.</summary>
public sealed record DispatchPairResponse
{
    /// <summary>Gets the device identifier.</summary>
    public required string DeviceId { get; init; }

    /// <summary>Gets the device credential. Shown once.</summary>
    public required string Credential { get; init; }

    /// <summary>Gets the credential expiry, Unix seconds.</summary>
    public required long CredentialExpiresAt { get; init; }

    /// <summary>Gets the hub origin.</summary>
    public required string HubOrigin { get; init; }

    /// <summary>Gets the hub verification keys.</summary>
    public required IReadOnlyList<DispatchVerificationKey> VerificationKeys { get; init; }

    /// <summary>Gets the limits the device must honour.</summary>
    public required DispatchLimits Limits { get; init; }

    /// <summary>Gets the capability snapshot stored on the device.</summary>
    public required IReadOnlyList<DispatchCapabilitySnapshot> Capabilities { get; init; }
}

/// <summary>One hub verification key in the pairing reply.</summary>
public sealed record DispatchVerificationKey
{
    /// <summary>Gets the key identifier.</summary>
    public required string Kid { get; init; }

    /// <summary>Gets the ES256 public JWK.</summary>
    public required IReadOnlyDictionary<string, string> Jwk { get; init; }

    /// <summary>Gets the start of the validity window, Unix seconds.</summary>
    public required long NotBefore { get; init; }

    /// <summary>Gets the end of the validity window, Unix seconds.</summary>
    public required long Expires { get; init; }
}

/// <summary>Limits returned at pairing.</summary>
public sealed record DispatchLimits
{
    /// <summary>Gets the queued-command cap.</summary>
    public required int MaxQueuedPerDevice { get; init; }

    /// <summary>Gets the device cap.</summary>
    public required int DevicesPerAccount { get; init; }

    /// <summary>Gets the payload cap.</summary>
    public required int MaxPayloadBytes { get; init; }

    /// <summary>Gets the queue time, in seconds.</summary>
    public required int QueueTtlSeconds { get; init; }
}

/// <summary>The task payload of a <c>code.prompt</c> command: the prompt under its <c>text</c> field, as the desktop reads it.</summary>
/// <param name="Text">The prompt text.</param>
public sealed record DispatchPromptPayload(string Text);
