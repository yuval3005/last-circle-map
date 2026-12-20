using System.Text.Json;

internal sealed record TownRoute(TownPoint Start, TownPoint End);

internal sealed class WarzoneLayout : IArenaLayout
{
    public const int WorldSize = 6000;
    public const float Radius = 250;
    public const float FlatRadius = 260;
    public const float TerrainRadius = 340;
    public const float ShoreRadius = 2500;
    public const float OpeningPvpRadius = 200;
    public const string MapName = "lastcircle-warzone-v2.map";
    public const string DataName = "LastCircleWarzoneV2";
    public const string CorrectedMapName = "lastcircle-warzone-v3.map";
    public const string CorrectedDataName = "LastCircleWarzoneV3";
    private const float RoadWidth = 3;
    public List<TownPrefab> Buildings { get; } = new();
    public List<TownPrefab> Props { get; } = new();
    public List<TownPoint> Crates { get; } = new();
    public List<TownRoute> Roads { get; } = new();
    private readonly bool _corrected;
    private readonly Dictionary<TownPoint, TownPrefab> _lootBuildings = new();

    public WarzoneLayout(bool corrected = false)
    {
        _corrected = corrected;
        var random = new Random(71839);
        var large = new[] { (3180631340u, 60f), (973576591u, 50f), (2302355126u, 45f),
            (2302355126u, 45f), (4255620866u, 45f), (891304283u, 35f) };
        bool complete = false;
        for (int layoutAttempt = 0; layoutAttempt < 200 && !complete; layoutAttempt++)
        {
            Buildings.Clear();
            foreach (var asset in large)
            {
                float clearance = asset.Item2 * MathF.Sqrt(2);
                if (!PlaceBuilding(random, asset.Item1, clearance, 1000))
                    break;
            }
            complete = Buildings.Count == large.Length;
        }
        if (!complete)
            throw new InvalidOperationException("Could not fit the native buildings inside the compact warzone.");
        if (corrected)
            for (int i = 0; i < Buildings.Count; i++)
                if (Buildings[i].Id == 973576591)
                    Buildings[i] = Buildings[i] with { Y = -3f };

        // Native 3x6m through 9x12m portacabins retain their original scale.
        var small = new[] { (3493941804u, 6f), (3406993485u, 6f), (2406720825u, 7f),
            (1304059969u, 7f), (4153132106u, 8f), (485000663u, 11f) };
        foreach (var asset in small)
            if (!PlaceBuilding(random, asset.Item1, asset.Item2, 10000))
                throw new InvalidOperationException("Could not place a small warzone building.");
        CreateRoads();

        if (corrected)
            PlaceBuildingLoot();
        else
        {
            float[] radii = { 20, 50, 90, 130, 170, 215 };
            for (int i = 0; i < 48; i++)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 30000 && !placed; attempt++)
                {
                    var road = Roads[random.Next(Roads.Count)];
                    float fraction = (float)random.NextDouble();
                    var point = new TownPoint(road.Start.x + (road.End.x - road.Start.x) * fraction, 0,
                        road.Start.z + (road.End.z - road.Start.z) * fraction);
                    float distance = MathF.Sqrt(point.x * point.x + point.z * point.z);
                    if (Math.Abs(distance - radii[i / 8]) > 18 || IsPlot(point.x, point.z) ||
                        Crates.Any(other => DistanceSquared(point.x, point.z, other.x, other.z) < 36))
                        continue;
                    Crates.Add(point);
                    placed = true;
                }
                if (!placed)
                    throw new InvalidOperationException($"Could not place warzone loot site {i} on an open route.");
            }
        }

        var clutter = new[] { (1015718190u, 2f), (3191885746u, 2f), (2194500231u, 2f),
            (901407623u, 2.5f), (192313713u, 4.5f), (3968593809u, 2.5f),
            (2717168649u, 7f), (477532245u, 1f), (3007326564u, 1f),
            (3321232586u, 4f), (1316718317u, 2f), (3808943482u, 1.5f) };
        for (int i = 0; i < 300; i++)
        {
            var asset = clutter[i % clutter.Length];
            PlaceProp(random, asset.Item1, "Decor", asset.Item2, null);
        }
        var patches = Enumerable.Range(0, 50).Select(_ => Point(random, Radius - 10)).ToArray();
        uint[] bushes = { 2139235056, 2700581554, 1416270327, 3814559739 };
        for (int i = 0; i < 450; i++)
            PlaceProp(random, bushes[i % bushes.Length], "Bush", 1.5f, patches);
        Validate();
    }

    private void PlaceBuildingLoot()
    {
        foreach (var building in Buildings)
        {
            int required = building.Id == 4255620866 || building.Id == 891304283 ? 8 :
                building.Clearance > 20 ? 5 : 2;
            int placed = 0;
            float angle = building.Yaw * MathF.PI / 180;
            foreach (var local in BuildingLootPoints(building.Id))
            {
                var point = new TownPoint(building.X + local.x * MathF.Cos(angle) + local.z * MathF.Sin(angle),
                    building.Y + local.y, building.Z - local.x * MathF.Sin(angle) + local.z * MathF.Cos(angle));
                if (point.x * point.x + point.z * point.z > Radius * Radius || IsRoad(point.x, point.z) ||
                    Crates.Any(other => DistanceSquared(point.x, point.z, other.x, other.z) < 2.25f))
                    continue;
                Crates.Add(point);
                _lootBuildings.Add(point, building);
                if (++placed == required)
                    break;
            }
            if (placed != required)
                throw new InvalidOperationException($"Building {building.Id} has only {placed}/{required} usable loot sites.");
        }
        Crates.Sort((a, b) => (a.x * a.x + a.z * a.z).CompareTo(b.x * b.x + b.z * b.z));
    }

    private static IEnumerable<TownPoint> BuildingLootPoints(uint id)
    {
        // Monument spawn points and apartment courtyard surfaces measured in the live native scene.
        switch (id)
        {
            case 973576591:
                return new TownPoint[] { new(-11.375f, 3.301f, 23.943f), new(-20.087f, 3.25f, 18.945f),
                    new(-11.364f, 4.315f, -8.108f), new(2.475f, 9.26f, 0.34f), new(18.727f, 3.25f, 24.772f) };
            case 4255620866:
                return new TownPoint[] { new(4.531f, 0, 9.432f), new(-9.171f, 0, 3.974f),
                    new(10.285f, 0, 13.105f), new(8.89f, 1.607f, 6.33f), new(-12.025f, 0.037f, -15.006f),
                    new(-0.97f, 4.38f, 6.975f), new(-5.47f, 5.51f, 0.725f), new(8.272f, 0.025f, 3.632f) };
            case 891304283:
                return new TownPoint[] { new(-0.412f, 0.098f, -3.981f), new(5.502f, 0.051f, -10.593f),
                    new(-6.132f, 0.051f, -11.883f), new(-9.046f, 0.291f, -1.743f), new(-1.99f, 0.098f, -1.31f),
                    new(3.93f, 0.051f, -14.53f), new(-8.09f, 0.051f, -13.88f), new(-10.32f, 0.291f, -2.68f) };
            case 3180631340:
                return new TownPoint[] { new(74.605f, 0, -16.413f), new(-4.305f, 0, 11.027f),
                    new(63.235f, 0, -46.044f), new(27.164f, 0, 46.277f), new(25.056f, 0, -33.839f) };
            case 2302355126:
                return new TownPoint[] { new(2.996f, 0, -42.036f), new(-2.905f, 0, 17.786f),
                    new(17.464f, 0, -62.925f), new(8.609f, 0, 13.593f), new(-1.227f, 0, -52.551f),
                    new(-16.031f, 0, -20.126f), new(23.199f, 0, 13.664f), new(-13.234f, 0, -48.447f),
                    new(35.208f, 0, -3.487f), new(-29.92f, 0, -19.06f) };
            case 3493941804:
            case 3406993485:
                return new TownPoint[] { new(-4.5f, 0, -1.2f), new(4.5f, 0, 1.2f) };
            case 2406720825:
            case 1304059969:
                return new TownPoint[] { new(-6f, 0, -1.8f), new(6f, 0, 1.8f) };
            case 4153132106:
                return new TownPoint[] { new(-6f, 0, -1.8f), new(6f, 0, 1.8f) };
            case 485000663:
                return new TownPoint[] { new(-8f, 0, -2.4f), new(8f, 0, 2.4f) };
            default:
                throw new InvalidOperationException($"No verified loot layout for building {id}.");
        }
    }

    private bool PlaceBuilding(Random random, uint id, float clearance, int attempts)
    {
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            var point = Point(random, Radius - clearance - 4);
            if (point.x * point.x + point.z * point.z < (clearance + 40) * (clearance + 40) ||
                Buildings.Any(other => DistanceSquared(point.x, point.z, other.X, other.Z) <
                    (clearance + other.Clearance + 8) * (clearance + other.Clearance + 8)))
                continue;
            Buildings.Add(new TownPrefab(id, "Monument", point.x, point.z,
                (float)random.NextDouble() * 360, clearance));
            return true;
        }
        return false;
    }

    private void PlaceProp(Random random, uint id, string category, float clearance, TownPoint[]? patches)
    {
        for (int attempt = 0; attempt < 30000; attempt++)
        {
            var point = Point(random, Radius - clearance);
            if (patches != null)
            {
                var anchor = patches[random.Next(patches.Length)];
                var offset = Point(random, 15);
                point = new TownPoint(anchor.x + offset.x, 0, anchor.z + offset.z);
            }
            if (point.x * point.x + point.z * point.z > (Radius - clearance) * (Radius - clearance) ||
                point.x * point.x + point.z * point.z < 35 * 35 ||
                InsidePlot(point.x, point.z, clearance) ||
                Roads.Any(road => SegmentDistanceSquared(point.x, point.z, road.Start, road.End) <
                    (RoadWidth + clearance) * (RoadWidth + clearance)) ||
                Crates.Any(crate => DistanceSquared(point.x, point.z, crate.x, crate.z) < (5 + clearance) * (5 + clearance)) ||
                Props.Any(prop => DistanceSquared(point.x, point.z, prop.X, prop.Z) <
                    (clearance + prop.Clearance) * (clearance + prop.Clearance)))
                continue;
            Props.Add(new TownPrefab(id, category, point.x, point.z, (float)random.NextDouble() * 360, clearance));
            return;
        }
        throw new InvalidOperationException($"Could not place warzone decoration {id}.");
    }

    private void CreateRoads()
    {
        var nodes = new List<TownPoint> { new(0, 0, 0) };
        for (int exit = 0; exit < 6; exit++)
        {
            bool placed = false;
            for (int offset = 0; offset < 72 && !placed; offset++)
            {
                float angle = (exit * 60 + offset * 5) * MathF.PI / 180;
                var point = new TownPoint(MathF.Cos(angle) * 245, 0, MathF.Sin(angle) * 245);
                if (InsidePlot(point.x, point.z, RoadWidth + 2) ||
                    nodes.Any(other => DistanceSquared(point.x, point.z, other.x, other.z) < 25))
                    continue;
                nodes.Add(point);
                placed = true;
            }
            if (!placed)
                throw new InvalidOperationException("Could not find an open warzone exit.");
        }
        // Visibility nodes route paths around native footprints instead of through buildings.
        foreach (var building in Buildings)
        for (int i = 0; i < 8; i++)
        {
            float distance = (building.Clearance + RoadWidth + 5) / MathF.Cos(MathF.PI / 8);
            float angle = i * MathF.PI / 4;
            var point = new TownPoint(building.X + MathF.Cos(angle) * distance, 0,
                building.Z + MathF.Sin(angle) * distance);
            if (point.x * point.x + point.z * point.z <= Radius * Radius &&
                !InsidePlot(point.x, point.z, RoadWidth + 1))
                nodes.Add(point);
        }
        var weights = new float[nodes.Count, nodes.Count];
        for (int i = 0; i < nodes.Count; i++)
        for (int j = 0; j < nodes.Count; j++)
        {
            bool blocked = Buildings.Any(building => SegmentDistanceSquared(building.X, building.Z, nodes[i], nodes[j]) <
                (building.Clearance + RoadWidth + 1) * (building.Clearance + RoadWidth + 1));
            weights[i, j] = blocked ? float.PositiveInfinity :
                MathF.Sqrt(DistanceSquared(nodes[i].x, nodes[i].z, nodes[j].x, nodes[j].z));
        }
        var distances = Enumerable.Repeat(float.PositiveInfinity, nodes.Count).ToArray();
        var previous = Enumerable.Repeat(-1, nodes.Count).ToArray();
        var visited = new bool[nodes.Count];
        distances[0] = 0;
        for (int step = 0; step < nodes.Count; step++)
        {
            int current = -1;
            for (int i = 0; i < nodes.Count; i++)
                if (!visited[i] && (current == -1 || distances[i] < distances[current]))
                    current = i;
            if (current == -1 || float.IsPositiveInfinity(distances[current]))
                break;
            visited[current] = true;
            for (int i = 0; i < nodes.Count; i++)
                if (!visited[i] && distances[current] + weights[current, i] < distances[i])
                {
                    distances[i] = distances[current] + weights[current, i];
                    previous[i] = current;
                }
        }
        for (int exit = 1; exit <= 6; exit++)
        {
            if (previous[exit] == -1)
                throw new InvalidOperationException("A warzone exit has no walkable route from the central loot.");
            for (int node = exit; node != 0; node = previous[node])
            {
                var route = new TownRoute(nodes[previous[node]], nodes[node]);
                if (!Roads.Contains(route))
                    Roads.Add(route);
            }
        }
    }

    public bool IsRoad(float x, float z) => Roads.Any(road => SegmentDistanceSquared(x, z, road.Start, road.End) <= RoadWidth * RoadWidth);
    public bool IsPlot(float x, float z) => InsidePlot(x, z, 0);
    private bool InsidePlot(float x, float z, float padding) => Buildings.Any(building =>
        DistanceSquared(x, z, building.X, building.Z) < (building.Clearance + padding) * (building.Clearance + padding));
    private static float DistanceSquared(float x, float z, float otherX, float otherZ) =>
        (x - otherX) * (x - otherX) + (z - otherZ) * (z - otherZ);
    internal static float SegmentDistanceSquared(float x, float z, TownPoint start, TownPoint end)
    {
        float dx = end.x - start.x, dz = end.z - start.z, length = dx * dx + dz * dz;
        float fraction = length == 0 ? 0 : Math.Clamp(((x - start.x) * dx + (z - start.z) * dz) / length, 0, 1);
        return DistanceSquared(x, z, start.x + fraction * dx, start.z + fraction * dz);
    }
    private static TownPoint Point(Random random, float radius)
    {
        double angle = random.NextDouble() * Math.PI * 2, distance = Math.Sqrt(random.NextDouble()) * radius;
        return new TownPoint((float)(Math.Cos(angle) * distance), 0, (float)(Math.Sin(angle) * distance));
    }

    public void Validate()
    {
        if (Buildings.Count != 12 || Crates.Count != 48 || Props.Count != 750 ||
            Buildings.Select(building => building.Id).Distinct().Count() < 10 ||
            Buildings.Select(building => building.Yaw).Distinct().Count() < 10)
            throw new InvalidOperationException("Warzone density, loot, or building variation is incomplete.");
        foreach (var building in Buildings)
        {
            if (MathF.Sqrt(building.X * building.X + building.Z * building.Z) + building.Clearance > Radius ||
                Buildings.Any(other => other != building && DistanceSquared(building.X, building.Z, other.X, other.Z) <
                    (building.Clearance + other.Clearance + 8) * (building.Clearance + other.Clearance + 8)))
                throw new InvalidOperationException("Warzone building footprints overlap or exceed the compact center.");
        }
        foreach (var crate in Crates)
            if (_corrected ? IsRoad(crate.x, crate.z) ||
                !Buildings.Any(building => DistanceSquared(crate.x, crate.z, building.X, building.Z) <
                    (building.Clearance + 4) * (building.Clearance + 4)) :
                IsPlot(crate.x, crate.z) || !IsRoad(crate.x, crate.z))
                throw new InvalidOperationException("Warzone loot obstructs a building or an escape route.");
    }

    public void WriteLootData(string path, string mapName)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        var json = _corrected ?
            JsonSerializer.Serialize(new { MapName = mapName, BuildingCount = Buildings.Count, Crates,
                CrateRotations = Crates.Select(point => _lootBuildings[point].Yaw).ToArray(),
                CrateBuildingIds = Crates.Select(point => _lootBuildings[point].Id).ToArray(),
                WorldSize, OpeningPvpRadius, CenterRadius = Radius }, options) :
            JsonSerializer.Serialize(new { MapName = mapName, BuildingCount = Buildings.Count, Crates,
                WorldSize, OpeningPvpRadius, CenterRadius = Radius }, options);
        File.WriteAllText(path, json);
    }
}
