using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scalar.AspNetCore;
using TaskTrack.Api.Common.Enums;
using TaskTrack.Api.Common.Errors;

namespace TaskTrack.Api.Common;

/// <summary>The HTTP setup shared by both APIs.</summary>
public static class ApiDefaultsExtensions
{
    public static IServiceCollection AddApiDefaults(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers(ReadEnumsByName)
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new EnumNameJsonConverterFactory()));

        // Only the OpenAPI document uses these options; it needs this converter to list the enum names.
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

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

    private static void ReadEnumsByName(MvcOptions options)
    {
        var providers = options.ModelBinderProviders;
        var builtIn = providers.OfType<EnumTypeModelBinderProvider>().Single();
        providers[providers.IndexOf(builtIn)] = new EnumNameModelBinderProvider();
    }
}
