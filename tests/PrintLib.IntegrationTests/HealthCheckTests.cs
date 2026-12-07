using System.Net;

namespace PrintLib.IntegrationTests;

public sealed class HealthCheckTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task ReadinessReportsHealthyWithRealDatabase()
    {
        using var client = api.Factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
