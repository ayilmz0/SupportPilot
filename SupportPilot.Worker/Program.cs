using SupportPilot.Application;
using SupportPilot.Infrastructure;
using SupportPilot.Worker;
using SupportPilot.Worker.Messaging;

var builder = Host.CreateApplicationBuilder(args);

// Application servisleri.
builder.Services.AddApplication();

// SQL Server, Redis, RabbitMQ ve diğer infrastructure servisleri.
builder.Services.AddInfrastructure(builder.Configuration);

// Token temizleme servisi.
builder.Services.AddHostedService<Worker>();

// RabbitMQ ticket event consumer.
builder.Services.AddHostedService<TicketEventConsumer>();

builder.Services.AddScoped<TicketEventProcessor>();

builder.Services.AddSingleton<TicketEventFailureHandler>();
builder.Services.AddSingleton<
    ITicketEventMessageAcknowledger,
    TicketEventMessageAcknowledger>();

builder.Services.AddSingleton<TicketEventMessageHandler>();

var host = builder.Build();

host.Run();
