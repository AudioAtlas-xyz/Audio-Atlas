using System.Net;
using System.Text;
using AudioAtlasApplication.DTOs.Dashboard;
using AudioAtlasInfrastructure.Services.Dashboard;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AudioAtlasInfrastructureTests;

public class AzureCostServiceTests
{
    private const string Subscription = "11111111-2222-3333-4444-555555555555";

    private const string TwoMonths = """
        {"properties":{"nextLink":null,
          "columns":[{"name":"PreTaxCost","type":"Number"},{"name":"BillingMonth","type":"Datetime"},{"name":"Currency","type":"String"}],
          "rows":[[41.5,"2026-11-01T00:00:00","DKK"],[12.25,"2026-12-01T00:00:00","DKK"]]}}
        """;

    private sealed class FakeAzure(HttpStatusCode status, string body) : HttpMessageHandler, IHttpClientFactory
    {
        public List<(HttpRequestMessage Request, string? Body)> Queries { get; } = [];
        public HttpRequestMessage? TokenRequest { get; private set; }
        public HttpStatusCode Status { get; set; } = status;

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.Host == "localhost")
            {
                TokenRequest = request;
                return Json(HttpStatusCode.OK, """{"access_token":"tok"}""");
            }

            Queries.Add((request, await request.Content!.ReadAsStringAsync(ct)));
            return Json(Status, body);
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 30, 15, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static AzureCostService Build(FakeAzure azure, FakeClock? clock = null, params (string Key, string? Value)[] overrides)
    {
        var settings = new Dictionary<string, string?>
        {
            ["IDENTITY_ENDPOINT"] = "http://localhost:42/msi/token",
            ["IDENTITY_HEADER"] = "secret-header",
            ["WEBSITE_OWNER_NAME"] = $"{Subscription}+my-group-WestEuropewebspace-Linux"
        };
        foreach (var (key, value) in overrides) settings[key] = value;

        return new AzureCostService(
            azure,
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            NullLogger<AzureCostService>.Instance,
            clock ?? new FakeClock());
    }

    [Fact]
    public async Task ReturnsSixMonths_WithGapsAsNullNotZero()
    {
        var azure = new FakeAzure(HttpStatusCode.OK, TwoMonths);

        var panel = await Build(azure).GetAsync();

        Assert.Equal(CostStatus.Ok, panel.Status);
        Assert.Equal(12.25m, panel.AzureMonthlySpend);
        Assert.Equal("DKK", panel.Currency);
        Assert.Equal(["2026-07", "2026-08", "2026-09", "2026-10", "2026-11", "2026-12"], panel.Months.Select(m => m.Month));
        Assert.Equal([null, null, null, null, 41.5m, 12.25m], panel.Months.Select(m => m.Amount));
    }

    [Fact]
    public async Task AsksForTheAppsOwnSubscription_AsItsManagedIdentity()
    {
        var azure = new FakeAzure(HttpStatusCode.OK, TwoMonths);

        await Build(azure).GetAsync();

        Assert.Equal("secret-header", azure.TokenRequest!.Headers.GetValues("X-IDENTITY-HEADER").Single());
        var (request, body) = Assert.Single(azure.Queries);
        Assert.StartsWith($"/subscriptions/{Subscription}/providers/Microsoft.CostManagement/query", request.RequestUri!.AbsolutePath);
        Assert.Equal("Bearer tok", request.Headers.Authorization!.ToString());
        Assert.Contains("\"granularity\":\"Monthly\"", body);
        Assert.Contains("\"from\":\"2026-07-01T00:00:00Z\"", body);
    }

    [Fact]
    public async Task ConfiguredSubscription_WinsOverTheAppsOwn()
    {
        var azure = new FakeAzure(HttpStatusCode.OK, TwoMonths);
        const string other = "99999999-2222-3333-4444-555555555555";

        await Build(azure, null, ("Admin:AzureSubscriptionId", other)).GetAsync();

        Assert.Contains(other, azure.Queries.Single().Request.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task NumericDates_AndRenamedCostColumn_AreRead()
    {
        var azure = new FakeAzure(HttpStatusCode.OK, """
            {"properties":{"columns":[{"name":"UsageDate"},{"name":"Currency"},{"name":"Cost"}],
              "rows":[[20261201,"USD",1.5],[20261202,"USD",2]]}}
            """);

        Assert.Equal(3.5m, (await Build(azure).GetAsync()).AzureMonthlySpend);
    }

    [Fact]
    public async Task NoIdentity_SaysNotConfigured_AndDoesNotCallAzure()
    {
        var azure = new FakeAzure(HttpStatusCode.OK, TwoMonths);

        var panel = await Build(azure, null, ("IDENTITY_ENDPOINT", null)).GetAsync();

        Assert.Equal(CostStatus.NotConfigured, panel.Status);
        Assert.Null(panel.AzureMonthlySpend);
        Assert.Contains("system-assigned identity", panel.Message);
        Assert.Empty(azure.Queries);
    }

    [Fact]
    public async Task Forbidden_NamesTheMissingRole_AndHidesAzuresBody()
    {
        var azure = new FakeAzure(HttpStatusCode.Forbidden, """{"error":{"message":"internal detail"}}""");

        var panel = await Build(azure).GetAsync();

        Assert.Equal(CostStatus.Unavailable, panel.Status);
        Assert.Null(panel.AzureMonthlySpend);
        Assert.Contains("Cost Management Reader", panel.Message);
        Assert.DoesNotContain("internal detail", panel.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"properties":{"columns":[{"name":"Surprise"}],"rows":[[1]]}}""")]
    public async Task UnreadableAnswer_IsUnavailable_NotZero(string body)
    {
        var panel = await Build(new FakeAzure(HttpStatusCode.OK, body)).GetAsync();

        Assert.Equal(CostStatus.Unavailable, panel.Status);
        Assert.Null(panel.AzureMonthlySpend);
        Assert.Empty(panel.Months);
    }

    [Fact]
    public async Task ManualFigure_IsUsedWhenAzureFails_AndKeepsTheReason()
    {
        var azure = new FakeAzure(HttpStatusCode.Forbidden, "{}");

        var panel = await Build(azure, null, ("Admin:AzureMonthlySpend", "30.5")).GetAsync();

        Assert.Equal(CostStatus.Manual, panel.Status);
        Assert.Equal(30.5m, panel.AzureMonthlySpend);
        Assert.Contains("Cost Management Reader", panel.Message);
    }

    [Fact]
    public async Task CachesSuccessForHours_AndFailureForMinutes()
    {
        var azure = new FakeAzure(HttpStatusCode.Forbidden, TwoMonths);
        var clock = new FakeClock();
        var service = Build(azure, clock);

        await service.GetAsync();
        await service.GetAsync();
        Assert.Single(azure.Queries);

        azure.Status = HttpStatusCode.OK;
        clock.Now = clock.Now.AddMinutes(11);
        Assert.Equal(CostStatus.Ok, (await service.GetAsync()).Status);
        Assert.Equal(2, azure.Queries.Count);

        clock.Now = clock.Now.AddHours(5);
        await service.GetAsync();
        Assert.Equal(2, azure.Queries.Count);

        clock.Now = clock.Now.AddHours(2);
        await service.GetAsync();
        Assert.Equal(3, azure.Queries.Count);
    }
}
