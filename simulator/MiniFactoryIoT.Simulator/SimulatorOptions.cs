using System.Globalization;

namespace MiniFactoryIoT.Simulator;

internal sealed record SimulatorOptions(
    string MachineId,
    string Line,
    string BrokerHost,
    int BrokerPort,
    double IntervalSeconds,
    int? Seed,
    int Count)
{
    public string Topic => $"factory/{Line}/{MachineId.ToLowerInvariant()}/telemetry";

    public static SimulatorOptions Parse(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
            {
                throw new ArgumentException($"Unexpected argument '{args[i]}'. Use --name value pairs.");
            }

            values[args[i][2..]] = args[++i];
        }

        var broker = values.GetValueOrDefault("broker", "localhost:1883");
        var parts = broker.Split(':');
        var port = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 1883;

        return new SimulatorOptions(
            MachineId: values.GetValueOrDefault("machine-id", "CONVEYOR-001"),
            Line: values.GetValueOrDefault("line", "line-1"),
            BrokerHost: parts[0],
            BrokerPort: port,
            IntervalSeconds: double.Parse(values.GetValueOrDefault("interval-seconds", "2"), CultureInfo.InvariantCulture),
            Seed: values.TryGetValue("seed", out var seed) ? int.Parse(seed, CultureInfo.InvariantCulture) : null,
            Count: int.Parse(values.GetValueOrDefault("count", "0"), CultureInfo.InvariantCulture));
    }

    public const string Usage = """
        Mini Factory IoT machine simulator

          dotnet run -- [--machine-id CONVEYOR-001] [--broker localhost:1883] [--interval-seconds 2]
                        [--line line-1] [--seed 42] [--count 0]

          --machine-id        Machine to simulate. The API only accepts registered machines.
          --broker            MQTT broker host[:port].
          --interval-seconds  Seconds between messages.
          --line              Production line, the second level of the topic.
          --seed              Fixed random seed, to replay the same run.
          --count             Stop after this many messages (0 = run until Ctrl+C).
        """;
}
