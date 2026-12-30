using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using AudioAtlasApplication;
using AudioAtlasInfrastructure.Database;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AudioAtlasView;

/// <summary>
/// Authenticates the content team by a shared key sent as a bearer token.
/// With no key configured the scheme rejects everything.
/// </summary>
public class ContentAgentKeyHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private const string Prefix = "Bearer ";

    private readonly IConfiguration _config;
    private readonly AppDbContext _db;

    public ContentAgentKeyHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IConfiguration config,
        AppDbContext db) : base(options, logger, encoder)
    {
        _config = config;
        _db = db;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var expected = _config[ContentAgent.ApiKeySetting]?.Trim();
        if (string.IsNullOrEmpty(expected) || expected.Length < ContentAgent.MinKeyLength)
        {
            Logger.LogWarning("Content agent request refused: {Setting} is not configured.", ContentAgent.ApiKeySetting);
            return AuthenticateResult.Fail("Agent access is not configured.");
        }

        // Compare hashes so neither length nor content leaks through timing.
        var suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(header[Prefix.Length..].Trim()));
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        if (!CryptographicOperations.FixedTimeEquals(suppliedHash, expectedHash))
            return AuthenticateResult.Fail("Invalid agent key.");

        var account = await _db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.UserName == ContentAgent.UserName && u.IsSystemUser, Context.RequestAborted);
        if (account is null)
        {
            Logger.LogError("Content agent request refused: account {UserName} does not exist.", ContentAgent.UserName);
            return AuthenticateResult.Fail("Agent account is missing.");
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
                new Claim(ClaimTypes.Name, ContentAgent.UserName)
            ],
            Scheme.Name);

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
