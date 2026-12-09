using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MQTTnet;
using MQTTnet.Protocol;
using Testcontainers.PostgreSql;

namespace MiniFactoryIoT.IntegrationTests;

/// <summary>
/// Real infrastructure for the tests: PostgreSQL and Mosquitto in containers, and the API running
/// in memory against them. Messages go through the real broker, just like in the demo.
/// </summary>
public sealed class FactoryFixture : IAsyncLifetime
{
    public const string MachineId = "CONVEYOR-001";
    public const string Topic = "factory/line-1/conveyor-001/telemetry";

    private const string MosquittoConfig = """
        listener 1883 0.0.0.0
        allow_anonymous true
        persistence false
        """;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();

    private readonly IContainer _mosquitto = new ContainerBuilder("eclipse-mosquitto:2.0")
        .WithPortBinding(1883, true)
        .WithResourceMapping(Encoding.UTF8.GetBytes(MosquittoConfig), "/mosquitto/config/mosquitto.conf")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("running"))
        .Build();

    private IMqttClient? _publisher;

    public WebApplicationFactory<Program> Api { get; private set; } = null!;

    public HttpClient Http { get; private set; } = null!;

    public string MqttHost => _mosquitto.Hostname;

    public int MqttPort => _mosquitto.GetMappedPublicPort(1883);

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _mosquitto.StartAsync());

        Api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
            builder.UseSetting("Mqtt:Host", MqttHost);
            builder.UseSetting("Mqtt:Port", MqttPort.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.UseSetting("Mqtt:ClientId", $"api-tests-{Guid.NewGuid():N}");
        });
        Http = Api.CreateClient();

        _publisher = new MqttClientFactory().CreateMqttClient();
        await _publisher.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer(MqttHost, MqttPort).Build());

        // Wait until the API has subscribed, so the first test's message is not published into the void.
        await Eventually.TrueAsync(async () =>
        {
            var health = await Http.GetFromJsonAsync<JsonElement>("/health");
            return health.GetProperty("status").GetString() == "Healthy";
        }, TimeSpan.FromSeconds(30));
    }

    public Task PublishAsync(object payload, string topic = Topic) =>
        PublishRawAsync(JsonSerializer.Serialize(payload), topic);

    public async Task PublishRawAsync(string payload, string topic = Topic)
    {
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();
        await _publisher!.PublishAsync(message);
    }

    public static object Reading(
        double temperature, string? messageId = null, long produced = 100, string machineId = MachineId, bool isRunning = true) => new
        {
            messageId = messageId ?? Guid.NewGuid().ToString(),
            machineId,
            timestampUtc = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture),
            temperatureCelsius = temperature,
            isRunning,
            totalProduced = produced,
            source = "integration-test",
        };

    public async ValueTask DisposeAsync()
    {
        _publisher?.Dispose();
        Http?.Dispose();
        if (Api is not null)
        {
            await Api.DisposeAsync();
        }

        await _mosquitto.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class FactoryCollection : ICollectionFixture<FactoryFixture>
{
    public const string Name = "factory";
}

internal static class Eventually
{
    public static async Task TrueAsync(Func<Task<bool>> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (true)
        {
            try
            {
                if (await condition())
                {
                    return;
                }
            }
            catch (HttpRequestException) when (DateTime.UtcNow < deadline)
            {
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The condition did not become true in time.");
            }

            await Task.Delay(200);
        }
    }
}
