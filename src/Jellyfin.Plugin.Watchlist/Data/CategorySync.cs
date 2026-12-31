using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.Watchlist.Data;

public class CategorySyncRequest
{
    [JsonPropertyName("userId")]
    public Guid UserId { get; set; }

    [JsonPropertyName("source")]
    public string Source { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("itemIds")]
    public List<Guid> ItemIds { get; set; } = new();
}

public class CategorySyncResult
{
    public const string Ok = "ok";
    public const string NameTaken = "nameTaken";
    public const string Deleted = "deleted";
    public const string Error = "error";

    [JsonPropertyName("status")]
    public string Status { get; set; } = Ok;

    [JsonPropertyName("added")]
    public int Added { get; set; }

    [JsonPropertyName("removed")]
    public int Removed { get; set; }

    [JsonPropertyName("dismissed")]
    public List<Guid> Dismissed { get; set; } = new();

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// Keeps one category in step with a list of items another plugin provides.
/// </summary>
public static class CategorySync
{
    public static CategorySyncResult Apply(UserWatchlist list, CategorySyncRequest request)
    {
        var wanted = request.ItemIds.Distinct().ToList();
        var source = list.Sources?.FirstOrDefault(s => s.Key == request.Source);
        Category? category;
        if (source is null)
        {
            if (wanted.Count == 0)
            {
                return new CategorySyncResult();
            }

            if (list.Categories.Any(c => string.Equals(c.Name, request.Name, StringComparison.OrdinalIgnoreCase)))
            {
                return new CategorySyncResult
                {
                    Status = CategorySyncResult.NameTaken,
                    Message = "The user already has a category with this name."
                };
            }

            category = new Category { Name = request.Name };
            list.Categories.Add(category);
            source = new CategorySource { Key = request.Source, CategoryId = category.Id };
            (list.Sources ??= new List<CategorySource>()).Add(source);
        }
        else
        {
            category = source.Deleted ? null : list.Categories.FirstOrDefault(c => c.Id == source.CategoryId);
        }

        if (category is null)
        {
            source.Deleted = true;
            return new CategorySyncResult
            {
                Status = CategorySyncResult.Deleted,
                Dismissed = source.Dismissed.ToList(),
                Message = "The user deleted this category."
            };
        }

        // Whatever we added and is gone now was taken out by the user.
        var present = category.Items.Select(i => i.ItemId).ToHashSet();
        foreach (var gone in source.Added.Where(id => !present.Contains(id)).ToList())
        {
            source.Added.Remove(gone);
            source.Dismissed.Add(gone);
        }

        var result = new CategorySyncResult();
        foreach (var id in source.Added.Where(id => !wanted.Contains(id)).ToList())
        {
            category.Items.RemoveAll(i => i.ItemId == id);
            source.Added.Remove(id);
            result.Removed++;
        }

        foreach (var id in wanted.Where(id => !present.Contains(id) && !source.Dismissed.Contains(id)))
        {
            category.Items.Add(new Entry { ItemId = id });
            source.Added.Add(id);
            result.Added++;
        }

        result.Dismissed = source.Dismissed.ToList();
        return result;
    }
}
