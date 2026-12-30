using AudioAtlasApplication.DTOs.Dashboard;

namespace AudioAtlasApplication.Services.Dashboard;

public interface IAzureCostService
{
    /// <summary>
    /// Azure spend for this month and the five before it. Never throws for an Azure fault:
    /// the panel's Status and Message say what went wrong.
    /// </summary>
    Task<CostPanel> GetAsync(CancellationToken ct = default);
}
