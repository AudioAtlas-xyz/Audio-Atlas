using AudioAtlasApplication.DTOs;

namespace AudioAtlasApplication.Services;

/// <summary>A signed-in user's own submissions and what became of them.</summary>
public interface IMyContributionsService
{
    /// <summary>All of the user's submissions, newest first. Only ever the caller's own.</summary>
    Task<IReadOnlyList<MyContributionDTO>> GetMineAsync(Guid userId, CancellationToken ct = default);
}
