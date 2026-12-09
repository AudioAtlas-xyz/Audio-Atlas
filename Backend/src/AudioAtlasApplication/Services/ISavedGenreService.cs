using AudioAtlasApplication.DTOs.Saved;

namespace AudioAtlasApplication.Services;

/// <summary>
/// Genres people save to come back to. Signed-in users' saves live in the
/// FavoriteGenre table; anonymous visitors keep theirs in the browser and use
/// the public lookups to display them.
/// </summary>
public interface ISavedGenreService
{
    /// <summary>The most a single request may name, for lookups and merges.</summary>
    public const int MaxIdsPerRequest = 500;

    Task<IReadOnlyList<SavedGenreDTO>> GetSavedAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Saves a genre. Returns false when no such (unarchived) genre exists. Saving twice is fine.</summary>
    Task<bool> SaveAsync(Guid userId, Guid genreId, CancellationToken ct = default);

    /// <summary>Removes a save. Removing one that is not there is fine.</summary>
    Task RemoveAsync(Guid userId, Guid genreId, CancellationToken ct = default);

    /// <summary>Adds browser saves to the account without duplicates; never removes anything.</summary>
    Task<MergeSavedGenresResultDTO> MergeAsync(Guid userId, IEnumerable<BrowserSaveDTO> saves, CancellationToken ct = default);

    /// <summary>Display data for genres saved in a browser. Unknown or archived ids are left out.</summary>
    Task<IReadOnlyList<SavedGenreDTO>> LookupAsync(IEnumerable<Guid> genreIds, CancellationToken ct = default);

    /// <summary>
    /// Genres added to the atlas after <paramref name="since"/> in any of the given
    /// countries (ISO 3166 alpha-3), newest first, at most <paramref name="limit"/>.
    /// </summary>
    Task<IReadOnlyList<SavedGenreDTO>> GetNewSinceAsync(IEnumerable<string> isoCodes, DateTime since, int limit, CancellationToken ct = default);
}
