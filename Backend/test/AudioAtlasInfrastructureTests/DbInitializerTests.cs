using System.Text.Json;
using AudioAtlasDomain.Users;
using AudioAtlasInfrastructure.Database;
using AudioAtlasInfrastructure.Database.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AudioAtlasInfrastructureTests;

public class DbInitializerTests
{
    [Fact]
    public async Task SeedDatabase_seeds_empty_database_with_expected_entities_and_system_user()
    {
        using var harness = new DbInitializerTestHarness();
        SeedCounts expected = ReadSeedCounts();

        await DbInitializer.SeedDatabase(harness.Context, harness.UserManager, harness.RoleManager, harness.Configuration, harness.Logger);

        ApplicationUser? systemUser = await harness.Context.Users.SingleOrDefaultAsync(u => u.UserName == "System");

        Assert.NotNull(systemUser);
        Assert.Equal(expected.CountryCount, await harness.Context.Countries.CountAsync());
        Assert.Equal(expected.InstrumentCount, await harness.Context.Instruments.CountAsync());
        Assert.Equal(expected.GenreCount, await harness.Context.Genres.CountAsync());
        Assert.All(await harness.Context.Genres.Select(g => g.AuthorId).ToListAsync(), authorId => Assert.Equal(systemUser!.Id, authorId));
    }

    [Fact]
    public async Task SeedDatabase_seeds_empty_database_with_expected_roles()
    {
        using var harness = new DbInitializerTestHarness();
        SeedCounts expected = ReadSeedCounts();

        await DbInitializer.SeedDatabase(harness.Context, harness.UserManager, harness.RoleManager, harness.Configuration, harness.Logger);

        string[] ExpectedRoleNames = ["Admin", "Banned", "Curator"];
        
        List<IdentityRole<Guid>> ActualRoles = await harness.Context.Roles.ToListAsync();

        Assert.NotNull(ActualRoles);
        Assert.True(ActualRoles.Any());
        Assert.Equal(expected.RoleCount, ActualRoles.Count);

        foreach (IdentityRole<Guid> role in ActualRoles)
        {
            Assert.True(ExpectedRoleNames.Contains(role.Name));
        }
    }


    [Fact]
    public async Task SeedDatabase_builds_expected_relationship_graph_from_seed_files()
    {
        using var harness = new DbInitializerTestHarness();
        SeedCounts expected = ReadSeedCounts();

        await DbInitializer.SeedDatabase(harness.Context, harness.UserManager, harness.RoleManager, harness.Configuration, harness.Logger);

        List<AudioAtlasDomain.Genres.Genre> genres = await harness.Context.Genres
            .Include(g => g.Author)
            .Include(g => g.Countries)
            .Include(g => g.Instruments)
            .Include(g => g.Aliases)
            .Include(g => g.Sources)
            .Include(g => g.SubGenres)
            .Include(g => g.ParentGenres)
            .Include(g => g.SimilarGenres)
            .ToListAsync();

        List<AudioAtlasDomain.Geography.Country> countries = await harness.Context.Countries
            .Include(c => c.Genres)
            .ToListAsync();

        List<AudioAtlasDomain.MusicMetadata.Instrument> instruments = await harness.Context.Instruments
            .Include(i => i.Genres)
            .ToListAsync();

        Assert.Equal(expected.AliasCount, genres.Sum(g => g.Aliases.Count));
        Assert.Equal(expected.SourceCount, genres.Sum(g => g.Sources.Count));
        Assert.Equal(expected.GenreCountryCount, countries.Sum(c => c.Genres.Count));
        Assert.Equal(expected.GenreInstrumentCount, instruments.Sum(i => i.Genres.Count));
        Assert.Equal(expected.GenreHierarchyCount, genres.Sum(g => g.SubGenres.Count));
        Assert.Equal(expected.GenreHierarchyCount, genres.Sum(g => g.ParentGenres.Count));
        Assert.Equal(expected.GenreSimilarityCount * 2, genres.Sum(g => g.SimilarGenres.Count));
        Assert.Contains(genres, g => g.Author is not null && g.Countries.Count > 0 && g.Instruments.Count > 0);
        Assert.Contains(genres, g => g.Aliases.Count > 0);
        Assert.Contains(genres, g => g.Sources.Count > 0);
    }

    [Fact]
    public async Task SeedDatabase_reuses_existing_system_user_as_genre_author()
    {
        using var harness = new DbInitializerTestHarness();

        ApplicationUser existingSystemUser = new()
        {
            UserName = "system",
            Email = "system@audioatlas.com",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            LockoutEnabled = true,
            LockoutEnd = DateTimeOffset.MaxValue,
            IsSystemUser = true
        };

        IdentityResult createResult = await harness.UserManager.CreateAsync(existingSystemUser);
        Assert.True(createResult.Succeeded, string.Join(", ", createResult.Errors.Select(e => e.Description)));

        await DbInitializer.SeedDatabase(harness.Context, harness.UserManager, harness.RoleManager, harness.Configuration, harness.Logger);

        string? normalizedSystemUserName = harness.UserManager.NormalizeName("System");
        List<ApplicationUser> users = await harness.Context.Users
            .Where(u => u.NormalizedUserName == normalizedSystemUserName)
            .ToListAsync();

        Assert.Single(users);
        Assert.Equal(existingSystemUser.Id, users[0].Id);
        Assert.True(users[0].IsSystemUser);
        Assert.All(await harness.Context.Genres.Select(g => g.AuthorId).ToListAsync(), authorId => Assert.Equal(existingSystemUser.Id, authorId));
    }

    [Fact]
    public async Task SeedDatabase_skips_domain_seed_when_domain_data_already_exists()
    {
        using var harness = new DbInitializerTestHarness();

        harness.Context.Countries.Add(new AudioAtlasDomain.Geography.Country
        {
            Name = "Existing Country",
            Region = "Existing Region",
            Continent = "Existing Continent",
            Description = "Existing description",
            isoCode = "EXISTING"
        });
        await harness.Context.SaveChangesAsync();

        await DbInitializer.SeedDatabase(harness.Context, harness.UserManager, harness.RoleManager, harness.Configuration, harness.Logger);

        // Initial domain seed is skipped (existing data). The supplemental seeder now runs
        // as a BackgroundService after startup — SeedDatabase alone leaves instruments/genres empty.
        Assert.Equal(1, await harness.Context.Countries.CountAsync());
        Assert.Empty(await harness.Context.Instruments.ToListAsync());
        Assert.Empty(await harness.Context.Genres.ToListAsync());
        Assert.NotNull(await harness.UserManager.FindByNameAsync("System"));
    }

    [Fact]
    public async Task Countries_reject_a_duplicate_isoCode()
    {
        // Production had two Countries rows with isoCode "XKX". The supplemental
        // seeder looks countries up by isoCode, and the duplicate made it throw
        // part-way through — after genres were saved but before any relations were
        // linked — leaving the catalogue full of orphaned genres. The unique index
        // makes that state unreachable.
        using var harness = new DbInitializerTestHarness();

        await DbInitializer.SeedDatabase(harness.Context, harness.UserManager, harness.RoleManager, harness.Configuration, harness.Logger);

        AudioAtlasDomain.Geography.Country existing =
            await harness.Context.Countries.FirstAsync(c => c.isoCode == "NRU");

        harness.Context.Countries.Add(new AudioAtlasDomain.Geography.Country
        {
            Name = existing.Name,
            Region = existing.Region,
            Continent = existing.Continent,
            Description = existing.Description,
            isoCode = existing.isoCode
        });

        await Assert.ThrowsAnyAsync<DbUpdateException>(() => harness.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task LogDataQuality_warns_when_a_genre_has_no_country()
    {
        // The seeder failing part-way through left genres with no country and went
        // unnoticed for days. This summary is the signal an alert rule hangs off,
        // so it needs to actually fire.
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();

        harness.Context.Genres.Add(new AudioAtlasDomain.Genres.Genre { Name = "Orphan" });
        await harness.Context.SaveChangesAsync();

        await DbInitializer.LogDataQualityAsync(harness.Context, logger);

        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("DataQuality") && e.Message.Contains("no country link"));
    }

    [Fact]
    public async Task LogDataQuality_reports_clean_when_every_genre_has_a_country()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();

        var country = new AudioAtlasDomain.Geography.Country
        {
            Name = "Norway", Region = "Northern Europe", Continent = "Europe", isoCode = "NOR"
        };
        harness.Context.Genres.Add(new AudioAtlasDomain.Genres.Genre
        {
            Name = "Linked",
            Countries = [country]
        });
        await harness.Context.SaveChangesAsync();

        await DbInitializer.LogDataQualityAsync(harness.Context, logger);

        Assert.DoesNotContain(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains(logger.Entries, e => e.Message.Contains("all 1 genres have at least one country link"));
    }

    private sealed class CapturingLogger : ILogger<DbInitializer>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public async Task SeedAdditionalData_backfills_an_example_song_but_never_overwrites_one()
    {
        // Every genre already exists by the time a song batch ships, and the
        // seeder only populates fields when it *creates* a genre — so the
        // exampleSongs section exists to fill gaps on genres that are already
        // there. It is keyed by name so it reaches main-seed and
        // contributor-created genres too, not just supplemental ones.
        //
        // Runs against the real seed file, so it also fails if a batch ships an
        // id the parser rejects or a genre name that does not exist.
        using var harness = new DbInitializerTestHarness();

        await DbInitializer.SeedDatabase(harness.Context, harness.UserManager, harness.RoleManager, harness.Configuration, harness.Logger);
        await DbInitializer.SeedAdditionalDataAsync(harness.Context, harness.Logger);

        (string name, string expectedId) = FirstSeedableExampleSong(harness.Context);

        AudioAtlasDomain.Genres.Genre genre = await harness.Context.Genres.FirstAsync(g => g.Name == name);
        Assert.Equal(expectedId, genre.ExampleSongYoutubeId);

        // A gap is filled, and the id is stored rather than the URL.
        genre.ExampleSongYoutubeId = null;
        await harness.Context.SaveChangesAsync();
        await DbInitializer.SeedAdditionalDataAsync(harness.Context, harness.Logger);
        await harness.Context.Entry(genre).ReloadAsync();
        Assert.Equal(expectedId, genre.ExampleSongYoutubeId);

        // An existing choice survives a later batch.
        genre.ExampleSongYoutubeId = "zzzzzzzzzzz";
        await harness.Context.SaveChangesAsync();
        await DbInitializer.SeedAdditionalDataAsync(harness.Context, harness.Logger);
        await harness.Context.Entry(genre).ReloadAsync();
        Assert.Equal("zzzzzzzzzzz", genre.ExampleSongYoutubeId);
    }

    private static JsonElement DescriptionUpdates(params (string Genre, string? Current, string? New)[] entries)
    {
        var payload = new
        {
            descriptionUpdates = entries.Select(e => new { genre = e.Genre, currentDescription = e.Current, description = e.New })
        };
        return JsonDocument.Parse(JsonSerializer.Serialize(payload)).RootElement.Clone();
    }

    [Fact]
    public async Task ApplyDescriptionUpdates_rewrites_a_description_that_still_matches()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        harness.Context.Genres.Add(new AudioAtlasDomain.Genres.Genre { Name = "Salsa", Description = "Old  one-liner.\r\n" });
        await harness.Context.SaveChangesAsync();

        await DbInitializer.ApplyDescriptionUpdatesAsync(harness.Context,
            DescriptionUpdates(("Salsa", "Old one-liner.", "  A reviewed, sourced description.  ")), logger);

        AudioAtlasDomain.Genres.Genre genre = await harness.Context.Genres.SingleAsync(g => g.Name == "Salsa");
        await harness.Context.Entry(genre).ReloadAsync();
        Assert.Equal("A reviewed, sourced description.", genre.Description);
        Assert.Contains(logger.Entries, e => e.Message.Contains("1 applied"));
    }

    [Fact]
    public async Task ApplyDescriptionUpdates_keeps_an_edit_made_after_the_batch_was_written()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        harness.Context.Genres.Add(new AudioAtlasDomain.Genres.Genre { Name = "Samba", Description = "A curator's newer edit." });
        await harness.Context.SaveChangesAsync();

        await DbInitializer.ApplyDescriptionUpdatesAsync(harness.Context,
            DescriptionUpdates(("Samba", "Old one-liner.", "Batch text.")), logger);

        Assert.Equal("A curator's newer edit.", (await harness.Context.Genres.SingleAsync(g => g.Name == "Samba")).Description);
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("DataQuality") && e.Message.Contains("changed since"));
    }

    [Fact]
    public async Task ApplyDescriptionUpdates_is_quiet_once_applied()
    {
        // Runs on every startup, so a batch that has already landed must not
        // warn forever after.
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        harness.Context.Genres.Add(new AudioAtlasDomain.Genres.Genre { Name = "Soul", Description = "Old one-liner." });
        await harness.Context.SaveChangesAsync();
        JsonElement batch = DescriptionUpdates(("Soul", "Old one-liner.", "New text."));

        await DbInitializer.ApplyDescriptionUpdatesAsync(harness.Context, batch, logger);
        await DbInitializer.ApplyDescriptionUpdatesAsync(harness.Context, batch, logger);

        Assert.DoesNotContain(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains(logger.Entries, e => e.Message.Contains("0 applied, 1 already applied, 0 skipped"));
    }

    [Fact]
    public async Task ApplyDescriptionUpdates_fills_an_empty_description()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        harness.Context.Genres.Add(new AudioAtlasDomain.Genres.Genre { Name = "Kompa", Description = null });
        await harness.Context.SaveChangesAsync();

        await DbInitializer.ApplyDescriptionUpdatesAsync(harness.Context,
            DescriptionUpdates(("Kompa", null, "New text.")), logger);

        Assert.Equal("New text.", (await harness.Context.Genres.SingleAsync(g => g.Name == "Kompa")).Description);
    }

    [Fact]
    public async Task ApplyDescriptionUpdates_skips_unknown_and_duplicated_names()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        harness.Context.Genres.AddRange(
            new AudioAtlasDomain.Genres.Genre { Name = "Nueva Trova", Description = "Copy one." },
            new AudioAtlasDomain.Genres.Genre { Name = "Nueva Trova", Description = "Copy one." });
        await harness.Context.SaveChangesAsync();

        await DbInitializer.ApplyDescriptionUpdatesAsync(harness.Context,
            DescriptionUpdates(("Nueva Trova", "Copy one.", "New."), ("Forró", "x", "New.")), logger);

        Assert.All(await harness.Context.Genres.Where(g => g.Name == "Nueva Trova").ToListAsync(),
            g => Assert.Equal("Copy one.", g.Description));
        Assert.Contains(logger.Entries, e => e.Message.Contains("more than one genre named 'Nueva Trova'"));
        Assert.Contains(logger.Entries, e => e.Message.Contains("unknown genre 'Forró'"));
    }

    private static async Task<Guid> AddUserAsync(DbInitializerTestHarness harness)
    {
        var user = new ApplicationUser { UserName = "System", Email = "system@example.test" };
        harness.Context.Users.Add(user);
        await harness.Context.SaveChangesAsync();
        return user.Id;
    }

    private static JsonElement Json(object payload) =>
        JsonDocument.Parse(JsonSerializer.Serialize(payload)).RootElement.Clone();

    [Fact]
    public async Task ApplyCatalogueFixes_renames_a_genre_and_drops_the_now_redundant_alias()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        var genre = new AudioAtlasDomain.Genres.Genre { Name = "Tanghetto" };
        genre.Aliases.Add(new AudioAtlasDomain.Genres.GenreAlias { Genre = genre, Alias = "Electrotango" });
        harness.Context.Genres.Add(genre);
        await harness.Context.SaveChangesAsync();
        JsonElement fixes = Json(new { genreRenames = new[] { new { id = genre.Id, currentName = "Tanghetto", name = "Electrotango" } } });

        await DbInitializer.ApplyCatalogueFixesAsync(harness.Context, fixes, Guid.NewGuid(), logger);
        await DbInitializer.ApplyCatalogueFixesAsync(harness.Context, fixes, Guid.NewGuid(), logger);

        var renamed = await harness.Context.Genres.Include(g => g.Aliases).SingleAsync(g => g.Id == genre.Id);
        Assert.Equal("Electrotango", renamed.Name);
        Assert.Empty(renamed.Aliases);
        Assert.DoesNotContain(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains(logger.Entries, e => e.Message.Contains("0 applied, 1 already applied, 0 skipped"));
    }

    [Fact]
    public async Task ApplyCatalogueFixes_keeps_a_name_a_curator_changed_since()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        var genre = new AudioAtlasDomain.Genres.Genre { Name = "Curated Name" };
        harness.Context.Genres.Add(genre);
        await harness.Context.SaveChangesAsync();

        await DbInitializer.ApplyCatalogueFixesAsync(harness.Context,
            Json(new { genreRenames = new[] { new { id = genre.Id, currentName = "Tanghetto", name = "Electrotango" } } }),
            Guid.NewGuid(), logger);

        Assert.Equal("Curated Name", (await harness.Context.Genres.SingleAsync(g => g.Id == genre.Id)).Name);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("DataQuality"));
    }

    [Fact]
    public async Task ApplyCatalogueFixes_merges_a_duplicate_into_its_survivor_and_archives_it()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        var user = new ApplicationUser { UserName = "fan", Email = "fan@example.test" };
        harness.Context.Users.Add(user);
        var into = new AudioAtlasDomain.Genres.Genre { Name = "Chicha (Andean Cumbia)" };
        var from = new AudioAtlasDomain.Genres.Genre { Name = "Cumbia Chicha" };
        from.Aliases.Add(new AudioAtlasDomain.Genres.GenreAlias { Genre = from, Alias = "Cumbia Amazónica" });
        from.Sources.Add(new AudioAtlasDomain.Genres.GenreSource { Genre = from, SourceLink = "https://example.test/chicha" });
        from.Favoritees.Add(user);
        harness.Context.Genres.AddRange(into, from);
        await harness.Context.SaveChangesAsync();
        Guid systemUserId = user.Id;
        JsonElement fixes = Json(new
        {
            genreMerges = new[] { new { fromId = from.Id, fromName = "Cumbia Chicha", intoId = into.Id, intoName = "Chicha (Andean Cumbia)", moveSources = true } }
        });

        await DbInitializer.ApplyCatalogueFixesAsync(harness.Context, fixes, systemUserId, logger);
        await DbInitializer.ApplyCatalogueFixesAsync(harness.Context, fixes, systemUserId, logger);

        var survivor = await harness.Context.Genres
            .Include(g => g.Aliases).Include(g => g.Sources).Include(g => g.Favoritees)
            .SingleAsync(g => g.Id == into.Id);
        Assert.Equal(["Cumbia Amazónica", "Cumbia Chicha"], survivor.Aliases.Select(a => a.Alias).Order().ToArray());
        Assert.Single(survivor.Sources);
        Assert.Single(survivor.Favoritees);
        Assert.False(await harness.Context.Genres.AnyAsync(g => g.Id == from.Id));
        var archived = await harness.Context.Genres.IgnoreQueryFilters().SingleAsync(g => g.Id == from.Id);
        Assert.True(archived.IsArchived);
        Assert.Equal(systemUserId, archived.ArchivedById);
        Assert.DoesNotContain(logger.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task ApplyCatalogueFixes_merges_same_named_duplicates_so_a_description_update_can_apply()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        Guid systemUserId = await AddUserAsync(harness);
        var keep = new AudioAtlasDomain.Genres.Genre { Name = "Nueva Trova", Description = "Copy one." };
        var dupe = new AudioAtlasDomain.Genres.Genre { Name = "Nueva Trova", Description = "Copy one." };
        dupe.Sources.Add(new AudioAtlasDomain.Genres.GenreSource { Genre = dupe, SourceLink = "https://example.test/other" });
        harness.Context.Genres.AddRange(keep, dupe);
        await harness.Context.SaveChangesAsync();

        await DbInitializer.ApplyCatalogueFixesAsync(harness.Context,
            Json(new { genreMerges = new[] { new { fromId = dupe.Id, fromName = "Nueva Trova", intoId = keep.Id, intoName = "Nueva Trova", moveSources = false } } }),
            systemUserId, logger);
        await DbInitializer.ApplyDescriptionUpdatesAsync(harness.Context,
            DescriptionUpdates(("Nueva Trova", "Copy one.", "New.")), logger);

        var survivor = await harness.Context.Genres.Include(g => g.Aliases).Include(g => g.Sources).SingleAsync(g => g.Name == "Nueva Trova");
        Assert.Equal(keep.Id, survivor.Id);
        Assert.Equal("New.", survivor.Description);
        Assert.Empty(survivor.Aliases);
        Assert.Empty(survivor.Sources);
    }

    [Fact]
    public async Task ApplyCatalogueFixes_archives_a_genre_once()
    {
        using var harness = new DbInitializerTestHarness();
        var logger = new CapturingLogger();
        Guid systemUserId = await AddUserAsync(harness);
        var genre = new AudioAtlasDomain.Genres.Genre { Name = "West African Popular Music" };
        harness.Context.Genres.Add(genre);
        await harness.Context.SaveChangesAsync();
        JsonElement fixes = Json(new { genreArchives = new[] { new { id = genre.Id, name = "West African Popular Music", reason = "Umbrella term" } } });

        await DbInitializer.ApplyCatalogueFixesAsync(harness.Context, fixes, systemUserId, logger);
        await DbInitializer.ApplyCatalogueFixesAsync(harness.Context, fixes, systemUserId, logger);

        Assert.False(await harness.Context.Genres.AnyAsync(g => g.Id == genre.Id));
        Assert.Contains(logger.Entries, e => e.Message.Contains("0 applied, 1 already applied, 0 skipped"));
    }

    [Fact]
    public void Every_seeded_catalogue_fix_names_its_genres_by_id_and_name()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(SeedFilePath()));
        foreach ((string section, string[] idKeys, string[] nameKeys) in new[]
        {
            ("genreRenames", new[] { "id" }, new[] { "currentName", "name" }),
            ("genreMerges", new[] { "fromId", "intoId" }, new[] { "fromName", "intoName" }),
            ("genreArchives", new[] { "id" }, new[] { "name" }),
        })
        {
            if (!doc.RootElement.TryGetProperty(section, out JsonElement entries)) continue;
            foreach (JsonElement entry in entries.EnumerateArray())
            {
                foreach (string key in idKeys) Assert.True(Guid.TryParse(entry.GetProperty(key).GetString(), out _), $"{section}: {key} is not a GUID");
                foreach (string key in nameKeys) Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty(key).GetString()), $"{section}: {key} is empty");
            }
        }
    }

    [Fact]
    public void Every_seeded_description_update_names_its_genre_and_new_text()
    {
        // Guards the batches as they ship: a malformed entry is skipped at
        // startup with only a log line to show for it.
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(SeedFilePath()));
        if (!doc.RootElement.TryGetProperty("descriptionUpdates", out JsonElement updates)) return;

        foreach (JsonElement entry in updates.EnumerateArray())
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty("genre").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty("description").GetString()));
            Assert.True(entry.TryGetProperty("currentDescription", out _),
                $"Description update for '{entry.GetProperty("genre").GetString()}' has no currentDescription.");
        }
    }

    [Fact]
    public void Every_seeded_example_song_parses_to_a_video_id()
    {
        // Guards future batches: an id the parser rejects would be silently
        // skipped at seed time and the genre would quietly never get a song.
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(SeedFilePath()));

        if (!doc.RootElement.TryGetProperty("exampleSongs", out JsonElement songs)) return;

        foreach (JsonElement entry in songs.EnumerateArray())
        {
            string? genre = entry.GetProperty("genre").GetString();
            string? raw = entry.GetProperty("youtubeId").GetString();

            Assert.True(AudioAtlasApplication.Media.YouTubeVideo.TryParseId(raw, out _),
                $"Example song for '{genre}' is not a valid YouTube video reference: {raw}");
        }
    }

    private static string SeedFilePath() => Path.Combine(AppContext.BaseDirectory, "genreSeeding2.json");

    /// <summary>
    /// First exampleSongs entry whose genre exists in the seed files. Entries for
    /// contributor-created genres are skipped here because they have no seed
    /// definition to create them in a fresh test database.
    /// </summary>
    private static (string Name, string ExpectedId) FirstSeedableExampleSong(AppDbContext context)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(SeedFilePath()));

        foreach (JsonElement entry in doc.RootElement.GetProperty("exampleSongs").EnumerateArray())
        {
            string name = entry.GetProperty("genre").GetString()!;
            if (!context.Genres.Any(g => g.Name == name)) continue;

            Assert.True(AudioAtlasApplication.Media.YouTubeVideo.TryParseId(
                entry.GetProperty("youtubeId").GetString(), out string id));
            return (name, id);
        }

        throw new InvalidOperationException("No exampleSongs entry matches a genre present in the seed files.");
    }

    [Fact]
    public async Task SeedAdditionalData_links_relations_for_supplemental_genres()
    {
        // The relation sections sit after the country lookup in the seeder, so this
        // asserts the seeder gets all the way through rather than stopping early.
        using var harness = new DbInitializerTestHarness();

        await DbInitializer.SeedDatabase(harness.Context, harness.UserManager, harness.RoleManager, harness.Configuration, harness.Logger);
        await DbInitializer.SeedAdditionalDataAsync(harness.Context, harness.Logger);

        AudioAtlasDomain.Genres.Genre? seeded = await harness.Context.Genres
            .Include(g => g.Countries)
            .FirstOrDefaultAsync(g => g.Name == "Reigen (Nauru)");

        Assert.NotNull(seeded);
        Assert.Contains(seeded!.Countries, c => c.isoCode == "NRU");
    }

    private static SeedCounts ReadSeedCounts()
    {
        string countryPath = Path.Combine(AppContext.BaseDirectory, "countrySeeding.json");
        string instrumentPath = Path.Combine(AppContext.BaseDirectory, "instrumentSeeding.json");
        string genrePath = Path.Combine(AppContext.BaseDirectory, "genreSeeding.json");

        using JsonDocument countryDoc = JsonDocument.Parse(File.ReadAllText(countryPath));
        using JsonDocument instrumentDoc = JsonDocument.Parse(File.ReadAllText(instrumentPath));
        using JsonDocument genreDoc = JsonDocument.Parse(File.ReadAllText(genrePath));

        JsonElement genreRoot = genreDoc.RootElement;
        HashSet<string> validGenreIds = ExtractValidGenreIds(genreRoot);

        return new SeedCounts(
            countryDoc.RootElement.GetArrayLength(),
            instrumentDoc.RootElement.GetArrayLength(),
            genreRoot.GetProperty("genres").GetArrayLength(),
            CountDistinctValuesPerGenre(genreRoot, "genreAliases", "genreId", "alias", validGenreIds),
            CountDistinctValuesPerGenre(genreRoot, "genreSources", "genreId", "sourceLink", validGenreIds),
            CountDistinctPairs(genreRoot, "genreCountry", "genreId", "countryId"),
            CountDistinctPairs(genreRoot, "genreInstrument", "genreId", "instrumentId"),
            CountDistinctPairs(genreRoot, "genreHierarchy", "genreId", "subgenreId"),
            CountDistinctPairs(genreRoot, "genreSimilarity", "similarId1", "similarId2"),
            3);
    }

    private static HashSet<string> ExtractValidGenreIds(JsonElement genreRoot) =>
        genreRoot.GetProperty("genres")
            .EnumerateArray()
            .Select(item => item.TryGetProperty("id", out JsonElement idProp) ? idProp.GetString() : null)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Cast<string>()
            .ToHashSet(StringComparer.Ordinal);

    private static int CountDistinctPairs(JsonElement root, string propertyName, string leftPropertyName, string rightPropertyName)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element) || element.ValueKind != JsonValueKind.Array)
        {
            return 0;
        }

        HashSet<(string Left, string Right)> pairs = new();

        foreach (JsonElement item in element.EnumerateArray())
        {
            string? left = item.TryGetProperty(leftPropertyName, out JsonElement leftProperty) ? leftProperty.GetString() : null;
            string? right = item.TryGetProperty(rightPropertyName, out JsonElement rightProperty) ? rightProperty.GetString() : null;

            if (!string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right))
            {
                pairs.Add((left, right));
            }
        }

        return pairs.Count;
    }

    // Counts unique pairs across two seed files — deduplicating pairs that appear in both
    // (e.g. supplemental genre-instrument links that the original seed already contains).
    private static int CountDistinctPairsUnion(JsonElement root1, JsonElement root2, string propertyName, string leftPropertyName, string rightPropertyName)
    {
        HashSet<(string Left, string Right)> pairs = new();

        foreach (JsonElement root in (JsonElement[])[root1, root2])
        {
            if (!root.TryGetProperty(propertyName, out JsonElement element) || element.ValueKind != JsonValueKind.Array)
                continue;

            foreach (JsonElement item in element.EnumerateArray())
            {
                string? left = item.TryGetProperty(leftPropertyName, out JsonElement leftProp) ? leftProp.GetString() : null;
                string? right = item.TryGetProperty(rightPropertyName, out JsonElement rightProp) ? rightProp.GetString() : null;

                if (!string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right))
                    pairs.Add((left, right));
            }
        }

        return pairs.Count;
    }

    private static int CountDistinctValuesPerGenre(
        JsonElement root,
        string propertyName,
        string genrePropertyName,
        string valuePropertyName,
        HashSet<string> validGenreIds)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element) || element.ValueKind != JsonValueKind.Array)
        {
            return 0;
        }

        HashSet<(string GenreId, string Value)> entries = new();

        foreach (JsonElement item in element.EnumerateArray())
        {
            string? genreId = item.TryGetProperty(genrePropertyName, out JsonElement genreProperty) ? genreProperty.GetString() : null;
            string? value = item.TryGetProperty(valuePropertyName, out JsonElement valueProperty) ? valueProperty.GetString() : null;

            if (string.IsNullOrWhiteSpace(genreId) ||
                string.IsNullOrWhiteSpace(value) ||
                !validGenreIds.Contains(genreId))
            {
                continue;
            }

            entries.Add((genreId, value.ToUpperInvariant()));
        }

        return entries.Count;
    }

    private sealed record SeedCounts(
        int CountryCount,
        int InstrumentCount,
        int GenreCount,
        int AliasCount,
        int SourceCount,
        int GenreCountryCount,
        int GenreInstrumentCount,
        int GenreHierarchyCount,
        int GenreSimilarityCount,
        int RoleCount);

    private sealed class DbInitializerTestHarness : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _serviceProvider;
        private readonly IServiceScope _scope;

        public DbInitializerTestHarness()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            ServiceCollection services = new();
            services.AddLogging();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
            services
                .AddIdentityCore<ApplicationUser>()
                .AddRoles<IdentityRole<Guid>>()
                .AddEntityFrameworkStores<AppDbContext>();

            _serviceProvider = services.BuildServiceProvider();
            _scope = _serviceProvider.CreateScope();

            Context = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
            UserManager = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            RoleManager = _scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            Logger = _scope.ServiceProvider.GetRequiredService<ILogger<DbInitializer>>();

            // Empty config — Admin:SeedEmails resolves to empty so the
            // admin seed no-ops.
            Configuration = new ConfigurationBuilder().Build();

            Context.Database.EnsureCreated();
        }

        public AppDbContext Context { get; }
        public UserManager<ApplicationUser> UserManager { get; }

        public RoleManager<IdentityRole<Guid>> RoleManager { get; }
        public ILogger<DbInitializer> Logger { get; }
        public IConfiguration Configuration { get; }

        public void Dispose()
        {
            _scope.Dispose();
            _serviceProvider.Dispose();
            _connection.Close();
            _connection.Dispose();
        }
    }
}
