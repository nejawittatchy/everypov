using EveryPOV.Infrastructure;
using EveryPOV.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddEveryPovInfrastructure(builder.Configuration);
builder.Services.AddHostedService<PhotoProcessingWorker>();

var host = builder.Build();
host.Run();
