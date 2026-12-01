using Autonogrammer.Presentation.Avatars;
using Shouldly;
using Xunit;

namespace Autonogrammer.Presentation.Tests.Avatars;

/// <summary>Avatar initials, deterministic palette colours, and preserved avatar decorations.</summary>
public sealed class AvatarSpecTests
{
    private static AvatarSpec Spec(string subjectId, string displayName) =>
        new(SubjectKind.User, subjectId, displayName, null, null);

    /// <summary>Initials come from the first two words, a single word's first two characters, or a placeholder.</summary>
    [Theory]
    [InlineData("Ada Lovelace", "AL")]
    [InlineData("Ada Lovelace Byron", "AL")]
    [InlineData("ada lovelace", "AL")]
    [InlineData("  grace   hopper  ", "GH")]
    [InlineData("Ada", "AD")]
    [InlineData("ada", "AD")]
    [InlineData("", "?")]
    [InlineData("   ", "?")]
    [InlineData("  x ", "X?")]
    public void InitialsDeriveFromTheDisplayName(string displayName, string expected) =>
        Spec("user-1", displayName).Initials.ShouldBe(expected);

    /// <summary>The palette keeps its stable keys in order, and a missing identifier falls back to slate.</summary>
    [Fact]
    public void PaletteIsStableAndMissingIdentifiersUseSlate()
    {
        AvatarPalette.ColorKeys.ShouldBe(
            ["purple", "teal", "amber", "rose", "green", "blue", "orange", "slate"]);
        AvatarPalette.ColorKeyFor(null).ShouldBe("slate");
        AvatarPalette.ColorKeyFor(string.Empty).ShouldBe("slate");
        Spec(string.Empty, "Ada").ColorKey.ShouldBe("slate");
    }

    /// <summary>The same identifier always yields the same palette key, and sample identifiers spread across keys.</summary>
    [Fact]
    public void ColourIsDeterministicInPaletteAndSpreadsAcrossSubjects()
    {
        var samples = Enumerable.Range(1, 16)
            .Select(index => $"user-{index}")
            .Concat(Enumerable.Range(1, 16).Select(index => $"agent-{index}"))
            .ToArray();

        foreach (var sample in samples)
        {
            AvatarPalette.ColorKeyFor(sample).ShouldBe(AvatarPalette.ColorKeyFor(sample));
            AvatarPalette.ColorKeys.Contains(AvatarPalette.ColorKeyFor(sample), StringComparer.Ordinal).ShouldBeTrue();
            Spec(sample, "Ada").ColorKey.ShouldBe(AvatarPalette.ColorKeyFor(sample));
        }

        samples.Select(AvatarPalette.ColorKeyFor).Distinct(StringComparer.Ordinal).Count().ShouldBeGreaterThanOrEqualTo(2);
    }

    /// <summary>Kind, identity, emoji, and icon key survive construction unchanged.</summary>
    [Fact]
    public void EmojiIconAndIdentityArePreserved()
    {
        var spec = new AvatarSpec(SubjectKind.Space, "space-1", "Research", "🚀", "space-rocket");

        spec.Kind.ShouldBe(SubjectKind.Space);
        spec.SubjectId.ShouldBe("space-1");
        spec.DisplayName.ShouldBe("Research");
        spec.Emoji.ShouldBe("🚀");
        spec.IconKey.ShouldBe("space-rocket");
        new AvatarSpec(SubjectKind.Agent, "agent-1", "Ada", null, null).Emoji.ShouldBeNull();
        new AvatarSpec(SubjectKind.Agent, "agent-1", "Ada", null, null).IconKey.ShouldBeNull();
    }

    /// <summary>Presence is trimmed, blank presence becomes null, and a running presence maps to the success tone.</summary>
    [Fact]
    public void PresenceIsTrimmedOrNullAndMapsToAToneKey()
    {
        var running = Spec("agent-1", "Ada") with { Presence = "  running  " };
        running.Presence.ShouldBe("running");
        running.PresenceToneKey.ShouldBe("success");

        var blank = Spec("agent-1", "Ada") with { Presence = "   " };
        blank.Presence.ShouldBeNull();
        blank.PresenceToneKey.ShouldBeNull();

        Spec("agent-1", "Ada").Presence.ShouldBeNull();
        AvatarPalette.PresenceToneKeyFor("RUNNING").ShouldBe("success");
        AvatarPalette.PresenceToneKeyFor("unknown-presence").ShouldBeNull();
        AvatarPalette.PresenceToneKeyFor(null).ShouldBeNull();
    }
}
