using System.Text;
using LZ4;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: MapInspect <Rust .map file>");
    return 2;
}

try
{
    using var file = File.OpenRead(args[0]);
    using var header = new BinaryReader(file, Encoding.UTF8, leaveOpen: true);
    uint version = header.ReadUInt32();
    if (version != 10)
        throw new InvalidDataException($"Unsupported map version {version}; expected 10.");
    long timestamp = header.ReadInt64();
    using var lz4 = new LZ4Stream(file, LZ4StreamMode.Decompress, LZ4StreamFlags.IsolateInnerStream, 1024 * 1024);
    using var world = new MemoryStream();
    lz4.CopyTo(world);
    world.Position = 0;
    Console.WriteLine($"Map format: {version}; timestamp: {timestamp}; uncompressed: {world.Length:N0} bytes");
    int prefabs = 0, paths = 0, maps = 0, worldSize = 0;
    var categories = new Dictionary<string, int>(StringComparer.Ordinal);
    int centralPrefabs = 0;
    var centralMonuments = new List<string>();
    while (world.Position < world.Length)
    {
        ulong tag = ReadVarint(world);
        int field = checked((int)(tag >> 3));
        int wire = (int)(tag & 7);
        if (field == 1 && wire == 0)
        {
            worldSize = checked((int)ReadVarint(world));
            Console.WriteLine($"World size: {worldSize}m");
        }
        else if (field == 2 && wire == 2)
        {
            long end = ReadEnd(world);
            string? name = null;
            long dataLength = -1;
            while (world.Position < end)
            {
                ulong nested = ReadVarint(world);
                int nestedField = checked((int)(nested >> 3));
                int nestedWire = (int)(nested & 7);
                if (nestedField == 1 && nestedWire == 2)
                {
                    int length = checked((int)ReadVarint(world));
                    if (length > end - world.Position)
                        throw new InvalidDataException("Map name exceeds its record.");
                    byte[] bytes = new byte[length];
                    world.ReadExactly(bytes);
                    name = Encoding.UTF8.GetString(bytes);
                }
                else if (nestedField == 2 && nestedWire == 2)
                {
                    long dataEnd = ReadEnd(world);
                    if (dataEnd > end)
                        throw new InvalidDataException("Map data exceeds its record.");
                    dataLength = dataEnd - world.Position;
                    if ((name == "terrain" || name == "water") && dataLength == 4097L * 4097L * 2L)
                    {
                        long start = world.Position;
                        if (worldSize <= 0)
                            throw new InvalidDataException("World size must be known before sampling terrain layers.");
                        using var reader = new BinaryReader(world, Encoding.UTF8, leaveOpen: true);
                        var samples = new List<string>();
                        foreach (int offset in new[] { 0, 1000, 1500, 1800, 2000 })
                        {
                            int pixel = 2048 + (int)Math.Round(offset * 4096.0 / worldSize);
                            world.Position = start + (2048L * 4097 + pixel) * 2;
                            samples.Add($"{offset}m={reader.ReadInt16()}");
                        }
                        Console.WriteLine($"Layer samples ({name}, east): {string.Join(", ", samples)}");
                    }
                    world.Position = dataEnd;
                }
                else
                {
                    Skip(world, nestedWire);
                }
                if (world.Position > end)
                    throw new InvalidDataException("Map record exceeds its boundary.");
            }
            if (name == null || dataLength < 0)
                throw new InvalidDataException("Map record is missing its name or data.");
            Console.WriteLine($"Layer: {name}, {dataLength:N0} bytes");
            maps++;
        }
        else if (field == 3 && wire == 2)
        {
            long end = ReadEnd(world);
            string category = "(unspecified)";
            ulong prefabId = 0;
            float? x = null, z = null;
            while (world.Position < end)
            {
                ulong nested = ReadVarint(world);
                int nestedField = checked((int)(nested >> 3));
                int nestedWire = (int)(nested & 7);
                if (nestedField == 1 && nestedWire == 2)
                {
                    long nameEnd = ReadEnd(world);
                    if (nameEnd > end) throw new InvalidDataException("Prefab category exceeds its record.");
                    byte[] bytes = new byte[checked((int)(nameEnd - world.Position))];
                    world.ReadExactly(bytes);
                    category = Encoding.UTF8.GetString(bytes);
                }
                else if (nestedField == 2 && nestedWire == 0)
                {
                    prefabId = ReadVarint(world);
                }
                else if (nestedField == 3 && nestedWire == 2)
                {
                    long vectorEnd = ReadEnd(world);
                    if (vectorEnd > end) throw new InvalidDataException("Prefab position exceeds its record.");
                    while (world.Position < vectorEnd)
                    {
                        ulong vectorTag = ReadVarint(world);
                        int coordinate = checked((int)(vectorTag >> 3));
                        int vectorWire = (int)(vectorTag & 7);
                        if ((coordinate == 1 || coordinate == 3) && vectorWire == 5)
                        {
                            byte[] bytes = new byte[4];
                            world.ReadExactly(bytes);
                            float value = BitConverter.ToSingle(bytes);
                            if (coordinate == 1) x = value; else z = value;
                        }
                        else Skip(world, vectorWire);
                        if (world.Position > vectorEnd) throw new InvalidDataException("Prefab coordinate exceeds its record.");
                    }
                }
                else Skip(world, nestedWire);
                if (world.Position > end) throw new InvalidDataException("Prefab field exceeds its record.");
            }
            categories.TryGetValue(category, out int count);
            categories[category] = count + 1;
            if (x.HasValue && z.HasValue && x.Value * x.Value + z.Value * z.Value < 250f * 250f)
            {
                centralPrefabs++;
                if (category.Equals("Monument", StringComparison.OrdinalIgnoreCase))
                    centralMonuments.Add($"id {prefabId}, x={x.Value:0.0}, z={z.Value:0.0}");
            }
            prefabs++;
        }
        else
        {
            if (field == 4 && wire == 2) paths++;
            Skip(world, wire);
        }
    }
    Console.WriteLine($"Layers: {maps}; prefab records: {prefabs:N0}; path records: {paths:N0}");
    Console.WriteLine($"Prefab records within 250m of center: {centralPrefabs:N0}");
    foreach (var category in categories.OrderByDescending(entry => entry.Value).Take(12))
        Console.WriteLine($"Prefab category: {category.Key}, {category.Value:N0}");
    foreach (string monument in centralMonuments)
        Console.WriteLine($"Central monument: {monument}");
    return 0;
}
catch (Exception error) when (error is IOException || error is InvalidDataException || error is OverflowException || error is ArgumentException)
{
    Console.Error.WriteLine($"Map inspection failed: {error.Message}");
    return 1;
}

static ulong ReadVarint(Stream stream)
{
    ulong value = 0;
    for (int shift = 0; shift < 70; shift += 7)
    {
        int b = stream.ReadByte();
        if (b < 0)
            throw new EndOfStreamException("Unexpected end of protobuf data.");
        if (shift == 63 && b > 1)
            throw new InvalidDataException("Protobuf varint is too large.");
        value |= (ulong)(b & 0x7f) << shift;
        if ((b & 0x80) == 0)
            return value;
    }
    throw new InvalidDataException("Invalid protobuf varint.");
}

static long ReadEnd(Stream stream)
{
    ulong length = ReadVarint(stream);
    if (length > (ulong)(stream.Length - stream.Position))
        throw new InvalidDataException("Length exceeds remaining protobuf data.");
    return stream.Position + (long)length;
}

static void Skip(Stream stream, int wire)
{
    switch (wire)
    {
        case 0:
            ReadVarint(stream);
            break;
        case 1:
            Advance(stream, 8);
            break;
        case 2:
            stream.Position = ReadEnd(stream);
            break;
        case 5:
            Advance(stream, 4);
            break;
        default:
            throw new InvalidDataException($"Unsupported protobuf wire type {wire}.");
    }
}

static void Advance(Stream stream, int count)
{
    if (count > stream.Length - stream.Position)
        throw new InvalidDataException("Field exceeds remaining protobuf data.");
    stream.Position += count;
}
