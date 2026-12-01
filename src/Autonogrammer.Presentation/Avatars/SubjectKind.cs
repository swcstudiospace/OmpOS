namespace Autonogrammer.Presentation.Avatars;

/// <summary>The kind of subject an <see cref="AvatarSpec"/> represents.</summary>
public enum SubjectKind
{
    /// <summary>A human user.</summary>
    User,

    /// <summary>An automated agent.</summary>
    Agent,

    /// <summary>A space: an identity and context container.</summary>
    Space,
}
