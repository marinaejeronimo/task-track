using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskTrack.Api.Common;
using TaskTrack.Api.Common.Errors;
using TaskTrack.Application.Tasks;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Tasks.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tasks")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class TasksController(ITaskService taskService) : ControllerBase
{
    private const string GetTaskRoute = "GetTask";

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TaskResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListAsync(
        [FromQuery] TaskItemStatus? status, CancellationToken cancellationToken) =>
        Ok(await taskService.ListAsync(User.GetRequiredUserId(), status, cancellationToken));

    [HttpGet("{id:guid}", Name = GetTaskRoute)]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await taskService.GetAsync(id, User.GetRequiredUserId(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult();
    }

    [HttpPost]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        var result = await taskService.CreateAsync(User.GetRequiredUserId(), request, cancellationToken);

        return result.IsSuccess
            ? CreatedAtRoute(GetTaskRoute, new { id = result.Value.Id }, result.Value)
            : result.Error.ToProblemResult();
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAsync(
        Guid id, UpdateTaskRequest request, CancellationToken cancellationToken)
    {
        var result = await taskService.UpdateAsync(id, User.GetRequiredUserId(), request, cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult();
    }

    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatusAsync(
        Guid id, ChangeStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await taskService.ChangeStatusAsync(id, User.GetRequiredUserId(), request, cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await taskService.DeleteAsync(id, User.GetRequiredUserId(), cancellationToken);

        return result.IsSuccess ? NoContent() : result.Error.ToProblemResult();
    }
}
