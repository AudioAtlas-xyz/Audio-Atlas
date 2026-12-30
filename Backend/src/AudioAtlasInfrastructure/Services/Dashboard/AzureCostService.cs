using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AudioAtlasApplication.DTOs.Dashboard;
using AudioAtlasApplication.Services.Dashboard;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AudioAtlasInfrastructure.Services.Dashboard;

/// <summary>
/// Reads the subscription's monthly spend from the Azure Cost Management Query API.
///
/// Signs in as the App Service's managed identity, so there is no secret to store or rotate.
/// The identity needs the "Cost Management Reader" role on the subscription.
/// The subscription is the one the App Service runs in unless Admin:AzureSubscriptionId is set.
/// </summary>
public sealed class AzureCostService : IAzureCostService
{
    public const string HttpClientName = "AzureCost";

    private const int MonthsShown = 6;
    private const string AzureManagement = "https://management.azure.com";

    // Azure refreshes cost data a few times a day at most and throttles this API hard.
    private static readonly TimeSpan SuccessLifetime = TimeSpan.FromHours(6);

    // Short enough that a fixed role assignment shows up soon, long enough not to hammer Azure.
    private static readonly TimeSpan FailureLifetime = TimeSpan.FromMinutes(10);

    private readonly IHttpClientFactory _httpClients;
    private readonly IConfiguration _config;
    private readonly ILogger<AzureCostService> _logger;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private CostPanel? _cached;
    private DateTimeOffset _cachedUntil;

    public AzureCostService(
        IHttpClientFactory httpClients,
        IConfiguration config,
        ILogger<AzureCostService> logger,
        TimeProvider? clock = null)
    {
        _httpClients = httpClients;
        _config = config;
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<CostPanel> GetAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var now = _clock.GetUtcNow();
            if (_cached != null && now < _cachedUntil)
                return _cached;

            var panel = await LoadAsync(now, ct);
            _cached = panel;
            _cachedUntil = now + (panel.Status == CostStatus.Ok ? SuccessLifetime : FailureLifetime);
            return panel;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<CostPanel> LoadAsync(DateTimeOffset now, CancellationToken ct)
    {
        var identityEndpoint = _config["IDENTITY_ENDPOINT"];
        var identityHeader = _config["IDENTITY_HEADER"];
        if (string.IsNullOrWhiteSpace(identityEndpoint) || string.IsNullOrWhiteSpace(identityHeader))
            return NotConfigured("Not linked to Azure yet: turn on the API App Service's system-assigned identity.");

        var subscriptionId = SubscriptionId();
        if (subscriptionId == null)
            return NotConfigured("Not linked to Azure yet: set Admin:AzureSubscriptionId to the subscription's ID.");

        try
        {
            var http = _httpClients.CreateClient(HttpClientName);
            var token = await GetTokenAsync(http, identityEndpoint, identityHeader, ct);
            return await QueryAsync(http, token, subscriptionId.Value, now, ct);
        }
        catch (AzureCostException ex)
        {
            _logger.LogError(ex, "AzureCostFailed: {Reason}", ex.Message);
            return Unavailable(ex.AdminMessage, now);
        }
        // A caller who navigated away is not an Azure fault; an HttpClient timeout is.
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "AzureCostFailed: could not read spend from Azure.");
            return Unavailable("Could not reach Azure for the spend figures. The API log has the details.", now);
        }
    }

    private Guid? SubscriptionId()
    {
        // App Service sets WEBSITE_OWNER_NAME to "<subscription id>+<resource group>-<region>webspace".
        var raw = _config["Admin:AzureSubscriptionId"];
        if (string.IsNullOrWhiteSpace(raw))
            raw = _config["WEBSITE_OWNER_NAME"]?.Split('+')[0];

        return Guid.TryParse(raw?.Trim(), out var id) ? id : null;
    }

    private static async Task<string> GetTokenAsync(
        HttpClient http, string endpoint, string header, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{endpoint}?resource={Uri.EscapeDataString(AzureManagement)}&api-version=2019-08-01");
        request.Headers.Add("X-IDENTITY-HEADER", header);

        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new AzureCostException(
                $"The managed identity endpoint returned {(int)response.StatusCode}.",
                "Azure would not sign the API in. Check that the App Service's system-assigned identity is on.");

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return body.RootElement.GetProperty("access_token").GetString()
            ?? throw new InvalidOperationException("The managed identity response had no access token.");
    }

    private static async Task<CostPanel> QueryAsync(
        HttpClient http, string token, Guid subscriptionId, DateTimeOffset now, CancellationToken ct)
    {
        var firstMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc)
            .AddMonths(-(MonthsShown - 1));

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{AzureManagement}/subscriptions/{subscriptionId}/providers/Microsoft.CostManagement/query?api-version=2025-03-01");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(new
        {
            type = "ActualCost",
            timeframe = "Custom",
            timePeriod = new { from = firstMonth, to = now.UtcDateTime },
            dataset = new
            {
                granularity = "Monthly",
                aggregation = new { totalCost = new { name = "PreTaxCost", function = "Sum" } }
            }
        });

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
            throw new AzureCostException(
                $"Cost Management returned {(int)response.StatusCode}: {body}",
                AdminMessageFor(response.StatusCode));

        // 204 is documented as "no content": Azure answered, and has no costs recorded.
        var (amounts, currency) = response.StatusCode == HttpStatusCode.NoContent
            ? (new Dictionary<string, decimal>(), null)
            : ReadRows(body);

        var months = Enumerable.Range(0, MonthsShown)
            .Select(i => firstMonth.AddMonths(i).ToString("yyyy-MM", CultureInfo.InvariantCulture))
            .Select(m => new MonthlyCostDto { Month = m, Amount = amounts.TryGetValue(m, out var a) ? a : null })
            .ToList();

        return new CostPanel
        {
            Status = CostStatus.Ok,
            AzureMonthlySpend = months[^1].Amount,
            Currency = currency,
            Months = months,
            RetrievedAt = now.UtcDateTime
        };
    }

    private static (Dictionary<string, decimal> Amounts, string? Currency) ReadRows(string body)
    {
        using var json = JsonDocument.Parse(body);
        var properties = json.RootElement.GetProperty("properties");

        var columns = properties.GetProperty("columns").EnumerateArray()
            .Select(c => c.GetProperty("name").GetString())
            .ToList();
        int Column(params string[] names)
        {
            var index = columns.FindIndex(c => names.Contains(c, StringComparer.OrdinalIgnoreCase));
            return index >= 0
                ? index
                : throw new InvalidOperationException(
                    $"Cost Management returned no {names[0]} column, only: {string.Join(", ", columns)}.");
        }

        var cost = Column("PreTaxCost", "Cost", "totalCost");
        var month = Column("BillingMonth", "UsageDate");
        var currencyColumn = Column("Currency");

        var amounts = new Dictionary<string, decimal>();
        string? currency = null;
        foreach (var row in properties.GetProperty("rows").EnumerateArray())
        {
            var rowCurrency = row[currencyColumn].GetString();
            if (currency != null && rowCurrency != currency)
                throw new InvalidOperationException($"Cost Management mixed {currency} and {rowCurrency}.");
            currency = rowCurrency;

            var key = MonthKey(row[month].ToString());
            amounts[key] = amounts.GetValueOrDefault(key) + row[cost].GetDecimal();
        }

        return (amounts, currency);
    }

    /// <summary>Months arrive as "2026-12-01T00:00:00"; dates as the number 20261201.</summary>
    private static string MonthKey(string value)
    {
        string[] formats = ["yyyyMMdd", "yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss'Z'"];
        return DateTime
            .ParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None)
            .ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    private static string AdminMessageFor(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            "Azure refused access. Give the API App Service's identity the Cost Management Reader role on the subscription. A new role can take a while to apply.",
        HttpStatusCode.TooManyRequests =>
            "Azure is limiting cost requests right now. This will try again in about ten minutes.",
        _ =>
            $"Azure could not return cost data (HTTP {(int)status}). Some subscription types, such as sponsorships and student credit, do not support it."
    };

    private CostPanel NotConfigured(string message) =>
        Fallback(new CostPanel { Status = CostStatus.NotConfigured, Message = message });

    private CostPanel Unavailable(string message, DateTimeOffset now) =>
        Fallback(new CostPanel
        {
            Status = CostStatus.Unavailable,
            Message = message,
            RetrievedAt = now.UtcDateTime
        });

    /// <summary>
    /// Shows the hand-entered figure, labelled as such, when Azure gave none. The message stays,
    /// so a fault is still visible.
    /// </summary>
    private CostPanel Fallback(CostPanel panel)
    {
        if (decimal.TryParse(_config["Admin:AzureMonthlySpend"], NumberStyles.Number, CultureInfo.InvariantCulture, out var manual))
        {
            panel.Status = CostStatus.Manual;
            panel.AzureMonthlySpend = manual;
        }

        return panel;
    }

    private sealed class AzureCostException(string message, string adminMessage) : Exception(message)
    {
        public string AdminMessage { get; } = adminMessage;
    }
}
