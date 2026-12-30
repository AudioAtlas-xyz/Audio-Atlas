using System.Data.Common;
using AudioAtlasDomain.Genres;
using AudioAtlasDomain.Geography;
using AudioAtlasInfrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Repository = AudioAtlasInfrastructure.Repositories.GenreRepository;

namespace AudioAtlasInfrastructureTests;

/// <summary>
/// The genre page loads seven lists, three of them with countries of their own. Loaded in one
/// joined query their sizes multiply: Indie Rock took 18 seconds in production and, under load,
/// hit the 30-second SQL timeout and failed the site build.
/// </summary>
public class GenreDetailQueryTests
{
    private sealed class RowCounter : DbCommandInterceptor
    {
        public int Rows { get; private set; }

        public override InterceptionResult DataReaderClosing(
            DbCommand command, DataReaderClosingEventData eventData, InterceptionResult result)
        {
            Rows += eventData.ReadCount;
            return result;
        }
    }

    [Fact]
    public void GetGenre_ReadsRowsInProportionToTheData_NotTheirProduct()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var counter = new RowCounter();
        AppDbContext Open() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection).AddInterceptors(counter).Options);

        var countries = Enumerable.Range(0, 3)
            .Select(i => new Country { Name = $"C{i}", Continent = "X", Region = "Y", isoCode = $"X{i}" })
            .ToList();
        Genre Related(string name) => new() { Name = name, Countries = [.. countries] };
        var genre = Related("Indie Rock");
        for (var i = 0; i < 4; i++)
        {
            genre.SimilarGenres.Add(Related($"Similar{i}"));
            genre.SubGenres.Add(Related($"Sub{i}"));
        }
        genre.ParentGenres.Add(Related("Parent"));
        genre.Aliases.Add(new GenreAlias { Alias = "A1" });
        genre.Aliases.Add(new GenreAlias { Alias = "A2" });

        using (var setup = Open())
        {
            setup.Database.EnsureCreated();
            setup.Genres.Add(genre);
            setup.SaveChanges();
        }

        var before = counter.Rows;
        using var db = Open();
        var loaded = new Repository(db).getGenre(genre.Id);

        Assert.Equal(4, loaded.SimilarGenres.Count);
        Assert.Equal(4, loaded.SubGenres.Count);
        Assert.Equal(3, loaded.Countries.Count);
        Assert.Equal(2, loaded.Aliases.Count);
        Assert.All(loaded.SimilarGenres.Concat(loaded.SubGenres).Concat(loaded.ParentGenres),
            g => Assert.Equal(3, g.Countries.Count));

        // Split: about 50 rows. As one join: 12 x 12 x 3 x 3 x 2 = 2,592.
        Assert.InRange(counter.Rows - before, 1, 100);
    }
}
