using AudioAtlasDomain.Enums;
using AudioAtlasDomain.Genres;
using AudioAtlasDomain.Submissions;
using AudioAtlasInfrastructure.Database;
using AudioAtlasInfrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace AudioAtlasInfrastructureTests;

public class MyContributionsServiceTests
{
    private static readonly Guid Me = Guid.NewGuid();

    private static (AppDbContext db, MyContributionsService service) Build()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        return (db, new MyContributionsService(db));
    }

    private static Submission Add(AppDbContext db, Guid account, string? name, SubmissionStatus status, DateTime at, Genre? target = null)
    {
        var s = new Submission { AccountId = account, NewGenreName = name, Status = status, SubmittedAt = at, TargetGenre = target, TargetGenreId = target?.Id };
        db.Submissions.Add(s);
        db.SaveChanges();
        return s;
    }

    [Fact]
    public async Task Lists_only_my_submissions_newest_first_with_plain_statuses()
    {
        var (db, service) = Build();
        Add(db, Me, "Kpanlogo", SubmissionStatus.Pending, new DateTime(2026, 12, 6));
        Add(db, Me, "Adowa", SubmissionStatus.OnHoldSensitivity, new DateTime(2026, 11, 30));
        Add(db, Guid.NewGuid(), "Someone else's", SubmissionStatus.Pending, new DateTime(2026, 12, 7));

        var mine = await service.GetMineAsync(Me);

        Assert.Equal(new[] { "Kpanlogo", "Adowa" }, mine.Select(c => c.Name));
        Assert.Equal(new[] { "pending", "on-hold" }, mine.Select(c => c.Status));
        Assert.All(mine, c => Assert.Equal("new", c.Kind));
    }

    [Fact]
    public async Task Rejected_shows_reason_guideline_and_curator_note()
    {
        var (db, service) = Build();
        db.RejectionReasons.Add(new RejectionReason { Code = "duplicate", Label = "Already exists in the atlas", GuidelineRef = "data-integrity", SortOrder = 1 });
        var s = Add(db, Me, "Ghanaian Afro House", SubmissionStatus.Rejected, new DateTime(2026, 11, 25));
        s.RejectionReasonCode = "duplicate";
        s.RejectedSubmission = new RejectedSubmission { SubmissionId = s.Id, Description = "Afro House already covers it." };
        db.SaveChanges();

        var c = Assert.Single(await service.GetMineAsync(Me));

        Assert.Equal("rejected", c.Status);
        Assert.Equal("Already exists in the atlas", c.RejectionReason);
        Assert.Equal("data-integrity", c.GuidelineRef);
        Assert.Equal("Afro House already covers it.", c.CuratorNote);
        Assert.Null(c.LiveGenreName);
    }

    [Fact]
    public async Task Approved_links_to_the_live_genre_only_while_it_exists_under_that_name()
    {
        var (db, service) = Build();
        db.Genres.Add(new Genre { Name = "Burger Highlife", AuthorId = Me });
        var highlife = new Genre { Name = "Highlife" };
        db.Genres.Add(highlife);
        db.SaveChanges();
        Add(db, Me, "Burger Highlife", SubmissionStatus.Approved, new DateTime(2026, 10, 2));
        Add(db, Me, "Renamed Since", SubmissionStatus.Approved, new DateTime(2026, 10, 1));
        Add(db, Me, null, SubmissionStatus.Approved, new DateTime(2026, 11, 18), highlife);

        var mine = await service.GetMineAsync(Me);

        var edit = mine.Single(c => c.Kind == "edit");
        Assert.Equal("Highlife", edit.Name);
        Assert.Equal("Highlife", edit.LiveGenreName);
        Assert.Equal("Burger Highlife", mine.Single(c => c.Name == "Burger Highlife").LiveGenreName);
        Assert.Null(mine.Single(c => c.Name == "Renamed Since").LiveGenreName);
    }

    [Fact]
    public async Task Edit_to_an_archived_genre_is_listed_without_a_link()
    {
        var (db, service) = Build();
        var gone = new Genre { Name = "Gone", IsArchived = true };
        db.Genres.Add(gone);
        db.SaveChanges();
        Add(db, Me, null, SubmissionStatus.Approved, new DateTime(2026, 11, 1), gone);

        var c = Assert.Single(await service.GetMineAsync(Me));
        Assert.Equal("Gone", c.Name);
        Assert.Null(c.LiveGenreName);
    }
}
