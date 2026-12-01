using Autonogrammer.Presentation.Spaces;
using Shouldly;
using Xunit;

namespace Autonogrammer.Presentation.Tests.Spaces;

/// <summary>The Space list flags its active row, moves the flag on selection, and upserts without losing the selection.</summary>
public sealed class SpaceListModelTests
{
    /// <summary>The constructor flags only the row named by the active identifier.</summary>
    [Fact]
    public void ConstructorFlagsTheActiveRow()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "b");

        model.Spaces.Select(space => space.IsActive).ShouldBe([false, true]);
        model.Active!.Id.ShouldBe("b");
    }

    /// <summary>Selecting an unknown identifier returns the same model with the selection unchanged.</summary>
    [Fact]
    public void SelectUnknownIsANoOp()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "a");

        var selected = model.Select("missing");

        selected.ShouldBeSameAs(model);
        selected.Active!.Id.ShouldBe("a");
    }

    /// <summary>Selecting a known identifier returns a new model with the active flag moved.</summary>
    [Fact]
    public void SelectKnownMovesTheActiveFlag()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "a");

        var selected = model.Select("b");

        selected.ShouldNotBeSameAs(model);
        selected.Spaces.Select(space => space.IsActive).ShouldBe([false, true]);
        selected.Active!.Id.ShouldBe("b");
        model.Active!.Id.ShouldBe("a");
    }

    /// <summary>Upsert replaces a row in place, adds a new row at the end, and keeps the active selection.</summary>
    [Fact]
    public void UpsertReplacesAddsAndPreservesActive()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "b");

        var replaced = model.Upsert(Row("a", "Alpha Two"));
        replaced.Spaces.Select(space => space.Id).ShouldBe(["a", "b"]);
        replaced.Spaces[0].Name.ShouldBe("Alpha Two");
        replaced.Active!.Id.ShouldBe("b");

        var added = replaced.Upsert(Row("c", "Gamma"));
        added.Spaces.Select(space => space.Id).ShouldBe(["a", "b", "c"]);
        added.Active!.Id.ShouldBe("b");
    }

    /// <summary>Upserting the active row replaces its data and keeps it active.</summary>
    [Fact]
    public void UpsertOfTheActiveRowKeepsItActive()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "a");

        var updated = model.Upsert(Row("a", "Alpha Prime") with { ColorKey = "teal" });

        updated.Active!.Id.ShouldBe("a");
        updated.Active.Name.ShouldBe("Alpha Prime");
        updated.Active.ColorKey.ShouldBe("teal");
    }

    /// <summary>Create appends a trimmed row and preserves the active selection.</summary>
    [Fact]
    public void CreateAppendsAndPreservesActive()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "b");

        var created = model.Create(Row("c", "  Gamma  "));

        created.ShouldNotBeSameAs(model);
        created.Spaces.Select(space => space.Id).ShouldBe(["a", "b", "c"]);
        created.Spaces[2].Name.ShouldBe("Gamma");
        created.Active!.Id.ShouldBe("b");
        model.Spaces.Count.ShouldBe(2);
    }

    /// <summary>Create rejects a trimmed name already used by a different Space, case-insensitively.</summary>
    [Fact]
    public void CreateWithADuplicateTrimmedNameThrows()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "a");

        var rejected = Should.Throw<ArgumentException>(() => model.Create(Row("c", "  ALPHA  ")));

        rejected.Message.ShouldContain("Duplicate");
        rejected.Message.ShouldContain("ALPHA");
    }

    /// <summary>Create rejects an identifier already used by a Space in the list.</summary>
    [Fact]
    public void CreateWithADuplicateIdentifierThrows()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "a");

        var rejected = Should.Throw<ArgumentException>(() => model.Create(Row("a", "Gamma")));

        rejected.Message.ShouldContain("Duplicate");
    }

    /// <summary>Rename trims and renames a known Space, preserving the active selection and other rows.</summary>
    [Fact]
    public void RenameKnownTrimsAndPreservesActive()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "b");

        var renamed = model.Rename("a", "  Alpha Prime  ");

        renamed.ShouldNotBeSameAs(model);
        renamed.Spaces.Select(space => space.Name).ShouldBe(["Alpha Prime", "Beta"]);
        renamed.Active!.Id.ShouldBe("b");
        model.Spaces[0].Name.ShouldBe("Alpha");
    }

    /// <summary>Rename rejects a trimmed name already used by a different Space, but allows a Space's own name.</summary>
    [Fact]
    public void RenameToADuplicateNameThrowsButOwnNameIsAllowed()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "a");

        var rejected = Should.Throw<ArgumentException>(() => model.Rename("b", "  alpha  "));
        rejected.Message.ShouldContain("Duplicate");

        model.Rename("a", "  ALPHA  ").Spaces[0].Name.ShouldBe("ALPHA");
    }

    /// <summary>Rename rejects empty and over-long trimmed names.</summary>
    [Theory]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123456789012345678901234567890123456789012345678901")]
    public void RenameWithAnInvalidNameThrows(string name)
    {
        var model = new SpaceListModel([Row("a", "Alpha")], "a");

        Should.Throw<ArgumentException>(() => model.Rename("a", name));
    }

    /// <summary>Renaming an unknown identifier returns the same model unchanged.</summary>
    [Fact]
    public void RenameUnknownIsANoOp()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "a");

        var renamed = model.Rename("missing", "Gamma");

        renamed.ShouldBeSameAs(model);
        renamed.Active!.Id.ShouldBe("a");
    }

    /// <summary>Deleting the active Space makes the first remaining Space active.</summary>
    [Fact]
    public void DeleteActiveSelectsTheFirstRemainingSpace()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta"), Row("c", "Gamma")], "b");

        var deleted = model.Delete("b");

        deleted.ShouldNotBeSameAs(model);
        deleted.Spaces.Select(space => space.Id).ShouldBe(["a", "c"]);
        deleted.Active!.Id.ShouldBe("a");
        model.Active!.Id.ShouldBe("b");
    }

    /// <summary>Deleting a non-active Space keeps the active selection.</summary>
    [Fact]
    public void DeleteNonActiveKeepsTheActiveSpace()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta"), Row("c", "Gamma")], "b");

        var deleted = model.Delete("c");

        deleted.Spaces.Select(space => space.Id).ShouldBe(["a", "b"]);
        deleted.Active!.Id.ShouldBe("b");
    }

    /// <summary>Deleting the last remaining Space leaves none active.</summary>
    [Fact]
    public void DeleteTheLastSpaceLeavesNoneActive()
    {
        var model = new SpaceListModel([Row("a", "Alpha")], "a");

        var deleted = model.Delete("a");

        deleted.Spaces.ShouldBeEmpty();
        deleted.Active.ShouldBeNull();
    }

    /// <summary>Deleting an unknown identifier returns the same model unchanged.</summary>
    [Fact]
    public void DeleteUnknownIsANoOp()
    {
        var model = new SpaceListModel([Row("a", "Alpha"), Row("b", "Beta")], "a");

        var deleted = model.Delete("missing");

        deleted.ShouldBeSameAs(model);
        deleted.Active!.Id.ShouldBe("a");
    }

    private static SpaceRow Row(string id, string name) => new(id, name, null, null, null, null, false);
}
