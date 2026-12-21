using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Abstractions;

public interface ITokenService
{
    AccessToken CreateToken(User user);
}
