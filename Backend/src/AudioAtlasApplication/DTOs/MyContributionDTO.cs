namespace AudioAtlasApplication.DTOs;

/// <summary>
/// One of the signed-in user's own submissions, as their Contributions tab shows it.
/// </summary>
public class MyContributionDTO
{
    public Guid Id { get; set; }

    /// <summary>"new" for a proposed genre, "edit" for a suggested change to an existing one.</summary>
    public string Kind { get; set; } = "new";

    /// <summary>The proposed name, or for an edit the name of the genre it changes.</summary>
    public string Name { get; set; } = null!;

    /// <summary>"pending", "approved", "rejected" or "on-hold".</summary>
    public string Status { get; set; } = "pending";

    public DateTime SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }

    /// <summary>Why it was not accepted (the curator's chosen reason). Null unless rejected.</summary>
    public string? RejectionReason { get; set; }

    /// <summary>Slug of the contribution-guidelines section the reason points to.</summary>
    public string? GuidelineRef { get; set; }

    /// <summary>The curator's own note, if they wrote one.</summary>
    public string? CuratorNote { get; set; }

    /// <summary>
    /// The live genre this contribution created or changed, for a link to its page.
    /// Null while not approved, or if that genre has since been renamed, merged or archived.
    /// </summary>
    public string? LiveGenreName { get; set; }

    /// <summary>Countries the contribution names, for context in the list.</summary>
    public IReadOnlyList<string> Countries { get; set; } = [];
}
