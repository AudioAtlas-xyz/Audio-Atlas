using AudioAtlasApplication.Repositories;
using AudioAtlasDomain.Genres;
using AudioAtlasInfrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace AudioAtlasInfrastructure.Repositories;

public class GenreRepository : IGenreRepository
{
    readonly AppDbContext _dbcontext;

    /// <summary>
    /// Initialises a new instance of GenreRepository class
    /// </summary>
    /// <param name="appDbContext"> The database context containing data </param>
    public GenreRepository(AppDbContext appDbContext)
    {
        _dbcontext = appDbContext;
    }

    /// <summary>
    /// Retrieves the description of a genre from the database
    /// </summary>
    /// <param name="id"> Unique identifier for a specific genre </param>
    /// <returns> The description of a specific genre or null </returns>
    public string? getDescription(Guid id)
    {
        return _dbcontext.Genres
            .Where(g => g.Id == id)
            .Single()
            .Description;
    }

    /// <summary>
    /// Retrieves the name corresponding to the genre
    /// </summary>
    /// <param name="id"> Unique identifier for a specific genre </param>
    /// <returns> A string corresponding to the genres name </returns>
    public string getName(Guid id)
    {
        return _dbcontext.Genres
            .Where(g => g.Id == id)
            .Single()
            .Name;
    }

    /// <summary>
    /// Retrieves a genre from the database based on id
    /// </summary>
    /// <param name="id"> Unique identifier for a specific genre </param>
    /// <returns> The genre corresponding to the ID </returns>
    public Genre getGenre(Guid id)
    {
        return _dbcontext.Genres
            .Include(g => g.Author)
            .Include(g => g.ParentGenres)
                .ThenInclude(pg => pg.Countries)
            .Include(g => g.SimilarGenres)
                .ThenInclude(sim => sim.Countries)
            .Include(g => g.SubGenres)
                .ThenInclude(sg => sg.Countries)
            .Include(g => g.Aliases)
            .Include(g => g.Sources)
            .Include(g => g.Countries)
            .Include(g => g.Instruments)
            // One query per list. Joined, the list sizes multiply: Indie Rock took 18 s in production.
            .AsSplitQuery()
            .Where(g => g.Id == id)
            .Single();
    }

    public async Task<ICollection<Genre>> getGenresByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return Array.Empty<Genre>();
        }

        return await _dbcontext.Genres
            .Where(genre => ids.Contains(genre.Id))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Retrieves a list of aliases for a genre
    /// </summary>
    /// <param name="id"> Unique identifier for a specific genre </param>
    /// <returns> A collection of aliases corresponding to a specific genre </returns>
    public ICollection<GenreAlias> getAliases(Guid id)
    {
        return _dbcontext.Genres
            .Include(g => g.Aliases)
            .Where(g => g.Id == id)
            .Single()
            .Aliases;
    }

    /// <summary>
    /// Retrieves the parent(s) of a specific genre
    /// </summary>
    /// <param name="id"> Unique identifier for a specific genre </param>
    /// <returns> A collection of parents corresponding to a specified genre </returns>
    public ICollection<Genre> getParents(Guid id)
    {
        return _dbcontext.Genres
            .Include(g => g.ParentGenres)
            .Where(g => g.Id == id)
            .Single()
            .ParentGenres;
    }

    /// <summary>
    /// Retrieves the subgenre(s) of a specific genre
    /// </summary>
    /// <param name="id"> Unique identifier for a specific genre </param>
    /// <returns> A collection of subgenres corresponding to a specified genre </returns>
    public ICollection<Genre> getSubGenres(Guid id)
    {
        return _dbcontext.Genres
            .Include(g => g.SubGenres)
            .Where(g => g.Id == id)
            .Single()
            .SubGenres;
    }

    /// <summary>
    /// Retrieves the similar genre(s) of a specific genre
    /// </summary>
    /// <param name="id"> Unique identifier for a specific genre </param>
    /// <returns> A collection of similar genres corresponding to a specified genre </returns>
    public ICollection<Genre> getSimilarGenres(Guid id)
    {
        return _dbcontext.Genres
            .Include(g => g.SimilarGenres)
            .Where(g => g.Id == id)
            .Single()
            .SimilarGenres;
    }

    /// <summary>
    /// Retrieves the related genre(s) to a specific genre
    /// </summary>
    /// <param name="id"> Unique identifier for a specific genre </param>
    /// <returns> A list with all related genres to a specific genre </returns>
    public ICollection<Genre> getRelated(Guid id)
    {
        return _dbcontext.Genres
            .Where(g => g.Id == id)
            .Single()
            .SubGenres.Union(getParents(id)).Union(getSimilarGenres(id))
            .ToList();
    }

    /// <summary>
    /// Retrieves all genres from the database
    /// </summary>
    /// <returns> A list with all genres </returns>
    public ICollection<Genre> getAllGenres()
    {
        return _dbcontext.Genres.ToList();
    }

    /// <summary>
    /// Retrieves all genres authored by a specific user
    /// </summary>
    /// <param name="id"> Unique identifier for a specific user </param>
    /// <returns> A list of genres authored by the user </returns>
    public ICollection<Genre> getGenresByAuthorId(Guid id)
    {
        return _dbcontext.Genres.Where(g => g.AuthorId == id).ToList();
    }

    public ICollection<Genre> GetGenresByGrouping(string grouping)
    {
        return _dbcontext.Genres
            .Include(g => g.Countries)
            .Where(g => g.Countries.Any(c =>
                c.Continent == grouping || c.Region == grouping))
            .OrderBy(g => g.Name)
            .ToList();
    }

    public async Task<ICollection<Genre>> SearchForGenres(string keyword)
    {
        return await _dbcontext.Genres
            .Include(g => g.Countries)
            .Where(g => EF.Functions.Like(g.Name, $"%{keyword}%"))
            .ToListAsync();
    }

    public async Task AddAsync(Genre genre, CancellationToken cancellationToken = default)
    {
        await _dbcontext.Genres.AddAsync(genre, cancellationToken);
    }

    /// <summary>
    /// Persists all pending changes to the database
    /// </summary>
    public async Task SaveChangesAsync()
    {
        await _dbcontext.SaveChangesAsync();
    }

    public async Task<Genre?> GetByIdWithRelationsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbcontext.Genres
            .IgnoreQueryFilters()
            .Include(g => g.Aliases)
            .Include(g => g.Sources)
            .Include(g => g.Countries)
            .Include(g => g.Instruments)
            .Include(g => g.SimilarGenres)
            .Include(g => g.SubGenres)
            .Include(g => g.ParentGenres)
            .FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
    }

    public async Task SyncSimilarGenresBidirectionalAsync(Genre genre, IReadOnlyCollection<Genre> newSimilar, CancellationToken cancellationToken = default)
    {
        var oldSimilarIds = genre.SimilarGenres.Select(g => g.Id).ToHashSet();
        var newSimilarIds = newSimilar.Select(g => g.Id).ToHashSet();

        var added = newSimilarIds.Except(oldSimilarIds).ToHashSet();
        var removed = oldSimilarIds.Except(newSimilarIds).ToHashSet();

        genre.SimilarGenres.Clear();
        foreach (var g in newSimilar) genre.SimilarGenres.Add(g);

        // Mirror: add this genre into newly linked genres' SimilarGenres.
        if (added.Count > 0)
        {
            var addedGenres = await _dbcontext.Genres
                .Include(g => g.SimilarGenres)
                .Where(g => added.Contains(g.Id))
                .ToListAsync(cancellationToken);

            foreach (var peer in addedGenres)
                if (peer.SimilarGenres.All(g => g.Id != genre.Id))
                    peer.SimilarGenres.Add(genre);
        }

        // Mirror: remove this genre from genres that were de-linked.
        if (removed.Count > 0)
        {
            var removedGenres = await _dbcontext.Genres
                .Include(g => g.SimilarGenres)
                .Where(g => removed.Contains(g.Id))
                .ToListAsync(cancellationToken);

            foreach (var peer in removedGenres)
            {
                var link = peer.SimilarGenres.FirstOrDefault(g => g.Id == genre.Id);
                if (link is not null) peer.SimilarGenres.Remove(link);
            }
        }
    }
}