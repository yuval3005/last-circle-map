using System.Text.Json;

/// <summary>
/// Warzone V4 — designed centre: an elevated plateau with terraced shelves and six gate ramps,
/// a clear plaza around the tower, six radial streets, six anchor buildings in six sectors and
/// portacabin blocks — instead of V3's random scatter.
/// </summary>
internal sealed class WarzoneV4Layout : IArenaLayout
{
    public const int WorldSize = 6000;
    public const float Radius = 250f;
    public const float FlatRadius = 235f;
    public const float TerrainRadius = 340f;
    public const float PlazaRadius = 42f;
    public const float RingStreetRadius = 60f;
    public const float RoadHalfWidth = 3f;
    public const float GateHalfWidth = 7f;
    public const string MapName = "lastcircle-warzone-v4.map";
    public const string DataName = "LastCircleWarzoneV4";

    private static readonly float[] StreetAngles = { 0f, 60f, 120f, 180f, 240f, 300f };
    // Anchor buildings: one per sector, sector centre = street angle + 30 deg.
    // Small single-family prefabs only. YOffset = native placement dy measured in-world
    // (lastcircle.monumentbounds): prefab pivot is not at the base for every monument.
    private static readonly (uint Id, float Clearance, float YOffset)[] AnchorTypes =
    {
        (3180631340u, 50f, 0f),     // apartment_complex_b_large — living quarters
        (3965959566u, 35f, -0.01f), // desert_military_base_a — military base
        (2778438472u, 35f, -0.01f), // desert_military_base_b
        (2940558852u, 35f, -0.01f), // desert_military_base_c
        (63296637u, 35f, -0.01f),   // desert_military_base_d
        (2302355126u, 40f, 0f)      // apartment_complex_b_small — living quarters
    };
    private const uint SpotlightPrefab = 2505683696u; // searchlight_static (always-on search light aimed at the tower)
    private const uint StreetlightPrefab = 263877350u; // plight.streetlight.on
    private static readonly uint[] TreePrefabs =
    {
        3710946948u, // american_beech_a
        2444113328u, // american_beech_b
        2239665695u, // birch_large_temp
        24718419u,   // birch_medium_temp
        944296745u   // birch_small_temp
    };
    private const int TreeCount = 110;
    private const int StreetlightCount = 12;
    private static readonly (uint Id, float Clearance)[] CabinTypes =
    {
        (3493941804u, 6f), (3406993485u, 6f), (2406720825u, 7f),
        (1304059969u, 7f), (4153132106u, 8f), (485000663u, 11f)
    };
    private static readonly (uint Id, float Clearance)[] CoverTypes =
    {
        (1015718190u, 2f), (3191885746u, 2f), (2194500231u, 2f), (901407623u, 2.5f),
        (192313713u, 4.5f), (3968593809u, 2.5f), (2717168649u, 7f), (477532245u, 1f),
        (3007326564u, 1f), (3321232586u, 4f), (1316718317u, 2f), (3808943482u, 1.5f)
    };
    private static readonly uint[] BushIds = { 2139235056u, 2700581554u, 1416270327u, 3814559739u };
    // Lowest-value native monuments (D1-D4 filler), removed inside r < 3120 m.
    private static readonly HashSet<uint> FillerMonuments = new HashSet<uint>
    {
        654103635u, 2624480487u, 1556711445u, 1547444377u, 2203204346u, 198044338u,
        2838540317u, 1017425168u, 779654519u, 1873767918u, 3605784707u, 179019713u,
        2495573051u, 3485432612u, 990927492u, 2063757536u, 526021709u, 3810520938u,
        610633799u, 873508118u, 3530204693u, 2563750503u, 2449773852u, 1550203025u,
        195135006u, 675967600u, 2909070250u, 1241151746u, 287240458u, 3653679896u,
        833926741u, 1213154741u, 976058547u, 2765648982u
    };
    private const double FillerCutoffMetres = 3120.0;

    public List<TownPrefab> Buildings { get; } = new();
    public List<TownPrefab> Props { get; } = new();
    public List<TownPoint> Crates { get; } = new();
    public List<float> CrateRotations { get; } = new();
    public List<uint> CrateBuildingIds { get; } = new();

    public WarzoneV4Layout()
    {
        BuildAnchors();
        BuildCabins();
        BuildCrates();
        BuildCover();
        BuildBushes();
        BuildTrees();
        BuildStreetlights();
        BuildPlazaDefence();
        Validate();
    }

    public static bool ShouldRemoveMonument(ulong id, double distance) =>
        distance < FillerCutoffMetres && FillerMonuments.Contains((uint)id);

    /// <summary>True when (x,z) lies inside one of the six radial gate corridors.</summary>
    public static bool InGate(float x, float z, float halfWidth, float maxAlong)
    {
        for (int k = 0; k < 6; k++)
        {
            double theta = k * Math.PI / 3;
            double cos = Math.Cos(theta), sin = Math.Sin(theta);
            double along = x * cos + z * sin;
            if (along < 232 || along > maxAlong)
                continue;
            if (Math.Abs(-x * sin + z * cos) <= halfWidth)
                return true;
        }
        return false;
    }

    private void BuildAnchors()
    {
        for (int k = 0; k < 6; k++)
        {
            var type = AnchorTypes[k];
            double angle = (30 + 60 * k) * Math.PI / 180;
            float radius = MathF.Max(RingStreetRadius + RoadHalfWidth + type.Clearance + 2f,
                2f * (type.Clearance + 3f) + 1f);
            Buildings.Add(new TownPrefab(type.Id, "Monument",
                (float)(radius * Math.Cos(angle)), (float)(radius * Math.Sin(angle)),
                30f + 60f * k, type.Clearance, type.YOffset));
        }
    }

    private void BuildCabins()
    {
        var slots = new (float Delta, float Radius)[] { (-13f, 155f), (13f, 185f), (0f, 215f) };
        var radiusOffsets = new float[] { 0, -3, -6, -9, -12, -16, 3, 6, 9, 12, 16, 20, 24 };
        var angleOffsets = new float[] { 0, -2, -4, 6, 2, -6, 4, 8, -8 };
        for (int k = 0; k < 6; k++)
        {
            float centre = 30f + 60f * k;
            for (int s = 0; s < slots.Length; s++)
            {
                var type = CabinTypes[(k * 3 + s) % CabinTypes.Length];
                bool placed = false;
                foreach (float dr in radiusOffsets)
                {
                    foreach (float da in angleOffsets)
                    {
                        float deg = centre + slots[s].Delta + da;
                        double rad = deg * Math.PI / 180;
                        float radius = slots[s].Radius + dr;
                        float x = (float)(radius * Math.Cos(rad));
                        float z = (float)(radius * Math.Sin(rad));
                        if (!CanPlaceBuilding(x, z, type.Clearance))
                            continue;
                        Buildings.Add(new TownPrefab(type.Id, "Monument", x, z, NormalizeDegrees(deg), type.Clearance));
                        placed = true;
                        break;
                    }
                    if (placed)
                        break;
                }
                if (!placed)
                    throw new InvalidOperationException($"Could not place V4 cabin {k}/{s}.");
            }
        }
    }

    private bool CanPlaceBuilding(float x, float z, float clearance)
    {
        float radius = (float)Math.Sqrt(x * x + z * z);
        if (radius + clearance > FlatRadius - 3f || radius - clearance < PlazaRadius + 3f)
            return false;
        if (RoadDistance(x, z) < clearance + 3.5f)
            return false;
        foreach (var building in Buildings)
            if (DistanceSquared(x, z, building.X, building.Z) <
                (clearance + building.Clearance + 6f) * (clearance + building.Clearance + 6f))
                return false;
        return true;
    }

    private void BuildCrates()
    {
        var items = new List<(TownPoint Point, float Rotation, uint BuildingId)>();
        var counts = new Dictionary<uint, int>
        {
            { 3180631340u, 4 }, { 3965959566u, 4 }, { 2778438472u, 4 },
            { 2940558852u, 4 }, { 63296637u, 4 }, { 2302355126u, 4 }
        };
        foreach (var building in Buildings)
        {
            int required;
            if (!counts.TryGetValue(building.Id, out required))
                required = 1; // portacabin block
            int placed = 0;
            float angle = building.Yaw * MathF.PI / 180f;
            foreach (var local in BuildingLootPoints(building.Id))
            {
                float x = building.X + local.x * MathF.Cos(angle) + local.z * MathF.Sin(angle);
                float z = building.Z - local.x * MathF.Sin(angle) + local.z * MathF.Cos(angle);
                if (x * x + z * z > Radius * Radius || RoadDistance(x, z) <= RoadHalfWidth ||
                    items.Any(other => DistanceSquared(x, z, other.Point.x, other.Point.z) < 2.25f))
                    continue;
                items.Add((new TownPoint(x, building.Y + local.y, z), building.Yaw, building.Id));
                if (++placed == required)
                    break;
            }
            if (placed != required)
                throw new InvalidOperationException($"V4 building {building.Id} has only {placed}/{required} usable loot sites.");
        }
        for (int k = 0; k < 6; k++)
        {
            double angle = (30 + 60 * k) * Math.PI / 180;
            float x = (float)(38 * Math.Cos(angle)), z = (float)(38 * Math.Sin(angle));
            if (items.Any(other => DistanceSquared(x, z, other.Point.x, other.Point.z) < 2.25f))
                throw new InvalidOperationException("V4 plaza crate overlaps another loot site.");
            items.Add((new TownPoint(x, 0f, z), 0f, 0u));
        }
        if (items.Count != 48)
            throw new InvalidOperationException($"V4 requires 48 loot sites, got {items.Count}.");
        items.Sort((a, b) => (a.Point.x * a.Point.x + a.Point.z * a.Point.z)
            .CompareTo(b.Point.x * b.Point.x + b.Point.z * b.Point.z));
        foreach (var item in items)
        {
            Crates.Add(item.Point);
            CrateRotations.Add(item.Rotation);
            CrateBuildingIds.Add(item.BuildingId);
        }
    }

    private void BuildCover()
    {
        // A. Cover flanks the six radial streets.
        for (int k = 0; k < 6; k++)
        {
            double street = StreetAngles[k] * Math.PI / 180;
            float[] radii = { 55, 75, 95, 115, 140, 165, 190, 215, 235 };
            for (int j = 0; j < radii.Length; j++)
            {
                float side = j % 2 == 0 ? 1f : -1f;
                double along = radii[j];
                double offset = 9.0;
                float x = (float)(along * Math.Cos(street) - side * offset * Math.Sin(street));
                float z = (float)(along * Math.Sin(street) + side * offset * Math.Cos(street));
                TryPlaceCover(x, z);
            }
        }
        // B. Cover lane along the ring street edge, alternating inside/outside.
        for (int i = 0; i < 30; i++)
        {
            double a = (i * 12 + 6) * Math.PI / 180;
            double radius = i % 2 == 0 ? 67 : 53;
            TryPlaceCover((float)(radius * Math.Cos(a)), (float)(radius * Math.Sin(a)));
        }
        // C. Fill the remaining cover budget with seeded scatter.
        var random = new Random(94821);
        int guard = 0;
        while (Props.Count < 300 && guard++ < 200000)
        {
            double a = random.NextDouble() * Math.PI * 2;
            double radius = Math.Sqrt(random.NextDouble()) * 232;
            TryPlaceCover((float)(radius * Math.Cos(a)), (float)(radius * Math.Sin(a)));
        }
        if (Props.Count != 300)
            throw new InvalidOperationException($"Could not place 300 V4 cover props (got {Props.Count}).");
    }

    private void TryPlaceCover(float x, float z)
    {
        for (int attempt = 0; attempt < CoverTypes.Length; attempt++)
        {
            var type = CoverTypes[(Props.Count + attempt) % CoverTypes.Length];
            if (!CanPlaceProp(x, z, type.Clearance))
                continue;
            Props.Add(new TownPrefab(type.Id, "Decor", x, z, RandYaw(x, z), type.Clearance));
            return;
        }
    }

    private bool CanPlaceProp(float x, float z, float clearance)
    {
        float radius = (float)Math.Sqrt(x * x + z * z);
        if (radius + clearance > FlatRadius - 3f || radius < PlazaRadius + 2f)
            return false;
        if (RoadDistance(x, z) < clearance + 3.2f)
            return false;
        foreach (var building in Buildings)
            if (DistanceSquared(x, z, building.X, building.Z) <
                (clearance + building.Clearance + 3f) * (clearance + building.Clearance + 3f))
                return false;
        foreach (var crate in Crates)
            if (DistanceSquared(x, z, crate.x, crate.z) < (clearance + 3f) * (clearance + 3f))
                return false;
        foreach (var prop in Props)
            if (DistanceSquared(x, z, prop.X, prop.Z) <
                (clearance + prop.Clearance + 1.0f) * (clearance + prop.Clearance + 1.0f))
                return false;
        return true;
    }

    private void BuildBushes()
    {
        var random = new Random(77123);
        int placed = 0, guard = 0;
        while (placed < 450 && guard++ < 500000)
        {
            int sector = random.Next(6);
            double angle = (30 + 60 * sector) * Math.PI / 180 + (random.NextDouble() - 0.5) * 0.84;
            double radius = 46 + random.NextDouble() * 186;
            float x = (float)(radius * Math.Cos(angle));
            float z = (float)(radius * Math.Sin(angle));
            if (!CanPlaceProp(x, z, 1.5f))
                continue;
            Props.Add(new TownPrefab(BushIds[placed % BushIds.Length], "Bush", x, z, RandYaw(x, z), 1.5f));
            placed++;
        }
        if (placed != 450)
            throw new InvalidOperationException($"Could not place 450 V4 bushes (got {placed}).");
    }

    public double RoadDistance(float x, float z)
    {
        double radius = Math.Sqrt(x * x + z * z);
        double distance = Math.Abs(radius - RingStreetRadius);
        foreach (float degrees in StreetAngles)
        {
            double a = degrees * Math.PI / 180;
            double along = x * Math.Cos(a) + z * Math.Sin(a);
            if (along < 0 || along > Radius)
                continue;
            double perpendicular = Math.Abs(-x * Math.Sin(a) + z * Math.Cos(a));
            distance = Math.Min(distance, perpendicular);
        }
        return distance;
    }

    public bool IsRoad(float x, float z) => RoadDistance(x, z) <= RoadHalfWidth;

    public bool IsPlot(float x, float z)
    {
        foreach (var building in Buildings)
            if (DistanceSquared(x, z, building.X, building.Z) <= building.Clearance * building.Clearance)
                return true;
        return false;
    }

    private void BuildTrees()
    {
        var random = new Random(60601);
        int placed = 0, guard = 0;
        while (placed < TreeCount && guard++ < 400000)
        {
            int sector = random.Next(6);
            double angle = (30 + 60 * sector) * Math.PI / 180 + (random.NextDouble() - 0.5) * 0.9;
            double radius = 70 + random.NextDouble() * 155;
            float x = (float)(radius * Math.Cos(angle));
            float z = (float)(radius * Math.Sin(angle));
            if (!CanPlaceProp(x, z, 3f))
                continue;
            Props.Add(new TownPrefab(TreePrefabs[placed % TreePrefabs.Length], "Tree", x, z, RandYaw(x, z), 3f));
            placed++;
        }
        if (placed != TreeCount)
            throw new InvalidOperationException($"Could not place {TreeCount} V4 trees (got {placed}).");
    }

    private void BuildStreetlights()
    {
        for (int i = 0; i < StreetlightCount; i++)
        {
            double a = (15 + 30 * i) * Math.PI / 180; // between the six sector radii
            float r = 64.5f; // just outside the ring street edge
            float x = (float)(r * Math.Cos(a)), z = (float)(r * Math.Sin(a));
            Props.Add(new TownPrefab(StreetlightPrefab, "Streetlight", x, z, (float)(a * 180.0 / Math.PI) + 180f, 1.5f));
        }
    }

    public void Validate()
    {
        if (Buildings.Count != 24 || Crates.Count != 48 || CrateRotations.Count != 48 || CrateBuildingIds.Count != 48)
            throw new InvalidOperationException("V4 layout count mismatch.");
        if (Props.Count(prop => prop.Category == "Decor") != 300 || Props.Count(prop => prop.Category == "Bush") != 450 ||
            Props.Count(prop => prop.Category == "Spotlight") != 6 || Props.Count(prop => prop.Category == "PlazaClutter") != 80 ||
            Props.Count(prop => prop.Category == "Tree") != TreeCount || Props.Count(prop => prop.Category == "Streetlight") != StreetlightCount)
            throw new InvalidOperationException("V4 cover or bush count mismatch.");
        foreach (var building in Buildings)
        {
            float radius = MathF.Sqrt(building.X * building.X + building.Z * building.Z);
            if (radius + building.Clearance > FlatRadius - 1f)
                throw new InvalidOperationException("V4 building exceeds the flat plateau.");
            if (RoadDistance(building.X, building.Z) < building.Clearance + 3f)
                throw new InvalidOperationException("V4 building overlaps a street.");
            foreach (var other in Buildings)
                if (other != building && DistanceSquared(building.X, building.Z, other.X, other.Z) <
                    (building.Clearance + other.Clearance + 4f) * (building.Clearance + other.Clearance + 4f))
                    throw new InvalidOperationException("V4 buildings overlap each other.");
        }
        for (int i = 0; i < Crates.Count; i++)
        {
            var crate = Crates[i];
            if (crate.x * crate.x + crate.z * crate.z > Radius * Radius || IsRoad(crate.x, crate.z))
                throw new InvalidOperationException($"V4 crate {i} is outside the arena or on a street.");
            for (int j = 0; j < i; j++)
                if (DistanceSquared(crate.x, crate.z, Crates[j].x, Crates[j].z) < 2.25f)
                    throw new InvalidOperationException($"V4 crate {i} overlaps crate {j}.");
        }
    }

    public void WriteLootData(string path, string mapName)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        var json = JsonSerializer.Serialize(new
        {
            MapName = mapName,
            BuildingCount = Buildings.Count,
            Crates,
            CrateRotations,
            CrateBuildingIds,
            WorldSize,
            OpeningPvpRadius = 200,
            CenterRadius = Radius
        }, options);
        File.WriteAllText(path, json);
    }

    private static IEnumerable<TownPoint> GroundRing(float radius, float y = 0f)
    {
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            yield return new TownPoint((float)(radius * Math.Cos(a)), y, (float)(radius * Math.Sin(a)));
        }
    }

    /// <summary>Spotlights on the plaza rim + a dense ring of cover/bushes inside the plaza (fighting zone).</summary>
    private void BuildPlazaDefence()
    {
        for (int k = 0; k < 6; k++)
        {
            double angle = (30 + 60 * k) * Math.PI / 180;
            float x = (float)(47.5 * Math.Cos(angle)), z = (float)(47.5 * Math.Sin(angle));
            Props.Add(new TownPrefab(SpotlightPrefab, "Spotlight", x, z, 30f + 60f * k + 180f, 1.5f));
        }
        var random = new Random(51521);
        int placedClutter = 0, guard = 0;
        while (placedClutter < 80 && guard++ < 500000)
        {
            double angle = random.NextDouble() * Math.PI * 2;
            double radius = 9 + random.NextDouble() * 31;
            float x = (float)(radius * Math.Cos(angle)), z = (float)(radius * Math.Sin(angle));
            (uint Id, float Clearance) type = placedClutter % 3 == 0
                ? (BushIds[placedClutter % BushIds.Length], 1.5f)
                : CoverTypes[placedClutter % CoverTypes.Length];
            if (radius < 9 + type.Clearance)
                continue;
            if (Crates.Any(c => DistanceSquared(x, z, c.x, c.z) < (type.Clearance + 3f) * (type.Clearance + 3f)))
                continue;
            bool clash = false;
            foreach (var prop in Props)
                if (DistanceSquared(x, z, prop.X, prop.Z) <
                    (type.Clearance + prop.Clearance + 0.5f) * (type.Clearance + prop.Clearance + 0.5f))
                { clash = true; break; }
            if (clash)
                continue;
            Props.Add(new TownPrefab(type.Id, "PlazaClutter", x, z, (float)(random.NextDouble() * 360.0), type.Clearance));
            placedClutter++;
        }
        if (placedClutter != 80)
            throw new InvalidOperationException($"Could not place 80 V4 plaza clutter props (got {placedClutter}).");
    }

    /// <summary>Deterministic yaw from position so repeated prefabs (wrecks, cover) do not all face the same way.</summary>
    private static float RandYaw(float x, float z)
    {
        double h = Math.Sin(x * 12.9898 + z * 78.233) * 43758.5453;
        return (float)((h - Math.Floor(h)) * 360.0);
    }

    private static float NormalizeDegrees(float degrees)
    {
        degrees %= 360f;
        return degrees < 0 ? degrees + 360f : degrees;
    }

    private static float DistanceSquared(float x, float z, float otherX, float otherZ) =>
        (x - otherX) * (x - otherX) + (z - otherZ) * (z - otherZ);

    private static IEnumerable<TownPoint> BuildingLootPoints(uint id)
    {
        switch (id)
        {
            case 3965959566: // desert_military_base_a
            case 2778438472: // desert_military_base_b
            case 63296637:   // desert_military_base_d
                return GroundRing(28f, 0.01f);
            case 2940558852: // desert_military_base_c: r28 angle 150 hits conc_pile (ringscan) -> r27
                return GroundRing(27f, 0.01f);
            case 182769745: // satellite_dish: ground ring inside the plot (local y cancels building.YOffset)
                return GroundRing(18f, 0.01f);
            case 3903103539: // sphere_tank
                return GroundRing(14f, 0.71f);
            case 2148214341: // mining_quarry_a: r 19–25 is the rock rim; ringscan found walkable ground at r 29–30.
                return new TownPoint[]
                {
                    new(-25.11f, 0f, -14.5f), new(-7.76f, 0f, -28.98f), new(25.11f, 0f, 14.5f), new(-14.5f, 0f, 25.11f),
                    new(28.98f, 0f, -7.76f), new(-25.98f, 0f, 15f), new(-21.21f, 0f, -21.21f), new(15f, 0f, 25.98f)
                };
            case 400079324: // radtown_1
                return GroundRing(22f, 0.21f);
            case 3653679896: // water_well_a
                return GroundRing(8f);
            case 3257319375: // radtown_small_3: 8 ground points on a 40 m ring inside the plot
                return GroundRing(40f);
            case 2200048243: // junkyard_1
                return GroundRing(36f);
            case 610633799: // lighthouse
                return GroundRing(20f);
            case 2250041975: // stables_a
                return GroundRing(24f);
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
            case 4153132106:
                return new TownPoint[] { new(-6f, 0, -1.8f), new(6f, 0, 1.8f) };
            case 485000663:
                return new TownPoint[] { new(-8f, 0, -2.4f), new(8f, 0, 2.4f) };
            default:
                throw new InvalidOperationException($"No verified loot layout for building {id}.");
        }
    }
}
