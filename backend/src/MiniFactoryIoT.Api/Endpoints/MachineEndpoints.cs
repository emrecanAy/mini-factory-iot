using Microsoft.AspNetCore.Http.HttpResults;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Application.Machines;
using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.Api.Endpoints;

internal static class MachineEndpoints
{
    private const int MaxTake = 500;

    public static IEndpointRouteBuilder MapMachineEndpoints(this IEndpointRouteBuilder app)
    {
        var machines = app.MapGroup("/api/machines").WithTags("Machines");

        machines.MapGet("/", async (IFactoryQueries queries, CancellationToken ct) =>
                TypedResults.Ok(await queries.GetMachinesAsync(ct)))
            .WithSummary("All machines with their latest state");

        machines.MapGet("/{machineId}", async Task<IResult> (string machineId, IFactoryQueries queries, CancellationToken ct) =>
                await queries.GetMachineAsync(machineId, ct) is { } machine
                    ? TypedResults.Ok(machine)
                    : MachineNotFound(machineId))
            .Produces<MachineView>()
            .WithSummary("One machine with its latest state and online/offline guess");

        machines.MapGet("/{machineId}/telemetry", async Task<IResult> (
                string machineId, IFactoryQueries queries, CancellationToken ct, int take = 50) =>
            {
                if (!TryTake(take, out var problem))
                {
                    return problem;
                }

                return await queries.GetMachineAsync(machineId, ct) is null
                    ? MachineNotFound(machineId)
                    : TypedResults.Ok(await queries.GetTelemetryAsync(machineId, take, ct));
            })
            .Produces<IReadOnlyList<TelemetryView>>()
            .WithSummary("Latest telemetry records, newest first");

        machines.MapGet("/{machineId}/alarms", async Task<IResult> (
                string machineId, IFactoryQueries queries, CancellationToken ct, int take = 20) =>
            {
                if (!TryTake(take, out var problem))
                {
                    return problem;
                }

                return await queries.GetMachineAsync(machineId, ct) is null
                    ? MachineNotFound(machineId)
                    : TypedResults.Ok(await queries.GetAlarmsAsync(machineId, null, take, ct));
            })
            .Produces<IReadOnlyList<AlarmView>>()
            .WithSummary("Latest alarms of a machine, open and resolved, newest first");

        app.MapGet("/api/alarms", async Task<IResult> (
                IFactoryQueries queries, CancellationToken ct, string? status = null, int take = 50) =>
            {
                if (!TryTake(take, out var problem))
                {
                    return problem;
                }

                AlarmStatus? filter = null;
                if (status is not null)
                {
                    if (!Enum.TryParse<AlarmStatus>(status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                    {
                        return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                        {
                            ["status"] = ["Use 'open' or 'resolved'."],
                        });
                    }

                    filter = parsed;
                }

                return TypedResults.Ok(await queries.GetAlarmsAsync(null, filter, take, ct));
            })
            .WithTags("Alarms")
            .Produces<IReadOnlyList<AlarmView>>()
            .WithSummary("Alarms of every machine, optionally only open or resolved ones");

        return app;
    }

    private static bool TryTake(int take, out IResult problem)
    {
        problem = TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["take"] = [$"Use a number from 1 to {MaxTake}."],
        });
        return take is > 0 and <= MaxTake;
    }

    private static ProblemHttpResult MachineNotFound(string machineId) =>
        TypedResults.Problem($"Machine '{machineId}' does not exist.", statusCode: StatusCodes.Status404NotFound, title: "Machine not found");
}
