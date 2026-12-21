using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TaskTrack.Domain.Entities;
using TaskTrack.Tests.Shared;

namespace TaskTrack.Tasks.Api.Tests.Endpoints;

public sealed class TaskEndpointsTests : IDisposable
{
    private const string TasksUrl = "/api/tasks";

    private static readonly Guid UserId = Guid.Parse("6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11");
    private static readonly Guid OtherUserId = Guid.Parse("b2a9d7de-7d0c-4c43-8a39-5b7a3b1f0e22");
    private static readonly DateOnly Today = TasksApiFactory.Today;

    private readonly TasksApiFactory _factory = new();
    private readonly HttpClient _client;

    public TaskEndpointsTests() => _client = _factory.CreateClientFor(UserId);

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Create_ValidTask_Returns201WithTaskAndLocation()
    {
        var response = await _client.PostAsJsonAsync(
            TasksUrl, new { title = "Write report", description = "Quarterly numbers", dueDate = "2026-03-15" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadJsonAsync(response);
        Assert.Equal("Write report", created.GetProperty("title").GetString());
        Assert.Equal("Quarterly numbers", created.GetProperty("description").GetString());
        Assert.Equal("2026-03-15", created.GetProperty("dueDate").GetString());
        Assert.Equal("Todo", created.GetProperty("status").GetString());
        Assert.False(created.GetProperty("isOverdue").GetBoolean());

        Assert.NotNull(response.Headers.Location);
        var found = await _client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Equal(created.GetRawText(), (await ReadJsonAsync(found)).GetRawText());
    }

    [Fact]
    public async Task Create_UserIdInBodyAndQuery_IsIgnoredInFavorOfToken()
    {
        var response = await _client.PostAsJsonAsync(
            $"{TasksUrl}?userId={OtherUserId}", new { title = "Write report", userId = OtherUserId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await _factory.Tasks.ListAsync(UserId, null, CancellationToken.None));
        Assert.Empty(await _factory.Tasks.ListAsync(OtherUserId, null, CancellationToken.None));
    }

    [Theory]
    [InlineData("   ", "2026-03-15", "TaskItem.TitleRequired")]
    [InlineData("Write report", "2026-03-09", "TaskItem.DueDateInPast")]
    public async Task Create_InvalidValue_Returns400ProblemWithCode(string title, string dueDate, string code)
    {
        var response = await _client.PostAsJsonAsync(TasksUrl, new { title, dueDate });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{ not json")]
    [InlineData("{\"title\":\"Write report\",\"dueDate\":\"tomorrow\"}")]
    public async Task Create_MissingTitleOrInvalidJson_Returns400Problem(string json)
    {
        var response = await _client.PostAsync(TasksUrl, Json(json));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_NoFilter_Returns200WithOnlyOwnTasks()
    {
        var overdue = await StoreTaskAsync(UserId, dueDate: Today.AddDays(-1));
        await StoreTaskAsync(OtherUserId);

        var response = await _client.GetAsync(TasksUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var task = Assert.Single((await ReadJsonAsync(response)).EnumerateArray());
        Assert.Equal(overdue.Id, task.GetProperty("id").GetGuid());
        Assert.True(task.GetProperty("isOverdue").GetBoolean());
    }

    [Fact]
    public async Task List_StatusFilter_Returns200WithOnlyThatStatus()
    {
        await StoreTaskAsync(UserId, TaskItemStatus.Todo);
        var inProgress = await StoreTaskAsync(UserId, TaskItemStatus.InProgress);

        var response = await _client.GetAsync($"{TasksUrl}?status=InProgress");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var task = Assert.Single((await ReadJsonAsync(response)).EnumerateArray());
        Assert.Equal(inProgress.Id, task.GetProperty("id").GetGuid());
        Assert.Equal("InProgress", task.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("99")]
    [InlineData("1")]
    [InlineData("Todo,Done")]
    [InlineData("Todo&status=Done")]
    public async Task List_UnknownStatus_Returns400Problem(string status)
    {
        var response = await _client.GetAsync($"{TasksUrl}?status={status}");

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Get_OwnTask_Returns200WithTask()
    {
        var task = await StoreTaskAsync(UserId);

        var response = await _client.GetAsync(UrlOf(task));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(task.Id, (await ReadJsonAsync(response)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Update_OwnTask_Returns200AndStoresNewValues()
    {
        var task = await StoreTaskAsync(UserId);

        var response = await _client.PutAsJsonAsync(UrlOf(task), new { title = "New title", dueDate = "2026-03-20" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("New title", (await ReadJsonAsync(response)).GetProperty("title").GetString());
        var stored = await _factory.Tasks.GetByIdAsync(task.Id, UserId, CancellationToken.None);
        Assert.Equal("New title", stored?.Title);
        Assert.Null(stored?.Description);
        Assert.Equal(new DateOnly(2026, 3, 20), stored?.DueDate);
    }

    [Fact]
    public async Task Update_InvalidValue_Returns400ProblemWithCode()
    {
        var task = await StoreTaskAsync(UserId);

        var response = await _client.PutAsJsonAsync(UrlOf(task), new { title = new string('a', 101) });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "TaskItem.TitleTooLong");
    }

    [Theory]
    [InlineData(TaskItemStatus.Todo, TaskItemStatus.InProgress)]
    [InlineData(TaskItemStatus.InProgress, TaskItemStatus.Todo)]
    public async Task ChangeStatus_AnotherStatus_Returns200AndStoresStatus(TaskItemStatus from, TaskItemStatus to)
    {
        var task = await StoreTaskAsync(UserId, from);

        var response = await _client.PatchAsJsonAsync($"{UrlOf(task)}/status", new { status = to.ToString() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(to.ToString(), (await ReadJsonAsync(response)).GetProperty("status").GetString());
        var stored = await _factory.Tasks.GetByIdAsync(task.Id, UserId, CancellationToken.None);
        Assert.Equal(to, stored?.Status);
    }

    [Fact]
    public async Task ChangeStatus_SameStatus_Returns400ProblemWithCode()
    {
        var task = await StoreTaskAsync(UserId);

        var response = await _client.PatchAsJsonAsync($"{UrlOf(task)}/status", new { status = "Todo" });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "TaskItem.InvalidStatusTransition");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"status\":null}")]
    [InlineData("{\"status\":\"Unknown\"}")]
    [InlineData("{\"status\":0}")]
    public async Task ChangeStatus_MissingOrUnknownStatus_Returns400ProblemAndKeepsStatus(string json)
    {
        var task = await StoreTaskAsync(UserId, TaskItemStatus.Done);

        var response = await _client.PatchAsync($"{UrlOf(task)}/status", Json(json));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
        var stored = await _factory.Tasks.GetByIdAsync(task.Id, UserId, CancellationToken.None);
        Assert.Equal(TaskItemStatus.Done, stored?.Status);
    }

    // Enum parsing would otherwise combine both names into a different status.
    [Fact]
    public async Task ChangeStatus_MoreThanOneStatus_Returns400ProblemAndKeepsStatus()
    {
        var task = await StoreTaskAsync(UserId);

        var response = await _client.PatchAsJsonAsync($"{UrlOf(task)}/status", new { status = "Todo, InProgress" });

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
        var stored = await _factory.Tasks.GetByIdAsync(task.Id, UserId, CancellationToken.None);
        Assert.Equal(TaskItemStatus.Todo, stored?.Status);
    }

    [Fact]
    public async Task Delete_OwnTask_Returns204AndRemovesTask()
    {
        var task = await StoreTaskAsync(UserId);

        var response = await _client.DeleteAsync(UrlOf(task));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await _factory.Tasks.GetByIdAsync(task.Id, UserId, CancellationToken.None));
    }

    [Theory]
    [InlineData("GET", "", null)]
    [InlineData("PUT", "", "{\"title\":\"Hijacked\"}")]
    [InlineData("PATCH", "/status", "{\"status\":\"InProgress\"}")]
    [InlineData("DELETE", "", null)]
    public async Task AnyTaskEndpoint_AnotherUsersTask_Returns404LikeAMissingTaskAndKeepsIt(
        string method, string suffix, string? json)
    {
        var task = await StoreTaskAsync(OtherUserId);

        var anotherUsers = await SendAsync(_client, method, $"{UrlOf(task)}{suffix}", json);
        var missing = await SendAsync(_client, method, $"{TasksUrl}/{Guid.NewGuid()}{suffix}", json);

        var problem = await AssertProblemAsync(anotherUsers, HttpStatusCode.NotFound, "TaskItem.NotFound");
        var missingProblem = await AssertProblemAsync(missing, HttpStatusCode.NotFound, "TaskItem.NotFound");
        Assert.Equal(missingProblem.GetProperty("detail").GetString(), problem.GetProperty("detail").GetString());
        var stored = await _factory.Tasks.GetByIdAsync(task.Id, OtherUserId, CancellationToken.None);
        Assert.Equal(task.Title, stored?.Title);
        Assert.Equal(task.Status, stored?.Status);
    }

    [Theory]
    [InlineData("GET", "/api/tasks", null)]
    [InlineData("GET", "/api/tasks/6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11", null)]
    [InlineData("POST", "/api/tasks", "{\"title\":\"Write report\"}")]
    [InlineData("PUT", "/api/tasks/6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11", "{\"title\":\"Write report\"}")]
    [InlineData("PATCH", "/api/tasks/6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11/status", "{\"status\":\"Done\"}")]
    [InlineData("DELETE", "/api/tasks/6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11", null)]
    public async Task AnyTaskEndpoint_WithoutToken_Returns401Problem(string method, string url, string? json)
    {
        using var anonymous = _factory.CreateClient();

        await ProblemAssert.IsProblemAsync(await SendAsync(anonymous, method, url, json), HttpStatusCode.Unauthorized);
    }

    public static TheoryData<string, string> RejectedTokens => new()
    {
        { "malformed", "not.a.token" },
        { "expired", TestTokens.Create(UserId.ToString(), expiresInMinutes: -10) },
        { "another key", TestTokens.Create(UserId.ToString(), key: "another-signing-key-with-32-bytes-or-more") },
        { "another issuer", TestTokens.Create(UserId.ToString(), issuer: "Someone.Else") },
        { "no sub", TestTokens.Create(sub: null) },
        { "sub is not an id", TestTokens.Create("not-a-guid") },
    };

    [Theory]
    [MemberData(nameof(RejectedTokens))]
    public async Task List_RejectedToken_Returns401Problem(string reason, string token)
    {
        using var client = _factory.CreateClientWithToken(token);

        var response = await client.GetAsync(TasksUrl);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{reason}: got {response.StatusCode}");
        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    private static string UrlOf(TaskItem task) => $"{TasksUrl}/{task.Id}";

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url, string? json)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        request.Content = json is null ? null : Json(json);
        return await client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode expectedStatus, string expectedCode)
    {
        var problem = await ProblemAssert.IsProblemAsync(response, expectedStatus);
        Assert.Equal(expectedCode, problem.GetProperty("code").GetString());
        return problem;
    }

    private async Task<TaskItem> StoreTaskAsync(
        Guid userId, TaskItemStatus status = TaskItemStatus.Todo, DateOnly? dueDate = null)
    {
        var task = TaskItem.Restore(
            Guid.NewGuid(), userId, "Write report", "Quarterly numbers", dueDate ?? Today, status);
        await _factory.Tasks.AddAsync(task, CancellationToken.None);
        return task;
    }
}
