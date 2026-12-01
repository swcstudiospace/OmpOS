namespace Autonogrammer.Harness.Rpc;

/// <summary>Bounds for <see cref="SupervisedRpcSession"/> revive behaviour.</summary>
internal sealed record SupervisionOptions
{
    /// <summary>Gets how many revive attempts stay silent before the supervisor raises reconnecting. Default 3.</summary>
    public int MaxSilentAttempts { get; init; } = 3;

    /// <summary>Gets the total revive attempts per failure before the supervisor gives up and the failure surfaces. A later call starts a new cycle (the manual retry). Default 6.</summary>
    public int MaxAttempts { get; init; } = 6;

    /// <summary>Gets the delay before the second attempt; doubles per attempt. Default 1 second.</summary>
    public TimeSpan InitialDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Gets the cap for the backoff delay. Default 30 seconds.</summary>
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(30);
}
