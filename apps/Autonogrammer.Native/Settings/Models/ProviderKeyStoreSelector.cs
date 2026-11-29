using Autonogrammer.Accounts.Desktop;
using Autonogrammer.Harness.Secrets;

namespace Autonogrammer.Native.Settings.Models;

/// <summary>
/// The <see cref="ISecretStore"/> the Models page stores provider keys through: the operating system store first,
/// with an owner-only file fallback that needs an explicit opt-in. It mirrors
/// <see cref="AccountSecretStoreSelector"/>: provider keys never land in the file without consent, and a failed
/// system store keeps keys in memory with an explicit message instead of silently dropping them.
/// </summary>
internal sealed class ProviderKeyStoreSelector : ISecretStore, IDisposable
{
    private const string NotRememberedMessage = "The key is kept in memory only because the system secret store is not available.";

    private readonly ISecretStore _os;
    private readonly ISecretStore _file;
    private readonly InMemorySessionSecretStore _memory = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private State _state;
    private SecretStoreFailure _degradedFailure = SecretStoreFailure.Unavailable;

    /// <summary>Initializes a new instance of the <see cref="ProviderKeyStoreSelector"/> class.</summary>
    /// <param name="osStore">The system secret store, for example <c>OsSecretStore</c>. It is not touched until a key is stored or listed.</param>
    /// <param name="fileStore">The owner-only file store used after consent, for example <c>OwnerOnlyFileSecretStore</c>.</param>
    /// <param name="hasStoredKeys">The value of <see cref="ProviderKeysSettingsKeys.HasStoredKeys"/>.</param>
    /// <param name="allowFileStore">The value of <see cref="ProviderKeysSettingsKeys.AllowFileSecretStore"/>.</param>
    public ProviderKeyStoreSelector(ISecretStore osStore, ISecretStore fileStore, bool hasStoredKeys, bool allowFileStore)
    {
        ArgumentNullException.ThrowIfNull(osStore);
        ArgumentNullException.ThrowIfNull(fileStore);
        _os = osStore;
        _file = fileStore;
        _state = new State(
            allowFileStore ? AccountSecretStoreMode.OwnerOnlyFile : hasStoredKeys ? AccountSecretStoreMode.OperatingSystem : AccountSecretStoreMode.NotAsked,
            hasStoredKeys,
            allowFileStore);
    }

    /// <summary>Occurs after <see cref="Mode"/>, <see cref="HasStoredKeys"/> or <see cref="AllowFileStore"/> changed. The head stores the new values.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets where provider keys are currently kept.</summary>
    public AccountSecretStoreMode Mode => Volatile.Read(ref _state).Mode;

    /// <summary>Gets whether provider keys were stored. The head persists the matching setting.</summary>
    public bool HasStoredKeys => Volatile.Read(ref _state).HasStoredKeys;

    /// <summary>Gets whether the person consented to the owner-only file fallback. The head persists the matching setting.</summary>
    public bool AllowFileStore => Volatile.Read(ref _state).AllowFileStore;

    /// <summary>
    /// The consent action "Remember provider keys on this device without system protection": switches to the owner-only file store, moves the secrets held in
    /// memory into it and sets <see cref="AllowFileStore"/>.
    /// </summary>
    /// <param name="cancellationToken">Cancels the move.</param>
    /// <returns>A task that completes once the file holds the secrets. It faults with the file store's exception, leaving the memory-only state, when the file cannot be written.</returns>
    public async Task AllowFileStoreAsync(CancellationToken cancellationToken)
    {
        State before = Volatile.Read(ref _state);
        try
        {
            await AllowCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            NotifyIfChanged(before);
        }
    }

    /// <inheritdoc />
    public async Task SetAsync(string name, SecretString secret, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(secret);

        State before = Volatile.Read(ref _state);
        try
        {
            await SetCoreAsync(name, secret, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            NotifyIfChanged(before);
        }
    }

    /// <inheritdoc />
    public async Task<SecretString?> GetAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        State before = Volatile.Read(ref _state);
        try
        {
            return await GetCoreAsync(name, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            NotifyIfChanged(before);
        }
    }

    /// <inheritdoc />
    public async Task<bool> RemoveAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        State before = Volatile.Read(ref _state);
        try
        {
            return await RemoveCoreAsync(name, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            NotifyIfChanged(before);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListNamesAsync(CancellationToken cancellationToken)
    {
        State before = Volatile.Read(ref _state);
        try
        {
            return await ListCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            NotifyIfChanged(before);
        }
    }

    /// <summary>Releases the gate.</summary>
    public void Dispose() => _gate.Dispose();

    /// <summary>Names the type. No path, name or value is included.</summary>
    /// <returns>The type name.</returns>
    public override string ToString() => nameof(ProviderKeyStoreSelector);

    private static bool IsDegradable(SecretStoreFailure failure) =>
        failure is SecretStoreFailure.Unavailable or SecretStoreFailure.Denied or SecretStoreFailure.Locked;

    private async Task AllowCoreAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            State before = _state;
            if (before.AllowFileStore)
            {
                return;
            }

            IReadOnlyList<string> names = await _memory.ListNamesAsync(cancellationToken).ConfigureAwait(false);
            int moved = 0;
            foreach (string name in names)
            {
                SecretString? secret = await _memory.GetAsync(name, cancellationToken).ConfigureAwait(false);
                if (secret is null)
                {
                    continue;
                }

                await _file.SetAsync(name, secret, cancellationToken).ConfigureAwait(false);
                _ = await _memory.RemoveAsync(name, cancellationToken).ConfigureAwait(false);
                moved++;
            }

            Publish(new State(AccountSecretStoreMode.OwnerOnlyFile, before.HasStoredKeys || moved > 0, AllowFileStore: true));
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    private async Task SetCoreAsync(string name, SecretString secret, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            State before = _state;
            switch (before.Mode)
            {
                case AccountSecretStoreMode.OwnerOnlyFile:
                    await _file.SetAsync(name, secret, cancellationToken).ConfigureAwait(false);
                    Publish(before with { HasStoredKeys = true });
                    return;
                case AccountSecretStoreMode.MemoryOnly:
                    await _memory.SetAsync(name, secret, cancellationToken).ConfigureAwait(false);
                    throw new SecretStoreException(NotRememberedMessage, _degradedFailure);
                default:
                    await SetInSystemStoreAsync(before, name, secret, cancellationToken).ConfigureAwait(false);
                    return;
            }
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    private async Task SetInSystemStoreAsync(State before, string name, SecretString secret, CancellationToken cancellationToken)
    {
        try
        {
            await _os.SetAsync(name, secret, cancellationToken).ConfigureAwait(false);
            Publish(new State(AccountSecretStoreMode.OperatingSystem, HasStoredKeys: true, before.AllowFileStore));
        }
        catch (SecretStoreException exception) when (IsDegradable(exception.Failure))
        {
            Degrade(before, exception.Failure);
            await _memory.SetAsync(name, secret, cancellationToken).ConfigureAwait(false);
            throw new SecretStoreException(NotRememberedMessage, exception.Failure, exception);
        }
    }

    private async Task<SecretString?> GetCoreAsync(string name, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            State before = _state;
            switch (before.Mode)
            {
                case AccountSecretStoreMode.OwnerOnlyFile:
                    return await _file.GetAsync(name, cancellationToken).ConfigureAwait(false);
                case AccountSecretStoreMode.MemoryOnly:
                    return await _memory.GetAsync(name, cancellationToken).ConfigureAwait(false);
                case AccountSecretStoreMode.NotAsked:
                    return null;
                default:
                    try
                    {
                        return await _os.GetAsync(name, cancellationToken).ConfigureAwait(false);
                    }
                    catch (SecretStoreException exception) when (IsDegradable(exception.Failure))
                    {
                        Degrade(before, exception.Failure);
                        return null;
                    }
            }
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    private async Task<bool> RemoveCoreAsync(string name, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            State before = _state;
            switch (before.Mode)
            {
                case AccountSecretStoreMode.OwnerOnlyFile:
                    bool removedFromFile = await _file.RemoveAsync(name, cancellationToken).ConfigureAwait(false);
                    Publish(before with { HasStoredKeys = false });
                    return removedFromFile;
                case AccountSecretStoreMode.MemoryOnly:
                    return await _memory.RemoveAsync(name, cancellationToken).ConfigureAwait(false);
                case AccountSecretStoreMode.NotAsked:
                    return false;
                default:
                    try
                    {
                        bool removed = await _os.RemoveAsync(name, cancellationToken).ConfigureAwait(false);
                        Publish(before with { HasStoredKeys = false });
                        return removed;
                    }
                    catch (SecretStoreException exception) when (IsDegradable(exception.Failure))
                    {
                        // The entry could not be reached to remove it; nothing is read from the system store again until a write happens.
                        Degrade(before, exception.Failure);
                        throw;
                    }
            }
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    private async Task<IReadOnlyList<string>> ListCoreAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            State before = _state;
            switch (before.Mode)
            {
                case AccountSecretStoreMode.OwnerOnlyFile:
                    return await _file.ListNamesAsync(cancellationToken).ConfigureAwait(false);
                case AccountSecretStoreMode.MemoryOnly:
                    return await _memory.ListNamesAsync(cancellationToken).ConfigureAwait(false);
                case AccountSecretStoreMode.NotAsked:
                    return [];
                default:
                    try
                    {
                        return await _os.ListNamesAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (SecretStoreException exception) when (IsDegradable(exception.Failure))
                    {
                        Degrade(before, exception.Failure);
                        return [];
                    }
            }
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    private void NotifyIfChanged(State before)
    {
        if (before != Volatile.Read(ref _state))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Publish(State next) => Volatile.Write(ref _state, next);

    private void Degrade(State before, SecretStoreFailure failure)
    {
        _degradedFailure = failure;
        Publish(before with { Mode = AccountSecretStoreMode.MemoryOnly, HasStoredKeys = false });
    }

    private sealed record State(AccountSecretStoreMode Mode, bool HasStoredKeys, bool AllowFileStore);
}
