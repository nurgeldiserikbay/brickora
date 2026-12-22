using System;
using System.Linq;
using System.Numerics;
using Brickora.Core;

// Engine-free audit of every part mesh the game draws (the same checks as the
// editor's GeometryAudit, plus style-specific shape checks).
internal static class BrickMeshChecks
{
    static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }
    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    public static void Run()
    {
        int peakVertices = 0, peakTriangles = 0;
        foreach (Shape shape in Enum.GetValues<Shape>())
            for (int turn = 0; turn < 2; turn++)
            {
                if (turn == 1 && shape > PartRange.LastClassicShape) continue;
                var part = new Part(shape, Ink.Red);
                var brick = new Brick(part, 0, 0, 0, turn);
                foreach (int segments in new[] { BrickMeshes.FullSegments, BrickMeshes.LiteSegments })
                {
                    var mesh = BrickMeshes.Create(part, brick.Turn, segments);
                    var v = mesh.Positions; var n = mesh.Normals; var t = mesh.Indices;
                    string id = $"{shape} turn {brick.Turn} segments {segments}";
                    Check(v.Count > 0 && v.Count == n.Count && t.Count > 0 && t.Count % 3 == 0 && t.All(i => i >= 0 && i < v.Count), "mesh structure " + id);
                    Check(v.All(Finite) && n.All(x => Finite(x) && Math.Abs(x.Length() - 1) < .02f), "finite vertices and unit normals " + id);
                    bool wound = true;
                    for (int i = 0; i < t.Count; i += 3)
                    {
                        var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                        if (face.LengthSquared() > 1e-12f && Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < -1e-6f) { wound = false; break; }
                    }
                    Check(wound, "front-face winding " + id);
                    var (min, max) = mesh.Bounds();
                    float top = part.Height * BrickMeshes.LayerHeight;
                    Check(Math.Abs(max.X - min.X - (brick.W - BrickMeshes.Gap)) < .002f && Math.Abs(max.Z - min.Z - (brick.D - BrickMeshes.Gap)) < .002f
                        && min.Y > -.002f && max.Y <= top + .16f && Math.Abs(min.X + max.X) < .002f && Math.Abs(min.Z + max.Z) < .002f, "centred nominal footprint " + id);
                    // Studs rise above the body exactly where the catalog has stud ports.
                    bool studsMatch = true;
                    for (int x = 0; x < part.Width; x++)
                        for (int z = 0; z < part.Depth; z++)
                        {
                            if (turn == 1) continue;
                            var centre = new Vector2(x + .5f - part.Width * .5f, z + .5f - part.Depth * .5f);
                            bool raised = v.Any(p => p.Y > top - .014f + .1f && Vector2.Distance(new Vector2(p.X, p.Z), centre) < .31f);
                            if (raised != part.StudAt(x, z)) studsMatch = false;
                        }
                    // Barrel studs sit on the ridge, between two columns of cells.
                    if (part.Style == PartStyle.Barrel)
                        studsMatch = Enumerable.Range(0, part.Depth).All(z => v.Any(p => p.Y > top + .1f && Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(0, z + .5f - part.Depth * .5f)) < .31f));
                    Check(mesh.Paint.Count == v.Count && mesh.Spin.Count == v.Count && mesh.Info.X > 0, "paint, spin and layout data " + id);
                    Check(studsMatch, "visible studs match connectors " + id);
                    if ((part.Style == PartStyle.Slope || part.Style == PartStyle.Curve) && turn == 0)
                    {
                        // Front edge is low; the sloped face never reaches full height in front of the back row.
                        float frontTop = v.Where(p => p.Z < min.Z + .01f).Max(p => p.Y);
                        Check(frontTop < top * .35f, "slope front lip is low " + id);
                    }
                    peakVertices = Math.Max(peakVertices, v.Count); peakTriangles = Math.Max(peakTriangles, t.Count / 3);
                }
            }
        Check(peakVertices < 65536 && peakTriangles < 40000, $"part mesh budget (peak {peakVertices} vertices, {peakTriangles} triangles)");
        // Palette: every ink has a distinct colour, and neighbouring inks differ.
        var colours = Enum.GetValues<Ink>().Select(InkPalette.Rgb).ToArray();
        Check(colours.Distinct().Count() == colours.Length, "distinct ink colours");
        double Distance((byte r, byte g, byte b) a, (byte r, byte g, byte b) b) =>
            Math.Sqrt(Math.Pow(a.r - b.r, 2) + Math.Pow(a.g - b.g, 2) + Math.Pow(a.b - b.b, 2));
        double closest = colours.SelectMany((a, i) => colours.Skip(i + 1).Select(b => Distance(a, b))).Min();
        Check(closest > 40, $"ink colours are separable (closest pair {closest:0})");
    }
}
