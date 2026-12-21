namespace TaskTrack.Application.Abstractions;

public interface IPasswordHasher
{
    /// <summary>
    /// A valid hash that belongs to no user. Verifying against it costs the same as a real
    /// verification, so response time does not reveal whether an email is registered.
    /// </summary>
    string DummyHash { get; }

    string Hash(string password);

    bool Verify(string password, string passwordHash);
}
