using System.Net;
using System.Text;
using SupportPilot.Tests.Integration.Infrastructure;

namespace SupportPilot.Tests.Integration.Security;

public sealed class CsrfProtectionTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    private const string AllowedOrigin = "http://localhost:53562";
    private const string DisallowedOrigin = "http://malicious.example";

    public CsrfProtectionTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.InitializeDatabase();
    }

    [Fact]
    public async Task CookieRequest_WithoutOrigin_ShouldReturnForbidden()
    {
        var response = await SendCookieRequestAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response);
    }

    [Fact]
    public async Task CookieRequest_WithDisallowedOrigin_ShouldReturnForbidden()
    {
        var response = await SendCookieRequestAsync(
            origin: DisallowedOrigin,
            includeCsrfHeader: true);

        Assert.Equal(HttpStatusCode.Forbidden, response);
    }

    [Fact]
    public async Task CookieRequest_WithoutCsrfHeader_ShouldReturnForbidden()
    {
        var response = await SendCookieRequestAsync(
            origin: AllowedOrigin);

        Assert.Equal(HttpStatusCode.Forbidden, response);
    }

    [Fact]
    public async Task CookieRequest_WithValidOriginAndCsrfHeader_ShouldPassCsrfCheck()
    {
        var response = await SendCookieRequestAsync(
            origin: AllowedOrigin,
            includeCsrfHeader: true);

        // CSRF kontrolü geçilir. Geçersiz JWT nedeniyle
        // Authentication middleware 401 döndürmelidir.
        Assert.Equal(HttpStatusCode.Unauthorized, response);
    }

    [Fact]
    public async Task BearerRequest_WithCookie_ShouldSkipCsrfCheck()
    {
        var response = await SendCookieRequestAsync(
            includeBearerToken: true);

        // Bearer kullanıldığı için CSRF kontrolü atlanır.
        // Ancak Bearer token geçersiz olduğu için 401 beklenir.
        Assert.Equal(HttpStatusCode.Unauthorized, response);
    }

    private async Task<HttpStatusCode> SendCookieRequestAsync(
        string? origin = null,
        bool includeCsrfHeader = false,
        bool includeBearerToken = false)
    {
        using var client = _factory.CreateClient();

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/Tickets");

        request.Headers.TryAddWithoutValidation(
            "Cookie",
            "supportpilot.access_token=invalid-token");

        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "Origin",
                origin);
        }

        if (includeCsrfHeader)
        {
            request.Headers.TryAddWithoutValidation(
                "X-CSRF-Protection",
                "1");
        }

        if (includeBearerToken)
        {
            request.Headers.TryAddWithoutValidation(
                "Authorization",
                "Bearer invalid.jwt.token");
        }

        request.Content = new StringContent(
            "{}",
            Encoding.UTF8,
            "application/json");

        using var response = await client.SendAsync(request);

        return response.StatusCode;
    }
}
