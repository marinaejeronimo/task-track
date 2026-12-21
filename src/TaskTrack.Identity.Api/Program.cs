using TaskTrack.Api.Common;
using TaskTrack.Application.Auth;
using TaskTrack.Identity.Api.RateLimiting;
using TaskTrack.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApiDefaults(builder.Configuration);
builder.Services.AddAuthRateLimit(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDatabaseInitialization();
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddScoped<IAuthService, AuthService>();

var app = builder.Build();

app.UseApiDefaults();

await app.RunAsync();
