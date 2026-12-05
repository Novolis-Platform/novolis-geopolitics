using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Scenarios;

/// <summary>
/// Deterministic procedural world: ~200 polities, ~1k provinces, continent grids + bridges.
/// Original fiction geography — not derived from any proprietary dataset.
/// </summary>
public static class ProceduralWorldGenerator
{
    internal static readonly string[] Continents =
    [
        "Aurora", "Boreal", "Cinder", "Delta", "Ember", "Frost", "Gale", "Haven",
    ];

    private static readonly string[] Prefixes =
    [
        "Val", "Nor", "Kas", "Mir", "Tor", "Bel", "Zen", "Ara", "Sol", "Kin",
        "Dar", "Lun", "Rav", "Osh", "Pel", "Qui", "Umb", "Wyr", "Xor", "Yul",
    ];

    private static readonly string[] Suffixes =
    [
        "ia", "or", "an", "um", "is", "ara", "enn", "ost", "heim", "gard",
        "mark", "land", "stan", "ovia", "ria", "eth", "une", "arae", "esk", "yr",
    ];

    public const int DefaultSeed = 20260802;
    public const int TargetPolities = 200;
    public const int ProvincesPerPolityMin = 4;
    public const int ProvincesPerPolityMax = 6;

    public static WorldState Generate(int seed = DefaultSeed)
    {
        var rng = new Random(seed);
        var world = new WorldState { Seed = seed, SeedName = "procedural-v2", Day = 0 };

        var politiesPerContinent = TargetPolities / Continents.Length;
        var remainder = TargetPolities % Continents.Length;
        var counters = new ProceduralWorldGeneratorBuild.GenerationCounters();
        var continentProvinceRanges = new List<(int Start, int End)>();

        for (var c = 0; c < Continents.Length; c++)
        {
            var count = politiesPerContinent + (c < remainder ? 1 : 0);
            continentProvinceRanges.Add(
                ProceduralWorldGeneratorBuild.PopulateContinent(world, rng, Continents[c], count, counters));
        }

        ProceduralWorldGeneratorBuild.LinkContinentBridges(world, rng, continentProvinceRanges);
        ProceduralWorldGeneratorBuild.SeedNeighborRelations(world, rng);
        return world;
    }

    public static WorldSeedDto GenerateDto(int seed = DefaultSeed, string attribution = "")
    {
        var world = Generate(seed);
        return WorldSeedLoader.FromWorldState(world, attribution);
    }

    internal static void TryBridgeCells(
        WorldState world,
        Random rng,
        List<ProvinceId> here,
        List<ProvinceId>?[,] cells,
        int row,
        int col,
        int rows,
        int cols)
    {
        if (row < 0 || col < 0 || row >= rows || col >= cols)
        {
            return;
        }

        var there = cells[row, col];
        if (there is null || there.Count == 0 || here.Count == 0)
        {
            return;
        }

        var links = 1 + rng.Next(0, 2);
        for (var i = 0; i < links; i++)
        {
            Link(world, here[rng.Next(here.Count)], there[rng.Next(there.Count)]);
        }
    }

    internal static void Link(WorldState world, ProvinceId a, ProvinceId b)
    {
        if (a == b)
        {
            return;
        }

        var pa = world.Provinces[a.Value];
        var pb = world.Provinces[b.Value];
        if (!pa.Neighbors.Contains(b))
        {
            pa.Neighbors.Add(b);
        }

        if (!pb.Neighbors.Contains(a))
        {
            pb.Neighbors.Add(a);
        }
    }

    internal static bool SharesBorder(WorldState world, PolityId a, PolityId b)
    {
        foreach (var pr in world.Provinces)
        {
            if (pr.OwnerId != a)
            {
                continue;
            }

            foreach (var n in pr.Neighbors)
            {
                if (world.Provinces[n.Value].OwnerId == b)
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static string MakeName(Random rng, int id)
    {
        var name = Prefixes[rng.Next(Prefixes.Length)] + Suffixes[rng.Next(Suffixes.Length)];
        // Ensure uniqueness-ish with id salt when collisions happen in practice.
        if (rng.NextDouble() < 0.15)
        {
            name += Suffixes[rng.Next(Suffixes.Length)];
        }

        return char.ToUpperInvariant(name[0]) + name[1..] + (id % 17 == 0 ? id.ToString() : "");
    }

    /// <summary>Continent-biased resource mix (fiction; not real Earth geology).</summary>
    internal static ResourceVector RollResourceWeights(Random rng, bool coastal, int continentIndex)
    {
        var raw = new double[ResourceKinds.Count];
        for (var i = 0; i < raw.Length; i++)
        {
            raw[i] = 0.4 + rng.NextDouble();
        }

        // Bias by continent index and coast.
        raw[(int)ResourceKind.Food] += continentIndex is 0 or 3 or 7 ? 0.6 : 0.1;
        raw[(int)ResourceKind.Energy] += continentIndex is 2 or 4 ? 0.8 : 0.15;
        raw[(int)ResourceKind.Materials] += continentIndex is 1 or 5 ? 0.7 : 0.2;
        raw[(int)ResourceKind.Rare] += continentIndex is 5 or 6 ? 0.5 : 0.05;
        if (coastal)
        {
            raw[(int)ResourceKind.Goods] += 0.4;
            raw[(int)ResourceKind.Energy] += 0.25;
        }

        raw[(int)ResourceKind.MilitaryGoods] += 0.2 + rng.NextDouble() * 0.3;

        var sum = raw.Sum();
        var v = new ResourceVector();
        for (var i = 0; i < raw.Length; i++)
        {
            v[(ResourceKind)i] = raw[i] / sum;
        }

        return v;
    }
}
