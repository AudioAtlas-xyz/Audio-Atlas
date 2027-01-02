using System.Security.Claims;
using AudioAtlasApplication;
using AudioAtlasApplication.DTOs;
using AudioAtlasApplication.Services;
using AudioAtlasDomain.Enums;
using AudioAtlasInfrastructure.Database;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AudioAtlasView.Controllers;

/// <summary>
/// The content team's only way in: propose new genres and edits for a curator
/// to review, and read back how earlier proposals were decided. Nothing here
/// can approve, reject or publish.
/// </summary>
[ApiController]
[Route("api/agent/submissions")]
[Authorize(AuthenticationSchemes = ContentAgent.Scheme)]
public class AgentSubmissionsController : ControllerBase
{
    private readonly ISubmissionService _submissions;
    private readonly IMyContributionsService _contributions;
    private readonly AppDbContext _db;

    public AgentSubmissionsController(
        ISubmissionService submissions,
        IMyContributionsService contributions,
        AppDbContext db)
    {
        _submissions = submissions;
        _contributions = contributions;
        _db = db;
    }

    /// <summary>
    /// The agent's own history with review outcomes, plus the names and target
    /// genres anyone already has awaiting review, so nothing is proposed twice.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        if (GetAccountId() is not { } accountId) return Unauthorized();

        var open = await OpenSubmissions()
            .Select(s => new
            {
                s.NewGenreName,
                s.TargetGenreId,
                Similar = s.SimilarGenres.Select(g => g.Id).ToList(),
                Sub = s.SubGenres.Select(g => g.Id).ToList(),
                Parent = s.PredecessorGenres.Select(g => g.Id).ToList()
            })
            .ToListAsync(ct);

        return Ok(new
        {
            remainingToday = Math.Max(0, ContentAgent.DailyLimit - await CountTodayAsync(accountId, ct)),
            openNewGenreNames = open.Where(s => s.TargetGenreId == null).Select(s => s.NewGenreName),
            openTargetGenreIds = open.Where(s => s.TargetGenreId != null).Select(s => s.TargetGenreId),
            // Approving an edit replaces each relation list it carries, so two open
            // entries that touch the same link would undo one another.
            openRelations = open
                .Select(s => new { s.TargetGenreId, LinkedGenreIds = s.Similar.Concat(s.Sub).Concat(s.Parent).Distinct().ToList() })
                .Where(s => s.LinkedGenreIds.Count > 0),
            submissions = await _contributions.GetMineAsync(accountId, ct)
        });
    }

    [HttpPost]
    public async Task<IActionResult> Propose([FromBody] CreateSubmissionRequest request, CancellationToken ct)
    {
        if (GetAccountId() is not { } accountId) return Unauthorized();

        var name = request.NewGenreName?.Trim() ?? string.Empty;
        if (await _db.Genres.AnyAsync(g => g.Name == name, ct))
            return Conflict(new { message = "A genre with this name already exists." });
        if (await OpenSubmissions().AnyAsync(s => s.TargetGenreId == null && s.NewGenreName == name, ct))
            return Conflict(new { message = "This genre is already awaiting review." });

        return await SubmitAsync(accountId, () => _submissions.createSubmissionAsync(accountId, request, ct), ct);
    }

    [HttpPost("suggest/{genreId:guid}")]
    public async Task<IActionResult> SuggestEdit(Guid genreId, [FromBody] SuggestEditRequest request, CancellationToken ct)
    {
        if (GetAccountId() is not { } accountId) return Unauthorized();

        if (await OpenSubmissions().AnyAsync(s => s.TargetGenreId == genreId, ct))
            return Conflict(new { message = "An edit to this genre is already awaiting review." });

        return await SubmitAsync(accountId, () => _submissions.suggestEditAsync(accountId, genreId, request, ct), ct);
    }

    private async Task<IActionResult> SubmitAsync(Guid accountId, Func<Task<Guid>> submit, CancellationToken ct)
    {
        if (await CountTodayAsync(accountId, ct) >= ContentAgent.DailyLimit)
            return StatusCode(StatusCodes.Status429TooManyRequests, new { message = "Daily submission limit reached." });

        try
        {
            return StatusCode(StatusCodes.Status201Created, new CreateSubmissionResponse { Id = await submit() });
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    private IQueryable<AudioAtlasDomain.Submissions.Submission> OpenSubmissions() =>
        _db.Submissions.AsNoTracking().Where(s =>
            s.Status == SubmissionStatus.Pending || s.Status == SubmissionStatus.OnHoldSensitivity);

    private Task<int> CountTodayAsync(Guid accountId, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddHours(-24);
        return _db.Submissions.CountAsync(s => s.AccountId == accountId && s.SubmittedAt > since, ct);
    }

    private Guid? GetAccountId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
