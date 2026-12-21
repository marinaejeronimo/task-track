using Microsoft.AspNetCore.Mvc;
using TaskTrack.Api.Common.Controllers;

namespace TaskTrack.Api.Common.Tests.Controllers;

public class HealthControllerTests
{
    [Fact]
    public void Get_WhenCalled_ReturnsOk()
    {
        Assert.IsType<OkObjectResult>(new HealthController().Get());
    }
}
