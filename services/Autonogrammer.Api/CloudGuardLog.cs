namespace Autonogrammer.Api;

/// <summary>Log messages of the Production in-memory settings guard in <c>Program.cs</c>.</summary>
internal static partial class CloudGuardLog
{
    [LoggerMessage(EventId = 6871, Level = LogLevel.Warning, Message = "Cloud:AllowInMemoryInProduction is true, so the Production host is starting with in-memory settings: {Offenders}. Session state is not durable and the harness is the development echo adapter.")]
    internal static partial void InMemoryAllowed(ILogger logger, string offenders);
}
