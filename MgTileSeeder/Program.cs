#region Disclaimer / License

// Copyright (C) 2017, Jackie Ng
// https://github.com/jumpinjackie/mapguide-maestro
//
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public
// License as published by the Free Software Foundation; either
// version 2.1 of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free Software
// Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301  USA
//

#endregion Disclaimer / License

using CommandLine;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.ObjectPool;
using OSGeo.MapGuide.MaestroAPI;
using OSGeo.MapGuide.MaestroAPI.Commands;
using OSGeo.MapGuide.MaestroAPI.Services;
using OSGeo.MapGuide.MaestroAPI.Tile;
using OSGeo.MapGuide.ObjectModels;
using OSGeo.MapGuide.ObjectModels.MapDefinition;
using OSGeo.MapGuide.ObjectModels.TileSetDefinition;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MgTileSeeder
{
    class BaseOptions
    {
        [Option("max-parallelism", HelpText = "The maximum degree of parallelism")]
        public int? MaxDegreeOfParallelism { get; set; }

        [Option("wait", Default = false)]
        public bool Wait { get; set; }

        public virtual void Validate() { }
    }

    class CommonSeederOptions : BaseOptions
    {
        // Making these virtual so that we can override and tack on [Option] in subclasses

        public virtual double MinX { get; set; }

        public virtual double MinY { get; set; }

        public virtual double MaxX { get; set; }

        public virtual double MaxY { get; set; }

        [Option("failed-requests", HelpText = "Path to file where failed requests will be logged to")]
        public string FailedRequestsFile { get; set; }
    }

    class BaseReplayOptions : BaseOptions
    {
        [Option("tile-list", Required = true, HelpText = "Path to file containing logged tiles")]
        public string TileListFile { get; set; }

        [Option("failed-requests", HelpText = "Path to file where failed requests will be logged to")]
        public string FailedRequestsFile { get; set; }
    }

    [Verb("xyz_replay", HelpText = "XYZ replay options")]
    class XYZReplayOptions : BaseReplayOptions
    {
        [Option("url", Required = true, HelpText = "The URL of the XYZ tile source. It must have {x}, {y} and {z} placeholders")]
        public string UrlTemplate { get; set; }
    }

    [Verb("mapguide_replay", HelpText = "MapGuide replay options")]
    class MgReplayOptions : BaseReplayOptions
    {
        [Option('m', "mapagent", Required = true, HelpText = "The mapagent endpoint URL")]
        public string MapAgentUri { get; set; }

        [Option("map", Required = true, HelpText = "The resource id of the tiled map definition or tile set definition to seed")]
        public string ResourceID { get; set; }

        [Option('u', "username", Default = "Anonymous", HelpText = "The MapGuide username")]
        public string Username { get; set; }

        [Option("password", Default = "", HelpText = "The password of the specified MapGuide user")]
        public string Password { get; set; }
    }

    enum XYZOutputType
    {
        Directory,
        MBTiles
    }

    [Verb("xyz", HelpText = "XYZ tiling options")]
    class XYZSeederOptions : CommonSeederOptions
    {
        [Option("url", Required = true, HelpText = "The URL of the XYZ tile source. It must have {x}, {y} and {z} placeholders")]
        public string UrlTemplate { get; set; }

        [Option("minx", SetName = "bbox", Required = true)]
        public override double MinX { get; set; }

        [Option("miny", SetName = "bbox", Required = true)]
        public override double MinY { get; set; }

        [Option("maxx", SetName = "bbox", Required = true)]
        public override double MaxX { get; set; }

        [Option("maxy", SetName = "bbox", Required = true)]
        public override double MaxY { get; set; }

        [Option("specific-zoom-levels", Required = false)]
        public IEnumerable<int> SpecificZoomLevels { get; set; }

        [Option("max-zoom-level", HelpText = "The custom maximum zoom level. The default is 19")]
        public int? MaxZoomLevel { get; set; }

        [Option("output-path", HelpText = "The path to output generated tiles to. Can be either a directory or an MBTiles database to create or update")]
        public string OutputPath { get; set; }

        [Option("output-type", HelpText = "The output type: Directory or MBTiles")]
        public XYZOutputType OutputType { get; set; }

        public override void Validate()
        {
            // Snap to within domain
            this.MinX = Math.Clamp(this.MinX, -180, 180);
            this.MaxX = Math.Clamp(this.MaxX, -180, 180);
            this.MinY = Math.Clamp(this.MinY, -XYZTileWalker.MAX_MERCATOR_LATITUDE, XYZTileWalker.MAX_MERCATOR_LATITUDE);
            this.MaxY = Math.Clamp(this.MaxY, -XYZTileWalker.MAX_MERCATOR_LATITUDE, XYZTileWalker.MAX_MERCATOR_LATITUDE);

            if (this.MinX > this.MaxX)
                throw new Exception("Invalid BBOX: minx > maxx"); //NOXLATE
            if (this.MinY > this.MaxY)
                throw new Exception("Invalid BBOX: miny > maxy"); //NOXLATE

            if (this.OutputType == XYZOutputType.MBTiles && string.IsNullOrWhiteSpace(this.OutputPath))
                throw new Exception("The --output-path option is required when --output-type is MBTiles."); //NOXLATE

            var maxZoomLevel = this.MaxZoomLevel ?? XYZTileWalker.DEFAULT_MAX_ZOOM_LEVEL;
            if (maxZoomLevel < 0 || maxZoomLevel > 30)
                throw new Exception("Invalid maximum zoom level: must be between 0 and 30"); //NOXLATE
            if (this.SpecificZoomLevels != null && this.SpecificZoomLevels.Any(z => z < 0 || z > maxZoomLevel))
                throw new Exception($"Invalid specific zoom level: values must be between 0 and {maxZoomLevel}"); //NOXLATE
        }
    }

    [Verb("mapguide", HelpText = "MapGuide tiling options")]
    class MgTileSeederOptions : CommonSeederOptions
    {
        [Option('m', "mapagent", Required = true, HelpText = "The mapagent endpoint URL")]
        public string MapAgentUri { get; set; }

        [Option("map", Required = true, HelpText = "The resource id of the tiled map definition or tile set definition to seed")]
        public string ResourceID { get; set; }

        [Option("groups", HelpText = "A list of base layer groups to seed. If not specified, all base layer groups of the specified map are seeded")]
        public IEnumerable<string> Groups { get; set; }

        [Option('u', "username", Default = "Anonymous", HelpText = "The MapGuide username")]
        public string Username { get; set; }

        [Option("password", Default = "", HelpText = "The password of the specified MapGuide user")]
        public string Password { get; set; }

        [Option("meters-per-unit", HelpText = "The meters per unit value. If connecting to a 2.6 or higher server and tiling a map definition, this value does not have to be specified as we can infer it from a CREATERUNTIMEMAP operation")]
        public double MetersPerUnit { get; set; }

        [Option("minx", SetName = "bbox")]
        public override double MinX { get; set; }

        [Option("miny", SetName = "bbox")]
        public override double MinY { get; set; }

        [Option("maxx", SetName = "bbox")]
        public override double MaxX { get; set; }

        [Option("maxy", SetName = "bbox")]
        public override double MaxY { get; set; }
    }

    class TileListWalker : ITileWalker
    {
        readonly string _file;

        public TileListWalker(string file)
        {
            _file = file;
        }

        public string ResourceID { get; set; }

        public TileRef[] GetTileList()
        {
            var tiles = new List<TileRef>();
            using (var sr = new StreamReader(_file))
            {
                string line = sr.ReadLine();
                while (line != null)
                {
                    var t = TileRef.Parse(line);
                    if (t.HasValue)
                    {
                        tiles.Add(t.Value);
                    }
                    line = sr.ReadLine();
                }
            }
            return tiles.ToArray();
        }
    }

    class Program
    {
        static async Task<int> Main(string[] args)
        {
            var result = Parser.Default
                  .ParseArguments<MgTileSeederOptions, XYZSeederOptions, MgReplayOptions, XYZReplayOptions>(args)
                  .MapResult(opts => RunAsync(opts), _ => Task.FromResult(1));

            var retCode = await result;
            return retCode;
        }

        class ConsoleProgress : IProgress<TileProgress>
        {
            public void Report(TileProgress value)
            {
                var processed = value.Rendered + value.Failed;
                Console.WriteLine($"Processed ({processed}/{value.Total}) tiles [{((double)processed / (double)value.Total):P}] - {value.Rendered} rendered, {value.Failed} failed"); //NOXLATE
            }
        }

        static readonly object _errorLoggerLock = new object();
        static readonly object _mbTilesWriteLock = new object();
        static string _mbTilesFormat;
        static int _mbTilesFailedWrites;

        static StreamWriter _output;

        static void ErrorLogger(TileRef tile, Exception ex)
        {
            if (ex != null)
                Interlocked.Increment(ref _mbTilesFailedWrites);
            if (_output != null)
            {
                lock (_errorLoggerLock)
                {
                    _output.WriteLine(tile.Serialize());
                }
            }
        }

        static async Task<int> RunAsync(object arg)
        {
            try
            {
                switch (arg)
                {
                    case MgReplayOptions mgReplay:
                        {
                            if (!string.IsNullOrEmpty(mgReplay.FailedRequestsFile))
                                _output = new StreamWriter(mgReplay.FailedRequestsFile);
                            int ret = await ReplayMapGuideAsync(mgReplay);
                            Environment.ExitCode = ret;
                            return ret;
                        }
                    case MgTileSeederOptions mgOpts:
                        {
                            if (!string.IsNullOrEmpty(mgOpts.FailedRequestsFile))
                                _output = new StreamWriter(mgOpts.FailedRequestsFile);
                            int ret = await RunMapGuideAsync(mgOpts);
                            Environment.ExitCode = ret;
                            return ret;
                        }
                    case XYZReplayOptions xyzReplay:
                        {
                            if (!string.IsNullOrEmpty(xyzReplay.FailedRequestsFile))
                                _output = new StreamWriter(xyzReplay.FailedRequestsFile);
                            int ret = await ReplayXYZAsync(xyzReplay);
                            Environment.ExitCode = ret;
                            return ret;
                        }
                    case XYZSeederOptions xyzOpts:
                        {
                            if (!string.IsNullOrEmpty(xyzOpts.FailedRequestsFile))
                                _output = new StreamWriter(xyzOpts.FailedRequestsFile);
                            int ret = await RunXYZAsync(xyzOpts);
                            Environment.ExitCode = ret;
                            return ret;
                        }
                    default:
                        throw new ArgumentException();
                }
            }
            finally
            {
                _output?.Close();
                _output?.Dispose();
            }
        }

        static async Task<int> ReplayXYZAsync(XYZReplayOptions options)
        {
            int ret = 0;
            try
            {
                options.Validate();

                var xyz = new XYZTileService(options.UrlTemplate);
                var walker = new TileListWalker(options.TileListFile);

                var seederOptions = new TileSeederOptions();
                seederOptions.MaxDegreeOfParallelism = options.MaxDegreeOfParallelism;
                seederOptions.ErrorLogger = ErrorLogger;
                var seeder = new TileSeeder(xyz, walker, seederOptions);

                var progress = new ConsoleProgress();
                var stats = await seeder.RunAsync(progress);

                Console.WriteLine($"Rendered {stats.TilesRendered} tiles in {stats.Duration}"); //NOXLATE
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                ret = 1;
            }
            finally
            {
                if (options.Wait)
                {
                    Console.WriteLine("Press any key to continue"); //NOXLATE
                    Console.Read();
                }
            }
            return ret;
        }

        static async Task<int> RunXYZAsync(XYZSeederOptions options)
        {
            int ret = 0;
            try
            {
                options.Validate();
                _mbTilesFormat = null;
                _mbTilesFailedWrites = 0;

                var xyz = new XYZTileService(options.UrlTemplate);
                var walker = new XYZTileWalker(options.MinX, options.MinY, options.MaxX, options.MaxY, options.MaxZoomLevel ?? XYZTileWalker.DEFAULT_MAX_ZOOM_LEVEL);

                var zoomLevels = options.SpecificZoomLevels?.Distinct().OrderBy(z => z).ToArray();
                if (zoomLevels != null && zoomLevels.Length > 0)
                    walker.SetSpecificZoomLevels(zoomLevels);

                var seederOptions = new TileSeederOptions();
                seederOptions.MaxDegreeOfParallelism = options.MaxDegreeOfParallelism;
                seederOptions.ErrorLogger = ErrorLogger;

                if (!string.IsNullOrEmpty(options.OutputPath))
                {
                    switch (options.OutputType)
                    {
                        case XYZOutputType.Directory:
                            {
                                var imgDir = options.OutputPath;
                                if (!Directory.Exists(imgDir))
                                {
                                    Directory.CreateDirectory(imgDir);
                                }
                                seederOptions.SaveTile = (tr, stream) =>
                                {
                                    var tilePath = Path.Combine(imgDir, tr.GroupName, $"{tr.Scale}" /* z */, $"{tr.Row}"  /* x */, $"{tr.Col}.png" /* y */);
                                    var parentDir = Path.GetDirectoryName(tilePath);
                                    if (!Directory.Exists(parentDir))
                                        Directory.CreateDirectory(parentDir);
                                    using (var fw = File.OpenWrite(tilePath))
                                    {
                                        Utility.CopyStream(stream, fw);
                                    }
                                };
                            }
                            break;
                        case XYZOutputType.MBTiles:
                            {
                                await SetupMBTilesAsync(options);
                                seederOptions.SaveTile = (tr, stream) =>
                                {
                                    WriteMBTile(options, tr, stream);
                                };
                            }
                            break;
                        default:
                            throw new ArgumentException($"Unsupported output type: {options.OutputType}"); //NOXLATE
                    }
                }
                else if (options.OutputType == XYZOutputType.MBTiles)
                {
                    throw new ArgumentException("The --output-path option is required when --output-type is MBTiles."); //NOXLATE
                }

                var seeder = new TileSeeder(xyz, walker, seederOptions);

                var progress = new ConsoleProgress();
                var stats = await seeder.RunAsync(progress);

                Console.WriteLine($"Rendered {stats.TilesRendered} tiles in {stats.Duration}"); //NOXLATE
                if (options.OutputType == XYZOutputType.MBTiles)
                {
                    if (stats.TilesRendered == 0 || _mbTilesFormat == null)
                        throw new InvalidOperationException("No tiles were saved, so an MBTiles format could not be determined."); //NOXLATE
                    if (_mbTilesFailedWrites > 0)
                        throw new InvalidOperationException($"{_mbTilesFailedWrites} tile request(s) failed; MBTiles metadata was not updated."); //NOXLATE
                    await UpdateMBTilesMetadataAsync(options, zoomLevels);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                ret = 1;
            }
            finally
            {
                if (options.Wait)
                {
                    Console.WriteLine("Press any key to continue"); //NOXLATE
                    Console.Read();
                }
            }
            return ret;
        }

        class SqliteConnectionPolicy : PooledObjectPolicy<SqliteConnection>
        {
            public override SqliteConnection Create()
            {
                return new SqliteConnection();
            }

            public override bool Return(SqliteConnection obj)
            {
                obj.Close();
                return true;
            }
        }

        static ObjectPool<SqliteConnection> smConnectionPool = new DefaultObjectPool<SqliteConnection>(new SqliteConnectionPolicy());

        static void WriteMBTile(XYZSeederOptions options, TileRef tr, Stream stream)
        {
            lock (_mbTilesWriteLock)
            {
                using var ms = MemoryStreamPool.GetStream();
                ms.Position = 0L;
                stream.CopyTo(ms);
                ms.Position = 0L;

                var msBuf = ms.GetBuffer();
                var format = DetectMBTilesFormat(msBuf, (int)ms.Length);
                if (_mbTilesFormat != null && !string.Equals(_mbTilesFormat, format, StringComparison.Ordinal))
                    throw new InvalidDataException($"MBTiles cannot contain mixed tile formats: expected {_mbTilesFormat}, received {format}."); //NOXLATE

                // Must write tile coordinates in TMS scheme
                var tmsTr = XYZToTMS(tr);

                var conn = smConnectionPool.Get();
                conn.ConnectionString = $"Data Source={options.OutputPath}";
                conn.Open();
                try
                {
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "INSERT OR REPLACE INTO tiles (zoom_level, tile_column, tile_row, tile_data) VALUES (@z, @x, @y, @img)";
                    cmd.Parameters.AddWithValue("@z", tmsTr.Scale);
                    cmd.Parameters.AddWithValue("@x", tmsTr.Row);
                    cmd.Parameters.AddWithValue("@y", tmsTr.Col);
                    // Set size to avoid writing a pooled byte array's trailing zeros.
                    cmd.Parameters.AddWithValue("@img", msBuf).Size = (int)ms.Length;

                    cmd.ExecuteNonQuery();
                    _mbTilesFormat = format;
                }
                finally
                {
                    smConnectionPool.Return(conn);
                }
            }
        }

        private static TileRef XYZToTMS(TileRef tr)
        {
            return new TileRef(tr.GroupName,
                tr.Row,                         //x
                (1 << tr.Scale) - tr.Col - 1,   //y = (1 << z) - y_xyz - 1
                tr.Scale);                      //z
        }

        static async Task<int> ConnExecuteAsync(SqliteConnection conn, string sql)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            var res = await cmd.ExecuteNonQueryAsync();
            return res;
        }

        static async Task SetupMBTilesAsync(XYZSeederOptions options)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(options.OutputPath));
            if (!Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            using (var conn = new SqliteConnection($"Data Source={options.OutputPath}"))
            {
                conn.Open();
                await ConnExecuteAsync(conn, "CREATE TABLE IF NOT EXISTS metadata (name text, value text);");
                await ConnExecuteAsync(conn, "CREATE TABLE IF NOT EXISTS tiles (zoom_level integer, tile_column integer, tile_row integer, tile_data blob);");
                await ConnExecuteAsync(conn, "CREATE UNIQUE INDEX IF NOT EXISTS tile_index on tiles (zoom_level, tile_column, tile_row);");

                _mbTilesFormat = await GetMetadataAsync(conn, "format");
                if (_mbTilesFormat != null && !new[] { "pbf", "jpg", "png", "webp" }.Contains(_mbTilesFormat, StringComparer.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Unsupported existing MBTiles format: {_mbTilesFormat}"); //NOXLATE
                _mbTilesFormat = _mbTilesFormat?.ToLowerInvariant();
            }
        }

        static string DetectMBTilesFormat(byte[] data, int length)
        {
            if (length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 &&
                data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
                return "png";
            if (length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return "jpg";
            if (length >= 12 && data[0] == 'R' && data[1] == 'I' && data[2] == 'F' && data[3] == 'F' &&
                data[8] == 'W' && data[9] == 'E' && data[10] == 'B' && data[11] == 'P')
                return "webp";
            if (length >= 2 && data[0] == 0x1F && data[1] == 0x8B)
                return "pbf";
            throw new InvalidDataException("Unable to determine MBTiles tile format from tile data."); //NOXLATE
        }

        static async Task<string> GetMetadataAsync(SqliteConnection conn, string name)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT value FROM metadata WHERE name = @name ORDER BY rowid DESC LIMIT 1";
            cmd.Parameters.AddWithValue("@name", name);
            return await cmd.ExecuteScalarAsync() as string;
        }

        static async Task UpdateMBTilesMetadataAsync(XYZSeederOptions options, IEnumerable<int> zoomLevels)
        {
            var minX = options.MinX;
            var minY = options.MinY;
            var maxX = options.MaxX;
            var maxY = options.MaxY;
            var minZoom = zoomLevels != null && zoomLevels.Any() ? zoomLevels.Min() : 0;
            var maxZoom = zoomLevels != null && zoomLevels.Any() ? zoomLevels.Max() : options.MaxZoomLevel ?? XYZTileWalker.DEFAULT_MAX_ZOOM_LEVEL;
            var name = Path.GetFileNameWithoutExtension(options.OutputPath);

            using (var conn = new SqliteConnection($"Data Source={options.OutputPath}"))
            {
                conn.Open();
                var existingBounds = await GetMetadataAsync(conn, "bounds");
                if (!string.IsNullOrWhiteSpace(existingBounds))
                {
                    var parts = existingBounds.Split(',').Select(p => double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
                    if (parts.Length == 4)
                    {
                        minX = Math.Min(minX, parts[0]);
                        minY = Math.Min(minY, parts[1]);
                        maxX = Math.Max(maxX, parts[2]);
                        maxY = Math.Max(maxY, parts[3]);
                    }
                }

                var existingMinZoom = await GetMetadataAsync(conn, "minzoom");
                var existingMaxZoom = await GetMetadataAsync(conn, "maxzoom");
                if (int.TryParse(existingMinZoom, NumberStyles.Integer, CultureInfo.InvariantCulture, out var oldMinZoom))
                    minZoom = Math.Min(minZoom, oldMinZoom);
                if (int.TryParse(existingMaxZoom, NumberStyles.Integer, CultureInfo.InvariantCulture, out var oldMaxZoom))
                    maxZoom = Math.Max(maxZoom, oldMaxZoom);

                var center = string.Join(",", new[]
                {
                    ((minX + maxX) / 2.0).ToString("R", CultureInfo.InvariantCulture),
                    ((minY + maxY) / 2.0).ToString("R", CultureInfo.InvariantCulture),
                    ((minZoom + maxZoom) / 2.0).ToString(CultureInfo.InvariantCulture)
                });
                var bounds = string.Join(",", new[] { minX, minY, maxX, maxY }.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));

                using var transaction = conn.BeginTransaction();
                await SetMetadataAsync(conn, transaction, "name", name);
                await SetMetadataAsync(conn, transaction, "format", _mbTilesFormat);
                await SetMetadataAsync(conn, transaction, "bounds", bounds);
                await SetMetadataAsync(conn, transaction, "center", center);
                await SetMetadataAsync(conn, transaction, "minzoom", minZoom.ToString(CultureInfo.InvariantCulture));
                await SetMetadataAsync(conn, transaction, "maxzoom", maxZoom.ToString(CultureInfo.InvariantCulture));
                transaction.Commit();
            }
        }

        static async Task SetMetadataAsync(SqliteConnection conn, SqliteTransaction transaction, string name, string value)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = "DELETE FROM metadata WHERE name = @name";
            cmd.Parameters.AddWithValue("@name", name);
            await cmd.ExecuteNonQueryAsync();

            cmd.Parameters.Clear();
            cmd.CommandText = "INSERT INTO metadata (name, value) VALUES (@name, @value)";
            cmd.Parameters.AddWithValue("@name", name);
            cmd.Parameters.AddWithValue("@value", value);
            await cmd.ExecuteNonQueryAsync();
        }

        static async Task<int> ReplayMapGuideAsync(MgReplayOptions options)
        {
            int ret = 0;
            try
            {
                options.Validate();

                var conn = ConnectionProviderRegistry.CreateConnection("Maestro.Http",
                    "Url", options.MapAgentUri,
                    "Username", options.Username,
                    "Password", options.Password);

                var tileSvc = (ITileService)conn.GetService((int)ServiceType.Tile);

                var walker = new TileListWalker(options.TileListFile);
                walker.ResourceID = options.ResourceID;

                var seederOptions = new TileSeederOptions();
                seederOptions.MaxDegreeOfParallelism = options.MaxDegreeOfParallelism;
                seederOptions.ErrorLogger = ErrorLogger;
                var seeder = new TileSeeder(tileSvc, walker, seederOptions);

                var progress = new ConsoleProgress();
                var stats = await seeder.RunAsync(progress);

                Console.WriteLine($"Rendered {stats.TilesRendered} tiles in {stats.Duration}"); //NOXLATE
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                ret = 1;
            }
            finally
            {
                if (options.Wait)
                {
                    Console.WriteLine("Press any key to continue"); //NOXLATE
                    Console.Read();
                }
            }
            return ret;
        }

        static async Task<int> RunMapGuideAsync(MgTileSeederOptions options)
        {
            int ret = 0;
            try
            { 
                options.Validate();

                var conn = ConnectionProviderRegistry.CreateConnection("Maestro.Http", 
                    "Url", options.MapAgentUri, 
                    "Username", options.Username, 
                    "Password", options.Password);

                var tileSvc = (ITileService)conn.GetService((int)ServiceType.Tile);
                var res = conn.ResourceService.GetResource(options.ResourceID);
                DefaultTileWalkOptions walkOptions = null;
                switch (res)
                {
                    case IMapDefinition mdf:
                        walkOptions = new DefaultTileWalkOptions(mdf, options.Groups.ToArray());
                        //If meters-per-unit not specified and this is >= 2.6 or higher, we can use
                        //CREATERUNTIMEMAP to get this value
                        if (options.MetersPerUnit == default(double))
                        {
                            if (conn.SiteVersion >= new Version(2, 6))
                            {
                                Console.WriteLine("Using CREATERUNTIMEMAP to obtain required meters-per-unit value"); //NOXLATE
                                var createRt = (ICreateRuntimeMap)conn.CreateCommand((int)CommandType.CreateRuntimeMap);
                                createRt.MapDefinition = options.ResourceID;
                                createRt.RequestedFeatures = (int)RuntimeMapRequestedFeatures.None;
                                var rtMapInfo = createRt.Execute();
                                options.MetersPerUnit = rtMapInfo.CoordinateSystem.MetersPerUnit;
                                Console.WriteLine($"Using meters-per-unit value of: {options.MetersPerUnit}"); //NOXLATE
                            }
                        }
                        break;
                    case ITileSetDefinition tsd:
                        walkOptions = new DefaultTileWalkOptions(tsd, options.Groups.ToArray());

                        //Wrong options. Fortunately we have enough information here to tell them what the *correct*
                        //arguments are
                        if (tsd.TileStoreParameters.TileProvider == "XYZ")
                        {
                            var bbox = tsd.Extents;
                            var urls = new List<string>();
                            foreach (var grp in tsd.BaseMapLayerGroups)
                            {
                                urls.Add(options.MapAgentUri + "?OPERATION=GETTILEIMAGE&VERSION=1.2.0&USERNAME=Anonymous&MAPDEFINITION=" + tsd.ResourceID + "&BASEMAPLAYERGROUPNAME=" + grp.Name + "&TILECOL={y}&TILEROW={x}&SCALEINDEX={z}");
                            }

                            Console.WriteLine("[ERROR]: Cannot use mapguide tiling mode for seeding XYZ tile sets. Use xyz tiling mode instead. Example(s):"); //NOXLATE
                            foreach (var url in urls)
                            {
                                Console.WriteLine($"  MgTileSeeder xyz --url \"{url}\" --minx {bbox.MinX} --miny {bbox.MinY} --maxx {bbox.MaxX} --maxy {bbox.MaxY}"); //NOXLATE
                            }
                            if (options.Wait)
                            {
                                Console.WriteLine("Press any key to continue"); //NOXLATE
                                Console.Read();
                            }
                            return 1;
                        }

                        //If meters-per-unit not specified and the tile set is using the "Default" provider, we can create
                        //a Map Definition linked to the tile set, save it to a temp resource and call CREATERUNTIMEMAP
                        //from it to obtain the reuqired meters-per-unit value
                        if (options.MetersPerUnit == default(double) && tsd.TileStoreParameters.TileProvider == "Default")
                        {
                            IMapDefinition3 mdf3 = (IMapDefinition3)ObjectFactory.CreateMapDefinition(new Version(3, 0, 0), "LinkedTileSet");
                            string tmpId = $"Session:{conn.SessionID}//{mdf3.Name}.MapDefinition";
                            var text = tsd.Extents;
                            mdf3.SetExtents(text.MinX, text.MinY, text.MaxX, text.MaxY);
                            mdf3.CoordinateSystem = tsd.GetDefaultCoordinateSystem();
                            mdf3.TileSetDefinitionID = tsd.ResourceID;
                            conn.ResourceService.SaveResourceAs(mdf3, tmpId);

                            Console.WriteLine("Using CREATERUNTIMEMAP to obtain required meters-per-unit value"); //NOXLATE
                            var createRt = (ICreateRuntimeMap)conn.CreateCommand((int)CommandType.CreateRuntimeMap);
                            createRt.MapDefinition = tmpId;
                            createRt.RequestedFeatures = (int)RuntimeMapRequestedFeatures.None;
                            var rtMapInfo = createRt.Execute();
                            options.MetersPerUnit = rtMapInfo.CoordinateSystem.MetersPerUnit;
                            Console.WriteLine($"Using meters-per-unit value of: {options.MetersPerUnit}"); //NOXLATE
                        }
                        break;
                    default:
                        throw new ArgumentException("Invalid resource type"); //NOXLATE
                }

                walkOptions.MetersPerUnit = options.MetersPerUnit;
                var walker = new DefaultTileWalker(walkOptions);

                var seederOptions = new TileSeederOptions();
                seederOptions.MaxDegreeOfParallelism = options.MaxDegreeOfParallelism;
                seederOptions.ErrorLogger = ErrorLogger;
                var seeder = new TileSeeder(tileSvc, walker, seederOptions);

                var progress = new ConsoleProgress();
                var stats = await seeder.RunAsync(progress);

                Console.WriteLine($"Rendered {stats.TilesRendered} tiles in {stats.Duration}"); //NOXLATE
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                ret = 1;
            }
            finally
            {
                if (options.Wait)
                {
                    Console.WriteLine("Press any key to continue"); //NOXLATE
                    Console.Read();
                }
            }
            return ret;
        }
    }
}
