using System.Reflection;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Providers.Tests;

/// <summary>
/// Golden-file contract for the muse-code provider surface: the recorded <c>omp models muse-code</c> listing
/// (Fixtures/omp-models-muse-code.json, captured 2026-11-29 against omp 19.3.0) must stay consistent with the
/// catalogue row. Re-record the fixture deliberately when omp changes the list; a diff is a signal, not noise.
/// Open question: which omp line is the pin (18.12.x fixture era vs 18.22 mentioned in tree vs installed 19.3.0).
/// </summary>
public sealed class OmpModelsGoldenTests
{
    private const string ResourceName = "Autonogrammer.Harness.Providers.Tests.Fixtures.omp-models-muse-code.json";

    [Fact]
    public void MuseCodeModelsGoldenIsSelfConsistentAndMatchesTheCatalogueRow()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The muse-code models fixture is not embedded.");
        using var document = JsonDocument.Parse(stream);

        var ids = new List<string>();
        foreach (var model in document.RootElement.GetProperty("models").EnumerateArray())
        {
            model.GetProperty("provider").GetString().ShouldBe("muse-code");
            var id = model.GetProperty("id").GetString();
            id.ShouldNotBeNullOrWhiteSpace();
            ids.Add(id!);
            model.GetProperty("selector").GetString().ShouldBe($"muse-code/{id}");
        }

        ids.Count.ShouldBeGreaterThan(0);
        ids.Distinct(StringComparer.Ordinal).Count().ShouldBe(ids.Count, "duplicate model id");
        ids.ShouldContain("muse-spark-1.3-contributor", StringComparer.Ordinal, "the flagship model the Settings surface offers");
        CatalogueRows.FindByOmpProviderId("muse-code").ShouldNotBeNull("the golden listing needs its catalogue row");
    }
}
