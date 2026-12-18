using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using NUnit.Framework;
using SFA.DAS.LearnerData.Api.Middleware;

namespace SFA.DAS.LearnerData.Api.UnitTests.Middleware;

public class WhenReturningLearnerDataResponses
{
    [TestCase(StatusCodes.Status200OK)]
    [TestCase(StatusCodes.Status400BadRequest)]
    [TestCase(StatusCodes.Status401Unauthorized)]
    public async Task Sets_the_api_security_headers_once(int statusCode)
    {
        using var host = await StartHost(statusCode);
        using var client = host.GetTestClient();

        using var response = await client.PostAsync("https://learner-data.example.org/providers/12345678/learners/by-ids", null);

        ((int)response.StatusCode).Should().Be(statusCode);
        response.Headers.GetValues("Strict-Transport-Security").Should().Equal("max-age=31536000; includeSubDomains");
        response.Headers.GetValues("Content-Security-Policy").Should().Equal("default-src 'none'; frame-ancestors 'none'");
        response.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        response.Headers.GetValues("Referrer-Policy").Should().Equal("no-referrer");
        response.Headers.GetValues("Permissions-Policy").Should().Equal("camera=(), microphone=(), geolocation=()");
        response.Headers.GetValues("X-Permitted-Cross-Domain-Policies").Should().Equal("none");
    }

    [Test]
    public async Task Replaces_existing_security_header_values()
    {
        using var host = await StartHost();

        var context = await host.GetTestServer().SendAsync(http =>
        {
            http.Response.Headers.XFrameOptions = "SAMEORIGIN";
            http.Response.Headers.XContentTypeOptions = "invalid";
            http.Response.Headers["X-Permitted-Cross-Domain-Policies"] = "all";
        });

        var headers = context.Response.Headers;
        headers.XFrameOptions.ToString().Should().Be("DENY");
        headers.XContentTypeOptions.ToString().Should().Be("nosniff");
        headers["X-Permitted-Cross-Domain-Policies"].ToString().Should().Be("none");
    }

    [Test]
    public async Task Does_not_set_hsts_over_http()
    {
        using var host = await StartHost();
        using var client = host.GetTestClient();

        using var response = await client.GetAsync("http://learner-data.example.org/learners");

        response.Headers.Contains("Strict-Transport-Security").Should().BeFalse();
    }

    [Test]
    public async Task Allows_swagger_ui_to_load_its_own_assets()
    {
        using var host = await StartHost();
        using var client = host.GetTestClient();

        using var response = await client.GetAsync("/index.html");

        response.EnsureSuccessStatusCode();
        (await response.Content.ReadAsStringAsync()).Should().Contain("swagger-ui-bundle.js");
        var policy = response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle().Which;
        policy.Should().Contain("default-src 'self'").And.Contain("frame-ancestors 'none'");
    }

    private static Task<IHost> StartHost(int statusCode = StatusCodes.Status200OK) =>
        new HostBuilder().ConfigureWebHost(web => web.UseTestServer().Configure(app =>
        {
            app.UseMiddleware<SecurityHeadersMiddleware>();
            app.UseSwaggerUI(options => options.RoutePrefix = string.Empty);
            app.Run(context =>
            {
                context.Response.StatusCode = statusCode;
                return Task.CompletedTask;
            });
        })).StartAsync();
}
