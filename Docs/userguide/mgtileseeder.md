---
uid: using-mgtileseeder
---

# Using MgTileSeeder

## Introduction

**MgTileSeeder** is the successor to **MgCooker** (which is no longer bundled with Maestro as of the `6.0m11` release). It has the following improvements over **MgCooker**:

 * Supports seeding of XYZ tile sets introduced in MapGuide Open Source 3.0
   * Can also function as a generic seeder for any tile set based on a XYZ tiling scheme (eg. OpenStreetMap)
 * A simpler, cleaner design with pluggable tile walking strategies
 * **MgTileSeeder** is a truly cross-platform console application, targeting .net Core 2.0 (and all the platforms supported by .net Core 2.0)

Unlike **MgCooker**, the **MgTileSeeder** tool is currently a purely commandline tool. There is no GUI counterpart.

> [!NOTE]
> **MgTileSeeder** is also only available currently as a standalone package. It is not currently bundled with MapGuide Maestro.

## Usage

**MgTileSeeder** has 2 modes of operation:

 * Standard tiling of MapGuide tiled map definitions or tile sets (using the default provider)
 * XYZ tiling of any XYZ tile set url with `{x}`, `{y}` and `{z}` placeholders and a specific bounding box in lat/long coordinates

The basic command syntax for standard tiling is as follows:

    MgTileSeeder.exe mapguide --mapagent <mapagent url> --map <mapdefinition/tileset resource id> --meters-per-unit <meters per unit> [--username <MapGuide username>] [--password <MapGuide user password>] [--groups <Base Layer Group Names>] [--minx <BBOX minx>] [--miny <BBOX miny>] [--maxx <BBOX maxx>] [--maxy <BBOX maxy>]

The basic command syntax for xyz tiling is as follows:

    MgTileSeeder.exe xyz --url <url> --minx <BBOX minx> --miny <BBOX miny> --maxx <BBOX maxx> --maxy <BBOX maxy>

For 6.0m12 release onwards, in xyz tiling mode you may optionally specify the following:

1. Download the requested tiles to a specific directory:

```
MgTileSeeder.exe xyz --url <url> --minx <BBOX minx> --miny <BBOX miny> --maxx <BBOX maxx> --maxy <BBOX maxy> --output-path path/to/directory --output-type Directory
```

2. Or you may choose to download tiles into a MBTiles database

```
MgTileSeeder.exe xyz --url <url> --minx <BBOX minx> --miny <BBOX miny> --maxx <BBOX maxx> --maxy <BBOX maxy> --output-path path/to/tileset.mbtiles --output-type MBTiles
```

MBTiles output stores XYZ tiles using the TMS row convention. Its metadata includes the output filename as the tileset name, the detected tile format, the tileset bounds and center, and its minimum and maximum zoom levels. Existing MBTiles files can be reused; tiles at matching coordinates are replaced, and bounds and zoom metadata expand to cover the existing and new tiles. All tiles in one MBTiles database must use the same format.

XYZ coordinates use the Web Mercator projection. Longitudes are clamped to `[-180, 180]` and latitudes to approximately `[-85.051129, 85.051129]` before tiling.

## Examples

The following example starts a tiling run for a tiled map `Library://Samples/Sheboygan/MapsTiled/Sheboygan.MapDefinition`

    MgTileSeeder mapguide --mapagent "http://localhost/mapguide/mapagent/mapagent.fcgi" --map "Library://Samples/Sheboygan/MapsTiled/Sheboygan.MapDefinition" --meters-per-unit 111319.4908

The following example downloads tiles from a MapGuide XYZ tileset `Library://Samples/Sheboygan/TileSets/SheboyganXYZ.TileSetDefinition`. The `xyz` verb expects an XYZ tile matrix; a MapGuide tileset with the `Default` provider uses a different tile matrix and should be seeded with the `mapguide` verb instead (which populates the MapGuide tile cache, not an MBTiles file).

    MgTileSeeder xyz --url "http://localhost/mapguide/mapagent/mapagent.fcgi?OPERATION=GETTILEIMAGE&VERSION=1.2.0&CLIENTAGENT=OpenLayers&USERNAME=Anonymous&MAPDEFINITION=Library://Samples/Sheboygan/TileSets/SheboyganXYZ.TileSetDefinition&BASEMAPLAYERGROUPNAME=Base+Layer+Group&TILECOL={y}&TILEROW={x}&SCALEINDEX={z}" --minx -87.797866013832 --miny 43.6868578621819 --maxx -87.6645277718692 --maxy 43.8037962206133

Note the `{x}`, `{y}` and `{z}` placeholders in the above example. MgTileSeeder's `xyz` mode can work with any XYZ tile set (not just ones served by MapGuide).