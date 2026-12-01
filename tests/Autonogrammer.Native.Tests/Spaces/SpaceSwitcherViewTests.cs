using Autonogrammer.Native.Views.Avatars;
using Autonogrammer.Native.Views.Spaces;
using Autonogrammer.Presentation.Spaces;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Spaces;

/// <summary>
/// The Space switcher (Phase 88): one button per Space with its avatar, name and workspace name, the active
/// button marked, a click raising the Space identifier, and the empty state offering Create space.
/// </summary>
public sealed class SpaceSwitcherViewTests
{
    private static readonly SpaceRow Research = new("research", "Research Lab", "ws-1", "Papers workspace", null, "teal", false);
    private static readonly SpaceRow Writing = new("writing", "Writing", "ws-2", "Drafts workspace", null, null, false);

    /// <summary>Each Space renders as a focusable button with its avatar initials, name and workspace name.</summary>
    [Fact]
    public async Task RendersOneButtonPerSpaceWithAvatarNameAndWorkspace()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var view = Show(new SpaceSwitcherView { Spaces = [Research, Writing] });

            view.SpaceButtons.Count.ShouldBe(2);
            view.EmptyState.IsVisible.ShouldBeFalse();

            var first = view.SpaceButtons[0];
            first.Focusable.ShouldBeTrue();
            AutomationProperties.GetName(first).ShouldBe("Research Lab");
            TextsOf(first).Contains("Research Lab", StringComparer.Ordinal).ShouldBeTrue();
            TextsOf(first).Contains("Papers workspace", StringComparer.Ordinal).ShouldBeTrue();
            AvatarOf(first).CentreLabel.Text.ShouldBe("RL");

            var second = view.SpaceButtons[1];
            AutomationProperties.GetName(second).ShouldBe("Writing");
            TextsOf(second).Contains("Drafts workspace", StringComparer.Ordinal).ShouldBeTrue();
            AvatarOf(second).CentreLabel.Text.ShouldBe("WR");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The button of the ActiveId Space carries the Selected class and the active automation status.</summary>
    [Fact]
    public async Task TheActiveSpaceButtonIsMarkedSelected()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var view = Show(new SpaceSwitcherView { Spaces = [Research, Writing], ActiveId = "writing" });

            view.SpaceButtons[0].Classes.Contains("Selected").ShouldBeFalse();
            view.SpaceButtons[1].Classes.Contains("Selected").ShouldBeTrue();
            AutomationProperties.GetItemStatus(view.SpaceButtons[1]).ShouldBe("Active space");

            view.ActiveId = null;
            view.SpaceButtons[1].Classes.Contains("Selected").ShouldBeFalse("no row is flagged active in the list");

            view.Spaces = [Research, Writing with { IsActive = true }];
            view.SpaceButtons[1].Classes.Contains("Selected").ShouldBeTrue("a row flagged active is marked when no ActiveId is set");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Clicking a Space button raises SpaceSelected with that Space's identifier.</summary>
    [Fact]
    public async Task ClickingASpaceButtonRaisesSpaceSelectedWithItsId()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var view = Show(new SpaceSwitcherView { Spaces = [Research, Writing] });
            var selected = new List<string>();
            view.SpaceSelected += (_, e) => selected.Add(e.SpaceId);

            Click(view.SpaceButtons[1]);
            Click(view.SpaceButtons[0]);

            selected.ShouldBe(["writing", "research"]);
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>With no Spaces the empty words and Create space button show, and clicking it raises CreateRequested.</summary>
    [Fact]
    public async Task TheEmptyStateShowsCreateSpaceAndRaisesCreateRequested()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var view = Show(new SpaceSwitcherView());
            var createRequested = 0;
            view.CreateRequested += (_, _) => createRequested++;

            view.SpaceButtons.ShouldBeEmpty();
            view.EmptyState.IsVisible.ShouldBeTrue();
            view.EmptyWords.Text.ShouldBe("No spaces yet");
            view.CreateButton.IsVisible.ShouldBeTrue();
            view.CreateButton.Focusable.ShouldBeTrue();
            view.CreateButton.Content.ShouldBe("Create space");

            Click(view.CreateButton);
            createRequested.ShouldBe(1);

            view.Spaces = [Research];
            view.EmptyState.IsVisible.ShouldBeFalse();
            view.SpaceButtons.Count.ShouldBe(1);
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private static SpaceSwitcherView Show(SpaceSwitcherView view)
    {
        var window = new Window { Content = view, Width = 300, Height = 300 };
        window.Show();
        window.UpdateLayout();
        return view;
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static List<string?> TextsOf(Control control) =>
        [.. control.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text)];

    private static AvatarView AvatarOf(Control control) =>
        control.GetVisualDescendants().OfType<AvatarView>().Single();
}
