using Microsoft.AspNetCore.Mvc;
using TaskTrack.Identity.Api.Controllers;

namespace TaskTrack.Identity.Api.Tests.Controllers;

public class HealthControllerTests
{
    [Fact]
    public void Get_WhenCalled_ReturnsOk()
    {
        Assert.IsType<OkObjectResult>(new HealthController().Get());
    }
}
