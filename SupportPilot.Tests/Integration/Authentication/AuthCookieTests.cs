using System.Net;
using System.Net.Http.Json;
using SupportPilot.Tests.Integration.Infrastructure;

namespace SupportPilot.Tests.Integration.Authentication;

public sealed class AuthCookieTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    private const string AllowedOrigin = "http://localhost:53562";
    private const string Password = "TestPassword123!";

    public AuthCookieTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.InitializeDatabase();
    }

    [Fact]
    public async Task Login_ShouldSetSecureAuthCookies()
    {
        using var client = CreateClient();

        await RegisterUserAsync(client);

        var loginResponse = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var cookies = GetSetCookieHeaders(loginResponse);

        Assert.Contains(cookies, cookie =>
            cookie.StartsWith("supportpilot.access_token="));

        Assert.Contains(cookies, cookie =>
            cookie.StartsWith("supportpilot.refresh_token="));

        AssertCookieSecurityOptions(cookies);
    }

    [Fact]
    public async Task Refresh_ShouldRenewAuthCookies()
    {
        using var client = CreateClient();

        await RegisterUserAsync(client);

        var loginResponse = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var refreshResponse = await client.PostAsync(
            "/api/Authentication/refresh",
            null);

        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);

        var cookies = GetSetCookieHeaders(refreshResponse);

        Assert.Contains(cookies, cookie =>
            cookie.StartsWith("supportpilot.access_token="));

        Assert.Contains(cookies, cookie =>
            cookie.StartsWith("supportpilot.refresh_token="));

        AssertCookieSecurityOptions(cookies);
    }

    [Fact]
    public async Task Logout_ShouldDeleteAuthCookies()
    {
        using var client = CreateClient();

        await RegisterUserAsync(client);

        var loginResponse = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var logoutResponse = await client.PostAsync(
            "/api/Authentication/logout",
            null);

        Assert.Equal(HttpStatusCode.OK, logoutResponse.StatusCode);

        var cookies = GetSetCookieHeaders(logoutResponse);

        var accessCookie = Assert.Single(
            cookies,
            cookie => cookie.StartsWith("supportpilot.access_token="));

        var refreshCookie = Assert.Single(
            cookies,
            cookie => cookie.StartsWith("supportpilot.refresh_token="));

        AssertCookieDeleted(accessCookie);
        AssertCookieDeleted(refreshCookie);
    }

    private HttpClient CreateClient()
    {
        var client = _factory.CreateClient();

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Origin",
            AllowedOrigin);

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-CSRF-Protection",
            "1");

        return client;
    }

    private static async Task RegisterUserAsync(HttpClient client)
    {
        var email = $"cookie-test-{Guid.NewGuid():N}@example.com";

        using var response = await client.PostAsJsonAsync(
            "/api/Authentication/register",
            new
            {
                FirstName = "Cookie",
                LastName = "Test",
                Email = email,
                Password
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // Login helper için e-posta adresini sakla.
        client.DefaultRequestHeaders.Remove("X-Test-Email");

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-Test-Email",
            email);
    }

    private static async Task<HttpResponseMessage> LoginAsync(
        HttpClient client)
    {
        var email = client.DefaultRequestHeaders
            .GetValues("X-Test-Email")
            .Single();

        return await client.PostAsJsonAsync(
            "/api/Authentication/login",
            new
            {
                Email = email,
                Password
            });
    }

    private static List<string> GetSetCookieHeaders(
        HttpResponseMessage response)
    {
        Assert.True(
            response.Headers.TryGetValues(
                "Set-Cookie",
                out var values));

        return values!.ToList();
    }

    private static void AssertCookieSecurityOptions(
        IEnumerable<string> cookies)
    {
        foreach (var cookie in cookies)
        {
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static void AssertCookieDeleted(string cookie)
    {
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);

        var isExpired =
            cookie.Contains("max-age=0", StringComparison.OrdinalIgnoreCase) ||
            cookie.Contains("expires=", StringComparison.OrdinalIgnoreCase);

        Assert.True(isExpired, $"Cookie deletion was not confirmed: {cookie}");
    }
}
