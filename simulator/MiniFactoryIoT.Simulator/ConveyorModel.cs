namespace MiniFactoryIoT.Simulator;

/// <summary>
/// A believable-looking conveyor motor. Nothing here is physics; it only has to produce data that
/// behaves like a machine: a temperature that wanders, now and then overheats, cools down when the
/// belt stops, and a production counter that only counts while the belt runs.
/// </summary>
internal sealed class ConveyorModel(Random random)
{
    private const double NormalLow = 65;
    private const double NormalHigh = 85;
    private const double StoppedFloor = 45;

    private int _stoppedTicksLeft;
    private double? _heatPeak;
    private bool _coolingDown;

    public double TemperatureCelsius { get; private set; } = 72;

    public bool IsRunning => _stoppedTicksLeft == 0;

    public long TotalProduced { get; private set; }

    public void Step()
    {
        UpdateRunning();
        UpdateTemperature();

        // Roughly two items every three seconds while the belt moves; none while it stands still.
        if (IsRunning && random.NextDouble() < 0.7)
        {
            TotalProduced += random.Next(1, 3);
        }
    }

    private void UpdateRunning()
    {
        if (_stoppedTicksLeft > 0)
        {
            _stoppedTicksLeft--;
            return;
        }

        // A short stop now and then: a jam, a material change, a break.
        if (_heatPeak is null && random.NextDouble() < 0.02)
        {
            _stoppedTicksLeft = random.Next(4, 10);
        }
    }

    private void UpdateTemperature()
    {
        if (!IsRunning)
        {
            // A stopped motor cools towards the hall temperature.
            TemperatureCelsius = Math.Max(StoppedFloor, TemperatureCelsius - (0.6 + random.NextDouble()));
            return;
        }

        if (_heatPeak is { } peak)
        {
            if (!_coolingDown)
            {
                TemperatureCelsius = Math.Min(peak, TemperatureCelsius + 1.5 + (random.NextDouble() * 1.5));
                _coolingDown = TemperatureCelsius >= peak;
            }
            else
            {
                TemperatureCelsius -= 1.5 + random.NextDouble();
                if (TemperatureCelsius <= 78)
                {
                    _heatPeak = null;
                    _coolingDown = false;
                }
            }

            return;
        }

        // Sometimes a hot spell starts: usually up to a Warning, more rarely past the Critical limit.
        if (random.NextDouble() < 0.035)
        {
            _heatPeak = random.NextDouble() < 0.3 ? 96 + (random.NextDouble() * 4) : 87 + (random.NextDouble() * 5);
            return;
        }

        // Normal operation: a slow random walk pulled back into the 65-85 °C band.
        var pull = (75 - TemperatureCelsius) * 0.08;
        TemperatureCelsius = Math.Clamp(TemperatureCelsius + pull + ((random.NextDouble() - 0.5) * 1.6), NormalLow, NormalHigh - 1);
    }
}
