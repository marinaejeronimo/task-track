namespace TaskTrack.Application.Abstractions;

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);
