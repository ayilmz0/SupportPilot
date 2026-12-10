using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Infrastructure;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Data.Repositories;
using SupportPilot.Infrastructure.Redis;
using SupportPilot.Infrastructure.Repositories;
using SupportPilot.Infrastructure.Security;
using Xunit;

namespace SupportPilot.Tests.Infrastructure;

public sealed class DependencyInjectionTests
{
    private static IConfiguration CreateConfiguration(
        bool includeSqlConnection = true,
        bool includeRedisConnection = true)
    {
        var settings = new Dictionary<string, string?>();

        if (includeSqlConnection)
        {
            settings["ConnectionStrings:DefaultConnection"] =
                "Server=(localdb)\\MSSQLLocalDB;Database=SupportPilotTests;Trusted_Connection=True;";
        }

        if (includeRedisConnection)
        {
            settings["Redis:ConnectionString"] = "localhost:6379";
        }

        settings["Jwt:Secret"] =
            "ThisIsATestSecretKeyThatIsLongEnoughForHmacSha256";

        settings["Jwt:Issuer"] = "SupportPilot.Tests";
        settings["Jwt:Audience"] = "SupportPilot.Tests";
        settings["Jwt:AccessTokenExpirationMinutes"] = "15";
        settings["Jwt:RefreshTokenExpirationDays"] = "7";

        return new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
    }

    [Fact]
    public void AddInfrastructure_WhenDefaultConnectionIsMissing_ShouldThrow()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(
            includeSqlConnection: false);

        Assert.Throws<InvalidOperationException>(
            () => services.AddInfrastructure(configuration));
    }

    [Fact]
    public void AddInfrastructure_WhenRedisConnectionIsMissing_ShouldThrow()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(
            includeRedisConnection: false);

        Assert.Throws<InvalidOperationException>(
            () => services.AddInfrastructure(configuration));
    }

    [Fact]
    public void AddInfrastructure_ShouldRegisterRepositoriesAsScoped()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration();

        services.AddInfrastructure(configuration);

        AssertScoped<ITicketRepository, TicketRepository>(services);
        AssertScoped<IUserRepository, UserRepository>(services);
        AssertScoped<IRefreshTokenRepository, RefreshTokenRepository>(services);
        AssertScoped<IDepartmentRepository, DepartmentRepository>(services);
        AssertScoped<IRevokedAccessTokenRepository, RevokedAccessTokenRepository>(services);
    }

    [Fact]
    public void AddInfrastructure_ShouldRegisterSecurityServicesAsScoped()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration();

        services.AddInfrastructure(configuration);

        AssertScoped<IPasswordHasher, BCryptPasswordHasher>(services);
        AssertScoped<IJwtTokenGenerator, JwtTokenGenerator>(services);
        AssertScoped<IRefreshTokenGenerator, RefreshTokenGenerator>(services);
    }

    [Fact]
    public void AddInfrastructure_ShouldRegisterRedisServiceAsScoped()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration();

        services.AddInfrastructure(configuration);

        AssertScoped<IRedisService, RedisService>(services);
    }

    [Fact]
    public void AddInfrastructure_ShouldRegisterRedisConnectionAsSingleton()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration();

        services.AddInfrastructure(configuration);

        var descriptor = services.SingleOrDefault(
            service => service.ServiceType == typeof(RedisConnection));

        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddInfrastructure_ShouldRegisterAppDbContext()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration();

        services.AddInfrastructure(configuration);

        var descriptor = services.SingleOrDefault(
            service => service.ServiceType == typeof(AppDbContext));

        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void AddInfrastructure_ShouldBindJwtSettings()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration();

        services.AddInfrastructure(configuration);

        using var serviceProvider = services.BuildServiceProvider();

        var jwtSettings = serviceProvider
            .GetRequiredService<IOptions<JwtSettings>>()
            .Value;

        Assert.Equal("ThisIsATestSecretKeyThatIsLongEnoughForHmacSha256",
            jwtSettings.Secret);
        Assert.Equal("SupportPilot.Tests", jwtSettings.Issuer);
        Assert.Equal("SupportPilot.Tests", jwtSettings.Audience);
        Assert.Equal(15, jwtSettings.AccessTokenExpirationMinutes);
        Assert.Equal(7, jwtSettings.RefreshTokenExpirationDays);
    }

    private static void AssertScoped<TService, TImplementation>(
        IServiceCollection services)
        where TService : class
        where TImplementation : class, TService
    {
        var descriptor = services.SingleOrDefault(
            service => service.ServiceType == typeof(TService));

        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        Assert.Equal(typeof(TImplementation), descriptor.ImplementationType);
    }


    [Fact]
    public void AddInfrastructure_ShouldConfigureAppDbContextWithSqlServer()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration();

        services.AddInfrastructure(configuration);

        using var serviceProvider = services.BuildServiceProvider();

        using var scope = serviceProvider.CreateScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Equal(
            "Microsoft.EntityFrameworkCore.SqlServer",
            dbContext.Database.ProviderName);
    }


    [Fact]
    public async Task AddInfrastructure_ShouldResolveRedisConnectionAsSingleton()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration();

        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var serviceProvider = services.BuildServiceProvider();

        var firstInstance = serviceProvider
            .GetRequiredService<RedisConnection>();

        var secondInstance = serviceProvider
            .GetRequiredService<RedisConnection>();

        Assert.Same(firstInstance, secondInstance);
    }
}
