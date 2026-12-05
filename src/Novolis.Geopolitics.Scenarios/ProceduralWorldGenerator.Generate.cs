using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Scenarios;

internal static class ProceduralWorldGeneratorBuild
{
    internal sealed class GenerationCounters
    {
        public int PolityId;
        public int ProvinceId;
    }

    internal static (int Start, int End) PopulateContinent(
        WorldState world,
        Random rng,
        string continent,
        int polityCount,
        GenerationCounters counters)
    {
        var continentStartProvince = counters.ProvinceId;
        var cols = (int)Math.Ceiling(Math.Sqrt(polityCount));
        var rows = (int)Math.Ceiling(polityCount / (double)cols);
        var cellPolities = new PolityId?[rows, cols];
        var cellProvinceLists = new List<ProvinceId>[rows, cols];

        for (var i = 0; i < polityCount; i++)
        {
            AddPolityOnGrid(world, rng, continent, i, cols, rows, cellPolities, cellProvinceLists, counters);
        }

        WireGridBorders(world, rng, rows, cols, cellProvinceLists);
        return (continentStartProvince, counters.ProvinceId);
    }

    private static void AddPolityOnGrid(
        WorldState world,
        Random rng,
        string continent,
        int index,
        int cols,
        int rows,
        PolityId?[,] cellPolities,
        List<ProvinceId>[] cellProvinceLists,
        GenerationCounters counters)
    {
        var row = index / cols;
        var col = index % cols;
        var coastalBias = row == 0 || row == rows - 1 || col == 0 || col == cols - 1;
        var polity = CreatePolity(rng, continent, counters.PolityId, coastalBias);
        world.Polities.Add(polity);
        cellPolities[row, col] = polity.Id;

        var continentIndex = Array.IndexOf(ProceduralWorldGenerator.Continents, continent);
        var local = CreateProvincesForPolity(world, rng, polity, coastalBias, continentIndex, counters);
        WireIntraPolityRing(world, local);
        cellProvinceLists[row, col] = local;
        counters.PolityId++;
    }

    private static Polity CreatePolity(
        Random rng,
        string continent,
        int polityId,
        bool coastalBias)
    {
        var name = ProceduralWorldGenerator.MakeName(rng, polityId);
        var gdp = 40_000 + rng.NextDouble() * 960_000;
        var tech = 0.8 + rng.NextDouble() * 1.4;
        var land = 80 + rng.NextDouble() * 420;
        var air = 20 + rng.NextDouble() * 180;
        var naval = coastalBias ? 40 + rng.NextDouble() * 220 : 5 + rng.NextDouble() * 40;
        var gov = GovernmentRules.Roll(rng);
        var tax = 0.15 + rng.NextDouble() * 0.2;
        var milShare = 0.18 + rng.NextDouble() * 0.25;

        return new Polity
        {
            Id = new PolityId(polityId),
            Name = name,
            Continent = continent,
            Government = gov,
            Gdp = gdp,
            Treasury = gdp * (0.08 + rng.NextDouble() * 0.12),
            TaxRate = tax,
            MilitaryBudgetShare = milShare,
            Stability = 0.45 + rng.NextDouble() * 0.5,
            TechLevel = tech,
            Military = new MilitaryForce { Land = land, Air = air, Naval = naval },
            Policy =
            {
                HouseholdTaxRate = tax,
                MilitaryShare = milShare,
                TransferShare = 0.15 + rng.NextDouble() * 0.25,
                InfrastructureShare = 0.35 + rng.NextDouble() * 0.3,
                PropagandaShare = 0.1 + rng.NextDouble() * 0.25,
            },
            Civic =
            {
                Legitimacy = 0.4 + rng.NextDouble() * 0.45,
                Approval = 0.35 + rng.NextDouble() * 0.45,
                Corruption = 0.05 + rng.NextDouble() * 0.35,
                HumanDevelopment = 0.35 + rng.NextDouble() * 0.5,
            },
        };
    }

    private static List<ProvinceId> CreateProvincesForPolity(
        WorldState world,
        Random rng,
        Polity polity,
        bool coastalBias,
        int continentIndex,
        GenerationCounters counters)
    {
        var provinceCount = rng.Next(
            ProceduralWorldGenerator.ProvincesPerPolityMin,
            ProceduralWorldGenerator.ProvincesPerPolityMax + 1);
        var local = new List<ProvinceId>(provinceCount);

        for (var p = 0; p < provinceCount; p++)
        {
            var coastal = coastalBias && (p == 0 || rng.NextDouble() < 0.45);
            var pr = new Province
            {
                Id = new ProvinceId(counters.ProvinceId),
                Name = $"{polity.Name}-{p + 1}",
                OwnerId = polity.Id,
                HomePolityId = polity.Id,
                Population = 200_000 + rng.NextDouble() * 4_800_000,
                Wealth = polity.Gdp / provinceCount * (0.7 + rng.NextDouble() * 0.6),
                Coastal = coastal,
                ResourceWeights = ProceduralWorldGenerator.RollResourceWeights(rng, coastal, continentIndex),
            };
            world.Provinces.Add(pr);
            local.Add(pr.Id);
            counters.ProvinceId++;
        }

        return local;
    }

    private static void WireIntraPolityRing(WorldState world, List<ProvinceId> local)
    {
        for (var p = 0; p < local.Count; p++)
        {
            var next = local[(p + 1) % local.Count];
            ProceduralWorldGenerator.Link(world, local[p], next);
            if (local.Count > 3 && p + 2 < local.Count)
            {
                ProceduralWorldGenerator.Link(world, local[p], local[p + 2]);
            }
        }
    }

    private static void WireGridBorders(
        WorldState world,
        Random rng,
        int rows,
        int cols,
        List<ProvinceId>[,] cellProvinceLists)
    {
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < cols; col++)
            {
                if (cellProvinceLists[row, col] is null)
                {
                    continue;
                }

                var here = cellProvinceLists[row, col]!;
                ProceduralWorldGenerator.TryBridgeCells(world, rng, here, cellProvinceLists, row, col + 1, rows, cols);
                ProceduralWorldGenerator.TryBridgeCells(world, rng, here, cellProvinceLists, row + 1, col, rows, cols);
            }
        }
    }

    internal static void LinkContinentBridges(WorldState world, Random rng, List<(int Start, int End)> continentProvinceRanges)
    {
        for (var c = 0; c < continentProvinceRanges.Count; c++)
        {
            var next = (c + 1) % continentProvinceRanges.Count;
            var (a0, a1) = continentProvinceRanges[c];
            var (b0, b1) = continentProvinceRanges[next];
            if (a1 <= a0 || b1 <= b0)
            {
                continue;
            }

            var bridges = c == continentProvinceRanges.Count - 1 ? 2 : 4;
            for (var i = 0; i < bridges; i++)
            {
                var pa = new ProvinceId(rng.Next(a0, a1));
                var pb = new ProvinceId(rng.Next(b0, b1));
                ProceduralWorldGenerator.Link(world, pa, pb);
                world.Provinces[pa.Value].Coastal = true;
                world.Provinces[pb.Value].Coastal = true;
            }
        }
    }

    internal static void SeedNeighborRelations(WorldState world, Random rng)
    {
        for (var i = 0; i < world.Polities.Count; i++)
        {
            for (var j = i + 1; j < world.Polities.Count; j++)
            {
                var a = world.Polities[i];
                var b = world.Polities[j];
                world.Relations.Set(a.Id, b.Id, ScoreInitialRelation(world, rng, a, b));
            }
        }
    }

    private static double ScoreInitialRelation(WorldState world, Random rng, Polity a, Polity b)
    {
        var shareBorder = ProceduralWorldGenerator.SharesBorder(world, a.Id, b.Id);
        double score;
        if (a.Continent == b.Continent)
        {
            score = shareBorder ? 10 + rng.NextDouble() * 40 : -5 + rng.NextDouble() * 25;
        }
        else
        {
            score = shareBorder ? -10 + rng.NextDouble() * 20 : -30 + rng.NextDouble() * 35;
        }

        if (a.Gdp > 700_000 && b.Gdp > 700_000)
        {
            score -= 15;
        }

        return score;
    }
}