source "$(dirname "$0")/term-lib.sh"
comment "Start the simulated conveyor belt: one reading per second, ten readings"
prompt; type_out "dotnet run --project simulator/MiniFactoryIoT.Simulator -- --interval-seconds 1 --count 10"
dotnet "$SIMULATOR_DLL" --interval-seconds 1 --count 10 --seed 3
sleep 2
