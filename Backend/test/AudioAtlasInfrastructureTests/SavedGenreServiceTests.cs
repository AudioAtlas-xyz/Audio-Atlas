using AudioAtlasApplication.DTOs.Saved;
using AudioAtlasDomain.Genres;
using AudioAtlasDomain.Geography;
using AudioAtlasInfrastructure.Database;
using AudioAtlasInfrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace AudioAtlasInfrastructureTests;

public class SavedGenreServiceTests
{
    private static readonly Guid User = Guid.NewGuid();

    private static (AppDbContext db, SavedGenreService service) Build()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        return (db, new SavedGenreService(db));
    }

    private static Country AddCountry(AppDbContext db, string name, string iso)
    {
        var c = new Country { Name = name, Region = "West Africa", Continent = "Africa", isoCode = iso };
        db.Countries.Add(c);
        db.SaveChanges();
        return c;
    }

    private static Genre AddGenre(AppDbContext db, string name, Country? country = null, DateTime? createdAt = null, bool archived = false)
    {
        var g = new Genre { Name = name, Description = name + " description.", CreatedAt = createdAt, IsArchived = archived };
        if (country != null) g.Countries.Add(country);
        db.Genres.Add(g);
        db.SaveChanges();
        return g;
    }

    [Fact]
    public async Task Save_is_idempotent_and_lists_newest_first()
    {
        var (db, service) = Build();
        var ghana = AddCountry(db, "Ghana", "GHA");
        var highlife = AddGenre(db, "Highlife", ghana);
        var hiplife = AddGenre(db, "Hiplife", ghana);

        Assert.True(await service.SaveAsync(User, highlife.Id));
        Assert.True(await service.SaveAsync(User, highlife.Id));
        await Task.Delay(5);
        Assert.True(await service.SaveAsync(User, hiplife.Id));

        var saved = await service.GetSavedAsync(User);
        Assert.Equal(new[] { "Hiplife", "Highlife" }, saved.Select(s => s.Name));
        Assert.Equal("GHA", saved[0].Countries.Single().IsoCode);
        Assert.All(saved, s => Assert.NotNull(s.SavedAt));
    }

    [Fact]
    public async Task Save_unknown_genre_returns_false()
    {
        var (_, service) = Build();
        Assert.False(await service.SaveAsync(User, Guid.NewGuid()));
    }

    [Fact]
    public async Task Remove_deletes_only_that_users_save_and_tolerates_missing()
    {
        var (db, service) = Build();
        var fado = AddGenre(db, "Fado");
        var other = Guid.NewGuid();
        await service.SaveAsync(User, fado.Id);
        await service.SaveAsync(other, fado.Id);

        await service.RemoveAsync(User, fado.Id);
        await service.RemoveAsync(User, fado.Id);

        Assert.Empty(await service.GetSavedAsync(User));
        Assert.Single(await service.GetSavedAsync(other));
    }

    [Fact]
    public async Task Archived_genres_drop_out_of_the_list()
    {
        var (db, service) = Build();
        var samba = AddGenre(db, "Samba");
        await service.SaveAsync(User, samba.Id);
        samba.IsArchived = true;
        db.SaveChanges();

        Assert.Empty(await service.GetSavedAsync(User));
    }

    [Fact]
    public async Task Merge_adds_new_counts_duplicates_and_skips_unknown_without_removing()
    {
        var (db, service) = Build();
        var highlife = AddGenre(db, "Highlife");
        var afrobeat = AddGenre(db, "Afrobeat");
        var juju = AddGenre(db, "Juju");
        await service.SaveAsync(User, afrobeat.Id);
        await service.SaveAsync(User, juju.Id);

        var browserTime = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var result = await service.MergeAsync(User, new[]
        {
            new BrowserSaveDTO { GenreId = highlife.Id, SavedAt = browserTime },
            new BrowserSaveDTO { GenreId = highlife.Id, SavedAt = browserTime.AddDays(1) },
            new BrowserSaveDTO { GenreId = afrobeat.Id, SavedAt = browserTime },
            new BrowserSaveDTO { GenreId = Guid.NewGuid(), SavedAt = browserTime }
        });

        Assert.Equal(1, result.Added);
        Assert.Equal(1, result.AlreadySaved);
        Assert.Equal(1, result.Skipped);
        Assert.Equal(3, result.Total);

        var saved = await service.GetSavedAsync(User);
        Assert.Equal(3, saved.Count);
        Assert.Equal(browserTime, saved.Single(s => s.Name == "Highlife").SavedAt);
    }

    [Fact]
    public async Task Merge_replaces_implausible_browser_times_with_now()
    {
        var (db, service) = Build();
        var morna = AddGenre(db, "Morna");
        var before = DateTime.UtcNow;

        await service.MergeAsync(User, new[] { new BrowserSaveDTO { GenreId = morna.Id, SavedAt = DateTime.UtcNow.AddYears(3) } });

        var savedAt = (await service.GetSavedAsync(User)).Single().SavedAt!.Value;
        Assert.InRange(savedAt, before, DateTime.UtcNow);
    }

    [Fact]
    public async Task Lookup_returns_known_unarchived_genres_only()
    {
        var (db, service) = Build();
        var cumbia = AddGenre(db, "Cumbia");
        var gone = AddGenre(db, "Gone", archived: true);

        var found = await service.LookupAsync(new[] { cumbia.Id, gone.Id, Guid.NewGuid() });

        Assert.Equal("Cumbia", Assert.Single(found).Name);
        Assert.Null(found[0].SavedAt);
    }

    [Fact]
    public async Task NewSince_filters_by_country_and_time_and_ignores_undated_genres()
    {
        var (db, service) = Build();
        var ghana = AddCountry(db, "Ghana", "GHA");
        var brazil = AddCountry(db, "Brazil", "BRA");
        var since = new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc);
        AddGenre(db, "Old Ghana", ghana, createdAt: since.AddDays(-2));
        AddGenre(db, "Undated Ghana", ghana, createdAt: null);
        AddGenre(db, "New Ghana", ghana, createdAt: since.AddDays(1));
        AddGenre(db, "Newer Brazil", brazil, createdAt: since.AddDays(2));

        var onlyGhana = await service.GetNewSinceAsync(new[] { "gha" }, since, 12);
        Assert.Equal(new[] { "New Ghana" }, onlyGhana.Select(g => g.Name));

        var both = await service.GetNewSinceAsync(new[] { "GHA", "BRA", "x" }, since, 12);
        Assert.Equal(new[] { "Newer Brazil", "New Ghana" }, both.Select(g => g.Name));

        Assert.Empty(await service.GetNewSinceAsync(Array.Empty<string>(), since, 12));
    }
}
