using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Secrets.Tests;

/// <summary>
/// Cross-process safety of <see cref="OwnerOnlyFileSecretStore"/>: concurrent writers through separate instances do not
/// interleave a read-modify-write cycle, so no written secret is lost.
/// </summary>
public sealed class OwnerOnlyFileSecretStoreConcurrencyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "autonogrammer-secrets-conc-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string StorePath => Path.Combine(_root, "state", "secrets.json");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task ConcurrentWritersThroughSeparateInstancesLoseNothing()
    {
        var first = new OwnerOnlyFileSecretStore(StorePath);
        var second = new OwnerOnlyFileSecretStore(StorePath);

        await Parallel.ForEachAsync(
            Enumerable.Range(0, 16),
            Token,
            async (index, token) =>
            {
                var store = index % 2 == 0 ? first : second;
                await store.SetAsync(
                    "CONCURRENT_KEY_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    new SecretString("concurrency-canary-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    token).ConfigureAwait(true);
            }).ConfigureAwait(true);

        var reader = new OwnerOnlyFileSecretStore(StorePath);
        var names = await reader.ListNamesAsync(Token).ConfigureAwait(true);
        names.Count.ShouldBe(16);
        foreach (var index in Enumerable.Range(0, 16))
        {
            var name = "CONCURRENT_KEY_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            (await reader.GetAsync(name, Token).ConfigureAwait(true))!.Reveal().ShouldBe("concurrency-canary-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
