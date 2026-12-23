using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SupportPilot.Application;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Infrastructure;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Data.Seed;
using SupportPilot.Infrastructure.Security;
using SupportPilot.WebAPI.Hubs;
using SupportPilot.WebAPI.Middleware;
using SupportPilot.WebAPI.Security;
using SupportPilot.WebAPI.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using SupportPilot.WebAPI.HealthChecks;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddJwtSettings(builder.Configuration);

builder.Services.Configure<CookieSettings>(
    builder.Configuration.GetSection(CookieSettings.SectionName));

builder.Services.AddApplication();


var allowedOrigins = builder.Configuration
    .GetSection("Security:AllowedOrigins")
    .Get<string[]>()
    ?? [];

if (allowedOrigins.Length == 0)
{
    throw new InvalidOperationException(
        "Security:AllowedOrigins configuration is missing.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactFrontend", policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});


var jwtSettings = builder.Configuration
    .GetSection(JwtSettings.SectionName)
    .Get<JwtSettings>()
    ?? throw new InvalidOperationException(
        "JWT settings could not be loaded.");

var signingKey = new SymmetricSecurityKey(
    Encoding.UTF8.GetBytes(jwtSettings.Secret));


builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,

            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,

            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,

            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var authorizationHeader =
                    context.Request.Headers.Authorization.ToString();

                if (!string.IsNullOrWhiteSpace(authorizationHeader))
                    return Task.CompletedTask;

                context.Token = context.Request.Cookies[
                    "supportpilot.access_token"];

                return Task.CompletedTask;
            },


            OnTokenValidated = async context =>
            {
                var loggerFactory = context.HttpContext
                    .RequestServices
                    .GetRequiredService<ILoggerFactory>();

                var logger = loggerFactory.CreateLogger("JwtBlacklist");

                var jti = context.Principal?
                    .FindFirst(JwtRegisteredClaimNames.Jti)?
                    .Value;

                if (string.IsNullOrWhiteSpace(jti))
                {
                    logger.LogWarning(
                        "JWT validation failed because token ID is missing.");

                    context.Fail("Token ID is missing.");
                    return;
                }

                try
                {
                    var redisService = context.HttpContext
                        .RequestServices
                        .GetRequiredService<IRedisService>();

                    var revokedTokenRepository = context.HttpContext
                        .RequestServices
                        .GetRequiredService<IRevokedAccessTokenRepository>();

                    // Önce Redis kontrolü.
                    var blacklistKey = $"blacklist:{jti}";

                    var isBlacklisted = await redisService.ExistsAsync(
                        blacklistKey,
                        context.HttpContext.RequestAborted);

                    if (isBlacklisted)
                    {
                        logger.LogWarning(
                            "A revoked access token was rejected by Redis. JTI: {Jti}",
                            jti);

                        context.Fail("This access token has been revoked.");
                        return;
                    }

                    // Ardından SQL Server kontrolü.
                    var isRevokedInDatabase =
                        await revokedTokenRepository.ExistsAsync(
                            jti,
                            context.HttpContext.RequestAborted);

                    if (isRevokedInDatabase)
                    {
                        logger.LogWarning(
                            "A revoked access token was rejected by SQL Server. JTI: {Jti}",
                            jti);

                        context.Fail("This access token has been revoked.");
                        return;
                    }
                }
                catch (OperationCanceledException)
                {
                    context.Fail("Token validation was cancelled.");
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        exception,
                        "Token revocation check failed. Access denied.");

                    context.Fail("Token validation could not be completed.");
                }
            }
        };

    });


builder.Services.AddAuthorization();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers();
builder.Services.AddSignalR();

builder.Services
    .AddHealthChecks()
    .AddCheck<SqlServerHealthCheck>(
        "sqlserver",
        tags: ["ready"])
    .AddCheck<RedisHealthCheck>(
        "redis",
        tags: ["ready"])
    .AddCheck<RabbitMqHealthCheck>(
        "rabbitmq",
        tags: ["ready"]);

builder.Services.AddScoped<IRealtimeNotificationService, RealtimeNotificationService>();
builder.Services.AddScoped<TicketAssignedNotificationHandler>();
builder.Services.AddSingleton<ITicketAssignedNotificationFailureHandler, TicketAssignedNotificationFailureHandler>();
builder.Services.AddHostedService<TicketAssignedNotificationConsumer>();
builder.Services.AddEndpointsApiExplorer();


builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "JWT token giriniz.",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.UseRequestInterceptor(
            "(request) => {" +
            "request.headers['X-CSRF-Protection'] = '1';" +
            "return request;" +
            "}"
        );
    });

    using var scope = app.Services.CreateScope();

    var dbContext = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    var passwordHasher = scope.ServiceProvider
    .GetRequiredService<IPasswordHasher>();

    var adminPassword = builder.Configuration["Seed:AdminPassword"]
        ?? throw new InvalidOperationException(
            "Seed:AdminPassword configuration is missing.");

    await DevelopmentDataSeeder.SeedAsync(
        dbContext,
        passwordHasher,
        adminPassword);
}


app.UseHttpsRedirection();

app.UseRouting();

app.UseCors("ReactFrontend");

app.UseMiddleware<CsrfProtectionMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapHub<NotificationHub>("/hubs/notifications");

app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";

        var response = new
        {
            status = report.Status.ToString(),
            totalDuration = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description,
                duration = entry.Value.Duration.TotalMilliseconds
            })
        };

        await context.Response.WriteAsync(
            JsonSerializer.Serialize(response));
    }
});

app.Run(); ;

public partial class Program { }