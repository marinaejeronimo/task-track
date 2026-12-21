namespace TaskTrack.Application.Auth;

public sealed record AuthResponse(string Token, DateTimeOffset ExpiresAt);
