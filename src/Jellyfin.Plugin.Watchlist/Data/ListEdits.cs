namespace Jellyfin.Plugin.Watchlist.Data;

/// <summary>
/// Changes to one list, shared by the user's own endpoints and the admin endpoints.
/// Methods that return an int return the HTTP status of the change.
/// </summary>
public static class ListEdits
{
    public const int MaxNameLength = 60;

    private const int Done = 204;
    private const int NotAllowed = 400;
    private const int NotFound = 404;
    private const int NameTaken = 409;

    /// <summary>Trims a category name. Returns null if it is empty or too long.</summary>
    public static string? CleanName(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxNameLength ? null : trimmed;
    }

    public static (Category? Created, bool Duplicate) Create(UserWatchlist list, string name)
    {
        if (HasName(list, name, null))
        {
            return (null, true);
        }

        var created = new Category { Name = name };
        list.Categories.Add(created);
        return (created, false);
    }

    public static int Rename(UserWatchlist list, Guid categoryId, string name)
    {
        var category = Find(list, categoryId);
        if (category is null)
        {
            return NotFound;
        }

        if (category.IsDefault)
        {
            return NotAllowed;
        }

        if (HasName(list, name, categoryId))
        {
            return NameTaken;
        }

        category.Name = name;
        return Done;
    }

    public static int Delete(UserWatchlist list, Guid categoryId)
    {
        var category = Find(list, categoryId);
        if (category is null)
        {
            return NotFound;
        }

        if (category.IsDefault)
        {
            return NotAllowed;
        }

        list.Categories.Remove(category);
        return Done;
    }

    /// <summary>
    /// Adds and removes items of one category. Items already there keep their date.
    /// </summary>
    public static int Change(UserWatchlist list, Guid categoryId, IReadOnlyCollection<Guid> add, IReadOnlyCollection<Guid> remove)
    {
        var category = Find(list, categoryId);
        if (category is null)
        {
            return NotFound;
        }

        category.Items.RemoveAll(i => remove.Contains(i.ItemId));
        var present = category.Items.Select(i => i.ItemId).ToHashSet();
        category.Items.AddRange(add.Where(present.Add).Select(id => new Entry { ItemId = id }));
        return Done;
    }

    private static Category? Find(UserWatchlist list, Guid categoryId)
        => list.Categories.FirstOrDefault(c => c.Id == categoryId);

    private static bool HasName(UserWatchlist list, string name, Guid? except)
        => list.Categories.Any(c => c.Id != except && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
}
