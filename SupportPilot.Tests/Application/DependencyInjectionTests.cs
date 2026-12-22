using Microsoft.Extensions.DependencyInjection;
using SupportPilot.Application;
using SupportPilot.Application.Features.Authentication.Login;
using SupportPilot.Application.Features.Authentication.Logout;
using SupportPilot.Application.Features.Authentication.Refresh;
using SupportPilot.Application.Features.Authentication.Register;
using SupportPilot.Application.Features.Departments.Deactivate;
using SupportPilot.Application.Features.Departments.GetAll;
using SupportPilot.Application.Features.Departments.Update;
using SupportPilot.Application.Features.Tickets.AnalyzeTicket;
using SupportPilot.Application.Features.Tickets.AssignTicket;
using SupportPilot.Application.Features.Tickets.CreateTicket;
using SupportPilot.Application.Features.Tickets.GetAllTickets;
using SupportPilot.Application.Features.Tickets.GetTicketById;
using SupportPilot.Application.Features.Tickets.UpdateTicket;
using SupportPilot.Application.Features.Tickets.UpdateTicketStatus;
using SupportPilot.Application.Features.Users.GetAllActiveAgents;
using SupportPilot.Application.Features.Departments.Create;
using SupportPilot.Application.Features.Users.ManageAgentDepartments;
using SupportPilot.Application.Features.AI.Assignment;
using SupportPilot.Application.Features.AI.Analysis;

namespace SupportPilot.Tests.Application;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void AddApplication_ShouldRegisterAllServicesAsScoped()
    {
        // Arrange
        var services = new ServiceCollection();

        var expectedServiceTypes = new[]
        {
            typeof(CreateTicketService),
            typeof(GetTicketByIdService),
            typeof(GetAllTicketsService),
            typeof(RegisterUserService),
            typeof(LoginUserService),
            typeof(RefreshTokenService),
            typeof(LogoutUserService),
            typeof(DepartmentService),
            typeof(UpdateDepartmentService),
            typeof(DeactivateDepartmentService),
            typeof(AssignTicketService),
            typeof(UpdateTicketStatusService),
            typeof(AnalyzeTicketService),
            typeof(UpdateTicketService),
            typeof(GetAllActiveAgentsService),
            typeof(CreateDepartmentService),
            typeof(AssignAgentDepartmentService),
            typeof(RemoveAgentDepartmentService),
            typeof(GetAgentDepartmentsService),
            typeof(SelectAgentForDepartmentService),
            typeof(IAnalyzeAndAssignTicketService)
        };

        // Act
        var result = services.AddApplication();

        // Assert
        Assert.Same(services, result);

        foreach (var serviceType in expectedServiceTypes)
        {
            var descriptor = services.FirstOrDefault(
                service => service.ServiceType == serviceType);

            Assert.NotNull(descriptor);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);

            if (serviceType == typeof(IAnalyzeAndAssignTicketService))
            {
                Assert.Equal(
                    typeof(AnalyzeAndAssignTicketService),
                    descriptor.ImplementationType);
            }
            else
            {
                Assert.Equal(serviceType, descriptor.ImplementationType);
            }
        }

        Assert.Equal(expectedServiceTypes.Length, services.Count);
    }
}
