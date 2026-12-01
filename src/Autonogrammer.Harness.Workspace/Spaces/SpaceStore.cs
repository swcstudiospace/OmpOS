using System.Globalization;
using System.Text.Json;
using Autonogrammer.Harness.Abstractions;

namespace Autonogrammer.Workspace.Spaces;

/// <summary>
/// Keeps the user's spaces in one versioned JSON file under the per-user configuration directory. Every call reads
/// the file afresh. A file that is corrupt, empty, or of an unknown version reads as no spaces and is moved aside
/// (quarantined); reading never throws for a damaged file. Writes go to a temporary file in the same directory and
/// replace the state by rename.
/// </summary>
public sealed class SpaceStore : IDisposable
{
    /// <summary>The only document version this store reads and writes.</summary>
    internal const int CurrentVersion = 1;

    private readonly string _path;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>
    /// Initializes a new instance of the <see cref="SpaceStore"/> class.
    /// </summary>
    /// <param name="path">The file. Its directory is created on the first write.</param>
    /// <param name="clock">Stamps quarantined files. The system clock when null.</param>
    public SpaceStore(string path, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>
    /// Returns the file in the user's configuration directory: <c>Autonogrammer/spaces.json</c> under the per-user application data folder.
    /// </summary>
    /// <exception cref="InvalidOperationException">The platform has no per-user configuration directory.</exception>
    public static string DefaultPath()
    {
        var configuration = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrEmpty(configuration))
        {
            throw new InvalidOperationException("The platform has no per-user configuration directory for the space file.");
        }

        return Path.Combine(UserDataDirectory.PathFor(configuration), "spaces.json");
    }

    /// <summary>
    /// Releases the lock that serializes access.
    /// </summary>
    public void Dispose() => _gate.Dispose();

    /// <summary>
    /// Lists the stored spaces.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The spaces, in the order they were first stored. An entry that no longer forms a space is left out.</returns>
    public async Task<IReadOnlyList<Space>> ListAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var document = await LoadAsync(cancellationToken).ConfigureAwait(false);
            var spaces = new List<Space>(document.Spaces.Count);
            foreach (var entry in document.Spaces)
            {
                if (TryRestore(entry) is { } restored)
                {
                    spaces.Add(restored);
                }
            }

            return spaces;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Gets one stored space.
    /// </summary>
    /// <param name="id">The identifier of the space.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The space, or null when no space has the identifier or the stored entry no longer forms a space.</returns>
    public async Task<Space?> GetAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var document = await LoadAsync(cancellationToken).ConfigureAwait(false);
            foreach (var entry in document.Spaces)
            {
                if (entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal))
                {
                    return TryRestore(entry);
                }
            }

            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Stores a space. A space with the same identifier is replaced where it stands; a new space is added at the end.
    /// Space names are unique per user: another space with a different identifier whose trimmed name matches
    /// case-insensitively is rejected, while renaming a space to its own name is allowed.
    /// </summary>
    /// <param name="space">The space to store.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <exception cref="ArgumentException">Another space already uses the same trimmed name (case-insensitive).</exception>
    public async Task UpsertAsync(Space space, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(space);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var document = await LoadAsync(cancellationToken).ConfigureAwait(false);
            var duplicate = document.Spaces.FirstOrDefault(entry =>
                entry is not null &&
                !string.Equals(entry.Id, space.Id, StringComparison.Ordinal) &&
                string.Equals(entry.Name?.Trim(), space.Name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (duplicate is not null)
            {
                throw new ArgumentException($"Duplicate space name '{space.Name}': another space already uses that name.", nameof(space));
            }

            var index = document.Spaces.FindIndex(entry => entry is not null && string.Equals(entry.Id, space.Id, StringComparison.Ordinal));
            if (index >= 0)
            {
                document.Spaces[index] = ToEntry(space);
            }
            else
            {
                document.Spaces.Add(ToEntry(space));
            }

            await WriteAsync(document, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Deletes a space.
    /// </summary>
    /// <param name="id">The identifier of the space.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>True when a space was removed.</returns>
    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var document = await LoadAsync(cancellationToken).ConfigureAwait(false);
            var removed = document.Spaces.RemoveAll(entry => entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal)) > 0;
            if (removed)
            {
                await WriteAsync(document, cancellationToken).ConfigureAwait(false);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static SpaceEntryDocument ToEntry(Space space) => new()
    {
        Id = space.Id,
        Name = space.Name,
        Instructions = space.Instructions,
        WorkspaceSetId = space.WorkspaceSetId,
        IconKey = space.IconKey,
        ColorKey = space.ColorKey,
    };

    private static Space? TryRestore(SpaceEntryDocument? entry)
    {
        if (entry is null)
        {
            return null;
        }

        try
        {
            return new Space(entry.Id, entry.Name, entry.Instructions, entry.WorkspaceSetId, entry.IconKey, entry.ColorKey);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static SpaceDocument NewDocument() => new() { Version = CurrentVersion };

    private async Task<SpaceDocument> LoadAsync(CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(_path, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return NewDocument();
        }
        catch (UnauthorizedAccessException)
        {
            return NewDocument();
        }

        SpaceDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(bytes, SpaceJsonContext.Default.SpaceDocument);
        }
        catch (JsonException)
        {
            document = null;
        }

        if (document is null || document.Version != CurrentVersion || document.Spaces is null)
        {
            Quarantine();
            return NewDocument();
        }

        return document;
    }

    /// <summary>
    /// Moves an unreadable file aside so it is kept for inspection and the next write starts a clean file. Best effort.
    /// </summary>
    private void Quarantine()
    {
        var stamp = _clock.GetUtcNow().ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
        var target = $"{_path}.quarantined-{stamp}-{Guid.NewGuid().ToString("N")}";
        try
        {
            File.Move(_path, target);
        }
        catch (IOException)
        {
            // The damaged file stays where it is; it lists nothing, and the next stored space replaces it.
        }
        catch (UnauthorizedAccessException)
        {
            // Same: the file is not trusted whether or not it could be moved.
        }
    }

    private async Task WriteAsync(SpaceDocument document, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(document, SpaceJsonContext.Default.SpaceDocument);
        var temporary = $"{_path}.{Guid.NewGuid().ToString("N")}.tmp";
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                Options = FileOptions.Asynchronous,
            };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            var stream = new FileStream(temporary, options);
            await using (stream.ConfigureAwait(false))
            {
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporary, _path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
