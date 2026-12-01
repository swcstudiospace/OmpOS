namespace Autonogrammer.Presentation.Spaces;

/// <summary>
/// An immutable list of Spaces with one active selection. <see cref="Select"/>, <see cref="Create"/>,
/// <see cref="Rename"/>, <see cref="Delete"/> and <see cref="Upsert"/> return a new model (or the same model
/// when an operation names no known Space), so callers replace the model they hold. Space names are unique
/// in the list by trimmed, case-insensitive comparison.
/// </summary>
public sealed class SpaceListModel
{
    /// <summary>The longest name a Space may carry, after trimming.</summary>
    private const int MaxNameLength = 80;

    /// <summary>Creates the model, flagging the row whose identifier is <paramref name="activeId"/> as active.</summary>
    /// <param name="spaces">The Spaces to list, in display order.</param>
    /// <param name="activeId">The identifier of the active Space, or null when none is active. An unknown identifier leaves none active.</param>
    /// <exception cref="ArgumentNullException"><paramref name="spaces"/> is null.</exception>
    public SpaceListModel(IReadOnlyList<SpaceRow> spaces, string? activeId)
    {
        ArgumentNullException.ThrowIfNull(spaces);

        Spaces = [.. spaces.Select(space => space with { IsActive = activeId is not null && string.Equals(space.Id, activeId, StringComparison.Ordinal) })];
    }

    /// <summary>Gets the Spaces in display order, with the active one flagged.</summary>
    public IReadOnlyList<SpaceRow> Spaces { get; }

    /// <summary>Gets the active Space, or null when none is active.</summary>
    public SpaceRow? Active => Spaces.FirstOrDefault(space => space.IsActive);

    /// <summary>Returns a model with the named Space active, or this model when the identifier names no known Space.</summary>
    /// <param name="id">The identifier of the Space to make active.</param>
    /// <returns>The new model, or this instance for an unknown identifier.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    public SpaceListModel Select(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        return Spaces.Any(space => string.Equals(space.Id, id, StringComparison.Ordinal)) ? new SpaceListModel(Spaces, id) : this;
    }

    /// <summary>
    /// Returns a model with <paramref name="row"/> replacing the Space of the same identifier, or appended when new.
    /// The active selection is preserved: a replacement of the active Space stays active, and an upserted row never
    /// steals the selection from another Space. When none was active, a row flagged active becomes active.
    /// </summary>
    /// <param name="row">The Space row to insert or replace.</param>
    /// <returns>The new model.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
    public SpaceListModel Upsert(SpaceRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        var activeId = Active?.Id ?? (row.IsActive ? row.Id : null);
        var spaces = new List<SpaceRow>(Spaces);
        var index = spaces.FindIndex(space => string.Equals(space.Id, row.Id, StringComparison.Ordinal));
        if (index >= 0)
        {
            spaces[index] = row;
        }
        else
        {
            spaces.Add(row);
        }

        return new SpaceListModel(spaces, activeId);
    }

    /// <summary>
    /// Returns a model with <paramref name="row"/> appended. Unlike <see cref="Upsert"/>, creating rejects a
    /// row whose identifier or trimmed name is already used by a Space in the list. The name is trimmed before
    /// it is stored. The active selection is preserved; when none was active, a row flagged active becomes active.
    /// </summary>
    /// <param name="row">The Space row to append.</param>
    /// <returns>The new model.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="row"/> reuses an identifier, its trimmed name is empty or too long, or another Space already
    /// uses its trimmed name (case-insensitive).
    /// </exception>
    public SpaceListModel Create(SpaceRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (Spaces.Any(space => string.Equals(space.Id, row.Id, StringComparison.Ordinal)))
        {
            throw new ArgumentException($"Duplicate space identifier '{row.Id}': a space with that identifier already exists.", nameof(row));
        }

        var name = ValidateName(row.Name, nameof(row));
        if (Spaces.Any(space => string.Equals(space.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"Duplicate space name '{name}': another space already uses that name.", nameof(row));
        }

        var created = row with { Name = name };
        var activeId = Active?.Id ?? (created.IsActive ? created.Id : null);
        return new SpaceListModel([.. Spaces, created], activeId);
    }

    /// <summary>
    /// Returns a model with the named Space renamed to the trimmed <paramref name="name"/>, or this model when
    /// the identifier names no known Space. Renaming a Space to its own name (in any casing) is allowed.
    /// </summary>
    /// <param name="id">The identifier of the Space to rename.</param>
    /// <param name="name">The new name; it is trimmed and must then be 1 to 80 characters.</param>
    /// <returns>The new model, or this instance for an unknown identifier.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> or <paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The trimmed name is empty or too long, or another Space already uses it (case-insensitive).
    /// </exception>
    public SpaceListModel Rename(string id, string name)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(name);

        var index = Spaces.ToList().FindIndex(space => string.Equals(space.Id, id, StringComparison.Ordinal));
        if (index < 0)
        {
            return this;
        }

        var trimmed = ValidateName(name, nameof(name));
        if (Spaces.Any(space => !string.Equals(space.Id, id, StringComparison.Ordinal) && string.Equals(space.Name?.Trim(), trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"Duplicate space name '{trimmed}': another space already uses that name.", nameof(name));
        }

        var spaces = new List<SpaceRow>(Spaces);
        spaces[index] = spaces[index] with { Name = trimmed };
        return new SpaceListModel(spaces, Active?.Id);
    }

    /// <summary>
    /// Returns a model without the named Space, or this model when the identifier names no known Space.
    /// Deleting the active Space makes the first remaining Space active, or none when no Space remains;
    /// deleting any other Space keeps the active selection.
    /// </summary>
    /// <param name="id">The identifier of the Space to delete.</param>
    /// <returns>The new model, or this instance for an unknown identifier.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    public SpaceListModel Delete(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        if (!Spaces.Any(space => string.Equals(space.Id, id, StringComparison.Ordinal)))
        {
            return this;
        }

        var wasActive = string.Equals(Active?.Id, id, StringComparison.Ordinal);
        var spaces = Spaces.Where(space => !string.Equals(space.Id, id, StringComparison.Ordinal)).ToList();
        var activeId = wasActive ? spaces.FirstOrDefault()?.Id : Active?.Id;
        return new SpaceListModel(spaces, activeId);
    }

    private static string ValidateName(string name, string paramName)
    {
        ArgumentNullException.ThrowIfNull(name, paramName);

        var trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("Space name must not be empty.", paramName);
        }

        if (trimmed.Length > MaxNameLength)
        {
            throw new ArgumentException($"Space name must be at most {MaxNameLength} characters.", paramName);
        }

        return trimmed;
    }
}
