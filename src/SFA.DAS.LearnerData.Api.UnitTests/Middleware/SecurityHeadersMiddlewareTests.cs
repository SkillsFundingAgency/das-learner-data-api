using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Moq;
using NUnit.Framework;
using SFA.DAS.LearnerData.Api.Middleware;

namespace SFA.DAS.LearnerData.Api.UnitTests.Middleware;

public class SecurityHeadersMiddlewareTests
{
    [TestCase(null, "nosniff")]
    [TestCase("OtherServer", "nosniff")]
    [TestCase("Microsoft-IIS/10.0", "")]
    public async Task Adds_Nosniff_Only_When_IIS_Is_Not_Providing_It(string? serverSoftware, string expected)
    {
        var context = new DefaultHttpContext();
        if (serverSoftware != null)
        {
            var variables = new Mock<IServerVariablesFeature>();
            variables.Setup(x => x["SERVER_SOFTWARE"]).Returns(serverSoftware);
            context.Features.Set(variables.Object);
        }

        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        context.Response.Headers.XContentTypeOptions.ToString().Should().Be(expected);
        context.Response.Headers.XFrameOptions.ToString().Should().Be("DENY");
    }
}
