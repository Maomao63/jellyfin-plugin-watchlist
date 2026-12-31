using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.Watchlist.Data;

/// <summary>
/// Watchlist of one user.
/// </summary>
public class UserWatchlist
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("categories")]
    public List<Category> Categories { get; set; } = new();

    /// <summary>
    /// Gets or sets what other plugins put into this list. Missing while no plugin does.
    /// </summary>
    [JsonPropertyName("sources")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CategorySource>? Sources { get; set; }
}

/// <summary>
/// Remembers what one source (another plugin) added, so nothing of the user is ever touched.
/// </summary>
public class CategorySource
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("categoryId")]
    public Guid CategoryId { get; set; }

    /// <summary>Gets or sets the items this source added and still wants.</summary>
    [JsonPropertyName("added")]
    public List<Guid> Added { get; set; } = new();

    /// <summary>Gets or sets the items the user took out; they never come back on their own.</summary>
    [JsonPropertyName("dismissed")]
    public List<Guid> Dismissed { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether the user deleted the category.</summary>
    [JsonPropertyName("deleted")]
    public bool Deleted { get; set; }
}

/// <summary>
/// A category created by the user.
/// </summary>
public class Category
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether this is the built-in "Watch later" category.
    /// It always exists and cannot be renamed or deleted.
    /// </summary>
    [JsonPropertyName("isDefault")]
    public bool IsDefault { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonPropertyName("items")]
    public List<Entry> Items { get; set; } = new();
}

/// <summary>
/// A bookmarked Jellyfin item (movie, series, season, episode ...).
/// </summary>
public class Entry
{
    [JsonPropertyName("itemId")]
    public Guid ItemId { get; set; }

    [JsonPropertyName("addedAt")]
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}

public class NameRequest
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public class OrderRequest
{
    [JsonPropertyName("ids")]
    public List<Guid> Ids { get; set; } = new();
}

public class SetItemRequest
{
    [JsonPropertyName("categoryIds")]
    public List<Guid> CategoryIds { get; set; } = new();
}

public class ChangeItemsRequest
{
    [JsonPropertyName("add")]
    public List<Guid> Add { get; set; } = new();

    [JsonPropertyName("remove")]
    public List<Guid> Remove { get; set; } = new();
}
