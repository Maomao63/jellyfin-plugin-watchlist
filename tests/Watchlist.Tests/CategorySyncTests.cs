using System.Text.Json;
using Jellyfin.Plugin.Watchlist.Data;
using Xunit;

namespace Watchlist.Tests;

public class CategorySyncTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();

    private readonly UserWatchlist _list = new()
    {
        Categories = { new Category { Name = "Watch later", IsDefault = true } }
    };

    private CategorySyncResult Sync(params Guid[] ids) => SyncAs("src:1", "Auto", ids);

    private CategorySyncResult SyncAs(string source, string name, params Guid[] ids)
        => CategorySync.Apply(_list, new CategorySyncRequest { Source = source, Name = name, ItemIds = ids.ToList() });

    private Category? Find(string name) => _list.Categories.FirstOrDefault(c => c.Name == name);

    private HashSet<Guid> Items(string name = "Auto") => Find(name)!.Items.Select(i => i.ItemId).ToHashSet();

    [Fact]
    public void Creates_category_and_adds_items()
    {
        var result = Sync(A, B);

        Assert.Equal("ok", result.Status);
        Assert.Equal(2, result.Added);
        Assert.Equal([A, B], Items());
    }

    [Fact]
    public void Empty_request_creates_no_category()
    {
        var result = Sync();

        Assert.Equal("ok", result.Status);
        Assert.Single(_list.Categories);
    }

    [Fact]
    public void Second_run_changes_nothing()
    {
        Sync(A, B);
        var result = Sync(A, B, B);

        Assert.Equal((0, 0), (result.Added, result.Removed));
        Assert.Equal(2, Find("Auto")!.Items.Count);
    }

    [Fact]
    public void Removes_only_its_own_items()
    {
        Sync(A, B);
        Find("Auto")!.Items.Add(new Entry { ItemId = C });

        var result = Sync(A);

        Assert.Equal(1, result.Removed);
        Assert.Equal([A, C], Items());
    }

    [Fact]
    public void Item_already_added_by_user_is_not_owned()
    {
        Sync(B);
        Find("Auto")!.Items.Add(new Entry { ItemId = A });

        Sync(A, B);
        Sync();

        Assert.Equal([A], Items());
    }

    [Fact]
    public void User_removed_item_stays_out()
    {
        Sync(A, B);
        Find("Auto")!.Items.RemoveAll(i => i.ItemId == A);

        var result = Sync(A, B);
        Assert.Equal([A], result.Dismissed);
        Assert.Equal([B], Items());

        Assert.Equal([A], Sync(A, B).Dismissed);
        Assert.Equal([B], Items());
    }

    [Fact]
    public void Withdrawn_item_comes_back()
    {
        Sync(A, B);
        Sync(A);
        var result = Sync(A, B);

        Assert.Equal([A, B], Items());
        Assert.Empty(result.Dismissed);
    }

    [Fact]
    public void Deleted_category_is_not_recreated()
    {
        Sync(A);
        _list.Categories.Remove(Find("Auto")!);

        Assert.Equal("deleted", Sync(A).Status);
        Assert.Equal("deleted", Sync(A, B).Status);
        Assert.Null(Find("Auto"));
    }

    [Fact]
    public void Renamed_category_is_found_by_source()
    {
        Sync(A);
        Find("Auto")!.Name = "X";

        Sync(A, B);

        Assert.Equal([A, B], Items("X"));
        Assert.Null(Find("Auto"));
    }

    [Fact]
    public void Own_category_with_same_name_is_untouched()
    {
        _list.Categories.Add(new Category { Name = "auto", Items = { new Entry { ItemId = C } } });

        var result = Sync(A);

        Assert.Equal("nameTaken", result.Status);
        Assert.Equal([C], Items("auto"));
        Assert.True(_list.Sources is null or { Count: 0 });
    }

    [Fact]
    public void Two_sources_do_not_interfere()
    {
        SyncAs("src:1", "One", A, B);
        SyncAs("src:2", "Two", B, C);
        SyncAs("src:1", "One", A);

        Assert.Equal([A], Items("One"));
        Assert.Equal([B, C], Items("Two"));
    }

    [Fact]
    public void Old_file_loads_and_saves_without_sources()
    {
        const string Old = """{"version":1,"categories":[{"id":"7f2c1c55-0000-0000-0000-000000000001","name":"Mine","isDefault":false,"createdAt":"2026-01-01T00:00:00Z","items":[]}]}""";

        var list = JsonSerializer.Deserialize<UserWatchlist>(Old)!;
        var saved = JsonSerializer.Serialize(list);

        Assert.Equal("Mine", list.Categories[0].Name);
        Assert.DoesNotContain("sources", saved);
    }

    [Fact]
    public void Sources_survive_saving()
    {
        Sync(A, B);
        Find("Auto")!.Items.RemoveAll(i => i.ItemId == A);
        var copy = JsonSerializer.Deserialize<UserWatchlist>(JsonSerializer.Serialize(_list))!;

        var result = CategorySync.Apply(copy, new CategorySyncRequest { Source = "src:1", Name = "Auto", ItemIds = [A, B] });

        Assert.Equal([A], result.Dismissed);
    }
}
