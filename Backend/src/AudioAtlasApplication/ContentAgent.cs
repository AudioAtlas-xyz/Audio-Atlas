namespace AudioAtlasApplication;

/// <summary>
/// The automated content team's identity. It can propose submissions for the
/// curation queue and nothing else: it holds no Curator or Admin role, and its
/// key is only accepted by AgentSubmissionsController.
/// </summary>
public static class ContentAgent
{
    /// <summary>Username shown beside its submissions in the queue.</summary>
    public const string UserName = "AtlasResearch";

    /// <summary>Authentication scheme name, deliberately not the default one.</summary>
    public const string Scheme = "ContentAgentKey";

    /// <summary>Configuration key (environment variable Agent__ApiKey).</summary>
    public const string ApiKeySetting = "Agent:ApiKey";

    /// <summary>Shorter keys are treated as not configured.</summary>
    public const int MinKeyLength = 32;

    /// <summary>Most submissions accepted in any 24 hours, so a leaked key cannot flood the queue.</summary>
    public const int DailyLimit = 100;
}
