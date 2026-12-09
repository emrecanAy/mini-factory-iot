using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace MiniFactoryIoT.IntegrationTests;

/// <summary>MQTT broker → API → PostgreSQL → REST and SignalR, with real containers.</summary>
[Collection(FactoryCollection.Name)]
public sealed class TelemetryPipelineTests(FactoryFixture factory)
{
    private const string MachineUrl = $"/api/machines/{FactoryFixture.MachineId}";

    [Fact]
    public async Task A_published_reading_is_stored_and_becomes_the_machine_state()
    {
        var messageId = Guid.NewGuid().ToString();

        await factory.PublishAsync(FactoryFixture.Reading(71.5, messageId, produced: 4242));

        await Eventually.TrueAsync(async () => (await TelemetryAsync()).Any(t => t.GetProperty("messageId").GetString() == messageId));
        var machine = await factory.Http.GetFromJsonAsync<JsonElement>(MachineUrl, TestContext.Current.CancellationToken);
        Assert.Equal(4242, machine.GetProperty("totalProduced").GetInt64());
        Assert.Equal(71.5, machine.GetProperty("temperatureCelsius").GetDouble());
        Assert.Equal("Online", machine.GetProperty("connectionStatus").GetString());

        var stored = (await TelemetryAsync()).Single(t => t.GetProperty("messageId").GetString() == messageId);
        Assert.NotEqual(stored.GetProperty("deviceTimestampUtc").GetString(), stored.GetProperty("receivedAtUtc").GetString());
    }

    [Fact]
    public async Task The_same_message_sent_twice_is_stored_once()
    {
        var messageId = Guid.NewGuid().ToString();
        var reading = FactoryFixture.Reading(72, messageId);

        await factory.PublishAsync(reading);
        await factory.PublishAsync(reading);
        var marker = Guid.NewGuid().ToString();
        await factory.PublishAsync(FactoryFixture.Reading(72, marker));

        // Messages are processed in order, so once the marker is stored both copies have been handled.
        await Eventually.TrueAsync(async () => (await TelemetryAsync()).Any(t => t.GetProperty("messageId").GetString() == marker));
        Assert.Single(await TelemetryAsync(), t => t.GetProperty("messageId").GetString() == messageId);
    }

    [Fact]
    public async Task Broken_json_does_not_stop_the_next_valid_message()
    {
        await factory.PublishRawAsync("{ this is not json");
        await factory.PublishRawAsync("""{"messageId":"missing-fields"}""");
        var messageId = Guid.NewGuid().ToString();
        await factory.PublishAsync(FactoryFixture.Reading(73, messageId));

        await Eventually.TrueAsync(async () => (await TelemetryAsync()).Any(t => t.GetProperty("messageId").GetString() == messageId));
    }

    [Fact]
    public async Task Readings_for_an_unregistered_machine_are_not_stored()
    {
        var ghost = Guid.NewGuid().ToString();
        await factory.PublishAsync(FactoryFixture.Reading(70, ghost, machineId: "GHOST-9"), "factory/line-1/ghost-9/telemetry");
        var marker = Guid.NewGuid().ToString();
        await factory.PublishAsync(FactoryFixture.Reading(70, marker));

        await Eventually.TrueAsync(async () => (await TelemetryAsync()).Any(t => t.GetProperty("messageId").GetString() == marker));
        var response = await factory.Http.GetAsync("/api/machines/GHOST-9", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Hot_readings_open_one_alarm_per_severity_and_cooling_resolves_them()
    {
        await factory.PublishAsync(FactoryFixture.Reading(88));
        await factory.PublishAsync(FactoryFixture.Reading(89));
        await factory.PublishAsync(FactoryFixture.Reading(90));
        await factory.PublishAsync(FactoryFixture.Reading(97));

        await Eventually.TrueAsync(async () => (await OpenAlarmsAsync()).Count == 2);
        var open = await OpenAlarmsAsync();
        Assert.Single(open, a => a.GetProperty("severity").GetString() == "Warning");
        Assert.Single(open, a => a.GetProperty("severity").GetString() == "Critical");

        await factory.PublishAsync(FactoryFixture.Reading(70));

        await Eventually.TrueAsync(async () => (await OpenAlarmsAsync()).Count == 0);
        var history = await factory.Http.GetFromJsonAsync<JsonElement[]>(
            $"{MachineUrl}/alarms?take=20", TestContext.Current.CancellationToken);
        Assert.Contains(history!, a => a.GetProperty("status").GetString() == "Resolved");
    }

    [Fact]
    public async Task The_dashboard_receives_live_updates_over_signalr()
    {
        await using var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Http.BaseAddress!, "/hubs/machines"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Api.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        var update = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var messageId = Guid.NewGuid().ToString();
        hub.On<JsonElement>("TelemetryUpdated", payload =>
        {
            if (payload.GetProperty("telemetry").GetProperty("messageId").GetString() == messageId)
            {
                update.TrySetResult(payload);
            }
        });
        await hub.StartAsync(TestContext.Current.CancellationToken);
        await hub.InvokeAsync("JoinMachine", FactoryFixture.MachineId, TestContext.Current.CancellationToken);

        await factory.PublishAsync(FactoryFixture.Reading(74.2, messageId, produced: 777));

        var received = await update.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        Assert.Equal(777, received.GetProperty("machine").GetProperty("totalProduced").GetInt64());
        Assert.Equal(74.2, received.GetProperty("telemetry").GetProperty("temperatureCelsius").GetDouble());
    }

    private async Task<List<JsonElement>> TelemetryAsync() =>
        [.. (await factory.Http.GetFromJsonAsync<JsonElement[]>($"{MachineUrl}/telemetry?take=500", TestContext.Current.CancellationToken))!];

    private async Task<List<JsonElement>> OpenAlarmsAsync() =>
        [.. (await factory.Http.GetFromJsonAsync<JsonElement[]>("/api/alarms?status=open", TestContext.Current.CancellationToken))!];
}
