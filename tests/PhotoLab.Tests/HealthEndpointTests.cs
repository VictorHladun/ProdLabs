using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PhotoLab.Tests;

public class HealthEndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_ReturnsOk()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Metrics_ExposesPhotolabMetrics()
    {
        using var client = factory.CreateClient();

        var body = await client.GetStringAsync("/metrics");

        Assert.Contains("photolab_queue_length", body);
    }

    [Fact]
    public async Task ListPhotos_ReturnsOk()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/photos");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
