using Autonogrammer.Accounts.Desktop;
using Autonogrammer.Harness.Secrets;
using Autonogrammer.Native.Settings.Models;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Settings.Models;

/// <summary>
/// The provider key store selector: the system store first, memory with an explicit message when the
/// system store degrades, and the owner-only file only after consent.
/// </summary>
public sealed class ProviderKeyStoreSelectorTests
{
    private const string Variable = "PROVIDER_API_KEY_UNDER_TEST";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AFirstLaunchWithNothingStoredMakesNoOsCallAndReportsNothingStored()
    {
        var os = new CountingStore();
        var file = new CountingStore();
        using var selector = new ProviderKeyStoreSelector(os, file, hasStoredKeys: false, allowFileStore: false);

        (await selector.GetAsync(Variable, Token).ConfigureAwait(true)).ShouldBeNull();
        (await selector.ListNamesAsync(Token).ConfigureAwait(true)).ShouldBeEmpty();
        (await selector.RemoveAsync(Variable, Token).ConfigureAwait(true)).ShouldBeFalse();

        os.Calls.ShouldBe(0);
        file.Calls.ShouldBe(0);
        selector.Mode.ShouldBe(AccountSecretStoreMode.NotAsked);
        selector.HasStoredKeys.ShouldBeFalse();
        selector.AllowFileStore.ShouldBeFalse();
    }

    [Fact]
    public async Task SavingWritesToTheSystemStoreAndRecordsStoredKeys()
    {
        var os = new CountingStore();
        using var selector = new ProviderKeyStoreSelector(os, new CountingStore(), hasStoredKeys: false, allowFileStore: false);
        var changes = 0;
        selector.Changed += (_, _) => changes++;

        await selector.SetAsync(Variable, new SecretString("key-1"), Token).ConfigureAwait(true);

        os.Calls.ShouldBeGreaterThanOrEqualTo(1);
        os.Contains(Variable).ShouldBeTrue();
        selector.Mode.ShouldBe(AccountSecretStoreMode.OperatingSystem);
        selector.HasStoredKeys.ShouldBeTrue();
        changes.ShouldBe(1);
    }

    [Theory]
    [InlineData(SecretStoreFailure.Unavailable)]
    [InlineData(SecretStoreFailure.Denied)]
    [InlineData(SecretStoreFailure.Locked)]
    public async Task AFailingSystemStoreKeepsTheKeyInMemoryAndConsentMovesItToTheFile(SecretStoreFailure failure)
    {
        var os = new CountingStore { Failure = failure };
        var file = new CountingStore();
        using var selector = new ProviderKeyStoreSelector(os, file, hasStoredKeys: false, allowFileStore: false);

        SecretStoreException? set = await Record.ExceptionAsync(() => selector.SetAsync(Variable, new SecretString("key-1"), Token)).ConfigureAwait(true) as SecretStoreException;
        set.ShouldNotBeNull().Message.ShouldContain("kept in memory", Case.Sensitive);

        selector.Mode.ShouldBe(AccountSecretStoreMode.MemoryOnly);
        file.Contains(Variable).ShouldBeFalse("no key reaches the file without consent");
        (await selector.GetAsync(Variable, Token).ConfigureAwait(true))!.Reveal().ShouldBe("key-1");

        await selector.AllowFileStoreAsync(Token).ConfigureAwait(true);

        selector.Mode.ShouldBe(AccountSecretStoreMode.OwnerOnlyFile);
        selector.AllowFileStore.ShouldBeTrue();
        selector.HasStoredKeys.ShouldBeTrue();
        file.Contains(Variable).ShouldBeTrue();
        (await selector.GetAsync(Variable, Token).ConfigureAwait(true))!.Reveal().ShouldBe("key-1");
    }

    [Fact]
    public async Task ConcurrentSavesSerializeAndKeepEveryKey()
    {
        using var selector = new ProviderKeyStoreSelector(new CountingStore(), new CountingStore(), hasStoredKeys: false, allowFileStore: false);

        await Parallel.ForEachAsync(
            Enumerable.Range(0, 8),
            Token,
            (index, token) => new ValueTask(selector.SetAsync($"VAR_{index}", new SecretString($"key-{index}"), token))).ConfigureAwait(true);

        selector.Mode.ShouldBe(AccountSecretStoreMode.OperatingSystem);
        selector.HasStoredKeys.ShouldBeTrue();
        IReadOnlyList<string> names = await selector.ListNamesAsync(Token).ConfigureAwait(true);
        names.Count.ShouldBe(8);
    }

    [Fact]
    public async Task ConsentDuringADegradedSaveKeepsTheKey()
    {
        var os = new CountingStore { Failure = SecretStoreFailure.Unavailable };
        var file = new CountingStore();
        using var selector = new ProviderKeyStoreSelector(os, file, hasStoredKeys: false, allowFileStore: false);

        var consentTask = Task.Run(() => selector.AllowFileStoreAsync(Token), Token);
        Exception? saveError = await Record.ExceptionAsync(() => selector.SetAsync(Variable, new SecretString("key-1"), Token)).ConfigureAwait(true);
        await consentTask.ConfigureAwait(true);
        (saveError is null || saveError is SecretStoreException).ShouldBeTrue();

        selector.Mode.ShouldBe(AccountSecretStoreMode.OwnerOnlyFile);
        (await selector.GetAsync(Variable, Token).ConfigureAwait(true))!.Reveal().ShouldBe("key-1");
    }

    [Fact]
    public async Task TheDefaultCompositionBuildsASelectorOverTheOsStore()
    {
        string root = Path.Combine(Path.GetTempPath(), "ag-79-provcomp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var os = new CountingStore();
            using var composition = ModelsSettingsComposition.Create(new ModelsSettingsCompositionOptions
            {
                StateRoot = root,
                ProviderOsStore = os,
            });

            composition.KeyStoreSelector.ShouldNotBeNull();
            await composition.KeyStoreSelector!.SetAsync(Variable, new SecretString("key-1"), Token).ConfigureAwait(true);
            os.Contains(Variable).ShouldBeTrue();
            composition.KeyStoreSelector.HasStoredKeys.ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class CountingStore : ISecretStore
    {
        private readonly Lock _gate = new();
        private readonly Dictionary<string, SecretString> _values = new(StringComparer.Ordinal);
        private int _calls;

        public SecretStoreFailure? Failure { get; set; }

        public int Calls => Volatile.Read(ref _calls);

        public bool Contains(string name)
        {
            lock (_gate)
            {
                return _values.ContainsKey(name);
            }
        }

        public Task SetAsync(string name, SecretString secret, CancellationToken cancellationToken)
        {
            Enter();
            lock (_gate)
            {
                _values[name] = secret;
            }

            return Task.CompletedTask;
        }

        public Task<SecretString?> GetAsync(string name, CancellationToken cancellationToken)
        {
            Enter();
            lock (_gate)
            {
                return Task.FromResult(_values.GetValueOrDefault(name));
            }
        }

        public Task<bool> RemoveAsync(string name, CancellationToken cancellationToken)
        {
            Enter();
            lock (_gate)
            {
                return Task.FromResult(_values.Remove(name));
            }
        }

        public Task<IReadOnlyList<string>> ListNamesAsync(CancellationToken cancellationToken)
        {
            Enter();
            lock (_gate)
            {
                return Task.FromResult<IReadOnlyList<string>>([.. _values.Keys]);
            }
        }

        private void Enter()
        {
            Interlocked.Increment(ref _calls);
            if (Failure is { } failure)
            {
                throw new SecretStoreException("Fake store failure.", failure);
            }
        }
    }
}
