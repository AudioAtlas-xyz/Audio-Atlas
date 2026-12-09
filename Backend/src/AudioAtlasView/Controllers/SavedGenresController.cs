using System.Security.Claims;
using AudioAtlasApplication.DTOs.Saved;
using AudioAtlasApplication.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AudioAtlasView.Controllers;

/// <summary>
/// "Saved" genres. The signed-in endpoints read and write the user's own saves
/// only; the two public lookups serve visitors whose saves live in their browser.
/// </summary>
[ApiController]
[Route("api/saved-genres")]
public class SavedGenresController : ControllerBase
{
    private readonly ISavedGenreService _saved;

    public SavedGenresController(ISavedGenreService saved)
    {
        _saved = saved;
    }

    [Authorize]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SavedGenreDTO>>> GetMine(CancellationToken ct)
    {
        if (CurrentUserId() is not Guid userId) return Unauthorized();
        return Ok(await _saved.GetSavedAsync(userId, ct));
    }

    [Authorize]
    [HttpPut("{genreId:guid}")]
    public async Task<IActionResult> Save(Guid genreId, CancellationToken ct)
    {
        if (CurrentUserId() is not Guid userId) return Unauthorized();
        return await _saved.SaveAsync(userId, genreId, ct) ? NoContent() : NotFound();
    }

    [Authorize]
    [HttpDelete("{genreId:guid}")]
    public async Task<IActionResult> Remove(Guid genreId, CancellationToken ct)
    {
        if (CurrentUserId() is not Guid userId) return Unauthorized();
        await _saved.RemoveAsync(userId, genreId, ct);
        return NoContent();
    }

    /// <summary>Moves saves made in the browser before signing in into the account.</summary>
    [Authorize]
    [HttpPost("merge")]
    public async Task<ActionResult<MergeSavedGenresResultDTO>> Merge([FromBody] MergeSavedGenresRequestDTO request, CancellationToken ct)
    {
        if (CurrentUserId() is not Guid userId) return Unauthorized();
        if (request.Saves.Count > ISavedGenreService.MaxIdsPerRequest)
            return BadRequest($"At most {ISavedGenreService.MaxIdsPerRequest} saves per request.");
        return Ok(await _saved.MergeAsync(userId, request.Saves, ct));
    }

    /// <summary>Display data for genres saved in a browser: <c>?ids=guid,guid</c>.</summary>
    [AllowAnonymous]
    [HttpGet("lookup")]
    public async Task<ActionResult<IReadOnlyList<SavedGenreDTO>>> Lookup([FromQuery] string? ids, CancellationToken ct)
    {
        var parsed = SplitList(ids).Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToList();
        if (parsed.Count > ISavedGenreService.MaxIdsPerRequest)
            return BadRequest($"At most {ISavedGenreService.MaxIdsPerRequest} ids per request.");
        return Ok(await _saved.LookupAsync(parsed, ct));
    }

    /// <summary>Genres added since a time in the given countries: <c>?countries=GHA,BRA&amp;since=2026-12-01T00:00:00Z</c>.</summary>
    [AllowAnonymous]
    [HttpGet("new")]
    public async Task<ActionResult<IReadOnlyList<SavedGenreDTO>>> NewSince([FromQuery] string? countries, [FromQuery] DateTime? since, CancellationToken ct)
    {
        if (since == null) return BadRequest("since is required.");
        return Ok(await _saved.GetNewSinceAsync(SplitList(countries), since.Value, 12, ct));
    }

    private Guid? CurrentUserId() =>
        Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

    private static IEnumerable<string> SplitList(string? value) =>
        (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
