using MassTransit;
using PulseForms.Infrastructure;
using PulseForms.Worker;

var builder = WebApplication.CreateBuilder(args);
builder.AddDefaults("pulseforms-worker");
builder.AddDatabase<WorkerDb>("worker");
builder.AddMessaging<WorkerDb>(x => x.AddConsumer<SurveyChangedConsumer>());
builder.Services.AddWorkerApplication();
var app = builder.Build();
app.UseDefaults();
await app.InitializeDatabase<WorkerDb>();
app.Run();
