using System.Text.Json;

try
{
    if (args.Length != 1) throw new ArgumentException("Pass one JSON input file");
    using var data = JsonDocument.Parse(File.ReadAllText(args[0]));
    Console.WriteLine(JsonSerializer.Serialize(Analyze(data.RootElement)));
    return 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or FormatException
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
    bool includePixelBounds = data.TryGetProperty("include_pixel_bounds", out var bounds) && bounds.GetBoolean();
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
        // Round the signed displacement first so a tiny negative offset stays west or north of center.
        double xOffset = longitude * worldPixels / 360;
        double yOffset = -Math.Asinh(Math.Tan(latitude * Math.PI / 180)) * worldPixels / (2 * Math.PI);
        long centeredX = xOffset == 0 && longitude < 0 ? -1 : (long)Math.Floor(xOffset);
        long centeredY = yOffset == 0 && latitude > 0 ? -1 : (long)Math.Floor(yOffset);
        long pixelX = Math.Clamp(worldPixels / 2 + centeredX, 0, worldPixels - 1);
        long pixelY = Math.Clamp(worldPixels / 2 + centeredY, 0, worldPixels - 1);
        long tileX = pixelX / tileSize;
        long tileY = pixelY / tileSize;
        var tile = new[] { tileX, tileY };
        var pixel = new[] { pixelX % tileSize, pixelY % tileSize };
        var global_pixel = new[] { pixelX, pixelY };
        bool longitude_wrapped = longitude != givenLon;
        bool latitude_clipped = latitude != givenLat;
        if (includePixelBounds)
        {
            var pixel_bounds = new { west = LongitudeAt(pixelX, worldPixels), east = LongitudeAt(pixelX + 1, worldPixels),
                                     north = LatitudeAt(pixelY, worldPixels), south = LatitudeAt(pixelY + 1, worldPixels) };
            locations.Add(new { label, tile, pixel, global_pixel, longitude_wrapped, latitude_clipped, pixel_bounds });
        }
        else
            locations.Add(new { label, tile, pixel, global_pixel, longitude_wrapped, latitude_clipped });
        tileBounds.TryAdd((tileX, tileY), new { tile,
            west = Math.Round(LongitudeAt(tileX, tilesPerSide), 10), east = Math.Round(LongitudeAt(tileX + 1, tilesPerSide), 10),
            north = Math.Round(LatitudeAt(tileY, tilesPerSide), 10), south = Math.Round(LatitudeAt(tileY + 1, tilesPerSide), 10) });
    }
    if (locations.Count == 0) throw new ArgumentException("Supply at least one coordinate.");
    return new { zoom, tile_size = tileSize, tiles_per_side = tilesPerSide, world_pixels = worldPixels,
        locations, tile_bounds = tileBounds.Values };
}

static double LongitudeAt(long edge, long tiles) => 360.0 * (edge - tiles / 2.0) / tiles;

static double LatitudeAt(long edge, long tiles)
{
    double mercator = Math.PI * (tiles - 2.0 * edge) / tiles;
    return Math.Atan(Math.Sinh(mercator)) * 180 / Math.PI;
}
