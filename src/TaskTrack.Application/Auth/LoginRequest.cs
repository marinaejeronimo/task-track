using System.ComponentModel.DataAnnotations;

namespace TaskTrack.Application.Auth;

public sealed record LoginRequest([Required] string Email, [Required] string Password);
