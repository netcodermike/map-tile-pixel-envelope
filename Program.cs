using System.Text.Json;

try
{
    if (args.Length != 1) throw new ArgumentException("Pass one JSON input file");
    using var data = JsonDocument.Parse(File.ReadAllText(args[0]));
    Console.WriteLine(JsonSerializer.Serialize(Analyze(data.RootElement)));
    return 0;
}
catch (Exception error) when (error is IOException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or ArithmeticException or IndexOutOfRangeException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static object Analyze(JsonElement data)
{
    int zoom = data.GetProperty("zoom").GetInt32();
    int tileSize = data.TryGetProperty("tile_size", out var size) ? size.GetInt32() : 256;
    if (zoom < 0 || zoom > 30 || tileSize is not (256 or 512))
        throw new ArgumentException("Use zoom 0 to 30 and tile size 256 or 512.");
    long tilesPerSide = 1L << zoom;
    long worldPixels = tilesPerSide * tileSize;
    double latitudeLimit = Math.Atan(Math.Sinh(Math.PI)) * 180 / Math.PI;
    var locations = new List<object>();
    var tileBounds = new Dictionary<(long X, long Y), object>();
    foreach (var point in data.GetProperty("points").EnumerateArray())
    {
        string label = point.GetProperty("label").GetString()?.Trim() ?? "";
        double givenLat = point.GetProperty("latitude").GetDouble();
        double givenLon = point.GetProperty("longitude").GetDouble();
        if (label.Length == 0 || !double.IsFinite(givenLat) || !double.IsFinite(givenLon) || Math.Abs(givenLat) > 90)
            throw new ArgumentException("Each point needs a label, latitude within ±90°, and finite longitude.");
        double latitude = Math.Clamp(givenLat, -latitudeLimit, latitudeLimit);
        double longitude = givenLon % 360;
        if (longitude < -180) longitude += 360;
        if (longitude >= 180) longitude -= 360;
        double x = (longitude + 180) / 360;
        double y = (1 - Math.Asinh(Math.Tan(latitude * Math.PI / 180)) / Math.PI) / 2;
        long pixelX = Math.Clamp((long)Math.Floor(x * worldPixels), 0, worldPixels - 1);
        long pixelY = Math.Clamp((long)Math.Floor(y * worldPixels), 0, worldPixels - 1);
        long tileX = pixelX / tileSize;
        long tileY = pixelY / tileSize;
        var tile = new[] { tileX, tileY };
        locations.Add(new { label, tile, pixel = new[] { pixelX % tileSize, pixelY % tileSize },
            global_pixel = new[] { pixelX, pixelY }, longitude_wrapped = longitude != givenLon,
            latitude_clipped = latitude != givenLat });
        tileBounds.TryAdd((tileX, tileY), new { tile,
            west = LongitudeAt(tileX, tilesPerSide), east = LongitudeAt(tileX + 1, tilesPerSide),
            north = LatitudeAt(tileY, tilesPerSide), south = LatitudeAt(tileY + 1, tilesPerSide) });
    }
    if (locations.Count == 0) throw new ArgumentException("Supply at least one coordinate.");
    return new { zoom, tile_size = tileSize, tiles_per_side = tilesPerSide, world_pixels = worldPixels,
        locations, tile_bounds = tileBounds.Values };
}

static double LongitudeAt(long edge, long tiles) => Math.Round(360.0 * edge / tiles - 180, 10);

static double LatitudeAt(long edge, long tiles)
{
    double mercator = Math.PI * (1 - 2.0 * edge / tiles);
    return Math.Round(Math.Atan(Math.Sinh(mercator)) * 180 / Math.PI, 10);
}
