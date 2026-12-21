using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scalar.AspNetCore;
using TaskTrack.Api.Common.Errors;

namespace TaskTrack.Api.Common;

/// <summary>The HTTP setup shared by both APIs.</summary>
public static class ApiDefaultsExtensions
{
    public static IServiceCollection AddApiDefaults(this IServiceCollection services, IConfiguration configuration)
    {
        // Enums travel as names. Controllers read the first options, the OpenAPI document reads the second.
        var enumConverter = new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false);
        services.AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(enumConverter));
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(enumConverter));

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddOpenApi();

        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

        return services;
    }

    public static WebApplication UseApiDefaults(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.MapControllers();

        return app;
    }
}
