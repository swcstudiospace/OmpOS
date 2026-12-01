using Autonogrammer.Workspace.Spaces;
using Shouldly;
using Xunit;

namespace Autonogrammer.Workspace.Tests.Spaces;

/// <summary>
/// Verifies the space store: upsert, get, list and delete, replacement by identifier, persistence across instances,
/// and a damaged or foreign-version file reading as empty and being moved aside.
/// </summary>
public sealed class SpaceStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "autonogrammer-spaces-" + Guid.NewGuid().ToString("N"));

    private string StorePath => Path.Combine(_directory, "config", "spaces.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static Space Sample(string id, string name) => new(id, name, "instructions-" + id, "set-" + id, "rocket", "teal");

    [Fact]
    public async Task UpsertGetListAndDeleteRoundTrip()
    {
        var ct = TestContext.Current.CancellationToken;
        using var store = new SpaceStore(StorePath);
        await store.UpsertAsync(Sample("alpha", "Alpha"), ct).ConfigureAwait(true);
        await store.UpsertAsync(Sample("beta", "Beta"), ct).ConfigureAwait(true);

        var alpha = await store.GetAsync("alpha", ct).ConfigureAwait(true);
        alpha.ShouldNotBeNull();
        alpha.Name.ShouldBe("Alpha");
        alpha.Instructions.ShouldBe("instructions-alpha");
        alpha.WorkspaceSetId.ShouldBe("set-alpha");
        alpha.IconKey.ShouldBe("rocket");
        alpha.ColorKey.ShouldBe("teal");
        (await store.GetAsync("missing", ct).ConfigureAwait(true)).ShouldBeNull();

        (await store.ListAsync(ct).ConfigureAwait(true)).Select(space => space.Id).ShouldBe(["alpha", "beta"]);

        (await store.DeleteAsync("alpha", ct).ConfigureAwait(true)).ShouldBeTrue();
        (await store.DeleteAsync("alpha", ct).ConfigureAwait(true)).ShouldBeFalse();
        (await store.GetAsync("alpha", ct).ConfigureAwait(true)).ShouldBeNull();
        (await store.ListAsync(ct).ConfigureAwait(true)).Select(space => space.Id).ShouldBe(["beta"]);
    }

    [Fact]
    public async Task UpsertingTheSameIdentifierReplacesTheSpace()
    {
        var ct = TestContext.Current.CancellationToken;
        using var store = new SpaceStore(StorePath);
        await store.UpsertAsync(Sample("alpha", "Alpha"), ct).ConfigureAwait(true);
        await store.UpsertAsync(Sample("beta", "Beta"), ct).ConfigureAwait(true);

        await store.UpsertAsync(Sample("alpha", "Alpha Renamed").WithInstructions("new notes"), ct).ConfigureAwait(true);

        var listed = await store.ListAsync(ct).ConfigureAwait(true);
        listed.Count.ShouldBe(2);
        var alpha = await store.GetAsync("alpha", ct).ConfigureAwait(true);
        alpha.ShouldNotBeNull();
        alpha.Name.ShouldBe("Alpha Renamed");
        alpha.Instructions.ShouldBe("new notes");
    }

    [Fact]
    public async Task UpsertWithADuplicateTrimmedNameUnderADifferentIdentifierIsRejected()
    {
        var ct = TestContext.Current.CancellationToken;
        using var store = new SpaceStore(StorePath);
        await store.UpsertAsync(Sample("alpha", "Alpha"), ct).ConfigureAwait(true);

        var rejected = await Should.ThrowAsync<ArgumentException>(
            () => store.UpsertAsync(Sample("beta", "  ALPHA  "), ct)).ConfigureAwait(true);

        rejected.Message.ShouldContain("Duplicate");
        rejected.Message.ShouldContain("ALPHA");
        (await store.GetAsync("beta", ct).ConfigureAwait(true)).ShouldBeNull();
        (await store.ListAsync(ct).ConfigureAwait(true)).Select(space => space.Id).ShouldBe(["alpha"]);
    }

    [Fact]
    public async Task UpsertWithTheSameIdentifierMayKeepItsOwnName()
    {
        var ct = TestContext.Current.CancellationToken;
        using var store = new SpaceStore(StorePath);
        await store.UpsertAsync(Sample("alpha", "Alpha"), ct).ConfigureAwait(true);
        await store.UpsertAsync(Sample("beta", "Beta"), ct).ConfigureAwait(true);

        await store.UpsertAsync(Sample("alpha", "  ALPHA  "), ct).ConfigureAwait(true);

        var listed = await store.ListAsync(ct).ConfigureAwait(true);
        listed.Count.ShouldBe(2);
        listed[0].Name.ShouldBe("ALPHA");
    }

    [Fact]
    public async Task AStoredSpaceSurvivesANewStoreInstance()
    {
        var ct = TestContext.Current.CancellationToken;
        using (var writer = new SpaceStore(StorePath))
        {
            await writer.UpsertAsync(Sample("alpha", "Alpha"), ct).ConfigureAwait(true);
        }

        using var reader = new SpaceStore(StorePath);
        var listed = await reader.ListAsync(ct).ConfigureAwait(true);

        var space = listed.ShouldHaveSingleItem();
        space.Id.ShouldBe("alpha");
        space.Name.ShouldBe("Alpha");
        space.Instructions.ShouldBe("instructions-alpha");
        space.WorkspaceSetId.ShouldBe("set-alpha");
        space.IconKey.ShouldBe("rocket");
        space.ColorKey.ShouldBe("teal");
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("""{ "version": 1, "spaces": [], "surprise": true }""")]
    [InlineData("")]
    public async Task ACorruptFileReadsAsEmptyAndIsMovedAside(string content)
    {
        var ct = TestContext.Current.CancellationToken;
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        await File.WriteAllTextAsync(StorePath, content, ct).ConfigureAwait(true);
        using var store = new SpaceStore(StorePath);

        (await store.ListAsync(ct).ConfigureAwait(true)).ShouldBeEmpty();

        File.Exists(StorePath).ShouldBeFalse();
        Directory.GetFiles(Path.GetDirectoryName(StorePath)!, "spaces.json.quarantined-*").Length.ShouldBe(1);
    }

    [Fact]
    public async Task AnUnknownVersionFileReadsAsEmptyAndIsMovedAside()
    {
        var ct = TestContext.Current.CancellationToken;
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        await File.WriteAllTextAsync(StorePath, """{ "version": 99, "spaces": [] }""", ct).ConfigureAwait(true);
        using var store = new SpaceStore(StorePath);

        (await store.ListAsync(ct).ConfigureAwait(true)).ShouldBeEmpty();
        (await store.GetAsync("alpha", ct).ConfigureAwait(true)).ShouldBeNull();

        File.Exists(StorePath).ShouldBeFalse();
        Directory.GetFiles(Path.GetDirectoryName(StorePath)!, "spaces.json.quarantined-*").Length.ShouldBe(1);
    }

    [Fact]
    public async Task AStoreRecoversAfterQuarantineAndAcceptsNewSpaces()
    {
        var ct = TestContext.Current.CancellationToken;
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        await File.WriteAllTextAsync(StorePath, "not json at all", ct).ConfigureAwait(true);
        using var store = new SpaceStore(StorePath);

        await store.UpsertAsync(Sample("alpha", "Alpha"), ct).ConfigureAwait(true);

        (await store.ListAsync(ct).ConfigureAwait(true)).Select(space => space.Id).ShouldBe(["alpha"]);
        Directory.GetFiles(Path.GetDirectoryName(StorePath)!, "spaces.json.quarantined-*").Length.ShouldBe(1);
    }

    [Fact]
    public async Task AnEntryThatNoLongerFormsASpaceIsLeftOutWhileTheOthersStay()
    {
        var ct = TestContext.Current.CancellationToken;
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        const string content = """
            { "version": 1, "spaces": [
              { "id": "Bad Id", "name": "Bad", "instructions": "", "workspaceSetId": null, "iconKey": null, "colorKey": null },
              { "id": "ok", "name": "Ok", "instructions": "", "workspaceSetId": null, "iconKey": null, "colorKey": null }
            ] }
            """;
        await File.WriteAllTextAsync(StorePath, content, ct).ConfigureAwait(true);
        using var store = new SpaceStore(StorePath);

        (await store.ListAsync(ct).ConfigureAwait(true)).Select(space => space.Id).ShouldBe(["ok"]);
        (await store.GetAsync("Bad Id", ct).ConfigureAwait(true)).ShouldBeNull();
    }

    [Fact]
    public void DefaultPathEndsWithTheSpacesFileUnderTheAutonogrammerDirectory()
    {
        var path = SpaceStore.DefaultPath();

        Path.GetFileName(path).ShouldBe("spaces.json");
        Path.GetFileName(Path.GetDirectoryName(path)).ShouldBe("Autonogrammer");
    }
}
