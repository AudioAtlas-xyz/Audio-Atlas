using AudioAtlasApplication.DTOs.Saved;
using AudioAtlasApplication.Services;
using AudioAtlasDomain.Genres;
using AudioAtlasDomain.Users;
using AudioAtlasInfrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace AudioAtlasInfrastructure.Services;

/// <inheritdoc />
public class SavedGenreService : ISavedGenreService
{
    // A browser's clock can be wrong; a saved time outside this window becomes "now".
    private static readonly DateTime EarliestPlausibleSave = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly AppDbContext _db;

    public SavedGenreService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<SavedGenreDTO>> GetSavedAsync(Guid userId, CancellationToken ct = default)
    {
        // Genres are soft-deleted with a global filter, so an archived genre
        // drops out of the join below and the list simply skips it.
        var saves = await _db.FavoriteGenres
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Join(_db.Genres, f => f.GenreId, g => g.Id, (f, g) => new { f.SavedAt, g.Id })
            .ToListAsync(ct);

        var genres = await LoadAsync(saves.Select(s => s.Id), ct);
        var savedAt = saves.ToDictionary(s => s.Id, s => s.SavedAt);
        foreach (var g in genres) g.SavedAt = savedAt[g.Id];

        return genres.OrderByDescending(g => g.SavedAt).ThenBy(g => g.Name).ToList();
    }

    public async Task<bool> SaveAsync(Guid userId, Guid genreId, CancellationToken ct = default)
    {
        if (!await _db.Genres.AnyAsync(g => g.Id == genreId, ct)) return false;
        if (await _db.FavoriteGenres.AnyAsync(f => f.UserId == userId && f.GenreId == genreId, ct)) return true;

        _db.FavoriteGenres.Add(new FavoriteGenre { UserId = userId, GenreId = genreId, SavedAt = DateTime.UtcNow });
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two taps can race each other. If the row is there, the genre is
            // saved either way; anything else is a real failure.
            _db.ChangeTracker.Clear();
            if (!await _db.FavoriteGenres.AnyAsync(f => f.UserId == userId && f.GenreId == genreId, ct)) throw;
        }
        return true;
    }

    public async Task RemoveAsync(Guid userId, Guid genreId, CancellationToken ct = default)
    {
        var row = await _db.FavoriteGenres.FirstOrDefaultAsync(f => f.UserId == userId && f.GenreId == genreId, ct);
        if (row == null) return;
        _db.FavoriteGenres.Remove(row);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<MergeSavedGenresResultDTO> MergeAsync(Guid userId, IEnumerable<BrowserSaveDTO> saves, CancellationToken ct = default)
    {
        // One entry per genre; if the browser somehow holds two, keep the earlier time.
        var wanted = saves
            .Where(s => s.GenreId != Guid.Empty)
            .GroupBy(s => s.GenreId)
            .Select(g => new BrowserSaveDTO { GenreId = g.Key, SavedAt = g.Min(s => s.SavedAt) })
            .Take(ISavedGenreService.MaxIdsPerRequest)
            .ToList();
        var ids = wanted.Select(s => s.GenreId).ToList();

        var existingGenres = (await _db.Genres.Where(g => ids.Contains(g.Id)).Select(g => g.Id).ToListAsync(ct)).ToHashSet();
        var alreadySaved = (await _db.FavoriteGenres
            .Where(f => f.UserId == userId && ids.Contains(f.GenreId))
            .Select(f => f.GenreId)
            .ToListAsync(ct)).ToHashSet();

        var now = DateTime.UtcNow;
        var result = new MergeSavedGenresResultDTO();
        foreach (var save in wanted)
        {
            if (!existingGenres.Contains(save.GenreId)) { result.Skipped++; continue; }
            if (alreadySaved.Contains(save.GenreId)) { result.AlreadySaved++; continue; }

            var at = save.SavedAt?.ToUniversalTime();
            if (at == null || at < EarliestPlausibleSave || at > now) at = now;
            _db.FavoriteGenres.Add(new FavoriteGenre { UserId = userId, GenreId = save.GenreId, SavedAt = at.Value });
            result.Added++;
        }

        if (result.Added > 0) await _db.SaveChangesAsync(ct);

        result.Total = await _db.FavoriteGenres
            .Where(f => f.UserId == userId)
            .Join(_db.Genres, f => f.GenreId, g => g.Id, (f, g) => g.Id)
            .CountAsync(ct);
        return result;
    }

    public async Task<IReadOnlyList<SavedGenreDTO>> LookupAsync(IEnumerable<Guid> genreIds, CancellationToken ct = default)
    {
        var ids = genreIds.Distinct().Take(ISavedGenreService.MaxIdsPerRequest).ToList();
        return await LoadAsync(ids, ct);
    }

    public async Task<IReadOnlyList<SavedGenreDTO>> GetNewSinceAsync(IEnumerable<string> isoCodes, DateTime since, int limit, CancellationToken ct = default)
    {
        var codes = isoCodes
            .Select(c => c.Trim().ToUpperInvariant())
            .Where(c => c.Length == 3)
            .Distinct()
            .Take(250)
            .ToList();
        if (codes.Count == 0) return [];

        var sinceUtc = since.ToUniversalTime();
        var ids = await _db.Genres
            .AsNoTracking()
            .Where(g => g.CreatedAt != null && g.CreatedAt > sinceUtc)
            .Where(g => g.Countries.Any(c => codes.Contains(c.isoCode.ToUpper())))
            .OrderByDescending(g => g.CreatedAt)
            .Select(g => g.Id)
            .Take(Math.Clamp(limit, 1, 50))
            .ToListAsync(ct);

        var genres = await LoadAsync(ids, ct);
        return genres.OrderByDescending(g => g.CreatedAt).ToList();
    }

    private async Task<List<SavedGenreDTO>> LoadAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return [];

        return await _db.Genres
            .AsNoTracking()
            .Where(g => idList.Contains(g.Id))
            .Select(g => new SavedGenreDTO
            {
                Id = g.Id,
                Name = g.Name,
                Description = g.Description,
                StartYear = g.StartYear,
                ExampleSongYoutubeId = g.ExampleSongYoutubeId,
                CreatedAt = g.CreatedAt,
                Countries = g.Countries
                    .OrderBy(c => c.Name)
                    .Select(c => new SavedGenreCountryDTO { Name = c.Name, IsoCode = c.isoCode })
                    .ToList()
            })
            .ToListAsync(ct);
    }
}
