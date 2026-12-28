using PersonalAIHub.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWorker(builder.Configuration);
builder.Build().Run();
