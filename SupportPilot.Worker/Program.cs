using SupportPilot.Infrastructure;
using SupportPilot.Worker;
using SupportPilot.Worker.Messaging;

var builder = Host.CreateApplicationBuilder(args);

// SQL Server, Redis, RabbitMQ ve diğer infrastructure servisleri.
builder.Services.AddInfrastructure(builder.Configuration);

// Mevcut token temizleme servisi.
builder.Services.AddHostedService<Worker>();

// RabbitMQ ticket event consumer.
builder.Services.AddHostedService<TicketEventConsumer>();

var host = builder.Build();

host.Run();
