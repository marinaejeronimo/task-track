using System.Text.Json.Serialization;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Tasks;

// Required, so a missing status is rejected instead of becoming Todo and reopening a Done task.
public sealed record ChangeStatusRequest([property: JsonRequired] TaskItemStatus Status);
