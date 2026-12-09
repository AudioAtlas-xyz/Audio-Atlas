namespace AudioAtlasDomain.Users;

/// <summary>
/// A genre a signed-in user saved to come back to ("Saved" in the UI).
///
/// Join row between <see cref="ApplicationUser.FavoriteGenres"/> and
/// <see cref="AudioAtlasDomain.Genres.Genre.Favoritees"/>. The table has existed
/// since the first migration; <see cref="SavedAt"/> was added later, so rows
/// written before then carry the migration's timestamp.
/// </summary>
public class FavoriteGenre
{
    public Guid UserId { get; set; }

    public Guid GenreId { get; set; }

    /// <summary>
    /// UTC time the genre was saved. When saves made in the browser before
    /// signing in are moved into the account, this keeps the browser's time.
    /// </summary>
    public DateTime SavedAt { get; set; } = DateTime.UtcNow;
}
