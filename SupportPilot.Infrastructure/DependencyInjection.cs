using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Interfaces.AI;
using SupportPilot.Infrastructure.AI;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Data.Repositories;
using SupportPilot.Infrastructure.Messaging;
using SupportPilot.Infrastructure.Redis;
using SupportPilot.Infrastructure.Repositories;
using SupportPilot.Infrastructure.Security;

namespace SupportPilot.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration
            .GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "DefaultConnection connection string bulunamadı.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IRefreshTokenGenerator, RefreshTokenGenerator>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IRedisService, RedisService>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<IRevokedAccessTokenRepository, RevokedAccessTokenRepository>();
        services.AddScoped<IAgentDepartmentRepository, AgentDepartmentRepository>();

        var redisConnectionString =
            configuration["Redis:ConnectionString"]
            ?? throw new InvalidOperationException(
                "Redis connection string is missing.");

        services.AddSingleton<RedisConnection>(serviceProvider =>
        {
            var logger = serviceProvider
                .GetRequiredService<ILogger<RedisConnection>>();

            return new RedisConnection(redisConnectionString, logger);
        });


        services.AddOptions<RabbitMqSettings>()
            .Bind(configuration.GetSection(RabbitMqSettings.SectionName))
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.Host),
                "RabbitMQ Host is required.")
            .Validate(
                settings => settings.Port is > 0 and <= 65535,
                "RabbitMQ Port must be between 1 and 65535.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.VirtualHost),
                "RabbitMQ VirtualHost is required.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.UserName),
                "RabbitMQ UserName is required.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.Password),
                "RabbitMQ Password is required.")
            .ValidateOnStart();

        services.AddSingleton<IRabbitMqConnectionFactory>(serviceProvider =>
        {
            var settings = serviceProvider
                .GetRequiredService<
                    Microsoft.Extensions.Options.IOptions<RabbitMqSettings>>()
                .Value;

            return new RabbitMqConnectionFactory(settings);
        });

        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();

        services.AddOptions<OpenRouterSettings>()
    .Bind(configuration.GetSection(OpenRouterSettings.SectionName))
    .Validate(
        settings => !string.IsNullOrWhiteSpace(settings.ApiKey),
        "OpenRouter API key is required.")
    .Validate(
        settings => !string.IsNullOrWhiteSpace(settings.Model),
        "OpenRouter model is required.")
    .Validate(
        settings => Uri.TryCreate(
            settings.BaseUrl,
            UriKind.Absolute,
            out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps,
        "OpenRouter BaseUrl must be a valid HTTPS URL.")
    .Validate(
        settings => settings.MinimumConfidence is >= 0 and <= 1,
        "MinimumConfidence must be between 0 and 1.")
    .Validate(
        settings => settings.TimeoutSeconds is > 0 and <= 300,
        "TimeoutSeconds must be between 1 and 300.");
    //.ValidateOnStart();

        services.AddHttpClient<IAiTicketAnalysisService, OpenRouterAiTicketAnalysisService>(
            (serviceProvider, httpClient) =>
            {
                var settings = serviceProvider
                    .GetRequiredService<
                        Microsoft.Extensions.Options.IOptions<OpenRouterSettings>>()
                    .Value;

                httpClient.BaseAddress = new Uri(settings.BaseUrl);
                httpClient.Timeout = TimeSpan.FromSeconds(
                    settings.TimeoutSeconds);

                httpClient.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue(
                        "Bearer",
                        settings.ApiKey);

                httpClient.DefaultRequestHeaders.Accept.Add(
                    new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue(
                        "application/json"));
            });

        services.AddJwtSettings(configuration);

        return services;
    }

    public static IServiceCollection AddJwtSettings(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .Validate(
                settings =>
                    !string.IsNullOrWhiteSpace(settings.Secret) &&
                    System.Text.Encoding.UTF8.GetByteCount(settings.Secret) >= 32,
                "JWT Secret must contain at least 32 bytes.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.Issuer),
                "JWT Issuer cannot be empty.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.Audience),
                "JWT Audience cannot be empty.")
            .Validate(
                settings => settings.AccessTokenExpirationMinutes > 0,
                "Access token expiration must be greater than zero.")
            .Validate(
                settings => settings.RefreshTokenExpirationDays > 0,
                "Refresh token expiration must be greater than zero.")
            .ValidateOnStart();

        return services;
    }
}
