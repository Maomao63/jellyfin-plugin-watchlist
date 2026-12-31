using System.Text.Json;
using Jellyfin.Plugin.Watchlist.Data;

namespace Jellyfin.Plugin.Watchlist;

/// <summary>
/// Entry point for other plugins on the same server, called via reflection.
/// Everything is exchanged as JSON because plugins do not share types.
/// </summary>
public static class PluginInterface
{
    internal static WatchlistStore? Store { get; set; }

    /// <summary>
    /// Keeps one category of a user in step with a list of items. See README, "For developers".
    /// </summary>
    /// <param name="json">A serialized <see cref="CategorySyncRequest"/>.</param>
    /// <returns>A serialized <see cref="CategorySyncResult"/>; never throws.</returns>
    public static async Task<string> SyncCategory(string json)
    {
        CategorySyncResult result;
        try
        {
            result = await SyncAsync(json).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The caller cannot reference our exception types.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            result = Error(ex.Message);
        }

        return JsonSerializer.Serialize(result);
    }

    private static async Task<CategorySyncResult> SyncAsync(string json)
    {
        if (Store is not { } store)
        {
            return Error("The watchlist is not ready yet.");
        }

        var request = JsonSerializer.Deserialize<CategorySyncRequest>(json);
        if (request is null || request.UserId == Guid.Empty || string.IsNullOrWhiteSpace(request.Source) || request.ItemIds is null)
        {
            return Error("userId, source or itemIds is missing.");
        }

        request.Name = request.Name?.Trim() ?? string.Empty;
        if (request.Name.Length is 0 or > WatchlistStore.MaxNameLength)
        {
            return Error("Name is missing or too long.");
        }

        return await store.UpdateAsync(request.UserId, list => CategorySync.Apply(list, request)).ConfigureAwait(false);
    }

    private static CategorySyncResult Error(string message)
        => new() { Status = CategorySyncResult.Error, Message = message };
}
