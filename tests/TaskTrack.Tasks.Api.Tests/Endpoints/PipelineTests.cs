using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TaskTrack.Application.Tasks;
using TaskTrack.Domain.Entities;
using TaskTrack.Tests.Shared;

namespace TaskTrack.Tasks.Api.Tests.Endpoints;

public sealed class PipelineTests : IDisposable
{
    private readonly TasksApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Health_Anonymous_Returns200()
    {
        var response = await _factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Startup_Always_RunsDatabaseInitializerOnce()
    {
        _factory.CreateClient();

        await _factory.DatabaseInitializer.Received(1).InitializeAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Startup_MissingJwtKey_FailsWithoutTouchingTheDatabase()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseSetting("Jwt:Key", string.Empty));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

        await _factory.DatabaseInitializer.DidNotReceive().InitializeAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnyEndpoint_UnhandledException_Returns500ProblemWithoutInternalDetails()
    {
        var taskService = Substitute.For<ITaskService>();
        taskService.ListAsync(Arg.Any<Guid>(), Arg.Any<TaskItemStatus?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("secret internal detail"));
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.Replace(ServiceDescriptor.Singleton(taskService))));
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/tasks");
        request.Headers.Authorization = new("Bearer", TestTokens.Create(Guid.NewGuid().ToString()));

        var response = await factory.CreateClient().SendAsync(request);

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("secret internal detail", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("http://localhost:4200", "PATCH", true)]
    [InlineData("http://localhost:4200", "DELETE", true)]
    [InlineData("http://evil.example", "DELETE", false)]
    public async Task Preflight_FromOrigin_IsAllowedOnlyForTheFrontend(string origin, string method, bool allowed)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/tasks");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(origins!));
        }
    }

    [Theory]
    [InlineData("Development", "/openapi/v1.json", HttpStatusCode.OK)]
    [InlineData("Development", "/scalar", HttpStatusCode.OK)]
    [InlineData("Production", "/openapi/v1.json", HttpStatusCode.NotFound)]
    [InlineData("Production", "/scalar", HttpStatusCode.NotFound)]
    public async Task ApiDocumentation_ByEnvironment_IsOnlyAvailableInDevelopment(
        string environment, string url, HttpStatusCode expected)
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));

        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task OpenApiDocument_TaskStatus_IsDescribedByItsNames()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

        var document = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        var names = document.GetProperty("components").GetProperty("schemas")
            .GetProperty(nameof(TaskItemStatus)).GetProperty("enum").EnumerateArray().Select(name => name.GetString());
        Assert.Equal(["Todo", "InProgress", "Done"], names);
    }
}
