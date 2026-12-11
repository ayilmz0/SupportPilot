namespace SupportPilot.WebAPI.Middleware;

public sealed class CsrfProtectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly HashSet<string> _allowedOrigins;

    public CsrfProtectionMiddleware(
        RequestDelegate next,
        IConfiguration configuration)
    {
        _next = next;

        _allowedOrigins = configuration
            .GetSection("Security:AllowedOrigins")
            .Get<string[]>()
            ?.ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? [];
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;

        // Veri değiştirmeyen HTTP metotlarını kontrol etme.
        var isUnsafeMethod =
            HttpMethods.IsPost(method) ||
            HttpMethods.IsPut(method) ||
            HttpMethods.IsPatch(method) ||
            HttpMethods.IsDelete(method);

        if (!isUnsafeMethod)
        {
            await _next(context);
            return;
        }

        // Authorization header varsa cookie tabanlı
        // kimlik doğrulama kullanılmıyor.
        if (!string.IsNullOrWhiteSpace(
                context.Request.Headers.Authorization))
        {
            await _next(context);
            return;
        }

        // Access veya refresh cookie yoksa CSRF kontrolü gerekmez.
        var hasAuthCookie =
            context.Request.Cookies.ContainsKey("supportpilot.access_token") ||
            context.Request.Cookies.ContainsKey("supportpilot.refresh_token");

        if (!hasAuthCookie)
        {
            await _next(context);
            return;
        }

        var origin = context.Request.Headers.Origin.ToString();

        if (string.IsNullOrWhiteSpace(origin) ||
            !_allowedOrigins.Contains(origin))
        {
            await RejectRequestAsync(
                context,
                "Request origin is not allowed.");

            return;
        }

        var csrfHeader = context.Request.Headers["X-CSRF-Protection"];

        if (csrfHeader != "1")
        {
            await RejectRequestAsync(
                context,
                "CSRF protection header is missing or invalid.");

            return;
        }

        await _next(context);
    }

    private static async Task RejectRequestAsync(
        HttpContext context,
        string message)
    {
        context.Response.StatusCode =
            StatusCodes.Status403Forbidden;

        await context.Response.WriteAsJsonAsync(new
        {
            error = message
        });
    }
}
