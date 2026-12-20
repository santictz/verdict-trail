using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VerdictTrail.Web.Tests;

// scripts/check-dashboard.sh also checks the address the real server listens on.
public class HostTests(WebApplicationFactory<Program> host) : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("localhost", HttpStatusCode.OK)]
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("invalid.example", HttpStatusCode.BadRequest)]
    public async Task AnswersOnlyToLocalNames(string name, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Host = name;

        using var response = await host.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }
}
