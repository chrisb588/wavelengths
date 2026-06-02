using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Wavelengths.Core.Models;
using Wavelengths.Features.Home;

namespace Wavelengths.Tests.Features.Home;

// Baseline example test. Demonstrates the unit-test conventions for this
// project: one test class per controller/service, AAA structure, and the
// Method_Scenario_Expectation naming pattern. See the test-feature skill for
// how to turn a use case into a full set of cases.
public class HomeControllerTests
{
    [Fact]
    public void Index_WhenRequested_ReturnsView()
    {
        // Arrange
        var controller = new HomeController();

        // Act
        var result = controller.Index();

        // Assert
        Assert.IsType<ViewResult>(result);
    }

    [Fact]
    public void Error_WhenRequested_ReturnsViewWithRequestId()
    {
        // Arrange — Error reads HttpContext.TraceIdentifier, so give the
        // controller a context. This is the pattern for any action that
        // touches HttpContext/User.
        var controller = new HomeController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { TraceIdentifier = "trace-123" },
            },
        };

        // Act
        var result = controller.Error();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ErrorViewModel>(view.Model);
        Assert.Equal("trace-123", model.RequestId);
        Assert.True(model.ShowRequestId);
    }
}
