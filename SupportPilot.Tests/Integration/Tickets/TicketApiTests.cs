using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Tests.Integration.Infrastructure;

namespace SupportPilot.Tests.Integration.Tickets;

public sealed class TicketApiTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    private const string AllowedOrigin = "http://localhost:53562";
    private const string Password = "TestPassword123!";

    public TicketApiTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.InitializeDatabase();
    }

    [Fact]
    public async Task CreateTicket_ShouldReturnCreatedAndPersistTicket()
    {
        using var client = await CreateAuthenticatedCustomerAsync();

        var request = new
        {
            Title = "Integration Test Ticket",
            Description = "Ticket created by integration test."
        };

        using var response = await client.PostAsJsonAsync(
            "/api/Tickets",
            request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var responseBody =
            await response.Content.ReadFromJsonAsync<JsonElement>();

        var ticketId = responseBody.GetProperty("id").GetGuid();

        Assert.NotEqual(Guid.Empty, ticketId);

        using var detailResponse = await client.GetAsync(
            $"/api/Tickets/{ticketId}");

        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);

        var detail =
            await detailResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            request.Title,
            detail.GetProperty("title").GetString());

        Assert.Equal(
            request.Description,
            detail.GetProperty("description").GetString());
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnOnlyCurrentCustomerTickets()
    {
        using var firstCustomer = await CreateAuthenticatedCustomerAsync();
        using var secondCustomer = await CreateAuthenticatedCustomerAsync();

        var firstTicketId = await CreateTicketAsync(
            firstCustomer,
            "First Customer Ticket");

        var secondTicketId = await CreateTicketAsync(
            secondCustomer,
            "Second Customer Ticket");

        using var response = await firstCustomer.GetAsync("/api/Tickets");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body =
            await response.Content.ReadFromJsonAsync<JsonElement>();

        var items = body.GetProperty("items");

        var returnedTicketIds = items
            .EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ToList();

        Assert.Contains(firstTicketId, returnedTicketIds);
        Assert.DoesNotContain(secondTicketId, returnedTicketIds);
    }

    [Fact]
    public async Task Agent_ShouldAnalyzeAndResolveAssignedTicket()
    {
        using var customer = await CreateAuthenticatedCustomerAsync();

        var agent = await CreateAuthenticatedAgentAsync();

        using var agentClient = agent.Client;

        var ticketId = await CreateTicketAsync(
            customer,
            "Agent Integration Test Ticket");

        await AssignTicketToAgentAsync(
            ticketId,
            agent.AgentId,
            agent.DepartmentId);

        using var analyzeResponse = await agentClient.PutAsJsonAsync(
            $"/api/Tickets/{ticketId}/analyze",
            new
            {
                Category = TicketCategory.Technical,
                Priority = TicketPriority.High
            });

        Assert.Equal(HttpStatusCode.OK, analyzeResponse.StatusCode);

        using var progressResponse = await agentClient.PutAsJsonAsync(
            $"/api/Tickets/{ticketId}/status",
            new
            {
                Status = TicketStatus.InProgress
            });

        Assert.Equal(HttpStatusCode.OK, progressResponse.StatusCode);

        using var resolveResponse = await agentClient.PutAsJsonAsync(
            $"/api/Tickets/{ticketId}/status",
            new
            {
                Status = TicketStatus.Resolved
            });

        Assert.Equal(HttpStatusCode.OK, resolveResponse.StatusCode);

        using var detailResponse = await agentClient.GetAsync(
            $"/api/Tickets/{ticketId}");

        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);

        var detail =
            await detailResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            (int)TicketStatus.Resolved,
            detail.GetProperty("status").GetInt32());

        Assert.Equal(
            (int)TicketPriority.High,
            detail.GetProperty("priority").GetInt32());

        Assert.NotEqual(
            JsonValueKind.Null,
            detail.GetProperty("resolvedAtUtc").ValueKind);
    }

    [Fact]
    public async Task Customer_ShouldNotUpdateTicketStatus()
    {
        using var customer = await CreateAuthenticatedCustomerAsync();

        var ticketId = await CreateTicketAsync(
            customer,
            "Customer Authorization Test");

        using var response = await customer.PutAsJsonAsync(
            $"/api/Tickets/{ticketId}/status",
            new
            {
                Status = TicketStatus.InProgress
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<HttpClient> CreateAuthenticatedCustomerAsync()
    {
        var client = _factory.CreateClient();

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Origin",
            AllowedOrigin);

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-CSRF-Protection",
            "1");

        var email = $"ticket-test-{Guid.NewGuid():N}@example.com";

        using var registerResponse = await client.PostAsJsonAsync(
            "/api/Authentication/register",
            new
            {
                FirstName = "Integration",
                LastName = "Customer",
                Email = email,
                Password
            });

        Assert.Equal(
            HttpStatusCode.Created,
            registerResponse.StatusCode);

        await LoginAndSetCookiesAsync(client, email);

        return client;
    }


    private async Task<(HttpClient Client, Guid AgentId, Guid DepartmentId)>
        CreateAuthenticatedAgentAsync()
    {
        var email = $"agent-test-{Guid.NewGuid():N}@example.com";

        using (var scope = _factory.Services.CreateScope())
        {
            var services = scope.ServiceProvider;

            var dbContext = services.GetRequiredService<AppDbContext>();
            var passwordHasher = services.GetRequiredService<IPasswordHasher>();

            var agent = new User(
                "Integration",
                "Agent",
                email,
                UserRole.SupportAgent);

            agent.SetPasswordHash(passwordHasher.Hash(Password));

            var department = new Department(
                $"Integration Department {Guid.NewGuid():N}",
                "Department for integration tests.");

            dbContext.Users.Add(agent);
            dbContext.Departments.Add(department);

            await dbContext.SaveChangesAsync();

            // Agent ile departman arasında üyelik oluştur.
            var agentDepartmentRepository =
                services.GetRequiredService<IAgentDepartmentRepository>();

            await agentDepartmentRepository.AssignAsync(
                agent.Id,
                department.Id);

            var agentId = agent.Id;
            var departmentId = department.Id;

            var client = _factory.CreateClient();

            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "Origin",
                AllowedOrigin);

            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "X-CSRF-Protection",
                "1");

            await LoginAndSetCookiesAsync(client, email);

            return (client, agentId, departmentId);
        }
    }


    private async Task LoginAndSetCookiesAsync(
        HttpClient client,
        string email)
    {
        using var loginResponse = await client.PostAsJsonAsync(
            "/api/Authentication/login",
            new
            {
                Email = email,
                Password
            });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        Assert.True(
            loginResponse.Headers.TryGetValues(
                "Set-Cookie",
                out var cookieHeaders));

        var cookies = cookieHeaders!
            .Where(cookie =>
                cookie.StartsWith("supportpilot.access_token=") ||
                cookie.StartsWith("supportpilot.refresh_token="))
            .Select(cookie => cookie.Split(';')[0])
            .ToArray();

        Assert.Contains(
            cookies,
            cookie => cookie.StartsWith("supportpilot.access_token="));

        Assert.Contains(
            cookies,
            cookie => cookie.StartsWith("supportpilot.refresh_token="));

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Cookie",
            string.Join("; ", cookies));
    }

    private async Task AssignTicketToAgentAsync(
        Guid ticketId,
        Guid agentId,
        Guid departmentId)
    {
        using var scope = _factory.Services.CreateScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var ticket = await dbContext.Tickets
            .FirstOrDefaultAsync(ticket => ticket.Id == ticketId);

        Assert.NotNull(ticket);

        ticket.AssignTo(agentId, departmentId);

        await dbContext.SaveChangesAsync();
    }

    private static async Task<Guid> CreateTicketAsync(
        HttpClient client,
        string title)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/Tickets",
            new
            {
                Title = title,
                Description = "Integration test description."
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body =
            await response.Content.ReadFromJsonAsync<JsonElement>();

        return body.GetProperty("id").GetGuid();
    }


    [Fact]
    public async Task Admin_ShouldAssignTicketToAgent()
    {
        using var customer = await CreateAuthenticatedCustomerAsync();

        var agent = await CreateAuthenticatedAgentAsync();
        using var agentClient = agent.Client;

        using var admin = await CreateAuthenticatedAdminAsync();

        var ticketId = await CreateTicketAsync(
            customer,
            "Admin Assignment Integration Test");

        using var response = await admin.PostAsJsonAsync(
            $"/api/Tickets/{ticketId}/assign",
            new
            {
                AgentId = agent.AgentId,
                DepartmentId = agent.DepartmentId
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var ticket = await dbContext.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(ticket => ticket.Id == ticketId);

        Assert.NotNull(ticket);
        Assert.Equal(agent.AgentId, ticket.AssignedAgentId);
        Assert.Equal(agent.DepartmentId, ticket.DepartmentId);
    }

    [Fact]
    public async Task Customer_ShouldNotAssignTicket()
    {
        using var customer = await CreateAuthenticatedCustomerAsync();

        var agent = await CreateAuthenticatedAgentAsync();
        using var agentClient = agent.Client;

        var ticketId = await CreateTicketAsync(
            customer,
            "Customer Assignment Authorization Test");

        using var response = await customer.PostAsJsonAsync(
            $"/api/Tickets/{ticketId}/assign",
            new
            {
                AgentId = agent.AgentId,
                DepartmentId = agent.DepartmentId
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<HttpClient> CreateAuthenticatedAdminAsync()
    {
        var email = $"admin-test-{Guid.NewGuid():N}@example.com";

        using (var scope = _factory.Services.CreateScope())
        {
            var services = scope.ServiceProvider;

            var dbContext = services.GetRequiredService<AppDbContext>();
            var passwordHasher = services.GetRequiredService<IPasswordHasher>();

            var admin = new User(
                "Integration",
                "Admin",
                email,
                UserRole.Admin);

            admin.SetPasswordHash(passwordHasher.Hash(Password));

            dbContext.Users.Add(admin);

            await dbContext.SaveChangesAsync();
        }

        var client = _factory.CreateClient();

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Origin",
            AllowedOrigin);

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-CSRF-Protection",
            "1");

        await LoginAndSetCookiesAsync(client, email);

        return client;
    }
}
