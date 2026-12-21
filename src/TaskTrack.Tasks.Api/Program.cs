using TaskTrack.Api.Common;
using TaskTrack.Application.Tasks;
using TaskTrack.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApiDefaults(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDatabaseInitialization();
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddScoped<ITaskService, TaskService>();

var app = builder.Build();

app.UseApiDefaults();

await app.RunAsync();
