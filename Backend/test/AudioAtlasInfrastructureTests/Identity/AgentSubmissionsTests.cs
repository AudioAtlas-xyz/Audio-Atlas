using System.Security.Claims;
using System.Text.Encodings.Web;
using AudioAtlasApplication;
using AudioAtlasApplication.DTOs;
using AudioAtlasDomain.Enums;
using AudioAtlasDomain.Genres;
using AudioAtlasDomain.Geography;
using AudioAtlasDomain.Submissions;
using AudioAtlasDomain.Users;
using AudioAtlasInfrastructure.Database;
using AudioAtlasInfrastructure.Services;
using AudioAtlasView;
using AudioAtlasView.Controllers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace AudioAtlasInfrastructureTests.Identity;

public class AgentSubmissionsTests
{
    private const string Key = "0123456789abcdef0123456789abcdef";

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static ApplicationUser AddAgent(AppDbContext db, bool isSystem = true)
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = ContentAgent.UserName, IsSystemUser = isSystem };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }

    private static async Task<AuthenticateResult> Authenticate(AppDbContext db, string? configured, string? header)
    {
        var options = new Mock<IOptionsMonitor<AuthenticationSchemeOptions>>();
        options.Setup(o => o.Get(It.IsAny<string>())).Returns(new AuthenticationSchemeOptions());
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [ContentAgent.ApiKeySetting] = configured }).Build();
        var handler = new ContentAgentKeyHandler(options.Object, NullLoggerFactory.Instance, UrlEncoder.Default, config, db);
        var context = new DefaultHttpContext();
        if (header != null) context.Request.Headers.Authorization = header;
        await handler.InitializeAsync(new AuthenticationScheme(ContentAgent.Scheme, null, typeof(ContentAgentKeyHandler)), context);
        return await handler.AuthenticateAsync();
    }

    private static AgentSubmissionsController Controller(AppDbContext db, Guid accountId) => new(
        new SubmissionService(new AudioAtlasInfrastructure.Repositories.CountryRepository(db), new AudioAtlasInfrastructure.Repositories.GenreRepository(db), new AudioAtlasInfrastructure.Repositories.InstrumentRepository(db), new AudioAtlasInfrastructure.Repositories.SubmissionRepository(db)),
        new MyContributionsService(db), db)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, accountId.ToString())], "test"))
            }
        }
    };

    [Fact]
    public async Task Key_Correct_SignsInWithoutAnyRole()
    {
        using var db = NewDb();
        var agent = AddAgent(db);

        var result = await Authenticate(db, Key, $"Bearer {Key}");

        Assert.True(result.Succeeded);
        Assert.Equal(agent.Id.ToString(), result.Principal!.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Empty(result.Principal!.FindAll(ClaimTypes.Role));
    }

    [Theory]
    [InlineData(Key, "Bearer wrong")]
    [InlineData(Key, null)]
    [InlineData(null, "Bearer " + Key)]
    [InlineData("", "Bearer ")]
    [InlineData("short", "Bearer short")]
    public async Task Key_WrongMissingOrUnconfigured_IsRefused(string? configured, string? header)
    {
        using var db = NewDb();
        AddAgent(db);

        Assert.False((await Authenticate(db, configured, header)).Succeeded);
    }

    [Fact]
    public async Task Key_AccountOwnedByAPerson_IsRefused()
    {
        using var db = NewDb();
        AddAgent(db, isSystem: false);

        Assert.False((await Authenticate(db, Key, $"Bearer {Key}")).Succeeded);
    }

    [Fact]
    public async Task Propose_NewGenre_IsPendingAndNotPublished()
    {
        using var db = NewDb();
        var agent = AddAgent(db);
        var country = new Country { Id = Guid.NewGuid(), Name = "Ghana", Continent = "Africa", Region = "Western Africa", isoCode = "GHA" };
        db.Countries.Add(country);
        db.SaveChanges();

        var request = new CreateSubmissionRequest { NewGenreName = "New One", Description = "Text", CountryIds = [country.Id] };
        var first = await Controller(db, agent.Id).Propose(request, default);
        var second = await Controller(db, agent.Id).Propose(request, default);

        Assert.Equal(201, Assert.IsType<ObjectResult>(first).StatusCode);
        Assert.IsType<ConflictObjectResult>(second);
        Assert.Equal(SubmissionStatus.Pending, Assert.Single(db.Submissions).Status);
        Assert.Empty(db.Genres);
    }

    [Fact]
    public async Task Propose_ExistingGenreName_Conflicts()
    {
        using var db = NewDb();
        var agent = AddAgent(db);
        db.Genres.Add(new Genre { Id = Guid.NewGuid(), Name = "Soca" });
        db.SaveChanges();

        Assert.IsType<ConflictObjectResult>(await Controller(db, agent.Id)
            .Propose(new CreateSubmissionRequest { NewGenreName = " Soca ", Description = "Text" }, default));
    }

    [Fact]
    public async Task Suggest_SecondOpenEditToSameGenre_Conflicts()
    {
        using var db = NewDb();
        var agent = AddAgent(db);
        var genre = new Genre { Id = Guid.NewGuid(), Name = "Soca" };
        db.Genres.Add(genre);
        db.SaveChanges();

        var request = new SuggestEditRequest { Description = "Better" };
        Assert.Equal(201, Assert.IsType<ObjectResult>(await Controller(db, agent.Id).SuggestEdit(genre.Id, request, default)).StatusCode);
        Assert.IsType<ConflictObjectResult>(await Controller(db, agent.Id).SuggestEdit(genre.Id, request, default));
        Assert.Null(db.Genres.Single().Description);
    }

    [Fact]
    public async Task Suggest_OverDailyLimit_IsRefused()
    {
        using var db = NewDb();
        var agent = AddAgent(db);
        var genre = new Genre { Id = Guid.NewGuid(), Name = "Soca" };
        db.Genres.Add(genre);
        for (var i = 0; i < ContentAgent.DailyLimit; i++)
            db.Submissions.Add(new Submission { AccountId = agent.Id, NewGenreName = $"G{i}" });
        db.SaveChanges();

        var result = await Controller(db, agent.Id).SuggestEdit(genre.Id, new SuggestEditRequest { Description = "x" }, default);

        Assert.Equal(429, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task Get_ListsRelationsOfOpenEntriesOnly()
    {
        using var db = NewDb();
        var agent = AddAgent(db);
        var target = new Genre { Id = Guid.NewGuid(), Name = "Soca" };
        var parent = new Genre { Id = Guid.NewGuid(), Name = "Calypso" };
        db.AddRange(target, parent,
            new Submission { AccountId = agent.Id, TargetGenreId = target.Id, PredecessorGenres = [parent] },
            new Submission { AccountId = agent.Id, NewGenreName = "No links" },
            new Submission { AccountId = agent.Id, NewGenreName = "Decided", Status = SubmissionStatus.Approved, SimilarGenres = [parent] });
        db.SaveChanges();

        var result = Assert.IsType<OkObjectResult>(await Controller(db, agent.Id).Get(default));

        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(result.Value));
        var open = Assert.Single(json.RootElement.GetProperty("openRelations").EnumerateArray());
        Assert.Equal(target.Id, open.GetProperty("TargetGenreId").GetGuid());
        Assert.Equal(parent.Id, Assert.Single(open.GetProperty("LinkedGenreIds").EnumerateArray()).GetGuid());
    }

    [Fact]
    public async Task Curator_CanEditASuggestionBeforeApproving()
    {
        using var db = NewDb();
        var genre = new Genre { Id = Guid.NewGuid(), Name = "Soca" };
        var submission = new Submission { AccountId = Guid.NewGuid(), TargetGenreId = genre.Id, Description = "Draft" };
        db.AddRange(genre, submission);
        db.SaveChanges();
        var service = new SubmissionService(new AudioAtlasInfrastructure.Repositories.CountryRepository(db), new AudioAtlasInfrastructure.Repositories.GenreRepository(db), new AudioAtlasInfrastructure.Repositories.InstrumentRepository(db), new AudioAtlasInfrastructure.Repositories.SubmissionRepository(db));

        // What the admin queue sends for a suggestion: a blank name.
        await service.updateSubmissionAsync(submission.Id, new UpdateSubmissionRequest { NewGenreName = "", Description = "Edited" });

        Assert.Equal("Edited", submission.Description);
        Assert.Null(submission.NewGenreName);
    }
}
