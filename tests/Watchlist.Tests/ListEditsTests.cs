using Jellyfin.Plugin.Watchlist.Data;
using Xunit;

namespace Watchlist.Tests;

public class ListEditsTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();

    private readonly Category _default = new() { Name = "Watch later", IsDefault = true };
    private readonly Category _own = new() { Name = "p1" };
    private readonly UserWatchlist _list;

    public ListEditsTests() => _list = new UserWatchlist { Categories = { _default, _own } };

    private static IEnumerable<Guid> Ids(Category category) => category.Items.Select(i => i.ItemId);

    [Fact]
    public void Create_adds_a_category()
    {
        var (created, duplicate) = ListEdits.Create(_list, "New");

        Assert.False(duplicate);
        Assert.Same(created, _list.Categories[^1]);
        Assert.Equal("New", created!.Name);
    }

    [Fact]
    public void Create_ignores_case_when_looking_for_duplicates()
    {
        var (created, duplicate) = ListEdits.Create(_list, "P1");

        Assert.True(duplicate);
        Assert.Null(created);
        Assert.Equal(2, _list.Categories.Count);
    }

    [Fact]
    public void Change_adds_once()
    {
        Assert.Equal(204, ListEdits.Change(_list, _own.Id, [A, A, B], []));
        var addedAt = _own.Items[0].AddedAt;
        Assert.Equal(204, ListEdits.Change(_list, _own.Id, [A], []));

        Assert.Equal([A, B], Ids(_own));
        Assert.Equal(addedAt, _own.Items[0].AddedAt);
        Assert.Empty(_default.Items);
    }

    [Fact]
    public void Change_removes()
    {
        ListEdits.Change(_list, _own.Id, [A, B], []);
        ListEdits.Change(_list, _default.Id, [A], []);

        Assert.Equal(204, ListEdits.Change(_list, _own.Id, [], [A, Guid.NewGuid()]));

        Assert.Equal([B], Ids(_own));
        Assert.Equal([A], Ids(_default));
    }

    [Fact]
    public void Rename_and_delete_work()
    {
        Assert.Equal(204, ListEdits.Rename(_list, _own.Id, "P1"));
        Assert.Equal("P1", _own.Name);
        Assert.Equal(204, ListEdits.Delete(_list, _own.Id));
        Assert.Equal([_default], _list.Categories);
    }

    [Fact]
    public void Default_cannot_be_renamed_or_deleted()
    {
        Assert.Equal(400, ListEdits.Rename(_list, _default.Id, "Other"));
        Assert.Equal(400, ListEdits.Delete(_list, _default.Id));
        Assert.Equal("Watch later", _default.Name);
        Assert.Contains(_default, _list.Categories);
    }

    [Fact]
    public void Unknown_category_is_404()
    {
        var unknown = Guid.NewGuid();

        Assert.Equal(404, ListEdits.Rename(_list, unknown, "Other"));
        Assert.Equal(404, ListEdits.Delete(_list, unknown));
        Assert.Equal(404, ListEdits.Change(_list, unknown, [A], []));
    }

    [Fact]
    public void Rename_to_existing_name_is_409()
    {
        Assert.Equal(409, ListEdits.Rename(_list, _own.Id, "watch LATER"));
        Assert.Equal("p1", _own.Name);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  p2 ", "p2")]
    public void CleanName_trims_and_rejects_empty(string? name, string? expected)
        => Assert.Equal(expected, ListEdits.CleanName(name));

    [Fact]
    public void CleanName_rejects_long_names()
    {
        Assert.NotNull(ListEdits.CleanName(new string('x', 60)));
        Assert.Null(ListEdits.CleanName(new string('x', 61)));
    }

    [Fact]
    public void Removed_finish_title_stays_out()
    {
        var request = new CategorySyncRequest { Source = "finish", Name = "Herbst 2026-Finish", ItemIds = [A, B] };
        CategorySync.Apply(_list, request);
        var finish = _list.Categories.Single(c => c.Name == "Herbst 2026-Finish");

        ListEdits.Change(_list, finish.Id, [], [A]);
        var result = CategorySync.Apply(_list, request);

        Assert.Equal([B], Ids(finish));
        Assert.Equal([A], result.Dismissed);
    }
}
