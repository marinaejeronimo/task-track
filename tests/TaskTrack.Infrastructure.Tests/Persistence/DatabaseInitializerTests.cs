namespace TaskTrack.Infrastructure.Tests.Persistence;

[Collection(SqlServerCollection.Name)]
[Trait("Category", "Integration")]
public class DatabaseInitializerTests(SqlServerFixture fixture)
{
    private const string DemoEmail = "demo@tasktrack.dev";

    [Fact]
    public async Task InitializeAsync_EmptyServer_SeedsDemoUserWithWorkingPassword()
    {
        var demo = await fixture.CreateRepository().GetByEmailAsync(DemoEmail, CancellationToken.None);

        Assert.NotNull(demo);
        Assert.True(fixture.PasswordHasher.Verify("Demo@123", demo.PasswordHash));
    }

    [Fact]
    public async Task InitializeAsync_AlreadyInitialized_KeepsExistingDemoUser()
    {
        var repository = fixture.CreateRepository();
        var before = await repository.GetByEmailAsync(DemoEmail, CancellationToken.None);

        await fixture.CreateInitializer().InitializeAsync(CancellationToken.None);

        var after = await repository.GetByEmailAsync(DemoEmail, CancellationToken.None);
        Assert.NotNull(before);
        Assert.Equal(before.Id, after?.Id);
        Assert.Equal(before.PasswordHash, after?.PasswordHash);
    }
}
