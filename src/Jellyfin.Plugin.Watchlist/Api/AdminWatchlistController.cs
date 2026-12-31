using Jellyfin.Plugin.Watchlist.Data;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Watchlist.Api;

/// <summary>
/// Lets administrators and API keys read and edit the list of a given user, for example to keep it in sync
/// with another server.
/// </summary>
[ApiController]
[Route("Watchlist/Users/{userId}")]
[Authorize(Policy = "RequiresElevation")]
public class AdminWatchlistController : ControllerBase
{
    private readonly WatchlistStore _store;
    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;

    public AdminWatchlistController(WatchlistStore store, ILibraryManager libraryManager, IUserManager userManager)
    {
        _store = store;
        _libraryManager = libraryManager;
        _userManager = userManager;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserWatchlist>> Get([FromRoute] Guid userId)
        => UserExists(userId) ? await _store.GetAsync(userId).ConfigureAwait(false) : NotFound("User not found.");

    [HttpPost("Categories")]
    public async Task<ActionResult<Category>> CreateCategory([FromRoute] Guid userId, [FromBody] NameRequest request)
    {
        if (!UserExists(userId))
        {
            return NotFound("User not found.");
        }

        if (ListEdits.CleanName(request.Name) is not { } name)
        {
            return BadRequest("Name is missing or too long.");
        }

        var (created, duplicate) = await _store.UpdateAsync(userId, list => ListEdits.Create(list, name)).ConfigureAwait(false);
        return duplicate ? Conflict("A category with this name already exists.") : created!;
    }

    [HttpPost("Categories/{categoryId}/Rename")]
    public async Task<ActionResult> RenameCategory([FromRoute] Guid userId, [FromRoute] Guid categoryId, [FromBody] NameRequest request)
    {
        if (!UserExists(userId))
        {
            return NotFound("User not found.");
        }

        if (ListEdits.CleanName(request.Name) is not { } name)
        {
            return BadRequest("Name is missing or too long.");
        }

        return StatusCode(await _store.UpdateAsync(userId, list => ListEdits.Rename(list, categoryId, name)).ConfigureAwait(false));
    }

    [HttpDelete("Categories/{categoryId}")]
    public async Task<ActionResult> DeleteCategory([FromRoute] Guid userId, [FromRoute] Guid categoryId)
        => UserExists(userId)
            ? StatusCode(await _store.UpdateAsync(userId, list => ListEdits.Delete(list, categoryId)).ConfigureAwait(false))
            : NotFound("User not found.");

    /// <summary>
    /// Adds and removes items of one category. If an item to add does not exist, nothing is changed.
    /// </summary>
    [HttpPost("Categories/{categoryId}/Items")]
    public async Task<ActionResult> ChangeItems([FromRoute] Guid userId, [FromRoute] Guid categoryId, [FromBody] ChangeItemsRequest request)
    {
        if (!UserExists(userId))
        {
            return NotFound("User not found.");
        }

        if (request.Add.Any(id => _libraryManager.GetItemById(id) is null))
        {
            return NotFound("Item not found.");
        }

        return StatusCode(await _store.UpdateAsync(userId, list => ListEdits.Change(list, categoryId, request.Add, request.Remove)).ConfigureAwait(false));
    }

    private bool UserExists(Guid userId) => userId != Guid.Empty && _userManager.GetUserById(userId) is not null;
}
