using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.UnitTests;

public sealed class MachineTests
{
    [Fact]
    public void A_machine_that_has_not_reported_within_the_window_is_offline()
    {
        var machine = new Machine("CONVEYOR-001", "Conveyor Belt 1", "Line 1", Telemetry.Now);
        machine.ApplyTelemetry(new TelemetryRecord("m1", "CONVEYOR-001", Telemetry.Now, Telemetry.Now, 70, true, 1, "test"));
        var window = TimeSpan.FromSeconds(10);

        Assert.Equal(ConnectionStatus.Online, machine.GetConnectionStatus(Telemetry.Now.AddSeconds(10), window));
        Assert.Equal(ConnectionStatus.Offline, machine.GetConnectionStatus(Telemetry.Now.AddSeconds(11), window));
    }

    [Fact]
    public void A_machine_that_never_reported_is_offline() =>
        Assert.Equal(
            ConnectionStatus.Offline,
            new Machine("CONVEYOR-001", "Conveyor Belt 1", "Line 1", Telemetry.Now).GetConnectionStatus(Telemetry.Now, TimeSpan.FromSeconds(10)));
}
