using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Tests.Integration.Infrastructure;

namespace SupportPilot.Tests.Integration.Authentication;

public sealed class AuthorizationTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    private const string Secret =
        "SupportPilot-Integration-Test-Secret-32Bytes-Minimum";

    private const string Issuer = "SupportPilot.Tests";
    private const string Audience = "SupportPilot.Tests";

    public AuthorizationTests(
        CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.InitializeDatabase();
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_ShouldReturnUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/Profile/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithInvalidToken_ShouldReturnUnauthorized()
    {
        using var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "invalid.jwt.token");

        var response = await client.GetAsync("/api/Profile/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithExpiredToken_ShouldReturnUnauthorized()
    {
        using var client = _factory.CreateClient();

        var token = GenerateExpiredToken();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/api/Profile/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Profile_WithValidToken_ShouldReturnOk()
    {
        using var client = _factory.CreateClient();

        var token = GenerateAccessToken("Customer");

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/api/Profile/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AssignTicket_WithCustomerRole_ShouldReturnForbidden()
    {
        using var client = _factory.CreateClient();

        var token = GenerateAccessToken("Customer");

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var ticketId = Guid.NewGuid();

        using var content = new StringContent(
            "{}",
            Encoding.UTF8,
            "application/json");

        var response = await client.PostAsync(
            $"/api/Tickets/{ticketId}/assign",
            content);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithRedisBlacklistedToken_ShouldReturnUnauthorized()
    {
        using var client = _factory.CreateClient();

        var token = GenerateAccessToken("Customer");
        var jti = GetTokenId(token);

        using var scope = _factory.Services.CreateScope();

        var redisService = scope.ServiceProvider
            .GetRequiredService<IRedisService>();

        await redisService.SetAsync(
            $"blacklist:{jti}",
            "revoked",
            TimeSpan.FromMinutes(20));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/api/Profile/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithDatabaseBlacklistedToken_ShouldReturnUnauthorized()
    {
        using var client = _factory.CreateClient();

        var token = GenerateAccessToken("Customer");
        var jti = GetTokenId(token);

        using var scope = _factory.Services.CreateScope();

        var repository = scope.ServiceProvider
            .GetRequiredService<IRevokedAccessTokenRepository>();

        await repository.AddAsync(
            jti,
            DateTime.UtcNow.AddMinutes(20));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/api/Profile/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    private string GenerateAccessToken(string role)
    {
        using var scope = _factory.Services.CreateScope();

        var tokenGenerator = scope.ServiceProvider
            .GetRequiredService<IJwtTokenGenerator>();

        return tokenGenerator.GenerateAccessToken(
            Guid.NewGuid(),
            "integration-test@example.com",
            role);
    }

    private static string GetTokenId(string token)
    {
        var jwt = new JwtSecurityTokenHandler()
            .ReadJwtToken(token);

        return jwt.Id;
    }

    private static string GenerateExpiredToken()
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(Secret));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new Claim(JwtRegisteredClaimNames.Email, "test@example.com"),
            new Claim(ClaimTypes.Role, "Customer"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-10),
            expires: DateTime.UtcNow.AddMinutes(-5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
