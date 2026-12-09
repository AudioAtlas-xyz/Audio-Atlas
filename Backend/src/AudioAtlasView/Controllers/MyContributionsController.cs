using System.Security.Claims;
using AudioAtlasApplication.DTOs;
using AudioAtlasApplication.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AudioAtlasView.Controllers;

/// <summary>The signed-in user's own submissions, for the Contributions tab.</summary>
[ApiController]
[Route("api/user/contributions")]
public class MyContributionsController : ControllerBase
{
    private readonly IMyContributionsService _contributions;

    public MyContributionsController(IMyContributionsService contributions)
    {
        _contributions = contributions;
    }

    [Authorize]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MyContributionDTO>>> GetMine(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)) return Unauthorized();
        return Ok(await _contributions.GetMineAsync(userId, ct));
    }
}
