using Autonogrammer.Presentation.Spaces;
using Autonogrammer.UI.Components.Spaces;
using Bunit;

using Shouldly;
using Xunit;

namespace Autonogrammer.UI.Tests;

/// <summary>The Space switcher renders each Space with its avatar and workspace, marks the active one, and reports picks.</summary>
public sealed class SpaceSwitcherTests : UiTestContext
{
    /// <summary>Each Space renders as a button with its name and workspace name; the active one is selected.</summary>
    [Fact]
    public void RendersSpacesWithTheActiveOneMarked()
    {
        var cut = Render<SpaceSwitcher>(parameters => parameters
            .Add(p => p.Spaces, Spaces())
            .Add(p => p.ActiveId, "beta"));

        var buttons = cut.FindAll("button.autonogrammer-space-option");
        buttons.Count.ShouldBe(2);
        buttons[0].GetAttribute("aria-selected").ShouldBe("false");
        buttons[1].GetAttribute("aria-selected").ShouldBe("true");
        buttons[0].TextContent.ShouldContain("Alpha");
        buttons[0].TextContent.ShouldContain("Workspace One");
        buttons[1].TextContent.ShouldContain("Beta");
    }

    /// <summary>Clicking a Space invokes OnSelect with its identifier.</summary>
    [Fact]
    public void ClickRaisesTheSpaceId()
    {
        string? selected = null;
        var cut = Render<SpaceSwitcher>(parameters => parameters
            .Add(p => p.Spaces, Spaces())
            .Add(p => p.ActiveId, "alpha")
            .Add(p => p.OnSelect, (string id) => selected = id));

        cut.FindAll("button.autonogrammer-space-option")[1].Click();

        selected.ShouldBe("beta");
    }

    /// <summary>With no Spaces the guided empty state shows, and its button invokes OnCreate.</summary>
    [Fact]
    public void EmptyStateOffersCreate()
    {
        var created = false;
        var cut = Render<SpaceSwitcher>(parameters => parameters
            .Add(p => p.Spaces, [])
            .Add(p => p.OnCreate, () => created = true));

        cut.Find("p").TextContent.ShouldContain("No spaces yet");
        cut.FindAll("button.autonogrammer-space-option").ShouldBeEmpty();
        var button = cut.FindAll("button").Single();
        button.TextContent.ShouldContain("Create space");

        button.Click();

        created.ShouldBeTrue();
    }

    /// <summary>While loading a busy skeleton replaces the list, with no buttons to act on.</summary>
    [Fact]
    public void LoadingStateShowsSkeletonWithoutButtons()
    {
        var cut = Render<SpaceSwitcher>(parameters => parameters
            .Add(p => p.Spaces, Spaces())
            .Add(p => p.IsLoading, true));

        cut.Find(".autonogrammer-space-skeleton").GetAttribute("aria-busy").ShouldBe("true");
        cut.FindAll("button").ShouldBeEmpty();
    }

    /// <summary>When none of the listed Spaces is active, no row is selected — the first is not made active.</summary>
    [Fact]
    public void NoSpaceIsSelectedWhenNoneIsActive()
    {
        var cut = Render<SpaceSwitcher>(parameters => parameters
            .Add(p => p.Spaces, Spaces()));

        var buttons = cut.FindAll("button.autonogrammer-space-option");
        buttons.Count.ShouldBe(2);
        buttons.ShouldAllBe(button => button.GetAttribute("aria-selected") == "false");
    }

    /// <summary>The avatar shows the initials derived from the Space name, with the name as its accessible label.</summary>
    [Fact]
    public void AvatarShowsInitials()
    {
        var cut = Render<SpaceSwitcher>(parameters => parameters
            .Add(p => p.Spaces, Spaces())
            .Add(p => p.ActiveId, "alpha"));

        var avatars = cut.FindAll(".autonogrammer-avatar");
        avatars[0].TextContent.Trim().ShouldBe("AL");
        avatars[0].GetAttribute("aria-label").ShouldBe("Alpha Lab");
        avatars[1].TextContent.Trim().ShouldBe("BE");
        avatars[1].GetAttribute("data-color").ShouldBe("teal");
    }

    /// <summary>The Avatar renders its emoji instead of initials when one is set.</summary>
    [Fact]
    public void AvatarShowsEmojiWhenSet()
    {
        var cut = Render<Avatar>(parameters => parameters
            .Add(p => p.DisplayName, "Rocket Space")
            .Add(p => p.Initials, "RS")
            .Add(p => p.Emoji, "🚀")
            .Add(p => p.ColorKey, "purple"));

        var avatar = cut.Find(".autonogrammer-avatar");
        avatar.TextContent.Trim().ShouldBe("🚀");
        avatar.GetAttribute("role").ShouldBe("img");
        avatar.GetAttribute("aria-label").ShouldBe("Rocket Space");
        avatar.GetAttribute("data-color").ShouldBe("purple");
    }

    private static IReadOnlyList<SpaceRow> Spaces() =>
    [
        new("alpha", "Alpha Lab", "ws-1", "Workspace One", null, "purple", false),
        new("beta", "Beta", "ws-2", "Workspace Two", null, "teal", false),
    ];
}
