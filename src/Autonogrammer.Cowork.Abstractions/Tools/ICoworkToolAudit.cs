namespace Autonogrammer.Cowork.Abstractions;

/// <summary>Appends a local audit record. Nothing from it goes to the ledger. For non-browser providers a write failure never fails the call; for the browser provider the host writes an intent record before the effect and an outcome record after it, and a surfaced write failure (for example <see cref="System.IO.IOException"/> or <see cref="System.UnauthorizedAccessException"/>) fails browser calls closed for the session until recovery.</summary>
public interface ICoworkToolAudit
{
    /// <summary>Records one call. The entry holds no arguments and no result bytes.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the record is stored; a write failure may surface as an exception so the host can apply fail-closed browser admission.</returns>
    ValueTask RecordAsync(CoworkToolAuditEntry entry, CancellationToken cancellationToken);
}
