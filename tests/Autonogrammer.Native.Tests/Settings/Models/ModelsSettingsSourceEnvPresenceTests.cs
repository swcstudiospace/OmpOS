using Autonogrammer.Presentation.Settings.Models;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Settings.Models;

/// <summary>
/// The models.yml env-var guard: omp resolves an unset variable name as a literal key, so a listing alone is not proof
/// for an env-keyed provider whose variable this process cannot see. The source must ask omp instead of assuming Present.
/// OpenAI stands in: its catalogue row names OPENAI_API_KEY.
/// </summary>
[Collection(EnvVarIsolation.Name)]
public sealed class ModelsSettingsSourceEnvPresenceTests
{
    private const string Variable = "OPENAI_API_KEY";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AListedEnvKeyedProviderWithoutItsVariableSetIsAskedNotAssumed()
    {
        SkipUnlessLinux();
        using var _ = EnvVarScope.Set((Variable, null));
        using var fake = new ModelsFakeOmp();
        fake.SetModels(ModelsFakeOmp.Row("openai", "gpt-x"));
        using var composition = fake.Compose();

        var snapshot = await composition.Source.LoadAsync(Token).ConfigureAwait(true);

        var asked = fake.Calls()
            .Where(call => string.Equals(call.Arguments[0], "token", StringComparison.Ordinal))
            .Select(call => call.Arguments[1])
            .ToHashSet(StringComparer.Ordinal);
        asked.ShouldContain("openai", StringComparer.Ordinal, "the listing alone must not prove an env-keyed credential");
        var card = snapshot.Providers.Single(provider => string.Equals(provider.Id, "openai", StringComparison.Ordinal));
        card.Credential.ShouldNotBe(CredentialState.Present);
    }

    [Fact]
    public async Task AListedEnvKeyedProviderWithItsVariableSetKeepsTheListingShortcut()
    {
        SkipUnlessLinux();
        using var _ = EnvVarScope.Set((Variable, "test-not-a-key"));
        using var fake = new ModelsFakeOmp();
        fake.SetModels(ModelsFakeOmp.Row("openai", "gpt-x"));
        using var composition = fake.Compose();

        var snapshot = await composition.Source.LoadAsync(Token).ConfigureAwait(true);

        var asked = fake.Calls()
            .Where(call => string.Equals(call.Arguments[0], "token", StringComparison.Ordinal))
            .Select(call => call.Arguments[1])
            .ToHashSet(StringComparer.Ordinal);
        asked.ShouldNotContain("openai", StringComparer.Ordinal, "a set variable keeps the listing shortcut");
        snapshot.Providers.Single(provider => string.Equals(provider.Id, "openai", StringComparison.Ordinal)).Credential.ShouldBe(CredentialState.Present);
    }

    private static void SkipUnlessLinux()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("The fake omp is a POSIX shell script.");
        }
    }
}
