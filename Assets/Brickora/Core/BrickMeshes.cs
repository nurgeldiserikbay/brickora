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
        // Paint: rgb is the printed colour, a is how much of the part's own ink
        // shows (1 = plain plastic). May be shorter than Positions; Pad fills it.
        public readonly List<Vector4> Paint = new List<Vector4>();
        // Vertices that turn with a wheel: (axle height, 1), otherwise zero.
        public readonly List<Vector2> Spin = new List<Vector2>();
        // Footprint, height and stud layout, read by the shader for contact shading.
        public Vector4 Info;
        public BrickMesh Pad()
        {
            while (Paint.Count < Positions.Count) Paint.Add(Vector4.One);
            while (Spin.Count < Positions.Count) Spin.Add(Vector2.Zero);
            return this;
        }
        public BrickMesh Painted(float r, float g, float b)
        {
            Paint.Clear();
            for (int i = 0; i < Positions.Count; i++) Paint.Add(new Vector4(r, g, b, 0));
            return this;
        }
        public BrickMesh Spun(float axle)
        {
            Spin.Clear();
            for (int i = 0; i < Positions.Count; i++) Spin.Add(new Vector2(axle, 1));
            return this;
        }
        // Rigid turns that keep the winding: +Y to +X, +Y to -X, +X to -Z.
        public BrickMesh YToX() => Map(p => new Vector3(p.Y, -p.X, p.Z));
        public BrickMesh YToMinusX() => Map(p => new Vector3(-p.Y, p.X, p.Z));
        public BrickMesh XToMinusZ() => Map(p => new Vector3(p.Z, p.Y, -p.X));
        BrickMesh Map(Func<Vector3, Vector3> f)
        {
            for (int i = 0; i < Positions.Count; i++) { Positions[i] = f(Positions[i]); Normals[i] = f(Normals[i]); }
            return this;
        }
        public string Name = "Brick";
        public int VertexCount => Positions.Count;
        public int TriangleCount => Indices.Count / 3;
        public void Append(BrickMesh other, Vector3 offset)
        {
            Pad(); other.Pad();
            Paint.AddRange(other.Paint); Spin.AddRange(other.Spin);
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
        const float Wall = .12f, Roof = .12f, StudRadius = .274f /* corner studs hide inside a two-stud round */, StudHeight = .15f;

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
                case PartStyle.Round: mesh = Round(part.Width, part.Height, segments); break;
                case PartStyle.Wheels: mesh = Wheels(segments); break;
                case PartStyle.Cone: mesh = Cone(part.Width, segments); break;
                case PartStyle.Dome: mesh = Dome(part.Width, segments); break;
                case PartStyle.Curve: mesh = Curve(width, depth, part.Height, segments); break;
                case PartStyle.Barrel: mesh = Barrel(width, depth, part.Height, segments); break;
                case PartStyle.Arch: mesh = Arch(width, depth, part.Height, segments); break;
                case PartStyle.Face: mesh = Face(part.Shape == Shape.Eye, part.Height, segments); break;
                case PartStyle.Window: mesh = Window(width, depth, part.Height, segments); break;
                case PartStyle.Stand: mesh = Stand(part.Height, segments); break;
                default: mesh = Shell(width, depth, part.Height, segments, _ => true); break;
            }
            // Stud layout for the shader: 0 none, 1 every cell, 2 the back row only.
            float studs = part.Style == PartStyle.Slope || part.Style == PartStyle.Curve ? 2
                : part.StudAt(0, 0) && part.StudAt(part.Width - 1, part.Depth - 1) ? 1 : 0;
            mesh.Info = new Vector4(width * .5f, depth * .5f, Top(part.Height), studs);
            mesh.Pad();
            mesh.Name = $"{part.Shape} {width}x{depth}" + (segments < FullSegments ? " lite" : "");
            return mesh;
        }
        // Classic rectangular brick or plate (the original Create overload).
        public static BrickMesh Brick(int width, int depth, int layers, int segments = FullSegments)
            {
            var mesh = Shell(width, depth, layers, segments, _ => true).Pad();
            mesh.Info = new Vector4(width * .5f, depth * .5f, Top(layers), 1);
            return mesh;
        }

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
            float radius = smooth ? .06f : .052f;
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
        // `skirt` extends it downwards into a curved surface.
        static BrickMesh Stud(int segments, float skirt = 0) => Lathe(new[]{new Vector2(0,-skirt),new Vector2(StudRadius,-skirt),
            new Vector2(StudRadius,.102f),new Vector2(.271f,.121f),new Vector2(.261f,.137f),
            new Vector2(.246f,.147f),new Vector2(.224f,.15f),new Vector2(0,StudHeight)}, segments);

        // Slope: a short vertical lip at the front (-Z), a sloped face up to the
        // back row, and a flat studded top over the back row. Solid underside
        // with sockets is implied by the shared collision envelope.
        static BrickMesh Slope(int width, int depth, int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float w = width - Gap, d = depth - Gap, h = Top(layers);
            float front = -d * .5f, back = d * .5f, ridge = depth * .5f - 1f + Gap * .5f, lip = Math.Min(.16f, h * .3f);
            var result = Prism(w, Rounded(new[]{
                new Vector2(front, 0), new Vector2(front, lip), new Vector2(ridge, h),
                new Vector2(back, h), new Vector2(back, 0) }, .045f), .04f);
            var studMesh = Stud(segments);
            for (int x = 0; x < width; x++)
                result.Append(studMesh, new Vector3(x + .5f - width * .5f, h - .008f, depth * .5f - .5f));
            return result;
        }

        // Circle segments: at least 16 and a multiple of four, so the footprint is exact.
        static int Quarters(int segments) => (Math.Max(segments, 16) + 3) / 4 * 4;

        // Round brick or plate: a cylinder with a soft edge and its studs.
        static BrickMesh Round(int size, int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float r = (size - Gap) * .5f, h = Top(layers), b = size > 1 ? .04f : .045f;
            var body = Lathe(new[]{ new Vector2(0,0), new Vector2(r-.008f,0), new Vector2(r,.012f),
                new Vector2(r,h-b), new Vector2(r-b*.12f,h-b*.5f), new Vector2(r-b*.5f,h-b*.12f), new Vector2(r-b,h), new Vector2(0,h) },
                (Quarters(size > 1 ? segments * 3 / 2 : segments) + 7) / 8 * 8);
            var stud = Stud(segments);
            for (int x = 0; x < size; x++) for (int z = 0; z < size; z++)
                body.Append(stud, new Vector3(x + .5f - size * .5f, h - .008f, z + .5f - size * .5f));
            return body;
        }

        // A clear stand: a round foot, a thin pole and a round cap with one
        // stud, so a figure seems to float above the floor.
        static BrickMesh Stand(int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float r = (1 - Gap) * .5f, h = Top(layers), pole = .12f;
            var body = Lathe(new[]{ new Vector2(0,0), new Vector2(r-.01f,0), new Vector2(r,.015f), new Vector2(r,.09f), new Vector2(r-.06f,.13f),
                new Vector2(pole+.05f,.17f), new Vector2(pole,.24f), new Vector2(pole,h-.24f), new Vector2(pole+.05f,h-.17f), new Vector2(r-.06f,h-.13f),
                new Vector2(r,h-.09f), new Vector2(r,h-.015f), new Vector2(r-.01f,h), new Vector2(0,h) }, (Quarters(segments) + 7) / 8 * 8);
            body.Append(Stud(segments), new Vector3(0, h - .008f, 0));
            return body;
        }

        // Two rubber tyres on an axle under a studded bearer. The hubs take the ink.
        static BrickMesh Wheels(int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            const float axle = .425f; float h = Top(3), w = 2 - Gap, d = 1 - Gap;
            var m = new BrickMesh();
            m.Append(RoundedBox(new Vector3(w, .16f, d), .045f), new Vector3(0, h - .08f, 0));
            m.Append(RoundedBox(new Vector3(1.24f, .5f, .56f), .06f), new Vector3(0, .58f, 0));
            int round = Quarters(segments * 5 / 4);
            for (int side = 0; side < 2; side++)
            {
                BrickMesh Turn(BrickMesh x) => side == 0 ? x.YToX() : x.YToMinusX();
                float start = side == 0 ? w * .5f - .31f : -(w * .5f - .31f);
                var tyre = Lathe(new[]{ new Vector2(0,0), new Vector2(.36f,0), new Vector2(.405f,.02f), new Vector2(axle-.005f,.07f), new Vector2(axle-.005f,.22f),
                    new Vector2(.405f,.275f), new Vector2(.36f,.30f), new Vector2(.30f,.30f), new Vector2(.285f,.25f), new Vector2(0,.25f) }, round).Painted(.13f, .14f, .16f).Pad();
                var hub = Lathe(new[]{ new Vector2(.29f,.20f), new Vector2(.287f,.285f), new Vector2(.262f,.295f), new Vector2(.225f,.25f),
                    new Vector2(.12f,.245f), new Vector2(.105f,.30f), new Vector2(.08f,.31f), new Vector2(0,.31f) }, round);
                m.Append(Turn(tyre).Spun(axle), new Vector3(start, axle, 0));
                m.Append(Turn(hub).Spun(axle), new Vector3(start, axle, 0));
                // Five nuts make the turning visible.
                for (int i = 0; i < 5; i++)
                {
                    double t = Math.PI * 2 * i / 5;
                    var nut = Lathe(new[]{ new Vector2(.034f,.24f), new Vector2(.034f,.275f), new Vector2(.02f,.285f), new Vector2(0,.285f) }, 8);
                    m.Append(Turn(nut).Spun(axle), new Vector3(start, axle + .175f * (float)Math.Cos(t), .175f * (float)Math.Sin(t)));
                }
            }
            var stud = Stud(segments);
            m.Append(stud, new Vector3(-.5f, h - .008f, 0)); m.Append(stud, new Vector3(.5f, h - .008f, 0));
            return m;
        }

        // A small cone keeps a stud on its tip; the big one ends in a soft point.
        static BrickMesh Cone(int size, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float r = (size - Gap) * .5f, h = Top(3), tip = size == 1 ? .30f : .16f;
            var points = new List<Vector2>{ new Vector2(0,0), new Vector2(r-.02f,0), new Vector2(r,.02f), new Vector2(r,.13f), new Vector2(r-.02f,.17f) };
            float b = size == 1 ? .03f : .10f;
            points.Add(new Vector2(tip + b * .55f, h - b * 1.3f)); points.Add(new Vector2(tip, h - b * .45f)); points.Add(new Vector2(tip - b * .55f, h - b * .08f));
            points.Add(new Vector2(Math.Max(.02f, tip - b * 1.2f), h)); points.Add(new Vector2(0, h));
            var body = Lathe(points.ToArray(), Quarters(size > 1 ? segments * 3 / 2 : segments));
            if (size == 1) body.Append(Stud(segments), new Vector3(0, h - .008f, 0));
            return body;
        }

        static BrickMesh Dome(int size, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float r = (size - Gap) * .5f, h = Top(3), foot = .10f;
            var points = new List<Vector2>{ new Vector2(0,0), new Vector2(r-.02f,0), new Vector2(r,.02f), new Vector2(r,foot) };
            int steps = Math.Max(6, segments / 2);
            for (int i = 1; i < steps; i++)
            {
                double t = Math.PI * .5 * i / steps;
                points.Add(new Vector2(r * (float)Math.Cos(t), foot + (h - foot) * (float)Math.Sin(t)));
            }
            points.Add(new Vector2(0, h));
            return Lathe(points.ToArray(), Quarters(segments * 3 / 2));
        }

        // Rounded slope: a convex face from the front lip to the studded back row.
        static BrickMesh Curve(int width, int depth, int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float w = width - Gap, d = depth - Gap, h = Top(layers), front = -d * .5f, back = d * .5f, ridge = depth * .5f - 1f + Gap * .5f, lip = .16f;
            var points = new List<Vector2>{ new Vector2(front, 0) };
            int steps = Math.Max(7, segments / 2);
            for (int i = 0; i <= steps; i++)
            {
                double t = Math.PI * .5 * i / steps;
                points.Add(new Vector2(ridge - (ridge - front) * (float)Math.Cos(t), lip + (h - lip) * (float)Math.Sin(t)));
            }
            points.Add(new Vector2(back - .045f, h)); points.Add(new Vector2(back - .013f, h - .013f)); points.Add(new Vector2(back, h - .045f)); points.Add(new Vector2(back, 0));
            var result = Prism(w, points.ToArray(), .04f);
            var stud = Stud(segments);
            for (int x = 0; x < width; x++) result.Append(stud, new Vector3(x + .5f - width * .5f, h - .008f, depth * .5f - .5f));
            return result;
        }

        // Half cylinder lying along Z, with studs on the ridge.
        static BrickMesh Barrel(int width, int depth, int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float w = width - Gap, d = depth - Gap, h = Top(layers), foot = .08f;
            var points = new List<Vector2>{ new Vector2(-w * .5f, 0) };
            int steps = Math.Max(12, segments);
            for (int i = 0; i <= steps; i++)
            {
                double t = Math.PI * i / steps;
                points.Add(new Vector2(-w * .5f * (float)Math.Cos(t), foot + (h - foot) * (float)Math.Sin(t)));
            }
            points.Add(new Vector2(w * .5f, 0));
            var result = Prism(d, points.ToArray(), .05f).XToMinusZ();
            var stud = Stud(segments, .06f);
            for (int z = 0; z < depth; z++) result.Append(stud, new Vector3(0, h - .008f, z + .5f - depth * .5f));
            return result;
        }

        // Bridge brick: two one-stud feet and a round opening between them.
        static BrickMesh Arch(int width, int depth, int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float w = width - Gap, d = depth - Gap, h = Top(layers), hx = w * .5f, hz = d * .5f, inner = depth * .5f - 1f + Gap * .5f, rise = h - .24f, b = .045f;
            var m = new BrickMesh();
            void Quad(Vector3 a, Vector3 q, Vector3 c, Vector3 e, Vector3 n0, Vector3 n1)
            {
                // a-e share n0, q-c share n1.
                int s = m.Positions.Count;
                bool flip = Vector3.Dot(Vector3.Cross(q - a, e - a), n0 + n1) < 0;
                m.Positions.AddRange(new[] { a, q, c, e }); m.Normals.AddRange(new[] { n0, n1, n1, n0 });
                if (flip) m.Indices.AddRange(new[] { s, s + 3, s + 1, s + 1, s + 3, s + 2 });
                else m.Indices.AddRange(new[] { s, s + 1, s + 3, s + 1, s + 2, s + 3 });
            }
            var X = Vector3.UnitX; var Y = Vector3.UnitY; var Z = Vector3.UnitZ;
            int steps = Math.Max(10, segments * 2 / 3);
            var opening = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++) { double t = Math.PI * i / steps; opening[i] = new Vector2(-inner * (float)Math.Cos(t), rise * (float)Math.Sin(t)); }
            foreach (int side in new[] { -1, 1 })
            {
                float x = hx * side;
                var n = X * side;
                Quad(new Vector3(x, 0, -hz + b), new Vector3(x, 0, -inner), new Vector3(x, h - b, -inner), new Vector3(x, h - b, -hz + b), n, n);
                Quad(new Vector3(x, 0, inner), new Vector3(x, 0, hz - b), new Vector3(x, h - b, hz - b), new Vector3(x, h - b, inner), n, n);
                for (int i = 0; i < steps; i++)
                    Quad(new Vector3(x, opening[i].Y, opening[i].X), new Vector3(x, opening[i + 1].Y, opening[i + 1].X),
                        new Vector3(x, h - b, opening[i + 1].X), new Vector3(x, h - b, opening[i].X), n, n);
                // Soft edges: along the top and down the four corners.
                Quad(new Vector3(x, h - b, -hz + b), new Vector3(x - b * side, h, -hz + b), new Vector3(x - b * side, h, hz - b), new Vector3(x, h - b, hz - b), n, Y);
                foreach (int end in new[] { -1, 1 })
                    Quad(new Vector3(x, 0, (hz - b) * end), new Vector3(x - b * side, 0, hz * end), new Vector3(x - b * side, h - b, hz * end), new Vector3(x, h - b, (hz - b) * end), n, Z * end);
            }
            foreach (int end in new[] { -1, 1 })
            {
                float z = hz * end;
                Quad(new Vector3(-hx + b, 0, z), new Vector3(hx - b, 0, z), new Vector3(hx - b, h - b, z), new Vector3(-hx + b, h - b, z), Z * end, Z * end);
                Quad(new Vector3(-hx + b, h - b, z), new Vector3(-hx + b, h, z - b * end), new Vector3(hx - b, h, z - b * end), new Vector3(hx - b, h - b, z), Z * end, Y);
                foreach (int side in new[] { -1, 1 })
                {
                    // Corner cap of the three soft edges.
                    var n = Vector3.Normalize(X * side + Y + Z * end); int s = m.Positions.Count;
                    var p0 = new Vector3(hx * side, h - b, (hz - b) * end); var p1 = new Vector3((hx - b) * side, h, (hz - b) * end); var p2 = new Vector3((hx - b) * side, h - b, hz * end);
                    m.Positions.AddRange(new[] { p0, p1, p2 }); m.Normals.AddRange(new[] { X * side, Y, Z * end });
                    m.Indices.AddRange(Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) >= 0 ? new[] { s, s + 1, s + 2 } : new[] { s, s + 2, s + 1 });
                }
                Quad(new Vector3(-hx, 0, inner * end), new Vector3(hx, 0, inner * end), new Vector3(hx, 0, (hz - b) * end), new Vector3(-hx, 0, (hz - b) * end), -Y, -Y);
            }
            Quad(new Vector3(-hx + b, h, -hz + b), new Vector3(hx - b, h, -hz + b), new Vector3(hx - b, h, hz - b), new Vector3(-hx + b, h, hz - b), Y, Y);
            for (int i = 0; i < steps; i++)
            {
                Vector3 N(int k) { var o = opening[k]; return Vector3.Normalize(new Vector3(0, -Math.Max(0, o.Y) / (rise * rise), -o.X / (inner * inner))); }
                Quad(new Vector3(-hx, opening[i].Y, opening[i].X), new Vector3(-hx, opening[i + 1].Y, opening[i + 1].X),
                    new Vector3(hx, opening[i + 1].Y, opening[i + 1].X), new Vector3(hx, opening[i].Y, opening[i].X), N(i), N(i + 1));
            }
            var stud = Stud(segments);
            for (int x = 0; x < width; x++) for (int z = 0; z < depth; z++)
                m.Append(stud, new Vector3(x + .5f - width * .5f, h - .008f, z + .5f - depth * .5f));
            return m;
        }

        // A brick with a printed round lens on both X sides: an eye or a lamp.
        static BrickMesh Face(bool eye, int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float w = 1 - Gap, h = Top(layers), y = h * .5f + .01f;
            var m = Shell(1, 1, layers, segments, _ => true);
            // Pull the X walls in, so the lens stays inside the nominal footprint.
            const float bulge = .045f;
            for (int i = 0; i < m.Positions.Count; i++)
            {
                var p = m.Positions[i];
                if (Math.Abs(p.X) > w * .5f - .06f) m.Positions[i] = new Vector3(p.X - Math.Sign(p.X) * bulge, p.Y, p.Z);
            }
            int round = Quarters(segments * 5 / 4);
            for (int side = 0; side < 2; side++)
            {
                BrickMesh Turn(BrickMesh x) => side == 0 ? x.YToX() : x.YToMinusX();
                float start = (w * .5f - bulge - .01f) * (side == 0 ? 1 : -1);
                void Add(BrickMesh x, float dy = 0, float dz = 0) => m.Append(Turn(x), new Vector3(start, y + dy, dz));
                if (eye)
                {
                    Add(Lathe(new[]{ new Vector2(.39f,0), new Vector2(.39f,.02f), new Vector2(.375f,.036f), new Vector2(.35f,.04f), new Vector2(0,.042f) }, round).Painted(.97f, .97f, .95f));
                    Add(Lathe(new[]{ new Vector2(.25f,.03f), new Vector2(.245f,.046f), new Vector2(.22f,.050f), new Vector2(0,.051f) }, round).Painted(.09f, .10f, .13f), -.01f);
                    Add(Lathe(new[]{ new Vector2(.085f,.045f), new Vector2(.08f,.053f), new Vector2(0,.055f) }, 12).Painted(1f, 1f, 1f), .10f, -.09f);
                }
                else
                {
                    Add(Lathe(new[]{ new Vector2(.40f,0), new Vector2(.40f,.03f), new Vector2(.385f,.048f), new Vector2(.34f,.05f), new Vector2(.31f,.022f), new Vector2(0,.022f) }, round).Painted(.80f, .83f, .87f));
                    Add(Lathe(new[]{ new Vector2(.31f,.015f), new Vector2(.29f,.030f), new Vector2(.2f,.045f), new Vector2(.1f,.053f), new Vector2(0,.055f) }, round).Painted(1f, .90f, .50f));
                }
            }
            return m;
        }

        // Framed glass, one stud wide: the pane shows on both X sides.
        static BrickMesh Window(int width, int depth, int layers, int segments)
        {
            segments = Math.Clamp(segments, 8, 48);
            float w = width - Gap, d = depth - Gap, h = Top(layers), bar = .17f;
            var m = new BrickMesh();
            m.Append(RoundedBox(new Vector3(w - .16f, h - .1f, d - .1f), .02f).Painted(.56f, .80f, .93f), new Vector3(0, h * .5f, 0));
            m.Append(RoundedBox(new Vector3(w, bar, d), .045f), new Vector3(0, bar * .5f, 0));
            m.Append(RoundedBox(new Vector3(w, bar, d), .045f), new Vector3(0, h - bar * .5f, 0));
            foreach (int side in new[] { -1, 1 }) m.Append(RoundedBox(new Vector3(w, h, bar), .045f), new Vector3(0, h * .5f, (d - bar) * .5f * side));
            m.Append(RoundedBox(new Vector3(w - .06f, h - .1f, .07f), .02f), new Vector3(0, h * .5f, 0));
            var stud = Stud(segments);
            for (int x = 0; x < width; x++) for (int z = 0; z < depth; z++)
                m.Append(stud, new Vector3(x + .5f - width * .5f, h - .008f, z + .5f - depth * .5f));
            return m;
        }

        // Replaces every corner above the floor by a short arc.
        static Vector2[] Rounded(Vector2[] profile, float radius)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < profile.Length; i++)
            {
                var p = profile[i];
                if (p.Y < .001f) { result.Add(p); continue; }
                var before = profile[(i + profile.Length - 1) % profile.Length] - p; var after = profile[(i + 1) % profile.Length] - p;
                var a = p + Vector2.Normalize(before) * Math.Min(radius, before.Length() * .45f); var b = p + Vector2.Normalize(after) * Math.Min(radius, after.Length() * .45f);
                for (int k = 0; k <= 4; k++) { float t = k / 4f; result.Add(a * (1 - t) * (1 - t) + p * 2 * t * (1 - t) + b * t * t); }
            }
            return result.ToArray();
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
            // Flat faces stay flat; short edges (rounded corners, curves) blend.
            const float flat = .22f;
            Vector2 EdgeNormal(int i) { var e = profile[(i + 1) % n] - profile[(i + n) % n]; return Vector2.Normalize(new Vector2(e.Y, -e.X)); }
            float EdgeLength(int i) => (profile[(i + 1) % n] - profile[(i + n) % n]).Length();
            Vector3 VertexNormal(int edge, int at)
            {
                int other = edge == at ? (at + n - 1) % n : at % n;
                var own = EdgeNormal(edge); var next = EdgeNormal(other);
                var normal = own;
                if (EdgeLength(edge) < flat && Vector2.Dot(own, next) > .55f)
                    normal = EdgeLength(other) >= flat ? next : Vector2.Normalize(own + next);
                return new Vector3(0, normal.Y, normal.X);
            }
            void Smooth(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
            {
                int s = m.Positions.Count;
                bool flip = Vector3.Dot(Vector3.Cross(b - a, d - a), na + nb + nc + nd) < 0;
                m.Positions.AddRange(new[] { a, b, c, d }); m.Normals.AddRange(new[] { na, nb, nc, nd });
                m.Indices.AddRange(flip ? new[] { s, s + 3, s + 1, s + 1, s + 3, s + 2 } : new[] { s, s + 1, s + 3, s + 1, s + 2, s + 3 });
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                var a = profile[i]; var b = profile[j];
                Vector3 na = VertexNormal(i, i), nb = VertexNormal(i, j);
                // Main face, inset at both caps, and its rounded strips to the caps.
                Smooth(P(-bx, a), P(bx, a), P(bx, b), P(-bx, b), na, na, nb, nb);
                var sa = Shrink(a); var sb = Shrink(b);
                Smooth(P(bx, a), P(hx, sa), P(hx, sb), P(bx, b), na, Vector3.UnitX, Vector3.UnitX, nb);
                Smooth(P(-hx, sa), P(-bx, a), P(-bx, b), P(-hx, sb), -Vector3.UnitX, na, nb, -Vector3.UnitX);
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
