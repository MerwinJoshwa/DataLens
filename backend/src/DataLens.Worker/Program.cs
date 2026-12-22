using DataLens.Application;
using DataLens.Infrastructure;
using DataLens.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<JobWorkerService>();

var host = builder.Build();
host.Run();
