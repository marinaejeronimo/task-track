using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using TaskTrack.Application.Abstractions;
using TaskTrack.Infrastructure.Persistence;

namespace TaskTrack.Tasks.Api.Tests;

/// <summary>Runs the real API pipeline in memory, with the database and the clock replaced by fakes.</summary>
public sealed class TasksApiFactory : WebApplicationFactory<Program>
{
    public static readonly DateOnly Today = new(2026, 3, 10);

    public InMemoryTaskRepository Tasks { get; } = new();

    public IDatabaseInitializer DatabaseInitializer { get; } = Substitute.For<IDatabaseInitializer>();

    public HttpClient CreateClientFor(Guid userId) => CreateClientWithToken(TestTokens.Create(userId.ToString()));

    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Key", TestTokens.SigningKey);
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ITaskRepository>(Tasks));
            services.Replace(ServiceDescriptor.Singleton(DatabaseInitializer));
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(
                new FakeTimeProvider(new DateTimeOffset(Today, new TimeOnly(12, 0), TimeSpan.Zero))));
        });
    }
}
