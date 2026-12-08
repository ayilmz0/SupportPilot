using SupportPilot.Infrastructure;
using SupportPilot.Worker;

var builder = Host.CreateApplicationBuilder(args);

// SQL Server, repositories and other infrastructure services.
builder.Services.AddInfrastructure(builder.Configuration);

// Background cleanup service.
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

host.Run();
