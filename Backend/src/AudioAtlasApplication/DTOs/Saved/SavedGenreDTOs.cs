namespace AudioAtlasApplication.DTOs.Saved;

/// <summary>
/// What the Saved page needs to show and play one genre.
/// </summary>
public class SavedGenreDTO
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public int? StartYear { get; set; }
    public string? ExampleSongYoutubeId { get; set; }
    public ICollection<SavedGenreCountryDTO> Countries { get; set; } = new List<SavedGenreCountryDTO>();

    /// <summary>When the user saved it. Null where the list is not a user's (lookup, new-since).</summary>
    public DateTime? SavedAt { get; set; }

    /// <summary>When the genre was added to the atlas. Null for genres older than the column.</summary>
    public DateTime? CreatedAt { get; set; }
}

public class SavedGenreCountryDTO
{
    public string Name { get; set; } = null!;
    public string IsoCode { get; set; } = null!;
}

/// <summary>One save made in the browser before signing in.</summary>
public class BrowserSaveDTO
{
    public Guid GenreId { get; set; }
    public DateTime? SavedAt { get; set; }
}

public class MergeSavedGenresRequestDTO
{
    public ICollection<BrowserSaveDTO> Saves { get; set; } = new List<BrowserSaveDTO>();
}

/// <summary>
/// Result of moving browser saves into an account. <see cref="Added"/> and
/// <see cref="AlreadySaved"/> count only genres that exist; ids of genres that
/// were removed or archived since they were saved are counted in <see cref="Skipped"/>.
/// </summary>
public class MergeSavedGenresResultDTO
{
    public int Added { get; set; }
    public int AlreadySaved { get; set; }
    public int Skipped { get; set; }
    public int Total { get; set; }
}
