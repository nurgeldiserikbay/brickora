// Level Forge: turns voxel sketches into staged V2 level files.
//
//   dotnet run --project Tools/LevelForge -c Release            (all models)
//   dotnet run --project Tools/LevelForge -c Release -- robot    (one model)
//   dotnet run --project Tools/LevelForge -c Release -- --check  (CI: assets
//                                       must match their sketches exactly)
//
// A model is a text file in Tools/LevelForge/Models:
//
//   name: Brick Robot
//   file: Z51_BrickRobot          (asset name; sets catalog order)
//   seed: 7                       (optional, changes the tiling)
//   stage: Legs
//   bricks                        (one brick-high slice; "plates" = plate-high)
//   bricks @21                    (explicit height in plate layers, e.g. for
//                                  parts that hang below a later bar)
//   KK.KK                         rows are Z, columns are X, '.' is empty
//   KK.KK
//   bricks
//   ...
//   stage: Body
//   ...
//
//   part SlopeSquare R 3 0 @12 N  (one explicit part: shape, colour, x, z of
//                                  its footprint's min corner, plate layer and,
//                                  for slopes, the side it slopes down to:
//                                  N = -Z, S = +Z, E = +X, W = -X)
//
//   Fixed parts may stand half a stud off the grid (x or z like 0.5) on the
//   ridge of a Barrel. For Eye and Lamp, N/S show the lens on the X sides and
//   E/W on the Z sides. "remake: yes" writes to Resources/BrickoraRemakes: such
//   a level replaces the shipped level of the same name and keeps its place.
//
// Colours: R red, B blue, Y yellow, G green, W white, O orange, P purple,
// K black, T tan, A gray, C azure, L lime, N brown, I pink. Each slice is tiled with the largest catalog bricks that fit,
// alternating direction per slice so the courses interlock. The forge tries
// different tilings until every stage attaches to the ones below it, then
// writes Assets/Brickora/Resources/BrickoraLevels/<file>.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Brickora.Core;

static class Forge
{
    sealed class Slice { public bool Plate; public int? Layer; public List<string> Rows = new List<string>(); }
    sealed class Fixed { public Shape Shape; public Ink Ink; public int X, Z, Layer, W, D, Orientation, OffsetX, OffsetZ; public HashSet<(int, int)> Studs = new HashSet<(int, int)>(); }
    sealed class Stage { public string Name; public List<Slice> Slices = new List<Slice>(); public List<Fixed> Parts = new List<Fixed>(); }
    sealed class Model { public string Name, File; public bool Remake; public int Seed = 1; public List<Stage> Stages = new List<Stage>(); }

    static readonly (Shape shape, int w, int d)[] BrickShapes = Shapes(false);
    static readonly (Shape shape, int w, int d)[] PlateShapes = Shapes(true);
    static (Shape, int, int)[] Shapes(bool plate) =>
        Enum.GetValues<Shape>().Where(s => s <= PartRange.LastClassicShape).Select(s => new Part(s, Ink.Red)).Where(p => (p.Height == 1) == plate)
            .Select(p => (p.Shape, p.Width, p.Depth)).ToArray();

    static int Main(string[] args)
    {
        string root = FindRoot();
        string models = Path.Combine(root, "Tools", "LevelForge", "Models");
        string output = Path.Combine(root, "Assets", "Brickora", "Resources", "BrickoraLevels");
        string remakes = Path.Combine(root, "Assets", "Brickora", "Resources", "BrickoraRemakes");
        Directory.CreateDirectory(remakes);
        bool checkOnly = args.Contains("--check");
        args = args.Where(a => a != "--check").ToArray();
        int failures = 0;
        foreach (var path in Directory.GetFiles(models, "*.txt").OrderBy(p => p, StringComparer.Ordinal))
        {
            if (args.Length > 0 && !args.Any(a => Path.GetFileNameWithoutExtension(path).Contains(a, StringComparison.OrdinalIgnoreCase))) continue;
            var model = Parse(File.ReadAllText(path));
            var started = DateTime.UtcNow;
            if (!TryForge(model, out var puzzle, out int attempts))
            {
                Console.Error.WriteLine($"FAIL {model.Name}: no connected staged tiling after {attempts} attempts");
                failures++; continue;
            }
            string text = SpatialLevelFile.Encode(puzzle);
            Check(SpatialLevelFile.TryDecode(text, SpatialCatalog.Standard, out _, out var error), error);
            string file = Path.Combine(model.Remake ? remakes : output, model.File + ".txt");
            if (checkOnly)
            {
                if (!File.Exists(file) || File.ReadAllText(file).Replace("\r\n", "\n") != text + "\n")
                { Console.Error.WriteLine($"FAIL {model.File}.txt is out of date; rerun the forge"); failures++; }
                else Console.WriteLine($"PASS {model.File}.txt matches its sketch");
                continue;
            }
            File.WriteAllText(file, text + "\n");
            if (!File.Exists(file + ".meta"))
                File.WriteAllText(file + ".meta", "fileFormatVersion: 2\nguid: " + Guid(model.File) + "\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");
            Console.WriteLine($"{model.Name}: {puzzle.Target.Count} parts, {puzzle.Stages.Count} stages ({string.Join(", ", puzzle.Stages.Select(s => s.Name + " " + s.Count))}), " +
                $"{attempts} attempt(s), {(DateTime.UtcNow - started).TotalMilliseconds:0} ms -> {model.File}.txt");
        }
        return failures == 0 ? 0 : 1;
    }

    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

    static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "Brickora"))) dir = dir.Parent;
        return dir?.FullName ?? throw new Exception("Run inside the Brickora repository.");
    }

    // Stable GUID per asset so regenerating a level keeps its Unity identity.
    static string Guid(string name)
    {
        using var md5 = System.Security.Cryptography.MD5.Create();
        return string.Concat(md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes("brickora-level:" + name)).Select(b => b.ToString("x2")));
    }

    static Model Parse(string text)
    {
        var model = new Model();
        Slice slice = null;
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0 || line.StartsWith("#")) { continue; }
            if (line.StartsWith("name:")) model.Name = line.Substring(5).Trim();
            else if (line.StartsWith("file:")) model.File = line.Substring(5).Trim();
            else if (line.StartsWith("remake:")) model.Remake = line.Substring(7).Trim() == "yes";
            else if (line.StartsWith("seed:")) model.Seed = int.Parse(line.Substring(5).Trim());
            else if (line.StartsWith("stage:")) { model.Stages.Add(new Stage { Name = line.Substring(6).Trim() }); slice = null; }
            else if (line.StartsWith("bricks") || line.StartsWith("plates"))
            {
                if (model.Stages.Count == 0) throw new Exception("Slice before first stage");
                var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                slice = new Slice { Plate = words[0] == "plates" };
                if (words.Length == 2 && words[1].StartsWith("@")) slice.Layer = int.Parse(words[1].Substring(1));
                else if (words.Length != 1 || (words[0] != "bricks" && words[0] != "plates")) throw new Exception("Bad slice line: " + line);
                model.Stages[^1].Slices.Add(slice);
            }
            else if (line.StartsWith("part "))
            {
                if (model.Stages.Count == 0) throw new Exception("Part before first stage");
                model.Stages[^1].Parts.Add(ParsePart(line));
                slice = null;
            }
            else if (slice != null) slice.Rows.Add(line);
            else throw new Exception("Unexpected line: " + line);
        }
        Check(LevelFile.ValidName(model.Name ?? ""), "bad name");
        Check(!string.IsNullOrEmpty(model.File), "missing file");
        return model;
    }

    static readonly Dictionary<char, Ink> Colours = new Dictionary<char, Ink>
    { ['R'] = Ink.Red, ['B'] = Ink.Blue, ['Y'] = Ink.Yellow, ['G'] = Ink.Green, ['W'] = Ink.White, ['O'] = Ink.Orange, ['P'] = Ink.Purple, ['K'] = Ink.Black,
      ['T'] = Ink.Tan, ['A'] = Ink.Gray, ['C'] = Ink.Azure, ['L'] = Ink.Lime, ['N'] = Ink.Brown, ['I'] = Ink.Pink,
      ['U'] = Ink.Gold, ['X'] = Ink.Clear, ['S'] = Ink.Glitter };

    // Orientation that keeps +Y up and turns the part's local +Z (the back,
    // where a slope keeps its studs) to the given world axis.
    static int Facing(ConnectorFace back) => Enumerable.Range(0, 24).First(i =>
        SpatialOrientation.All[i].Y == ConnectorFace.PositiveY && SpatialOrientation.All[i].Z == back);

    // Whole studs, or halves for parts on a barrel ridge.
    static bool Stud(string text, out int cell, out int offset)
    {
        bool ok = decimal.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var value);
        cell = (int)Math.Floor(value); offset = (int)((value - cell) * 100);
        return ok && (offset == 0 || offset == 50);
    }

    static Fixed ParsePart(string line)
    {
        var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length < 6 || w.Length > 7 || !Enum.TryParse<Shape>(w[1], out var shape) || w[2].Length != 1 || !Colours.TryGetValue(w[2][0], out var ink)
            || !Stud(w[3], out int x, out int offsetX) || !Stud(w[4], out int z, out int offsetZ) || !w[5].StartsWith("@") || !int.TryParse(w[5].Substring(1), out int layer))
            throw new Exception("Bad part line: " + line);
        string facing = w.Length == 7 ? w[6] : "N";
        // Slopes descend towards the facing side, so their back is opposite.
        var back = facing switch { "N" => ConnectorFace.PositiveZ, "S" => ConnectorFace.NegativeZ, "E" => ConnectorFace.NegativeX, "W" => ConnectorFace.PositiveX, _ => throw new Exception("Bad facing: " + line) };
        var part = new Part(shape, ink);
        bool across = back == ConnectorFace.PositiveX || back == ConnectorFace.NegativeX;
        var result = new Fixed { Shape = shape, Ink = ink, X = x, Z = z, Layer = layer, W = across ? part.Depth : part.Width, D = across ? part.Width : part.Depth, Orientation = Facing(back) };
        result.OffsetX = offsetX; result.OffsetZ = offsetZ;
        // World cells that carry studs, from the part's local stud layout.
        var o = SpatialOrientation.All[result.Orientation];
        for (int lx = 0; lx < part.Width; lx++)
            for (int lz = 0; lz < part.Depth; lz++)
            {
                if (!part.StudAt(lx, lz)) continue;
                var local = new SpatialPoint(lx * 2 + 1 - part.Width, 0, lz * 2 + 1 - part.Depth); // doubled, centred
                var world = o.Transform(local);
                result.Studs.Add((x + (int)(world.X + result.W - 1) / 2, z + (int)(world.Z + result.D - 1) / 2));
            }
        return result;
    }

    // Union-find over placed parts plus stud surfaces: lets the tiler prefer
    // bricks that bridge seams between pieces that are not yet connected.
    sealed class Context
    {
        public readonly List<int> Parent = new List<int>();
        public readonly Dictionary<(int x, int z, int layer), int> Tops = new Dictionary<(int, int, int), int>();
        public readonly Dictionary<(int x, int z, int layer), int> Bottoms = new Dictionary<(int, int, int), int>();
        public int Root(int i) { while (Parent[i] != i) i = Parent[i] = Parent[Parent[i]]; return i; }
        public void Union(int a, int b) { a = Root(a); b = Root(b); if (a != b) Parent[b] = a; }
    }

    static Model current;
    static void AddFixed(Context context, int maxStage)
    {
        for (int s = 0; s <= maxStage && s < current.Stages.Count; s++)
            foreach (var f in current.Stages[s].Parts)
                Add(context, f.X, f.Z, f.W, f.D, f.Layer, new Part(f.Shape, f.Ink).Height, f.Studs);
    }

    static Context Build(List<(Shape shape, Ink ink, int x, int z, int turn)>[] tiles, int[] layers, int[] heights, int exclude, int[] stageOf)
    {
        var context = new Context();
        AddFixed(context, stageOf[exclude]);
        for (int s = 0; s < tiles.Length; s++)
        {
            // Later stages cannot help: each stage must attach on its own.
            if (s == exclude || tiles[s] == null || stageOf[s] > stageOf[exclude]) continue;
            foreach (var (shape, _, x, z, turn) in tiles[s])
            {
                var p = new Part(shape, Ink.Red);
                int w = turn == 0 ? p.Width : p.Depth, d = turn == 0 ? p.Depth : p.Width;
                Add(context, x, z, w, d, layers[s], heights[s]);
            }
        }
        return context;
    }

    static int Add(Context context, int ox, int oz, int w, int d, int layer, int height, HashSet<(int, int)> studs = null)
    {
        int id = context.Parent.Count;
        context.Parent.Add(id);
        for (int a = ox; a < ox + w; a++)
            for (int b = oz; b < oz + d; b++)
            {
                if (context.Tops.TryGetValue((a, b, layer), out int below)) context.Union(id, below);
                if (context.Bottoms.TryGetValue((a, b, layer + height), out int above)) context.Union(id, above);
                if (studs == null || studs.Contains((a, b))) context.Tops[(a, b, layer + height)] = id;
                context.Bottoms[(a, b, layer)] = id;
            }
        return id;
    }

    static bool TryForge(Model model, out SpatialPuzzle puzzle, out int attempts)
    {
        puzzle = null; current = model;
        int turned = Enumerable.Range(0, 24).First(i => SpatialOrientation.All[i].Y == ConnectorFace.PositiveY && SpatialOrientation.All[i].Z == ConnectorFace.PositiveX);
        var slices = model.Stages.SelectMany((stage, i) => stage.Slices.Select(slice => (slice, stage: i))).ToArray();
        var layers = new int[slices.Length];
        var heights = new int[slices.Length];
        int cursor = 0;
        for (int i = 0; i < slices.Length; i++)
        {
            // The next slice continues on top of this one.
            layers[i] = slices[i].slice.Layer ?? cursor;
            heights[i] = slices[i].slice.Plate ? 1 : 3;
            cursor = layers[i] + heights[i];
        }
        var stageOf = slices.Select(x => x.stage).ToArray();
        List<(string, IEnumerable<SpatialPart>)> stages = null;
        for (attempts = 1; attempts <= 60; attempts++)
        {
            var random = new Random(model.Seed * 7919 + attempts);
            var tiles = new List<(Shape, Ink, int, int, int)>[slices.Length];
            // Bottom-up first pass, then local search: re-tile one slice at a
            // time knowing every piece above and below it, until connected.
            for (int i = 0; i < slices.Length; i++)
                tiles[i] = Tile(slices[i].slice, i, layers[i], heights[i], Build(tiles, layers, heights, i, stageOf), random, attempts);
            // Local search: re-tile one slice at a time knowing every piece
            // around it; keep the change unless it splits more stages.
            int cost = Cost(tiles, layers, heights, stageOf);
            for (int step = 0; step < 400 && slices.Length > 0 && cost > model.Stages.Count; step++)
            {
                int i = random.Next(slices.Length);
                var previous = tiles[i];
                tiles[i] = Tile(slices[i].slice, i, layers[i], heights[i], Build(tiles, layers, heights, i, stageOf), random, attempts + step + 1);
                int next = Cost(tiles, layers, heights, stageOf);
                if (next <= cost) cost = next; else tiles[i] = previous;
            }
            stages = Assemble(model, stageOf, tiles, layers, turned);
            if (SpatialPuzzle.TryCreateStaged(model.Name, SpatialCatalog.Standard, stages, out puzzle)) return true;
        }
        attempts--;
        Diagnose(model, stages);
        return false;
    }

    // Sum over stages of the number of separate pieces after that stage.
    static int Cost(List<(Shape shape, Ink ink, int x, int z, int turn)>[] tiles, int[] layers, int[] heights, int[] stageOf)
    {
        int total = 0;
        for (int stage = 0; stage < current.Stages.Count; stage++)
        {
            var context = new Context();
            AddFixed(context, stage);
            for (int s = 0; s < tiles.Length; s++)
            {
                if (stageOf[s] > stage) continue;
                foreach (var (shape, _, x, z, turn) in tiles[s])
                {
                    var p = new Part(shape, Ink.Red);
                    Add(context, x, z, turn == 0 ? p.Width : p.Depth, turn == 0 ? p.Depth : p.Width, layers[s], heights[s]);
                }
            }
            var roots = new HashSet<int>();
            for (int i = 0; i < context.Parent.Count; i++) roots.Add(context.Root(i));
            total += roots.Count;
        }
        return total;
    }

    static List<(string, IEnumerable<SpatialPart>)> Assemble(Model model, int[] stageOfSlice,
        List<(Shape shape, Ink ink, int x, int z, int turn)>[] tiles, int[] layers, int turned)
    {
        var stages = model.Stages.Select(s => (s.Name, new List<SpatialPart>())).ToList();
        int id = 1;
        for (int i = 0; i < tiles.Length; i++)
            foreach (var (shape, ink, x, z, turn) in tiles[i])
            {
                var p = new Part(shape, ink);
                int w = turn == 0 ? p.Width : p.Depth, d = turn == 0 ? p.Depth : p.Width;
                var pose = new SpatialPose(new SpatialPoint(x * 100 + w * 50, layers[i] * 32, z * 100 + d * 50), turn == 0 ? 0 : turned);
                Check(SpatialCatalog.Standard.TryCreate(shape.ToString(), id++, ink, pose, out var part), "create");
                stages[stageOfSlice[i]].Item2.Add(part);
            }
        for (int s = 0; s < model.Stages.Count; s++)
            foreach (var f in model.Stages[s].Parts)
            {
                var pose = new SpatialPose(new SpatialPoint(f.X * 100 + f.OffsetX + f.W * 50, f.Layer * 32, f.Z * 100 + f.OffsetZ + f.D * 50), f.Orientation);
                Check(SpatialCatalog.Standard.TryCreate(f.Shape.ToString(), id++, f.Ink, pose, out var part), "create part " + f.Shape);
                stages[s].Item2.Add(part);
            }
        return stages.Select(s => (s.Name, (IEnumerable<SpatialPart>)s.Item2)).ToList();
    }

    static string Describe(SpatialPart p) => $"{p.Definition.Key} {p.Ink} at x{p.Pose.Position.X / 100f:0.#} z{p.Pose.Position.Z / 100f:0.#} @{p.Pose.Position.Y / 32}";

    static void Diagnose(Model model, List<(string name, IEnumerable<SpatialPart> parts)> stages)
    {
        var all = stages.SelectMany(s => s.parts).ToList();
        for (int i = 0; i < all.Count; i++)
            for (int j = 0; j < i; j++)
                foreach (var a in all[i].Bounds) foreach (var b in all[j].Bounds)
                    if (a.Intersects(b)) { Console.Error.WriteLine($"  collision: {Describe(all[j])} and {Describe(all[i])}"); return; }
        for (int k = 1; k <= stages.Count; k++)
            if (!SpatialPuzzle.TryCreateStaged(model.Name, SpatialCatalog.Standard, stages.Take(k), out _))
            {
                var prefix = stages.Take(k).SelectMany(s => s.parts).ToArray();
                SpatialConnectivity.TryBuild(prefix.Select(p => p.Connectors).ToArray(), out var graph);
                Console.Error.WriteLine($"  stage '{stages[k - 1].name}' does not attach ({graph?.ComponentCount} separate pieces after it)");
                if (Environment.GetEnvironmentVariable("FORGE_DEBUG") == "1")
                    for (int i = 0; i < prefix.Length; i++)
                    {
                        var b = prefix[i].Bounds[0];
                        int root = Enumerable.Range(0, prefix.Length).First(j => graph.AreConnected(i, j));
                        Console.Error.WriteLine($"    #{prefix[i].Id} {prefix[i].Definition.Key} {prefix[i].Ink} x{b.Min.X / 100.0}-{b.Max.X / 100.0} z{b.Min.Z / 100.0}-{b.Max.Z / 100.0} y{b.Min.Y / 32} group {root}");
                    }
                return;
            }
    }

    // Randomised greedy cover of one slice by same-coloured rectangles,
    // preferring large bricks that join separate pieces above or below.
    static List<(Shape, Ink, int, int, int)> Tile(Slice slice, int index, int layer, int height, Context context,
        Random random, int attempt)
    {
        int depth = slice.Rows.Count, width = slice.Rows.Max(r => r.Length);
        var colour = new Ink?[width, depth];
        for (int z = 0; z < depth; z++)
            for (int x = 0; x < slice.Rows[z].Length; x++)
            {
                char c = slice.Rows[z][x];
                if (c == '.' || c == ' ') continue;
                if (!Colours.TryGetValue(c, out var ink)) throw new Exception("Unknown colour " + c);
                colour[x, z] = ink;
            }
        var covered = new bool[width, depth];
        var shapes = slice.Plate ? PlateShapes : BrickShapes;
        bool alongX = (index + (attempt > 1 ? random.Next(2) : 0)) % 2 == 0;
        var result = new List<(Shape, Ink, int, int, int)>();
        bool reverse = attempt > 1 && random.Next(2) == 0;
        double noise = attempt <= 1 ? .1 : 2 + attempt % 11 * 3;
        var touched = new HashSet<int>();
        int Root(int x, int z)
        {
            if (context.Tops.TryGetValue((x, z, layer), out int below)) return context.Root(below);
            if (context.Bottoms.TryGetValue((x, z, layer + height), out int above)) return context.Root(above);
            return -1;
        }
        // Seam pass: first place pieces across neighbouring cells whose
        // supporting pieces are still separate, so they become one piece.
        var seams = new List<(int x, int z, int x2, int z2)>();
        for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
            {
                if (colour[x, z] == null) continue;
                if (x + 1 < width && colour[x + 1, z] == colour[x, z]) seams.Add((x, z, x + 1, z));
                if (z + 1 < depth && colour[x, z + 1] == colour[x, z]) seams.Add((x, z, x, z + 1));
            }
        foreach (var (x, z, x2, z2) in seams.OrderBy(_ => random.Next()))
        {
            if (covered[x, z] || covered[x2, z2]) continue;
            int r1 = Root(x, z), r2 = Root(x2, z2);
            if (r1 == r2) continue;
            var ink = colour[x, z].Value;
            (int w, int d, Shape shape, int turn, int ox, int oz, double score) best = default;
            best.score = double.MinValue;
            foreach (var (shape, sw, sd) in shapes)
                for (int turn = 0; turn < (sw == sd ? 1 : 2); turn++)
                {
                    int w = turn == 0 ? sw : sd, d = turn == 0 ? sd : sw;
                    for (int ox = Math.Max(x, x2) - w + 1; ox <= Math.Min(x, x2); ox++)
                        for (int oz = Math.Max(z, z2) - d + 1; oz <= Math.Min(z, z2); oz++)
                        {
                            if (!Fits(colour, covered, ox, oz, w, d, ink)) continue;
                            touched.Clear();
                            for (int a = ox; a < ox + w; a++)
                                for (int b = oz; b < oz + d; b++) { int r = Root(a, b); if (r >= 0) touched.Add(r); }
                            double score = touched.Count * 20 + w * d + random.NextDouble() * noise;
                            if (score > best.score) best = (w, d, shape, turn, ox, oz, score);
                        }
                }
            if (best.score == double.MinValue) continue;
            for (int a = best.ox; a < best.ox + best.w; a++)
                for (int b = best.oz; b < best.oz + best.d; b++) covered[a, b] = true;
            Add(context, best.ox, best.oz, best.w, best.d, layer, height);
            result.Add((best.shape, ink, best.ox, best.oz, best.turn));
        }
        for (int zi = 0; zi < depth; zi++)
            for (int xi = 0; xi < width; xi++)
            {
                int x = reverse ? width - 1 - xi : xi, z = zi;
                if (covered[x, z] || colour[x, z] == null) continue;
                var ink = colour[x, z].Value;
                (Shape shape, int w, int d, int turn, int ox, int oz, double score) best = default;
                best.score = double.MinValue;
                foreach (var (shape, sw, sd) in shapes)
                    for (int turn = 0; turn < (sw == sd ? 1 : 2); turn++)
                    {
                        int w = turn == 0 ? sw : sd, d = turn == 0 ? sd : sw;
                        // Any rectangle of free same-coloured cells containing the scan cell.
                        for (int dx = 0; dx < w; dx++)
                        for (int dz = 0; dz < d; dz++)
                        {
                        int ox = x - dx, oz = z - dz;
                        if (!Fits(colour, covered, ox, oz, w, d, ink)) continue;
                        touched.Clear();
                        for (int a = ox; a < ox + w; a++)
                            for (int b = oz; b < oz + d; b++)
                            {
                                if (context.Tops.TryGetValue((a, b, layer), out int below)) touched.Add(context.Root(below));
                                if (context.Bottoms.TryGetValue((a, b, layer + height), out int above)) touched.Add(context.Root(above));
                            }
                        double score = w * d * 2 + ((w >= d) == alongX ? 3 : 0) + touched.Count * 20 +
                            (touched.Count == 0 && context.Parent.Count > 0 ? -15 : 0) + random.NextDouble() * noise;
                        if (score > best.score) best = (shape, w, d, turn, ox, oz, score);
                        }
                    }
                for (int a = best.ox; a < best.ox + best.w; a++)
                    for (int b = best.oz; b < best.oz + best.d; b++) covered[a, b] = true;
                Add(context, best.ox, best.oz, best.w, best.d, layer, height);
                result.Add((best.shape, ink, best.ox, best.oz, best.turn));
            }
        return result;
    }

    static bool Fits(Ink?[,] colour, bool[,] covered, int x, int z, int w, int d, Ink ink)
    {
        if (x < 0 || z < 0 || x + w > colour.GetLength(0) || z + d > colour.GetLength(1)) return false;
        for (int a = x; a < x + w; a++)
            for (int b = z; b < z + d; b++)
                if (covered[a, b] || colour[a, b] != ink) return false;
        return true;
    }
}
