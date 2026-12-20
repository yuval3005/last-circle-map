using System.Buffers.Binary;
using System.Text;
using LZ4;

if (args.Length < 2 || args.Length > 3 || (args.Length == 3 && args[2] != "--town" && args[2] != "--warzone" && args[2] != "--warzone-v3" && args[2] != "--warzone-v4"))
{
    Console.Error.WriteLine("Usage: RoundMap <source.map> <new-output.map> [--town | --warzone | --warzone-v3 | --warzone-v4]");
    return 2;
}

try
{
    string source = Path.GetFullPath(args[0]);
    string destination = Path.GetFullPath(args[1]);
    if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("The output must be a different file from the source.");
    if (File.Exists(destination))
        throw new IOException("The output already exists; choose a new file name.");
    bool v4Mode = args.Length == 3 && args[2] == "--warzone-v4";
    bool correctedMode = args.Length == 3 && args[2] == "--warzone-v3";
    bool warzoneMode = args.Length == 3 && (args[2] == "--warzone" || correctedMode || v4Mode);
    bool townMode = args.Length == 3;
    string mapName = v4Mode ? WarzoneV4Layout.MapName : correctedMode ? WarzoneLayout.CorrectedMapName : warzoneMode ? WarzoneLayout.MapName : "lastcircle-town-v1.map";
    string dataName = v4Mode ? WarzoneV4Layout.DataName : correctedMode ? WarzoneLayout.CorrectedDataName : warzoneMode ? WarzoneLayout.DataName : "LastCircleNativeTown";
    string lootDataPath = Path.Combine(Path.GetDirectoryName(destination)!, dataName + ".json");
    if (townMode && (Path.GetFileName(destination) != mapName || File.Exists(lootDataPath)))
        throw new IOException($"Arena output must be named {mapName} with no existing {dataName}.json beside it.");
    IArenaLayout? town = v4Mode ? new WarzoneV4Layout() : warzoneMode ? new WarzoneLayout(correctedMode) : townMode ? new TownLayout() : null;
    double flatRadius = v4Mode ? WarzoneV4Layout.FlatRadius : warzoneMode ? WarzoneLayout.FlatRadius : townMode ? TownLayout.FlatRadius : 180;
    double terrainRadius = v4Mode ? WarzoneV4Layout.TerrainRadius : warzoneMode ? WarzoneLayout.TerrainRadius : townMode ? TownLayout.TerrainRadius : 300;
    double shoreRadius = warzoneMode ? WarzoneLayout.ShoreRadius : 1600;
    double shoreStart = correctedMode || v4Mode ? double.PositiveInfinity : shoreRadius - 250;
    double prefabLimit = warzoneMode ? shoreStart : 1300;

    using var input = File.OpenRead(source);
    using var reader = new BinaryReader(input, Encoding.UTF8, leaveOpen: true);
    uint version = reader.ReadUInt32();
    if (version != 10)
        throw new InvalidDataException($"Unsupported map format {version}; expected 10.");
    reader.ReadInt64();
    using var decoded = new MemoryStream();
    using (var compression = new LZ4Stream(input, LZ4StreamMode.Decompress, LZ4StreamFlags.IsolateInnerStream, 1024 * 1024))
        compression.CopyTo(decoded);
    byte[] bytes = decoded.ToArray();
    var records = ReadFields(bytes, 0, bytes.Length);
    var worldSizeField = records.Single(field => field.Number == 1 && field.Wire == 0);
    int worldSize = checked((int)ReadUnsigned(bytes, worldSizeField.DataStart, worldSizeField.DataEnd));
    int expectedSourceSize = correctedMode || v4Mode ? WarzoneLayout.WorldSize : 4250;
    if (worldSize != expectedSourceSize)
        throw new InvalidDataException($"This generator requires a natively generated {expectedSourceSize}m source map, not {worldSize}m.");
    if (warzoneMode && !correctedMode && !v4Mode)
    {
        float scale = WarzoneLayout.WorldSize / (float)worldSize;
        worldSize = WarzoneLayout.WorldSize;
        using var sizeBytes = new MemoryStream();
        using (var sizeWriter = new BinaryWriter(sizeBytes, Encoding.UTF8, leaveOpen: true))
            WriteUnsigned(sizeWriter, (ulong)worldSize);
        if (sizeBytes.Length != worldSizeField.DataEnd - worldSizeField.DataStart)
            throw new InvalidDataException("Expanded world size cannot be encoded in the existing field.");
        sizeBytes.ToArray().CopyTo(bytes, worldSizeField.DataStart);
        foreach (var record in records.Where(field => (field.Number == 3 || field.Number == 4) && field.Wire == 2))
        {
            int coordinateField = record.Number == 3 ? 3 : 15;
            foreach (var position in ReadFields(bytes, record.DataStart, record.DataEnd)
                .Where(field => field.Number == coordinateField && field.Wire == 2))
                ScalePosition(bytes, position, scale);
        }
    }

    var layers = new Dictionary<string, Field>(StringComparer.Ordinal);
    foreach (var record in records.Where(field => field.Number == 2 && field.Wire == 2))
    {
        var fields = ReadFields(bytes, record.DataStart, record.DataEnd);
        var name = fields.Single(field => field.Number == 1 && field.Wire == 2);
        var data = fields.Single(field => field.Number == 2 && field.Wire == 2);
        string key = Encoding.UTF8.GetString(bytes, name.DataStart, name.DataEnd - name.DataStart);
        layers.Add(key, data);
    }

    const int heightResolution = 4097, textureResolution = 2048;
    CheckLayer(layers, "terrain", heightResolution * heightResolution * 2);
    CheckLayer(layers, "height", heightResolution * heightResolution * 2);
    CheckLayer(layers, "water", heightResolution * heightResolution * 2);
    CheckLayer(layers, "alpha", textureResolution * textureResolution);
    CheckLayer(layers, "topology", textureResolution * textureResolution * 4);
    CheckLayer(layers, "splat", textureResolution * textureResolution * 8);

    var terrain = layers["terrain"];
    int middle = heightResolution / 2;
    int centerIndex = terrain.DataStart + (middle * heightResolution + middle) * 2;
    short arenaHeight = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(centerIndex, 2));
    if (arenaHeight <= 16383)
        throw new InvalidDataException("The current map center is underwater; a different source map is needed.");

    double[] gateEnds = new double[6];
    double arenaMeters = (arenaHeight - 16383) * 1000.0 / 32766.0;
    if (v4Mode)
    {
        for (int k = 0; k < 6; k++)
        {
            double theta = k * Math.PI / 3;
            int px = (int)Math.Round((Math.Cos(theta) * 460.0 / worldSize + 0.5) * (heightResolution - 1));
            int pz = (int)Math.Round((Math.Sin(theta) * 460.0 / worldSize + 0.5) * (heightResolution - 1));
            short sample = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(layers["terrain"].DataStart + (pz * heightResolution + px) * 2, 2));
            gateEnds[k] = (sample - 16383) * 1000.0 / 32766.0;
        }
    }
    foreach (string name in new[] { "terrain", "height", "water" })
    {
        var layer = layers[name];
        for (int z = 0; z < heightResolution; z++)
        {
            double worldZ = ((double)z / (heightResolution - 1) - 0.5) * worldSize;
            for (int x = 0; x < heightResolution; x++)
            {
                double worldX = ((double)x / (heightResolution - 1) - 0.5) * worldSize;
                double distance = Math.Sqrt(worldX * worldX + worldZ * worldZ);
                int offset = layer.DataStart + (z * heightResolution + x) * 2;
                short original = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(offset, 2));
                short value = original;
                if (v4Mode)
                {
                    value = V4Terrain(name, worldX, worldZ, original, arenaMeters, gateEnds);
                }
                else if (name == "water")
                {
                    if (distance < terrainRadius || distance > shoreStart) value = 0;
                }
                else if (distance < terrainRadius)
                {
                    double blend = Smooth(Math.Clamp((distance - flatRadius) / (terrainRadius - flatRadius), 0, 1));
                    value = checked((short)Math.Round(arenaHeight * (1 - blend) + original * blend));
                }
                else if (distance > shoreStart)
                {
                    double heightMeters = Math.Clamp((shoreRadius - distance) * 0.12, -60, 30);
                    double desired = 16383 + heightMeters * 32766 / 1000;
                    double blend = Smooth(Math.Clamp((distance - shoreStart) / 100, 0, 1));
                    value = checked((short)Math.Round(original * (1 - blend) + desired * blend));
                }
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(offset, 2), value);
            }
        }
    }

    int pixels = textureResolution * textureResolution;
    for (int z = 0; z < textureResolution; z++)
    {
        double worldZ = ((z + 0.5) / textureResolution - 0.5) * worldSize;
        for (int x = 0; x < textureResolution; x++)
        {
            double worldX = ((x + 0.5) / textureResolution - 0.5) * worldSize;
            double distance = Math.Sqrt(worldX * worldX + worldZ * worldZ);
            if (distance >= terrainRadius && distance <= shoreStart) continue;
            int index = z * textureResolution + x;
            bytes[layers["alpha"].DataStart + index] = 255;
            int topology = distance < terrainRadius ? 1 << 29 : distance < shoreRadius ? 1 << 4 : 1 << 7;
            int activeSplat = distance < terrainRadius ? 0 : 2;
            if (v4Mode)
            {
                if (distance < WarzoneV4Layout.PlazaRadius)
                {
                    topology = 1;
                    activeSplat = 0;
                }
                else if (distance < flatRadius)
                {
                    bool road = town!.IsRoad((float)worldX, (float)worldZ);
                    bool plot = town.IsPlot((float)worldX, (float)worldZ);
                    topology = road ? 2048 : plot ? 1024 : 1;
                    activeSplat = road || plot ? 0 : 4;
                }
                else
                {
                    if (WarzoneV4Layout.InGate((float)worldX, (float)worldZ, WarzoneV4Layout.GateHalfWidth + 1f, 340f))
                    {
                        topology = 2048;
                        activeSplat = 0;
                    }
                    else
                    {
                        topology = 1 << 29;
                        activeSplat = V4TerraceRock(distance) ? 3 : 4;
                    }
                }
            }
            else if (town != null && distance < flatRadius)
            {
                bool road = town.IsRoad((float)worldX, (float)worldZ);
                bool plot = town.IsPlot((float)worldX, (float)worldZ);
                topology = road ? 2048 : plot ? 1024 : 1;
                activeSplat = warzoneMode ? road ? 0 : 4 : road ? 7 : plot ? 0 : 4;
            }
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(layers["topology"].DataStart + index * 4, 4), topology);
            if (v4Mode)
            {
                // 2x2 supersampling of the splat channel: 255 -> proportional blend so road/plot/grass/rock
                // edges are anti-aliased instead of hard one-hot pixels (2048 px over 6000 m = 2.9 m/px).
                int[] counts = new int[8];
                double step = worldSize / (double)textureResolution * 0.25;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    double sxp = worldX + (sx == 0 ? -step : step);
                    double szp = worldZ + (sy == 0 ? -step : step);
                    double sd = Math.Sqrt(sxp * sxp + szp * szp);
                    int ch;
                    if (sd < WarzoneV4Layout.PlazaRadius) ch = 0;
                    else if (sd < flatRadius)
                    {
                        bool road = town!.IsRoad((float)sxp, (float)szp);
                        bool plot = town.IsPlot((float)sxp, (float)szp);
                        ch = road || plot ? 0 : 4;
                    }
                    else if (WarzoneV4Layout.InGate((float)sxp, (float)szp, WarzoneV4Layout.GateHalfWidth + 1f, 340f)) ch = 0;
                    else ch = V4TerraceRock(sd) ? 3 : 4;
                    counts[ch]++;
                }
                for (int channel = 0; channel < 8; channel++)
                    bytes[layers["splat"].DataStart + channel * pixels + index] = (byte)(counts[channel] * 255 / 4);
            }
            else
            {
                for (int channel = 0; channel < 8; channel++)
                    bytes[layers["splat"].DataStart + channel * pixels + index] = channel == activeSplat ? (byte)255 : (byte)0;
            }
        }
    }

    int removedPrefabs = 0, removedPaths = 0;
    using var outputWorld = new MemoryStream();
    foreach (var record in records)
    {
        if (record.Number == 3 && record.Wire == 2)
        {
            var fields = ReadFields(bytes, record.DataStart, record.DataEnd);
            var positions = fields.Where(field => field.Number == 3 && field.Wire == 2).ToList();
            if (positions.Count != 1) throw new InvalidDataException("Prefab is missing its position.");
            var point = ReadPosition(bytes, positions[0]);
            double distance = Math.Sqrt(point.X * point.X + point.Z * point.Z);
            var categoryField = fields.Single(field => field.Number == 1 && field.Wire == 2);
            string category = Encoding.UTF8.GetString(bytes, categoryField.DataStart, categoryField.DataEnd - categoryField.DataStart);
            bool underground = (correctedMode || v4Mode) && (category == "DungeonBase" || category == "Dungeon");
            if (v4Mode && category == "Monument")
            {
                var idField = fields.Single(field => field.Number == 2 && field.Wire == 0);
                ulong prefabId = ReadUnsigned(bytes, idField.DataStart, idField.DataEnd);
                if (WarzoneV4Layout.ShouldRemoveMonument(prefabId, distance)) { removedPrefabs++; continue; }
            }
            if (v4Mode && !underground && distance >= terrainRadius && distance < 480 &&
                WarzoneV4Layout.InGate((float)point.X, (float)point.Z, 12f, 480f)) { removedPrefabs++; continue; }
            if (!underground && (distance < terrainRadius || distance > prefabLimit)) { removedPrefabs++; continue; }
        }
        if (record.Number == 4 && record.Wire == 2)
        {
            var nodes = ReadFields(bytes, record.DataStart, record.DataEnd)
                .Where(field => field.Number == 15 && field.Wire == 2)
                .Select(field => ReadPosition(bytes, field)).ToList();
            if (nodes.Count == 0) throw new InvalidDataException("A map path has no recognizable nodes.");
            if (nodes.Any(point => Distance(point) < terrainRadius || Distance(point) > prefabLimit) ||
                nodes.Zip(nodes.Skip(1), SegmentDistance).Any(distance => distance < terrainRadius))
            {
                if (correctedMode || v4Mode)
                {
                    WriteClippedPath(outputWorld, bytes, record, terrainRadius);
                    removedPaths++;
                    continue;
                }
                removedPaths++;
                continue;
            }
        }
        outputWorld.Write(bytes, record.Start, record.End - record.Start);
    }

    if (town != null)
    {
        float groundHeight = (arenaHeight - 16383) * 1000f / 32766;
        foreach (var prefab in town.Buildings.Concat(town.Props))
        {
            if (prefab.Id == 0)
                throw new InvalidDataException("Town prefab ID must be verified before map generation.");
            WritePrefab(outputWorld, prefab, groundHeight);
        }
    }

    using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
    {
        using var writer = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true);
        writer.Write(version);
        writer.Write(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        using var compression = new LZ4Stream(output, LZ4StreamMode.Compress, LZ4StreamFlags.IsolateInnerStream, 1024 * 1024);
        outputWorld.Position = 0;
        outputWorld.CopyTo(compression);
    }
    if (town != null)
    {
        town.WriteLootData(lootDataPath, Path.GetFileName(destination));
        Console.WriteLine($"Native town: {town.Buildings.Count} buildings, {town.Props.Count} decorations, {town.Crates.Count} managed loot positions.");
        Console.WriteLine($"Generated runtime loot data: {lootDataPath}");
    }
    Console.WriteLine($"Created experimental round-island map: {destination}");
    Console.WriteLine($"World {worldSize}m; flattened {flatRadius}m center; " +
        (correctedMode || v4Mode ? "native shoreline and exterior terrain preserved; " : $"shoreline radius {shoreRadius}m; ") +
        $"removed {removedPrefabs} prefab records; {(correctedMode || v4Mode ? "clipped" : "removed")} {removedPaths} paths.");
    Console.WriteLine("Native prefab alignment, interiors, and terrain grass require in-game validation before production use.");
    return 0;
}
catch (Exception error) when (error is IOException || error is InvalidDataException || error is OverflowException || error is ArgumentException || error is InvalidOperationException)
{
    Console.Error.WriteLine($"Map generation failed: {error.Message}");
    return 1;
}

static double Smooth(double t) => t * t * (3 - 2 * t);

static void WriteClippedPath(Stream output, byte[] bytes, Field record, double radius)
{
    var fields = ReadFields(bytes, record.DataStart, record.DataEnd);
    var nodes = fields.Where(field => field.Number == 15 && field.Wire == 2)
        .Select(field => ReadVector(bytes, field)).ToList();
    var nameField = fields.Single(field => field.Number == 1 && field.Wire == 2);
    string name = Encoding.UTF8.GetString(bytes, nameField.DataStart, nameField.DataEnd - nameField.DataStart);
    var chunks = PathClipper.OutsideCircle(nodes, radius);
    for (int index = 0; index < chunks.Count; index++)
    {
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body, Encoding.UTF8, leaveOpen: true);
        foreach (var field in fields.Where(field => field.Number != 15))
        {
            if (field.Number == 1 && index > 0)
            {
                byte[] chunkName = Encoding.UTF8.GetBytes($"{name} part {index}");
                WriteUnsigned(writer, 10);
                WriteUnsigned(writer, (ulong)chunkName.Length);
                writer.Write(chunkName);
            }
            else
                body.Write(bytes, field.Start, field.End - field.Start);
        }
        foreach (var node in chunks[index])
            WriteVector(writer, 15, node.x, node.y, node.z);
        using var outer = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true);
        WriteUnsigned(outer, 34);
        WriteUnsigned(outer, (ulong)body.Length);
        body.Position = 0;
        body.CopyTo(output);
    }
}

static TownPoint ReadVector(byte[] bytes, Field vector)
{
    float x = 0, y = 0, z = 0;
    foreach (var field in ReadFields(bytes, vector.DataStart, vector.DataEnd))
    {
        if (field.Wire != 5 || field.Number < 1 || field.Number > 3)
            continue;
        float value = BitConverter.ToSingle(bytes, field.DataStart);
        if (!float.IsFinite(value))
            throw new InvalidDataException("Map position is not finite.");
        if (field.Number == 1) x = value;
        else if (field.Number == 2) y = value;
        else z = value;
    }
    return new TownPoint(x, y, z);
}

static void ScalePosition(byte[] bytes, Field vector, float scale)
{
    foreach (var field in ReadFields(bytes, vector.DataStart, vector.DataEnd))
    {
        if (field.Wire != 5 || (field.Number != 1 && field.Number != 3))
            continue;
        float value = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(field.DataStart, 4)));
        if (!float.IsFinite(value))
            throw new InvalidDataException("A source map coordinate is not finite.");
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(field.DataStart, 4), BitConverter.SingleToInt32Bits(value * scale));
    }
}

static void WritePrefab(Stream output, TownPrefab prefab, float groundHeight)
{
    using var record = new MemoryStream();
    using var writer = new BinaryWriter(record, Encoding.UTF8, leaveOpen: true);
    byte[] category = Encoding.UTF8.GetBytes(prefab.Category);
    WriteUnsigned(writer, 10);
    WriteUnsigned(writer, (ulong)category.Length);
    writer.Write(category);
    WriteUnsigned(writer, 16);
    WriteUnsigned(writer, prefab.Id);
    WriteVector(writer, 3, prefab.X, groundHeight + prefab.Y, prefab.Z);
    WriteVector(writer, 4, 0, prefab.Yaw, 0);
    WriteVector(writer, 5, 1, 1, 1);
    using var outer = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true);
    WriteUnsigned(outer, 26);
    WriteUnsigned(outer, (ulong)record.Length);
    record.Position = 0;
    record.CopyTo(output);
}

static void WriteVector(BinaryWriter writer, int number, float x, float y, float z)
{
    WriteUnsigned(writer, (ulong)(number << 3 | 2));
    WriteUnsigned(writer, 15);
    writer.Write((byte)13);
    writer.Write(x);
    writer.Write((byte)21);
    writer.Write(y);
    writer.Write((byte)29);
    writer.Write(z);
}

static void WriteUnsigned(BinaryWriter writer, ulong value)
{
    while (value >= 128)
    {
        writer.Write((byte)((value & 127) | 128));
        value >>= 7;
    }
    writer.Write((byte)value);
}

static void CheckLayer(Dictionary<string, Field> layers, string name, int expected)
{
    if (!layers.TryGetValue(name, out var field) || field.DataEnd - field.DataStart != expected)
        throw new InvalidDataException($"Missing or unexpected {name} layer.");
}

static List<Field> ReadFields(byte[] bytes, int start, int end)
{
    var fields = new List<Field>();
    int position = start;
    while (position < end)
    {
        int fieldStart = position;
        ulong tag = Varint(bytes, ref position, end);
        int number = checked((int)(tag >> 3)), wire = (int)(tag & 7);
        if (number == 0) throw new InvalidDataException("Invalid protobuf field number.");
        int dataStart = position, dataEnd;
        switch (wire)
        {
            case 0:
                Varint(bytes, ref position, end);
                dataEnd = position;
                break;
            case 1:
                dataEnd = checked(position + 8);
                position = dataEnd;
                break;
            case 2:
                ulong length = Varint(bytes, ref position, end);
                dataStart = position;
                if (length > (ulong)(end - position)) throw new InvalidDataException("Protobuf field exceeds its container.");
                dataEnd = position + (int)length;
                position = dataEnd;
                break;
            case 5:
                dataEnd = checked(position + 4);
                position = dataEnd;
                break;
            default:
                throw new InvalidDataException($"Unsupported protobuf wire type {wire}.");
        }
        if (position > end) throw new InvalidDataException("Protobuf field exceeds its container.");
        fields.Add(new Field(number, wire, fieldStart, position, dataStart, dataEnd));
    }
    return fields;
}

static ulong Varint(byte[] bytes, ref int position, int end)
{
    ulong value = 0;
    for (int shift = 0; shift < 70; shift += 7)
    {
        if (position >= end) throw new InvalidDataException("Truncated protobuf varint.");
        byte b = bytes[position++];
        if (shift == 63 && b > 1) throw new InvalidDataException("Protobuf varint is too large.");
        value |= (ulong)(b & 127) << shift;
        if ((b & 128) == 0) return value;
    }
    throw new InvalidDataException("Invalid protobuf varint.");
}

static ulong ReadUnsigned(byte[] bytes, int start, int end)
{
    int position = start;
    return Varint(bytes, ref position, end);
}

static Point ReadPosition(byte[] bytes, Field vector)
{
    var point = ReadVector(bytes, vector);
    return new Point(point.x, point.z);
}

static double Distance(Point point) => Math.Sqrt(point.X * point.X + point.Z * point.Z);

static double SegmentDistance(Point a, Point b)
{
    double dx = b.X - a.X, dz = b.Z - a.Z;
    double length = dx * dx + dz * dz;
    double t = length == 0 ? 0 : Math.Clamp(-(a.X * dx + a.Z * dz) / length, 0, 1);
    return Math.Sqrt(Math.Pow(a.X + t * dx, 2) + Math.Pow(a.Z + t * dz, 2));
}

static short V4Terrain(string name, double wx, double wz, short original, double arenaMeters, double[] gateEnds)
{
    double distance = Math.Sqrt(wx * wx + wz * wz);
    if (name == "water")
        return distance < WarzoneV4Layout.TerrainRadius ? (short)0 : original;
    if (distance >= 460)
        return original;
    double originalMeters = (original - 16383) * 1000.0 / 32766.0;
    double h;
    if (distance >= WarzoneV4Layout.TerrainRadius) h = originalMeters;
    else if (distance <= 232) h = arenaMeters;
    else if (distance < 252) h = Lerp(arenaMeters, 89.0, Smooth((distance - 232) / 20.0));
    else if (distance < 278) h = 89.0;
    else if (distance < 296) h = Lerp(89.0, 78.0, Smooth((distance - 278) / 18.0));
    else if (distance < 310) h = 78.0;
    else h = Lerp(78.0, originalMeters, Smooth((distance - 310) / 30.0));
    bool gated = false;
    for (int k = 0; k < 6; k++)
    {
        double theta = k * Math.PI / 3;
        double cos = Math.Cos(theta), sin = Math.Sin(theta);
        double along = wx * cos + wz * sin;
        if (along <= 232 || along >= 460)
            continue;
        double perpendicular = Math.Abs(-wx * sin + wz * cos);
        if (perpendicular >= 14)
            continue;
        double gate = arenaMeters + (gateEnds[k] - arenaMeters) * ((along - 232) / 228.0);
        double t = Smooth(Math.Clamp((perpendicular - WarzoneV4Layout.GateHalfWidth) / 7.0, 0, 1));
        h = gate * (1 - t) + h * t;
        gated = true;
    }
    if (distance >= WarzoneV4Layout.TerrainRadius && !gated)
        return original;
    return checked((short)Math.Round(h * 32766.0 / 1000.0 + 16383.0));
}

static bool V4TerraceRock(double distance) =>
    (distance >= 232 && distance < 252) || (distance >= 278 && distance < 296) || distance >= 310;

static double Lerp(double a, double b, double t) => a + (b - a) * t;

readonly record struct Field(int Number, int Wire, int Start, int End, int DataStart, int DataEnd);
readonly record struct Point(double X, double Z);
