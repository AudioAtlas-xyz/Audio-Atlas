using AudioAtlasDomain.Genres;
using AudioAtlasDomain.Geography;
using AudioAtlasDomain.MusicMetadata;
using AudioAtlasDomain.Search;
using AudioAtlasDomain.Submissions;
using AudioAtlasDomain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AudioAtlasInfrastructure.Database;

/// <summary>
/// Represents the primary database context for the application.
/// 
/// The context integrates identity management with the domain model,
/// including genres, metadata, geographical context, and user submissions.
/// 
/// It serves as the central coordination point between the domain layer
/// and the underlying database, managing entity persistence and relationships.
/// </summary>
public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    /// <summary>
    /// Initializes a new instance of the database context.
    /// </summary>
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }
    /// <summary>
    /// Canonical genre entities representing accepted knowledge.
    /// </summary>
    public DbSet<Genre> Genres => Set<Genre>();

    /// <summary>
    /// Genres users have saved (the "FavoriteGenre" join table).
    /// </summary>
    public DbSet<FavoriteGenre> FavoriteGenres => Set<FavoriteGenre>("FavoriteGenre");

    /// <summary>
    /// Alternative names for genres.
    /// </summary>
    public DbSet<GenreAlias> GenreAliases => Set<GenreAlias>();

    /// <summary>
    /// External sources supporting genre data.
    /// </summary>
    public DbSet<GenreSource> GenreSources => Set<GenreSource>();

    /// <summary>
    /// Countries providing geographical and cultural context.
    /// </summary>
    public DbSet<Country> Countries => Set<Country>();

    /// <summary>
    /// Instruments contributing to genre sound characteristics.
    /// </summary>
    public DbSet<Instrument> Instruments => Set<Instrument>();

    /// <summary>
    /// User submissions representing proposed or unvalidated data.
    /// </summary>
    public DbSet<Submission> Submissions => Set<Submission>();

    /// <summary>
    /// Proposed aliases within submissions.
    /// </summary>
    public DbSet<SubmissionAlias> SubmissionAliases => Set<SubmissionAlias>();

    /// <summary>
    /// Sources provided as part of submissions.
    /// </summary>
    public DbSet<SubmissionSource> SubmissionSources => Set<SubmissionSource>();

    /// <summary>
    /// Records of rejected submissions with associated reasoning.
    /// </summary>
    public DbSet<RejectedSubmission> RejectedSubmissions => Set<RejectedSubmission>();

    /// <summary>
    /// Lookup table of structured rejection reason codes used by curators.
    /// </summary>
    public DbSet<RejectionReason> RejectionReasons => Set<RejectionReason>();

    /// <summary>
    /// Pending external logins that still need onboarding completion.
    /// </summary>
    public DbSet<PendingExternalRegistration> PendingExternalRegistrations => Set<PendingExternalRegistration>();

    /// <summary>
    /// Audit trail for admin-initiated role changes.
    /// </summary>
    public DbSet<RoleChangeAuditLog> RoleChangeAuditLogs => Set<RoleChangeAuditLog>();

    /// <summary>
    /// Append-only log of search queries for analytics (no PII stored).
    /// </summary>
    public DbSet<SearchQuery> SearchQueries => Set<SearchQuery>();

    /// <summary>
    /// Configures the entity model and applies all configurations
    /// defined within the current assembly.
    /// 
    /// This ensures that entity relationships, constraints, and behaviors
    /// are consistently applied across the domain.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // IsRowVersion() sets ValueGeneratedOnAddOrUpdate, which tells EF to omit
        // RowVersion from INSERTs and let SQL Server auto-generate it. SQLite (used
        // in tests) has no rowversion equivalent, so switch to ValueGeneratedNever
        // so EF sends the property value on INSERT, satisfying the NOT NULL constraint.
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            modelBuilder.Entity<AudioAtlasDomain.Genres.Genre>()
                .Property(g => g.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
        }
    }
}
