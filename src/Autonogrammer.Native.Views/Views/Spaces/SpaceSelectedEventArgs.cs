namespace Autonogrammer.Native.Views.Spaces;

/// <summary>The arguments of <see cref="SpaceSwitcherView.SpaceSelected"/>: the Space the selection is about.</summary>
internal sealed class SpaceSelectedEventArgs : EventArgs
{
    /// <summary>Creates the arguments for one Space.</summary>
    /// <param name="spaceId">The identifier of the Space.</param>
    /// <exception cref="ArgumentNullException"><paramref name="spaceId"/> is null.</exception>
    public SpaceSelectedEventArgs(string spaceId)
    {
        ArgumentNullException.ThrowIfNull(spaceId);

        SpaceId = spaceId;
    }

    /// <summary>Gets the identifier of the Space.</summary>
    public string SpaceId { get; }
}
