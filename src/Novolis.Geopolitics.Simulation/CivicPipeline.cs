using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Simulation;

/// <summary>
/// Middle-layer civic period: builds world context and calls Core <see cref="CivicEngine"/>.
/// Apps / AI only enqueue policy changes — they do not settle stocks.
/// </summary>
public static class CivicPipeline
{
    public static void RunMonth(WorldState world, WorldTelemetry telemetry) =>
        CivicPipelineMonth.Run(world, telemetry);
}
