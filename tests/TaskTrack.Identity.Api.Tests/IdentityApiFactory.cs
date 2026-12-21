using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using TaskTrack.Application.Abstractions;
using TaskTrack.Infrastructure.Persistence;

namespace TaskTrack.Identity.Api.Tests;

/// <summary>Runs the real API pipeline in memory, with the database replaced by fakes.</summary>
public sealed class IdentityApiFactory : WebApplicationFactory<Program>
{
    public InMemoryUserRepository Users { get; } = new();

    public IDatabaseInitializer DatabaseInitializer { get; } = Substitute.For<IDatabaseInitializer>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Key", "api-test-signing-key-with-32-bytes-or-more");
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IUserRepository>(Users));
            services.Replace(ServiceDescriptor.Singleton(DatabaseInitializer));
        });
    }
}
