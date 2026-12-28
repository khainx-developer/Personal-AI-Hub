using PersonalAIHub.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWorker();
builder.Build().Run();
