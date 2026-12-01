using Autonogrammer.Workspace.Spaces;
using Shouldly;
using Xunit;

namespace Autonogrammer.Workspace.Tests.Spaces;

/// <summary>
/// Verifies the space invariants: slug identifiers, trimmed bounded names and instructions, trimmed-or-null optional
/// keys, and every change returning a new space that leaves the original alone.
/// </summary>
public sealed class SpaceTests
{
    private static Space Sample() => new("team-space", "Team", "Be kind.", "web-set", "rocket", "teal");

    [Fact]
    public void ConstructionTrimsTheNameAndTheOptionalKeysAndTurnsNullInstructionsIntoEmpty()
    {
        var space = new Space("team-space", "  Team  ", null, "  web-set ", " rocket", "teal ");

        space.Name.ShouldBe("Team");
        space.Instructions.ShouldBe(string.Empty);
        space.WorkspaceSetId.ShouldBe("web-set");
        space.IconKey.ShouldBe("rocket");
        space.ColorKey.ShouldBe("teal");
    }

    [Fact]
    public void BlankOptionalKeysBecomeNull()
    {
        var space = new Space("team-space", "Team", "notes", " ", "", null);

        space.WorkspaceSetId.ShouldBeNull();
        space.IconKey.ShouldBeNull();
        space.ColorKey.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Team Space")]
    [InlineData("UPPER")]
    [InlineData("under_score")]
    [InlineData("dot.name")]
    [InlineData("slash/name")]
    public void ANonSlugIdentifierIsRejected(string id)
    {
        Should.Throw<ArgumentException>(() => new Space(id, "Team", null, null, null, null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AnEmptyNameIsRejected(string name)
    {
        Should.Throw<ArgumentException>(() => new Space("team-space", name, null, null, null, null));
    }

    [Fact]
    public void ANameLongerThanEightyCharactersAfterTrimmingIsRejectedButEightyIsAccepted()
    {
        Should.Throw<ArgumentException>(() => new Space("team-space", new string('a', Space.MaxNameLength + 1), null, null, null, null));

        new Space("team-space", " " + new string('a', Space.MaxNameLength) + " ", null, null, null, null)
            .Name.Length.ShouldBe(Space.MaxNameLength);
    }

    [Fact]
    public void InstructionsLongerThanEightThousandCharactersAreRejectedButEightThousandIsAccepted()
    {
        Should.Throw<ArgumentException>(() =>
            new Space("team-space", "Team", new string('x', Space.MaxInstructionsLength + 1), null, null, null));

        new Space("team-space", "Team", new string('x', Space.MaxInstructionsLength), null, null, null)
            .Instructions.Length.ShouldBe(Space.MaxInstructionsLength);
    }

    [Fact]
    public void RenameReturnsANewSpaceAndLeavesTheOriginalAlone()
    {
        var original = Sample();

        var renamed = original.Rename("  Renamed  ");

        renamed.ShouldNotBeSameAs(original);
        renamed.Name.ShouldBe("Renamed");
        renamed.Id.ShouldBe(original.Id);
        renamed.Instructions.ShouldBe(original.Instructions);
        renamed.WorkspaceSetId.ShouldBe(original.WorkspaceSetId);
        renamed.IconKey.ShouldBe(original.IconKey);
        renamed.ColorKey.ShouldBe(original.ColorKey);
        original.Name.ShouldBe("Team");
        Should.Throw<ArgumentException>(() => original.Rename(" "));
    }

    [Fact]
    public void WithInstructionsReturnsANewSpaceAndLeavesTheOriginalAlone()
    {
        var original = Sample();

        var changed = original.WithInstructions(null);

        changed.ShouldNotBeSameAs(original);
        changed.Instructions.ShouldBe(string.Empty);
        changed.Name.ShouldBe(original.Name);
        original.Instructions.ShouldBe("Be kind.");
    }

    [Fact]
    public void WithWorkspaceSetReturnsANewSpaceAndCanClearTheSet()
    {
        var original = Sample();

        var changed = original.WithWorkspaceSet(" other-set ");
        var cleared = original.WithWorkspaceSet(null);

        changed.ShouldNotBeSameAs(original);
        changed.WorkspaceSetId.ShouldBe("other-set");
        cleared.WorkspaceSetId.ShouldBeNull();
        original.WorkspaceSetId.ShouldBe("web-set");
    }

    [Fact]
    public void WithAvatarReturnsANewSpaceAndCanClearTheAvatar()
    {
        var original = Sample();

        var changed = original.WithAvatar("star", "rose");
        var cleared = original.WithAvatar(null, " ");

        changed.ShouldNotBeSameAs(original);
        changed.IconKey.ShouldBe("star");
        changed.ColorKey.ShouldBe("rose");
        cleared.IconKey.ShouldBeNull();
        cleared.ColorKey.ShouldBeNull();
        original.IconKey.ShouldBe("rocket");
        original.ColorKey.ShouldBe("teal");
    }
}
