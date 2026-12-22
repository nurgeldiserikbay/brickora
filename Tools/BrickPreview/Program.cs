using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using Brickora.Core;

// Brickora preview renderer: draws the game's own part meshes and levels to
// PNG without Unity, for design review and pull requests.
//
//   dotnet run --project Tools/BrickPreview -c Release -- parts <dir>
//   dotnet run --project Tools/BrickPreview -c Release -- palette <dir>
//   dotnet run --project Tools/BrickPreview -c Release -- level "<name or file>" <out.png> [size]
//   dotnet run --project Tools/BrickPreview -c Release -- levels <dir> [size]
//   dotnet run --project Tools/BrickPreview -c Release -- sheet <level folder> <out.png> [size] [columns]
internal static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: parts|palette <dir> | level <name|file> <out.png> [size] | levels <dir> [size]"); return 2; }
        var watch = Stopwatch.StartNew();
        switch (args[0])
        {
            case "parts":
                foreach (Shape shape in Enum.GetValues<Shape>())
                    RenderParts(new[] { (new Part(shape, PartInk(shape)), Matrix4x4.Identity) }, Path.Combine(args[1], shape + ".png"), 360, 30);
                break;
            case "palette":
                foreach (Ink ink in Enum.GetValues<Ink>())
                    RenderParts(new[] { (new Part(Shape.Square, ink), Matrix4x4.Identity) }, Path.Combine(args[1], ink + ".png"), 240, 30);
                break;
            case "level":
                {
                    var puzzle = FindLevel(args[1]);
                    if (puzzle == null) { Console.Error.WriteLine("level not found: " + args[1]); return 1; }
                    RenderLevel(puzzle, args[2], args.Length > 3 ? int.Parse(args[3]) : 900);
                    break;
                }
            case "levels":
                foreach (var puzzle in AllLevels())
                    RenderLevel(puzzle, Path.Combine(args[1], Slug(puzzle.Name) + ".png"), args.Length > 2 ? int.Parse(args[2]) : 600);
                break;
            case "sheet":
                {
                    // Contact sheet of every level file in a folder.
                    int size = args.Length > 3 ? int.Parse(args[3]) : 360, columns = args.Length > 4 ? int.Parse(args[4]) : 6;
                    var files = Directory.GetFiles(args[1], "*.txt").OrderBy(f => f, StringComparer.Ordinal).ToArray();
                    int rows = (files.Length + columns - 1) / columns;
                    var sheet = new byte[columns * size * rows * size * 3];
                    for (int i = 0; i < files.Length; i++)
                    {
                        var puzzle = FindLevel(files[i]);
                        if (!SpatialPuzzle.TryFromLegacy(puzzle, out var spatial)) continue;
                        var pixels = new Renderer { Margin = .06f, Yaw = 42 }.Render(LevelScene(spatial), size, size, 2);
                        for (int y = 0; y < size; y++)
                            Array.Copy(pixels, y * size * 3, sheet, ((i / columns * size + y) * columns * size + i % columns * size) * 3, size * 3);
                    }
                    Png.Write(args[2], sheet, columns * size, rows * size);
                    break;
                }
            default: Console.Error.WriteLine("unknown command " + args[0]); return 2;
        }
        Console.WriteLine($"done in {watch.ElapsedMilliseconds} ms");
        return 0;
    }

    static Ink PartInk(Shape shape) => new Part(shape, Ink.Red).Style switch
    {
        PartStyle.Tile => Ink.Azure, PartStyle.Slope => Ink.Red, PartStyle.Round => Ink.Lime,
        _ => shape <= PartRange.LastClassicShape && new Part(shape, Ink.Red).Height == 1 ? Ink.Yellow : Ink.Blue
    };

    static string Slug(string name) => new string(name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

    static void RenderParts(IEnumerable<(Part part, Matrix4x4 transform)> parts, string path, int size, float pitch)
    {
        var scene = new Scene();
        foreach (var (part, transform) in parts)
            scene.Add(BrickMeshes.Create(part), transform, Scene.ToLinear(InkPalette.Rgb(part.Ink)));
        var renderer = new Renderer { Pitch = pitch, Margin = .12f };
        Png.Write(path, renderer.Render(scene, size, size), size, size);
        Console.WriteLine("wrote " + path);
    }

    static void RenderLevel(Puzzle puzzle, string path, int size)
    {
        if (!SpatialPuzzle.TryFromLegacy(puzzle, out var spatial)) { Console.Error.WriteLine("not spatial: " + puzzle.Name); return; }
        var scene = LevelScene(spatial);
        var renderer = new Renderer { Margin = .06f };
        Png.Write(path, renderer.Render(scene, size, size, spatial.Target.Count > 300 ? 2 : 3), size, size);
        Console.WriteLine($"wrote {path} ({spatial.Target.Count} parts, {scene.Indices.Count / 3} triangles)");
    }

    static Scene LevelScene(SpatialPuzzle spatial)
    {
        var scene = new Scene();
        int segments = spatial.Target.Count > 120 ? BrickMeshes.LiteSegments : BrickMeshes.FullSegments;
        var meshes = new Dictionary<Shape, BrickMesh>();
        foreach (var p in spatial.Target)
        {
            var shape = Enum.Parse<Shape>(p.Definition.Key);
            if (!meshes.TryGetValue(shape, out var mesh)) meshes[shape] = mesh = BrickMeshes.Create(new Part(shape, p.Ink), 0, segments);
            scene.Add(mesh, PoseMatrix(p.Pose), Scene.ToLinear(InkPalette.Rgb(p.Ink)));
        }
        return scene;
    }

    // Local mesh axes follow the orientation's signed axis permutation; the
    // pivot sits on the pose position (1 unit per stud, 100 lattice units).
    static Matrix4x4 PoseMatrix(SpatialPose pose)
    {
        Vector3 Axis(SpatialPoint p) => new Vector3(p.X, p.Y, p.Z);
        var o = pose.Orientation;
        var x = Axis(o.Transform(new SpatialPoint(1, 0, 0)));
        var y = Axis(o.Transform(new SpatialPoint(0, 1, 0)));
        var z = Axis(o.Transform(new SpatialPoint(0, 0, 1)));
        const float s = 1f / SpatialCatalog.UnitsPerStud;
        return new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0,
            pose.Position.X * s, pose.Position.Y * s, pose.Position.Z * s, 1);
    }

    static string LevelFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets"))) dir = dir.Parent;
        return dir == null ? null : Path.Combine(dir.FullName, "Assets", "Brickora", "Resources", "BrickoraLevels");
    }

    static IEnumerable<Puzzle> AllLevels()
    {
        foreach (var p in Levels.All) yield return p;
        var folder = LevelFolder();
        if (folder == null || !Directory.Exists(folder)) yield break;
        foreach (var file in Directory.EnumerateFiles(folder, "*.txt").OrderBy(f => f, StringComparer.Ordinal))
            if (LevelFile.TryDecode(File.ReadAllText(file), out var puzzle, out _)) yield return puzzle;
    }

    static Puzzle FindLevel(string nameOrFile)
    {
        if (File.Exists(nameOrFile))
            return LevelFile.TryDecode(File.ReadAllText(nameOrFile), out var fromFile, out var error) ? fromFile : throw new Exception(error);
        return AllLevels().FirstOrDefault(p => string.Equals(p.Name, nameOrFile, StringComparison.OrdinalIgnoreCase));
    }
}
