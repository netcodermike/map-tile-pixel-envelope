# Map Tile Pixel Envelope

Convert a Web Mercator point and zoom into tile and pixel coordinates, handling antimeridian wrapping and latitude limits.

![Sample run from Map Tile Pixel Envelope](docs/demo.webp)

## Interactive explorer

[Open the browser version](https://surfingcoder.com/apps/map-tile-pixel-envelope/) or open `index.html` directly from a local checkout. The page runs offline without a server. Explore the Web Mercator grid. Cross the date line or approach a pole to see longitude wrap and latitude clip.

Use **Download input** to save the current example as JSON for the CLI. Open **Inspect results** for the numerical breakdown. The browser controls cover a bounded example. The command-line interface below supports the full input format.

![Locate a map pixel](docs/explorer.webp)

## Run

Install .NET 8 SDK and runtime. Run these commands from the repository root.

```sh
dotnet build --nologo
dotnet bin/Debug/net8.0/App.dll sample.json
```

Replace `sample.json` with a JSON file following the same structure. The app prints a JSON report to standard output.

Enter degree coordinates, an integer zoom from 0 to 30, and optional tile size in pixels, 256 or 512. Longitude is wrapped to the half-open range starting at -180 degrees. Latitude is clipped at the limits of the square Web Mercator map. Tile and pixel coordinates are [x, y] from the northwest corner. The report also gives geographic bounds for each distinct tile. This calculator runs offline without requesting map imagery. [Projection reference](https://learn.microsoft.com/en-us/azure/azure-maps/zoom-levels-and-tile-grid).

Set optional `include_pixel_bounds` to `true` to also include each containing pixel’s geographic west, east, north, and south edges. The tile and pixel indices use the standard Web Mercator origin at the northwest corner.

## Verify

Run `python check.py` with Python 3.11 or newer after the build step when applicable. The check verifies the bundled scenario and covers valid and invalid inputs and the optional report fields.

After building the CLI as described above, run `node --test explorer.test.cjs` with Node.js 22 or newer to check the interactive model, edge case and exported inputs against the original program.
