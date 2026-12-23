using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Infrastructure.Data;
using SupportPilot.WebAPI.Services;

namespace SupportPilot.Tests.Integration.Infrastructure;

public sealed class CustomWebApplicationFactory
    : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;

    private readonly Dictionary<string, string?> _originalEnvironmentVariables = new();

    public CustomWebApplicationFactory()
    {
        SetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection",
            "Data Source=:memory:");

        SetEnvironmentVariable(
            "Redis__ConnectionString",
            "localhost:6379,abortConnect=false");

        SetEnvironmentVariable(
            "Jwt__Secret",
            "SupportPilot-Integration-Test-Secret-32Bytes-Minimum");

        SetEnvironmentVariable(
            "Jwt__Issuer",
            "SupportPilot.Tests");

        SetEnvironmentVariable(
            "Jwt__Audience",
            "SupportPilot.Tests");

        SetEnvironmentVariable(
            "Jwt__AccessTokenExpirationMinutes",
            "15");

        SetEnvironmentVariable(
            "Jwt__RefreshTokenExpirationDays",
            "7");

        SetEnvironmentVariable(
            "Security__CookieSecurePolicy",
            "SameAsRequest");

        SetEnvironmentVariable(
            "RabbitMq__UserName",
            "integration-test");

        SetEnvironmentVariable(
            "RabbitMq__Password",
            "integration-test-password");

        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    private void SetEnvironmentVariable(string key, string value)
    {
        _originalEnvironmentVariables[key] =
            Environment.GetEnvironmentVariable(key);

        Environment.SetEnvironmentVariable(key, value);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            // Integration testlerinde gerçek RabbitMQ consumer çalışmasın.
            // Yalnızca TicketAssignedNotificationConsumer kaldırılır.
            var hostedServiceDescriptor = services.FirstOrDefault(
                descriptor =>
                    descriptor.ServiceType == typeof(IHostedService) &&
                    descriptor.ImplementationType ==
                        typeof(TicketAssignedNotificationConsumer));

            if (hostedServiceDescriptor is not null)
            {
                services.Remove(hostedServiceDescriptor);
            }

            // SQLite test veritabanı
            services.RemoveAll<
                IDbContextOptionsConfiguration<AppDbContext>>();

            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddSingleton(_connection);

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(_connection));

            // Gerçek Redis yerine InMemoryRedisService
            services.RemoveAll<IRedisService>();

            services.AddSingleton<IRedisService, InMemoryRedisService>();

            // Gerçek RabbitMQ publisher yerine FakeMessagePublisher
            services.RemoveAll<IMessagePublisher>();

            services.AddSingleton<IMessagePublisher, FakeMessagePublisher>();
        });
    }

    public void InitializeDatabase()
    {
        using var scope = Services.CreateScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        dbContext.Database.EnsureCreated();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();

            foreach (var item in _originalEnvironmentVariables)
            {
                Environment.SetEnvironmentVariable(
                    item.Key,
                    item.Value);
            }
        }
    }
}
