using System.Text.Json;
using TaskTrack.Application.Tasks;

namespace TaskTrack.Application.Tests.Tasks;

public class ChangeStatusRequestTests
{
    // Without this, an empty body would become Todo and silently reopen a Done task.
    [Fact]
    public void Deserialize_MissingStatus_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ChangeStatusRequest>("{}"));
    }
}
