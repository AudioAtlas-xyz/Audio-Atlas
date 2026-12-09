using AudioAtlasApplication.DTOs;
using AudioAtlasApplication.Services;
using AudioAtlasDomain.Enums;
using AudioAtlasInfrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace AudioAtlasInfrastructure.Services;

/// <inheritdoc />
public class MyContributionsService : IMyContributionsService
{
    private readonly AppDbContext _db;

    public MyContributionsService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<MyContributionDTO>> GetMineAsync(Guid userId, CancellationToken ct = default)
    {
        // IgnoreQueryFilters: an edit to a genre that was later archived is still
        // the user's contribution, and should still be listed (without a link).
        var rows = await _db.Submissions
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(s => s.AccountId == userId)
            .OrderByDescending(s => s.SubmittedAt)
            .Select(s => new
            {
                s.Id,
                s.NewGenreName,
                s.TargetGenreId,
                TargetName = s.TargetGenre != null ? s.TargetGenre.Name : null,
                TargetArchived = s.TargetGenre != null && s.TargetGenre.IsArchived,
                s.Status,
                s.SubmittedAt,
                s.ReviewedAt,
                Reason = s.RejectionReason != null ? s.RejectionReason.Label : null,
                Guideline = s.RejectionReason != null ? s.RejectionReason.GuidelineRef : null,
                Note = s.RejectedSubmission != null ? s.RejectedSubmission.Description : null,
                Countries = s.Countries.OrderBy(c => c.Name).Select(c => c.Name).ToList()
            })
            .ToListAsync(ct);

        // An approved proposal created a genre with this user as author and the
        // proposed name. If a curator has since renamed or archived it, there is
        // no page to link to, so the link is left out rather than guessed.
        var proposedNames = rows
            .Where(r => r.Status == SubmissionStatus.Approved && r.TargetGenreId == null && r.NewGenreName != null)
            .Select(r => r.NewGenreName!)
            .ToList();
        var liveAuthored = proposedNames.Count == 0
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : (await _db.Genres
                .AsNoTracking()
                .Where(g => g.AuthorId == userId && proposedNames.Contains(g.Name))
                .Select(g => g.Name)
                .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return rows.Select(r =>
        {
            var isEdit = r.TargetGenreId != null;
            string? live = null;
            if (r.Status == SubmissionStatus.Approved)
            {
                if (isEdit) live = r.TargetArchived ? null : r.TargetName;
                else if (r.NewGenreName != null && liveAuthored.Contains(r.NewGenreName)) live = liveAuthored.First(n => string.Equals(n, r.NewGenreName, StringComparison.OrdinalIgnoreCase));
            }

            var rejected = r.Status == SubmissionStatus.Rejected;
            return new MyContributionDTO
            {
                Id = r.Id,
                Kind = isEdit ? "edit" : "new",
                Name = (isEdit ? r.TargetName : r.NewGenreName) ?? "Untitled",
                Status = r.Status switch
                {
                    SubmissionStatus.Approved => "approved",
                    SubmissionStatus.Rejected => "rejected",
                    SubmissionStatus.OnHoldSensitivity => "on-hold",
                    _ => "pending"
                },
                SubmittedAt = r.SubmittedAt,
                ReviewedAt = r.ReviewedAt,
                RejectionReason = rejected ? r.Reason : null,
                GuidelineRef = rejected ? r.Guideline : null,
                CuratorNote = rejected && !string.IsNullOrWhiteSpace(r.Note) ? r.Note : null,
                LiveGenreName = live,
                Countries = r.Countries
            };
        }).ToList();
    }
}
