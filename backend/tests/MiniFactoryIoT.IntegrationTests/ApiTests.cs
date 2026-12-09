using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MiniFactoryIoT.IntegrationTests;

[Collection(FactoryCollection.Name)]
public sealed class ApiTests(FactoryFixture factory)
{
    [Fact]
    public async Task The_seeded_machine_is_listed()
    {
        var machines = await factory.Http.GetFromJsonAsync<JsonElement[]>("/api/machines", TestContext.Current.CancellationToken);

        var machine = Assert.Single(machines!);
        Assert.Equal("CONVEYOR-001", machine.GetProperty("machineId").GetString());
        Assert.Equal("Conveyor Belt 1", machine.GetProperty("name").GetString());
    }

    [Fact]
    public async Task An_unknown_machine_is_404()
    {
        var response = await factory.Http.GetAsync("/api/machines/NOPE", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/machines/CONVEYOR-001/telemetry?take=0")]
    [InlineData("/api/machines/CONVEYOR-001/telemetry?take=501")]
    [InlineData("/api/alarms?status=sleeping")]
    public async Task Bad_query_values_are_400(string url)
    {
        var response = await factory.Http.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Health_reports_the_database_and_the_broker()
    {
        var health = await factory.Http.GetFromJsonAsync<JsonElement>("/health", TestContext.Current.CancellationToken);

        Assert.Equal("Healthy", health.GetProperty("checks").GetProperty("database").GetProperty("status").GetString());
        Assert.Equal("Healthy", health.GetProperty("checks").GetProperty("telemetry-source").GetProperty("status").GetString());
    }
}
