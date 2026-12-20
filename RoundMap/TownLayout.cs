using System.Text.Json;

internal sealed record TownPrefab(uint Id, string Category, float X, float Z, float Yaw, float Clearance, float Y = 0);
internal sealed record TownPoint(float x, float y, float z);

internal interface IArenaLayout
{
    List<TownPrefab> Buildings { get; }
    List<TownPrefab> Props { get; }
    List<TownPoint> Crates { get; }
    bool IsRoad(float x, float z);
    bool IsPlot(float x, float z);
    void WriteLootData(string path, string mapName);
}

internal sealed class TownLayout : IArenaLayout
{
    public const float Radius = 400;
    public const float FlatRadius = 410;
    public const float TerrainRadius = 500;
    private static readonly float[] Streets = { -280, -140, 0, 140, 280 };
    public List<TownPrefab> Buildings { get; } = new();
    public List<TownPrefab> Props { get; } = new();
    public List<TownPoint> Crates { get; } = new();

    public TownLayout()
    {
        // IDs are verified against the preview server's GameManifest prefab registry.
        uint[] buildingIds = { 3180631340, 891304283, 2302355126, 3180631340,
            4255620866, 973576591, 2302355126, 4255620866,
            2302355126, 891304283, 973576591, 2302355126,
            3180631340, 4255620866, 973576591, 3180631340 };
        float[] centers = { -210, -70, 70, 210 };
        for (int z = 0; z < centers.Length; z++)
        for (int x = 0; x < centers.Length; x++)
            Buildings.Add(new TownPrefab(buildingIds[z * 4 + x], "Monument", centers[x], centers[z],
                z < 2 ? 0 : 180, 60));

        Crates.AddRange(new[] { new TownPoint(-20, 0, -8), new TownPoint(0, 0, -8), new TownPoint(20, 0, -8),
            new TownPoint(-20, 0, 8), new TownPoint(0, 0, 8), new TownPoint(20, 0, 8),
            new TownPoint(-8, 0, -20), new TownPoint(8, 0, 20) });
        foreach (float radius in new[] { 50f, 100f, 155f, 210f, 270f })
            Crates.AddRange(new[] { new TownPoint(-radius, 0, -8), new TownPoint(0, 0, -radius),
                new TownPoint(radius, 0, -8), new TownPoint(-radius, 0, 8),
                new TownPoint(0, 0, radius), new TownPoint(radius, 0, 8),
                new TownPoint(-8, 0, -radius), new TownPoint(8, 0, radius) });

        foreach (float street in Streets)
        for (float distance = -340; distance <= 340; distance += 40)
        {
            AddStreetlight(street + 9.5f, distance, 90);
            AddStreetlight(distance, street + 9.5f, 0);
        }

        var random = new Random(60923);
        var clutter = new[] { (3321232586u, 4f), (4022536054u, 4f), (1125861365u, 4f),
            (1316718317u, 2f), (2207797265u, 2f), (905536918u, 2f),
            (3808943482u, 1.5f), (249052504u, 1.5f), (2677593356u, 2f), (2638064803u, 2f) };
        for (int i = 0; i < 400; i++)
        {
            var asset = clutter[i % clutter.Length];
            bool placed = false;
            for (int attempt = 0; attempt < 10000 && !placed; attempt++)
            {
                var point = Point(random, Radius - asset.Item2);
                if (!CanPlace(point.x, point.z, asset.Item2))
                    continue;
                Props.Add(new TownPrefab(asset.Item1, "Decor", point.x, point.z,
                    (float)random.NextDouble() * 360, asset.Item2));
                placed = true;
            }
            if (!placed)
                throw new InvalidOperationException($"Unable to place town clutter {i}.");
        }

        var patches = Enumerable.Range(0, 80).Select(_ => Point(random, Radius - 15)).ToArray();
        uint[] bushes = { 2139235056, 2700581554, 1416270327, 3814559739 };
        for (int i = 0; i < 800; i++)
        {
            bool placed = false;
            for (int attempt = 0; attempt < 10000 && !placed; attempt++)
            {
                var anchor = patches[random.Next(patches.Length)];
                var offset = Point(random, 22);
                float x = anchor.x + offset.x, z = anchor.z + offset.z;
                if (!CanPlace(x, z, 1.5f))
                    continue;
                Props.Add(new TownPrefab(bushes[i % bushes.Length], "Bush", x, z,
                    (float)random.NextDouble() * 360, 1.5f));
                placed = true;
            }
            if (!placed)
                throw new InvalidOperationException($"Unable to place town bush {i}.");
        }
        Validate();
    }

    public bool IsRoad(float x, float z) => Streets.Any(street => Math.Abs(x - street) <= 8 || Math.Abs(z - street) <= 8);
    public bool IsPlot(float x, float z) => Buildings.Any(building => Math.Abs(x - building.X) <= building.Clearance &&
        Math.Abs(z - building.Z) <= building.Clearance);

    private void AddStreetlight(float x, float z, float yaw)
    {
        if (CanPlace(x, z, 0.5f))
            Props.Add(new TownPrefab(263877350, "Decor", x, z, yaw, 0.5f));
    }

    private bool CanPlace(float x, float z, float clearance)
    {
        if (x * x + z * z > (Radius - clearance) * (Radius - clearance) || x * x + z * z < 35 * 35 ||
            Streets.Any(street => Math.Abs(x - street) < 8 + clearance || Math.Abs(z - street) < 8 + clearance) ||
            Buildings.Any(building => Math.Abs(x - building.X) < building.Clearance + clearance &&
                Math.Abs(z - building.Z) < building.Clearance + clearance) ||
            Crates.Any(crate => Square(x - crate.x) + Square(z - crate.z) < Square(5 + clearance)) ||
            Props.Any(prop => Square(x - prop.X) + Square(z - prop.Z) < Square(clearance + prop.Clearance)))
            return false;
        return true;
    }

    private static float Square(float value) => value * value;
    private static TownPoint Point(Random random, float radius)
    {
        double angle = random.NextDouble() * Math.PI * 2;
        double distance = Math.Sqrt(random.NextDouble()) * radius;
        return new TownPoint((float)(Math.Cos(angle) * distance), 0, (float)(Math.Sin(angle) * distance));
    }

    public void Validate()
    {
        if (Buildings.Count != 16 || Crates.Count != 48 ||
            Buildings.Select(building => building.Id).Distinct().Count() != 5)
            throw new InvalidOperationException("Town is missing its building variety or loot sites.");
        foreach (var building in Buildings)
        {
            if (Math.Sqrt(Square(Math.Abs(building.X) + building.Clearance) +
                Square(Math.Abs(building.Z) + building.Clearance)) > FlatRadius)
                throw new InvalidOperationException("Town building extends beyond the flattened terrain.");
        }
        foreach (var crate in Crates)
            if (IsPlot(crate.x, crate.z) || !IsRoad(crate.x, crate.z) ||
                Crates.Any(other => other != crate && Square(other.x - crate.x) + Square(other.z - crate.z) < 36))
                throw new InvalidOperationException("Town loot sites overlap or obstruct a building.");
    }

    public void WriteLootData(string path, string mapName)
    {
        var json = JsonSerializer.Serialize(new { MapName = mapName, BuildingCount = Buildings.Count, Crates },
            new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }
}
