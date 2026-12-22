using Microsoft.Extensions.DependencyInjection;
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
using SupportPilot.Application.Features.Users.ManageAgentDepartments;
using SupportPilot.Application.Features.Departments.Create;
using SupportPilot.Application.Features.AI.Assignment;
using SupportPilot.Application.Features.AI.Analysis;

namespace SupportPilot.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services)
    {
        services.AddScoped<CreateTicketService>();
        services.AddScoped<GetTicketByIdService>();
        services.AddScoped<GetAllTicketsService>();
        services.AddScoped<RegisterUserService>();
        services.AddScoped<LoginUserService>();
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<LogoutUserService>();
        services.AddScoped<DepartmentService>();
        services.AddScoped<UpdateDepartmentService>();
        services.AddScoped<DeactivateDepartmentService>();
        services.AddScoped<AssignTicketService>();
        services.AddScoped<UpdateTicketStatusService>();
        services.AddScoped<AnalyzeTicketService>();
        services.AddScoped<UpdateTicketService>();
        services.AddScoped<GetAllActiveAgentsService>();
        services.AddScoped<AssignAgentDepartmentService>();
        services.AddScoped<RemoveAgentDepartmentService>();
        services.AddScoped<GetAgentDepartmentsService>();
        services.AddScoped<CreateDepartmentService>();
        services.AddScoped<SelectAgentForDepartmentService>();
        services.AddScoped<IAnalyzeAndAssignTicketService, AnalyzeAndAssignTicketService>();

        return services;
    }
}