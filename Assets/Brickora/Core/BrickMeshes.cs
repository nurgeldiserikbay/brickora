using System;
using System.Collections.Generic;
using System.Numerics;

namespace Brickora.Core
{
    // Engine-free triangle mesh: one position, normal per vertex. Front faces
    // satisfy Cross(b - a, c - a) . normal >= 0 (the Unity runtime convention).
    public sealed class BrickMesh
    {
        public readonly List<Vector3> Positions = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<int> Indices = new List<int>();
        public string Name = "Brick";
        public int VertexCount => Positions.Count;
        public int TriangleCount => Indices.Count / 3;
        public void Append(BrickMesh other, Vector3 offset)
        {
            int start = Positions.Count;
            foreach (var p in other.Positions) Positions.Add(p + offset);
            Normals.AddRange(other.Normals);
            foreach (int i in other.Indices) Indices.Add(start + i);
        }
        public (Vector3 min, Vector3 max) Bounds()
        {
            var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
            foreach (var p in Positions) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            return (min, max);
        }
    }

    // Original procedural toy geometry, shared by the Unity runtime and the
    // license-free preview renderer. Units: 1 per stud, LayerHeight per plate.
    // The mesh pivot is the footprint centre at the bottom face.
    public static class BrickMeshes
    {
        public const float Gap = .026f, LayerHeight = .32f;
        public const int FullSegments = 24, LiteSegments = 12;
        const float Wall = .12f, Roof = .12f, StudRadius = .30f, StudHeight = .15f;

        // Footprint (width, depth) is the turned footprint for classic parts.
        // Tiles, slopes and round parts are free-space only and never turned.
        public static BrickMesh Create(Part part, int turn = 0, int segments = FullSegments)
        {
            int width = turn == 0 ? part.Width : part.Depth, depth = turn == 0 ? part.Depth : part.Width;
            BrickMesh mesh;
            switch (part.Style)
            {
                case PartStyle.Tile: mesh = Shell(width, depth, part.Height, segments, _ => false); break;
                case PartStyle.Slope: mesh = Slope(width, depth, part.Height, segments); break;
                case PartStyle.Round: mesh = Round(part.Height, segments); break;
                default: mesh = Shell(width, depth, part.Height, segments, _ => true); break;
            }
            mesh.Name = $"{part.Shape} {width}x{depth}" + (segments < FullSegments ? " lite" : "");
            return mesh;
        }
        // Classic rectangular brick or plate (the original Create overload).
        public static BrickMesh Brick(int width, int depth, int layers, int segments = FullSegments)
            => Shell(width, depth, layers, segments, _ => true);

        static float Top(int layers) => layers * LayerHeight - .014f;

        static BrickMesh Shell(int width, int depth, int layers, int segments, Func<(int x, int z), bool> stud)
        {
            segments = Math.Clamp(segments, 8, 48);
            int small = Math.Max(8, segments * 5 / 6);
            float w = width - Gap, d = depth - Gap, h = Top(layers);
            var result = new BrickMesh();
            float wallHeight = h - Roof;
            // One seamless rounded outer skin with an open bottom, an inward
            // facing cavity under the roof, and a rim joining the two.
            bool smooth = !stud((0, 0));
            float radius = smooth ? .05f : .035f;
            result.Append(RoundedBox(new Vector3(w, h, d), radius, openBottom: true), new Vector3(0, h * .5f, 0));
            AddCavity(result, w, d, wallHeight, Math.Min(radius, Math.Min(w, Math.Min(h, d)) * .5f * .8f));
            var studMesh = Stud(segments);
            for (int x = 0; x < width; x++)
                for (int z = 0; z < depth; z++)
                    if (stud((x, z))) result.Append(studMesh, new Vector3(x + .5f - width * .5f, h - .008f, z + .5f - depth * .5f));
            AddTubes(result, width, depth, wallHeight, segments, small);
            return result;
        }

        // Inner cavity walls (normals inward) and the bottom rim from the
        // outer skin's open edge to the cavity.
        static void AddCavity(BrickMesh m, float w, float d, float wallHeight, float outerRadius)
        {
            float ix = (w - 2 * Wall) * .5f, iz = (d - 2 * Wall) * .5f, ox = w * .5f - outerRadius, oz = d * .5f - outerRadius;
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector3 normal)
            {
                int s = m.Positions.Count;
                if (Vector3.Dot(Vector3.Cross(b - a, e - a), normal) < 0) (b, e) = (e, b);
                m.Positions.AddRange(new[] { a, b, c, e });
                for (int k = 0; k < 4; k++) m.Normals.Add(normal);
                m.Indices.AddRange(new[] { s, s + 1, s + 3, s + 1, s + 2, s + 3 });
            }
            float y = wallHeight;
            // Cavity walls face the centre; the cavity ceiling faces down.
            Quad(new Vector3(-ix, 0, -iz), new Vector3(-ix, 0, iz), new Vector3(-ix, y, iz), new Vector3(-ix, y, -iz), Vector3.UnitX);
            Quad(new Vector3(ix, 0, -iz), new Vector3(ix, y, -iz), new Vector3(ix, y, iz), new Vector3(ix, 0, iz), -Vector3.UnitX);
            Quad(new Vector3(-ix, 0, -iz), new Vector3(-ix, y, -iz), new Vector3(ix, y, -iz), new Vector3(ix, 0, -iz), Vector3.UnitZ);
            Quad(new Vector3(-ix, 0, iz), new Vector3(ix, 0, iz), new Vector3(ix, y, iz), new Vector3(-ix, y, iz), -Vector3.UnitZ);
            Quad(new Vector3(-ix, y, -iz), new Vector3(-ix, y, iz), new Vector3(ix, y, iz), new Vector3(ix, y, -iz), -Vector3.UnitY);
            // Rim: four trapezoids between the outer open edge and the cavity.
            Quad(new Vector3(-ox, 0, -oz), new Vector3(ox, 0, -oz), new Vector3(ix, 0, -iz), new Vector3(-ix, 0, -iz), -Vector3.UnitY);
            Quad(new Vector3(ox, 0, -oz), new Vector3(ox, 0, oz), new Vector3(ix, 0, iz), new Vector3(ix, 0, -iz), -Vector3.UnitY);
            Quad(new Vector3(ox, 0, oz), new Vector3(-ox, 0, oz), new Vector3(-ix, 0, iz), new Vector3(ix, 0, iz), -Vector3.UnitY);
            Quad(new Vector3(-ox, 0, oz), new Vector3(-ox, 0, -oz), new Vector3(-ix, 0, -iz), new Vector3(-ix, 0, iz), -Vector3.UnitY);
        }

        // Clutch tubes between studs, clear of the incoming studs.
        static void AddTubes(BrickMesh result, int width, int depth, float wallHeight, int segments, int small)
        {
            if (width > 1 && depth > 1)
            {
                var tube = Tube(.28f, .205f, wallHeight, segments);
                for (int x = 1; x < width; x++)
                    for (int z = 1; z < depth; z++)
                        result.Append(tube, new Vector3(x - width * .5f, 0, z - depth * .5f));
            }
            else if (depth > 1)
            {
                var tube = Tube(.13f, .085f, wallHeight, small);
                for (int z = 1; z < depth; z++) result.Append(tube, new Vector3(0, 0, z - depth * .5f));
            }
            else if (width > 1)
            {
                var tube = Tube(.13f, .085f, wallHeight, small);
                for (int x = 1; x < width; x++) result.Append(tube, new Vector3(x - width * .5f, 0, 0));
            }
        }

        // Solid stud with a curved shoulder.
        static BrickMesh Stud(int segments) => Lathe(new[]{new Vector2(0,0),new Vector2(.274f,0),new Vector2(StudRadius,.026f),
            new Vector2(StudRadius,.112f),new Vector2(.298f,.125f),new Vector2(.291f,.137f),
            new Vector2(.280f,.146f),new Vector2(.266f,.15f),new Vector2(0,StudHeight)}, segments);

        // Slope: a short vertical lip at the front (-Z), a sloped face up to the
        // back row, and a flat studded top over the back row. Solid underside
        // with sockets is implied by the shared collision envelope.
        static BrickMesh Slope(int width, int depth, int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float w = width - Gap, d = depth - Gap, h = Top(layers);
            float front = -d * .5f, back = d * .5f, ridge = depth * .5f - 1f + Gap * .5f, lip = Math.Min(.16f, h * .3f);
            var result = Prism(w, new[]{
                new Vector2(front, 0), new Vector2(front, lip), new Vector2(ridge, h),
                new Vector2(back, h), new Vector2(back, 0) }, .018f);
            var studMesh = Stud(segments);
            for (int x = 0; x < width; x++)
                result.Append(studMesh, new Vector3(x + .5f - width * .5f, h - .008f, depth * .5f - .5f));
            return result;
        }

        // Round 1x1 brick or plate: a bevelled cylinder with one stud.
        static BrickMesh Round(int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float r = (1 - Gap) * .5f, h = Top(layers), b = .03f;
            var body = Lathe(new[]{ new Vector2(0,0), new Vector2(r-.02f,0), new Vector2(r,.02f),
                new Vector2(r,h-b), new Vector2(r-b*.3f,h-b*.3f), new Vector2(r-b,h), new Vector2(0,h) }, Math.Max(segments, 16));
            body.Append(Stud(segments), new Vector3(0, h - .008f, 0));
            return body;
        }

        // A convex profile in the (z, y) plane extruded across x, with flat
        // faces and slightly bevelled caps so silhouettes read on mobile.
        static BrickMesh Prism(float width, Vector2[] profile, float inset)
        {
            var m = new BrickMesh();
            float hx = width * .5f;
            int n = profile.Length;
            // Orient the profile so the side quads face outward.
            float area = 0;
            for (int i = 0; i < n; i++) { var a = profile[i]; var b = profile[(i + 1) % n]; area += a.X * b.Y - b.X * a.Y; }
            if (area < 0) Array.Reverse(profile);
            var centre = Vector2.Zero; foreach (var p in profile) centre += p; centre /= n;
            Vector3 P(float x, Vector2 zy) => new Vector3(x, zy.Y, zy.X);
            Vector2 Shrink(Vector2 p) { var dir = centre - p; float len = dir.Length(); return len < 1e-5f ? p : p + dir / len * inset; }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                int s = m.Positions.Count;
                var normal = Vector3.Normalize(Vector3.Cross(b - a, d - a));
                if (Vector3.Dot(normal, outward) < 0) { (b, d) = (d, b); normal = -normal; }
                m.Positions.AddRange(new[] { a, b, c, d });
                for (int k = 0; k < 4; k++) m.Normals.Add(normal);
                m.Indices.AddRange(new[] { s, s + 1, s + 3, s + 1, s + 2, s + 3 });
            }
            void Fan(Vector3[] ring, Vector3 normal)
            {
                int s = m.Positions.Count;
                m.Positions.AddRange(ring);
                for (int k = 0; k < ring.Length; k++) m.Normals.Add(normal);
                bool flip = Vector3.Dot(Vector3.Cross(ring[1] - ring[0], ring[2] - ring[0]), normal) < 0;
                for (int k = 1; k < ring.Length - 1; k++)
                    if (flip) m.Indices.AddRange(new[] { s, s + k + 1, s + k });
                    else m.Indices.AddRange(new[] { s, s + k, s + k + 1 });
            }
            float bx = hx - inset;
            for (int i = 0; i < n; i++)
            {
                var a = profile[i]; var b = profile[(i + 1) % n];
                var edge = b - a; var outward2 = Vector2.Normalize(new Vector2(edge.Y, -edge.X));
                var outward = new Vector3(0, outward2.Y, outward2.X);
                // Main face, inset at both caps, and its bevel strips to the caps.
                Quad(P(-bx, a), P(bx, a), P(bx, b), P(-bx, b), outward);
                var sa = Shrink(a); var sb = Shrink(b);
                Quad(P(bx, a), P(hx, sa), P(hx, sb), P(bx, b), Vector3.Normalize(outward + Vector3.UnitX));
                Quad(P(-hx, sa), P(-bx, a), P(-bx, b), P(-hx, sb), Vector3.Normalize(outward - Vector3.UnitX));
            }
            var right = new Vector3[n]; var left = new Vector3[n];
            for (int i = 0; i < n; i++) { var s = Shrink(profile[i]); right[i] = P(hx, s); left[i] = P(-hx, s); }
            Fan(right, Vector3.UnitX); Fan(left, -Vector3.UnitX);
            return m;
        }

        public static BrickMesh RoundedBox(Vector3 size, float radius, bool openBottom = false)
        {
            var m = new BrickMesh { Name = "Rounded shell" };
            var half = size * .5f; float r = Math.Min(radius, Math.Min(half.X, Math.Min(half.Y, half.Z)) * .8f);
            var inner = half - new Vector3(r);
            Vector3[] n = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
            Vector3[] u = { Vector3.UnitY, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitX, Vector3.UnitY };
            Vector3[] v = { Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX };
            float[] Axis(float h) => new[] { -h, -h + r * .35f, -h + r, h - r, h - r * .35f, h };
            float Half(Vector3 axis) => Vector3.Dot(half, Vector3.Abs(axis));
            for (int f = 0; f < 6; f++)
            {
                if (openBottom && f == 3) continue;
                int offset = m.Positions.Count;
                foreach (float y in Axis(Half(v[f]))) foreach (float x in Axis(Half(u[f])))
                    {
                        Vector3 p = n[f] * Half(n[f]) + u[f] * x + v[f] * y;
                        var q = Vector3.Clamp(p, -inner, inner);
                        var d = p - q; var normal = d.LengthSquared() > 0 ? Vector3.Normalize(d) : n[f];
                        m.Positions.Add(q + normal * r); m.Normals.Add(normal);
                    }
                for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++)
                    {
                        int i = offset + y * 6 + x;
                        m.Indices.AddRange(new[] { i, i + 1, i + 6, i + 1, i + 7, i + 6 });
                    }
            }
            return m;
        }

        // Molded lead-in lip on both ends of an open clutch tube.
        static BrickMesh Tube(float outer, float inner, float height, int segments)
        {
            float bevel = Math.Min(.012f, Math.Min((outer - inner) * .24f, height * .2f));
            return Lathe(new[]{
                new Vector2(inner+bevel,0),new Vector2(outer-bevel,0),
                new Vector2(outer,bevel),new Vector2(outer,height),
                new Vector2(inner,height),new Vector2(inner,bevel),
                new Vector2(inner+bevel,0)}, segments);
        }

        // Profile (radius, height) revolved around +Y. Smooth normals across
        // gentle profile joins, crisp creases elsewhere.
        static BrickMesh Lathe(Vector2[] profile, int segments)
        {
            var m = new BrickMesh { Name = "Molded circular detail" };
            var rings = new Dictionary<(int, Vector2), int>();
            var directions = new Vector3[segments];
            for (int j = 0; j < segments; j++)
            {
                double angle = 2 * Math.PI * j / segments;
                directions[j] = new Vector3((float)Math.Cos(angle), 0, (float)Math.Sin(angle));
            }
            int Ring(int index, Vector2 normal)
            {
                var key = (index, normal);
                if (rings.TryGetValue(key, out int existing)) return existing;
                int start = m.Positions.Count;
                var point = profile[index];
                foreach (var radial in directions)
                {
                    m.Positions.Add(radial * point.X + Vector3.UnitY * point.Y);
                    m.Normals.Add(radial * normal.X + Vector3.UnitY * normal.Y);
                }
                rings.Add(key, start);
                return start;
            }
            for (int p = 0; p < profile.Length - 1; p++)
            {
                var a = profile[p]; var b = profile[p + 1]; var direction = b - a;
                if (direction.LengthSquared() < .000001f) continue;
                var normal = Vector2.Normalize(new Vector2(direction.Y, -direction.X));
                Vector2 SmoothNormal(int at)
                {
                    if (at <= 0 || at >= profile.Length - 1 || profile[at].X <= 0) return normal;
                    var before = profile[at] - profile[at - 1];
                    var after = profile[at + 1] - profile[at];
                    var aNormal = Vector2.Normalize(new Vector2(before.Y, -before.X));
                    var bNormal = Vector2.Normalize(new Vector2(after.Y, -after.X));
                    return Vector2.Dot(aNormal, bNormal) > .65f ? Vector2.Normalize(aNormal + bNormal) : normal;
                }
                int ringA = Ring(p, SmoothNormal(p)), ringB = Ring(p + 1, SmoothNormal(p + 1));
                for (int j = 0; j < segments; j++)
                {
                    int next = (j + 1) % segments;
                    if (a.X > 0) m.Indices.AddRange(new[] { ringA + j, ringB + j, ringA + next });
                    if (b.X > 0) m.Indices.AddRange(new[] { ringB + j, ringB + next, ringA + next });
                }
            }
            return m;
        }
    }
}
