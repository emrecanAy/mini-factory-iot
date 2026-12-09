using System.Globalization;
using System.Text.Json;
using MiniFactoryIoT.Simulator;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine(SimulatorOptions.Usage);
    return 0;
}

SimulatorOptions options;
try
{
    options = SimulatorOptions.Parse(args);
}
catch (Exception ex) when (ex is ArgumentException or FormatException)
{
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine(SimulatorOptions.Usage);
    return 1;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

var random = options.Seed is { } seed ? new Random(seed) : new Random();
var model = new ConveyorModel(random);
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);

using var client = new MqttClientFactory().CreateMqttClient();
var connectOptions = new MqttClientOptionsBuilder()
    .WithTcpServer(options.BrokerHost, options.BrokerPort)
    .WithClientId($"simulator-{options.MachineId.ToLowerInvariant()}-{Environment.ProcessId}")
    .WithProtocolVersion(MqttProtocolVersion.V500)
    .WithCleanStart(true)
    .Build();

Console.WriteLine($"Simulating {options.MachineId}: publishing to {options.Topic} on {options.BrokerHost}:{options.BrokerPort} every {options.IntervalSeconds}s. Ctrl+C stops.");
Console.WriteLine("The production counter starts at 0 on every run; that is fine for a demo.");

var sent = 0;
using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.IntervalSeconds));
try
{
    do
    {
        if (!client.IsConnected && !await TryConnectAsync())
        {
            continue;
        }

        model.Step();
        var payload = new
        {
            messageId = Guid.NewGuid().ToString(),
            machineId = options.MachineId,
            timestampUtc = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            temperatureCelsius = Math.Round(model.TemperatureCelsius, 1),
            isRunning = model.IsRunning,
            totalProduced = model.TotalProduced,
            source = "simulator",
        };

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(options.Topic)
            .WithPayload(JsonSerializer.SerializeToUtf8Bytes(payload, json))
            .WithContentType("application/json")
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

        try
        {
            await client.PublishAsync(message, stop.Token);
            sent++;
            var marker = payload.temperatureCelsius >= 95 ? "  CRITICAL" : payload.temperatureCelsius >= 85 ? "  WARNING" : "";
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{DateTime.Now:HH:mm:ss}  {payload.temperatureCelsius,5:0.0} °C  {(payload.isRunning ? "running" : "stopped"),-7}  produced {payload.totalProduced,5}{marker}"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.Error.WriteLine($"Publish failed: {ex.Message}");
        }

        if (options.Count > 0 && sent >= options.Count)
        {
            break;
        }
    }
    while (await timer.WaitForNextTickAsync(stop.Token));
}
catch (OperationCanceledException)
{
    // Ctrl+C
}

if (client.IsConnected)
{
    await client.DisconnectAsync();
}

Console.WriteLine($"Stopped after {sent} messages.");
return 0;

async Task<bool> TryConnectAsync()
{
    try
    {
        await client.ConnectAsync(connectOptions, stop.Token);
        Console.WriteLine("Connected to the broker.");
        return true;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        Console.Error.WriteLine($"Broker not reachable ({ex.Message}); retrying.");
        return false;
    }
}
