using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Threading.Tasks;

// Small CPU renderer for license-free previews of the game's own part meshes:
// orthographic camera at the in-game thumbnail angle, a soft studio key light
// with a shadow map, hemispheric fill, plastic specular and toy-style outlines.
internal sealed class Scene
{
    public readonly List<Vector3> Positions = new List<Vector3>();
    public readonly List<Vector3> Normals = new List<Vector3>();
    public readonly List<Vector3> Albedo = new List<Vector3>(); // linear, per vertex
    public readonly List<int> Indices = new List<int>();
    public Vector3 Min = new Vector3(float.MaxValue), Max = new Vector3(float.MinValue);

    public void Add(Brickora.Core.BrickMesh mesh, Matrix4x4 transform, Vector3 linearColour)
    {
        int start = Positions.Count;
        for (int i = 0; i < mesh.VertexCount; i++)
        {
            var p = Vector3.Transform(mesh.Positions[i], transform);
            Positions.Add(p); Min = Vector3.Min(Min, p); Max = Vector3.Max(Max, p);
            Normals.Add(Vector3.Normalize(Vector3.TransformNormal(mesh.Normals[i], transform)));
            if (i < mesh.Paint.Count && mesh.Paint[i].W < .5f)
            {
                var c = mesh.Paint[i];
                Albedo.Add(ToLinear(((byte)(c.X * 255), (byte)(c.Y * 255), (byte)(c.Z * 255))));
            }
            else Albedo.Add(linearColour);
        }
        foreach (int i in mesh.Indices) Indices.Add(start + i);
    }
    public static float ToLinear(byte c) { float s = c / 255f; return s <= .04045f ? s / 12.92f : MathF.Pow((s + .055f) / 1.055f, 2.4f); }
    public static Vector3 ToLinear((byte r, byte g, byte b) c) => new Vector3(ToLinear(c.r), ToLinear(c.g), ToLinear(c.b));
}

internal sealed class Renderer
{
    public float Yaw = 35, Pitch = 30, Margin = .08f;
    public Vector3 Background = new Vector3(.91f, .94f, .97f); // the game's backdrop (sRGB)
    public bool Ground = true;

    static Vector3 Forward(float yaw, float pitch)
    {
        float y = yaw * MathF.PI / 180, p = pitch * MathF.PI / 180;
        return Vector3.Normalize(new Vector3(MathF.Sin(y) * MathF.Cos(p), -MathF.Sin(p), MathF.Cos(y) * MathF.Cos(p)));
    }
    static void Basis(Vector3 forward, out Vector3 right, out Vector3 up)
    {
        // Unity is left-handed: right = up x forward.
        right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
        up = Vector3.Cross(forward, right);
    }

    public byte[] Render(Scene scene, int width, int height, int supersample = 3)
    {
        int W = width * supersample, H = height * supersample;
        var forward = Forward(Yaw, Pitch); Basis(forward, out var right, out var up);
        // Fit the model's bounding box corners on screen.
        var corners = new List<Vector3>();
        for (int i = 0; i < 8; i++)
            corners.Add(new Vector3((i & 1) == 0 ? scene.Min.X : scene.Max.X, (i & 2) == 0 ? scene.Min.Y : scene.Max.Y, (i & 4) == 0 ? scene.Min.Z : scene.Max.Z));
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (var c in corners)
        {
            float x = Vector3.Dot(c, right), y = Vector3.Dot(c, up);
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }
        float spanX = maxX - minX, spanY = maxY - minY;
        float scale = Math.Min(W * (1 - 2 * Margin) / Math.Max(spanX, 1e-3f), H * (1 - 2 * Margin) / Math.Max(spanY, 1e-3f));
        float cx = (minX + maxX) * .5f, cy = (minY + maxY) * .5f;
        Vector2 Screen(Vector3 p) => new Vector2((Vector3.Dot(p, right) - cx) * scale + W * .5f, H * .5f - (Vector3.Dot(p, up) - cy) * scale);

        // Light: soft key from the upper left front, as in the studio scene.
        var toLight = Vector3.Normalize(new Vector3(-.45f, .85f, -.55f));
        var shadow = new ShadowMap(scene, -toLight, 2048);

        var depth = new float[W * H]; Array.Fill(depth, float.MaxValue);
        var colour = new Vector3[W * H];
        var normalBuffer = new Vector3[W * H];
        var bg = new Vector3(Scene.ToLinear((byte)(Background.X * 255)), Scene.ToLinear((byte)(Background.Y * 255)), Scene.ToLinear((byte)(Background.Z * 255)));
        for (int y = 0; y < H; y++)
        {
            // Gentle vertical studio gradient.
            float t = y / (float)H;
            var c = Vector3.Lerp(bg * 1.04f, bg * .86f, t);
            for (int x = 0; x < W; x++) colour[y * W + x] = c;
        }
        float groundY = scene.Min.Y;
        if (Ground)
        {
            // Ground plane: shadows only, faded into the backdrop.
            var size = scene.Max - scene.Min; float reach = Math.Max(size.X, size.Z) * 1.6f + 2;
            var centre = (scene.Min + scene.Max) * .5f;
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    // Ray from the pixel along forward; intersect y = groundY.
                    float sx = (x - W * .5f) / scale + cx, sy = (H * .5f - y) / scale + cy;
                    var origin = right * sx + up * sy - forward * 1000;
                    if (Math.Abs(forward.Y) < 1e-4f) continue;
                    float k = (groundY - origin.Y) / forward.Y;
                    var p = origin + forward * k;
                    float d = Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(centre.X, centre.Z));
                    if (d > reach) continue;
                    float lit = shadow.Visibility(p + Vector3.UnitY * .01f);
                    float fade = 1 - Math.Clamp(d / reach, 0, 1);
                    float darken = (1 - lit) * .30f * fade * fade;
                    colour[y * W + x] *= 1 - darken;
                }
            });
        }

        var ambientSky = new Vector3(.62f, .66f, .72f) * .55f; var ambientGround = new Vector3(.42f, .40f, .38f) * .45f;
        var keyColour = new Vector3(1f, .95f, .88f) * 1.05f;
        var fillDir = Vector3.Normalize(new Vector3(.8f, .45f, .2f)); var fillColour = new Vector3(.8f, .88f, 1f) * .28f;
        var rimDir = Vector3.Normalize(new Vector3(.1f, .55f, .9f)); var rimColour = new Vector3(1f, .91f, .82f) * .22f;
        var view = -forward;
        var half = Vector3.Normalize(toLight + view);

        var pos = scene.Positions; var nor = scene.Normals; var alb = scene.Albedo; var idx = scene.Indices;
        int triCount = idx.Count / 3;
        var screen = new Vector2[pos.Count]; var z = new float[pos.Count];
        for (int i = 0; i < pos.Count; i++) { screen[i] = Screen(pos[i]); z[i] = Vector3.Dot(pos[i], forward); }
        // Rasterize in horizontal bands so threads never share pixels.
        int bands = Environment.ProcessorCount * 4, bandHeight = (H + bands - 1) / bands;
        Parallel.For(0, bands, band =>
        {
            int y0 = band * bandHeight, y1 = Math.Min(H, y0 + bandHeight);
            for (int t = 0; t < triCount; t++)
            {
                int ia = idx[3 * t], ib = idx[3 * t + 1], ic = idx[3 * t + 2];
                var a = screen[ia]; var b = screen[ib]; var c = screen[ic];
                float minYf = Math.Min(a.Y, Math.Min(b.Y, c.Y)), maxYf = Math.Max(a.Y, Math.Max(b.Y, c.Y));
                if (maxYf < y0 || minYf >= y1) continue;
                float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                if (Math.Abs(area) < 1e-9f) continue;
                int xs = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)))), xe = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
                int ys = Math.Max(y0, (int)Math.Floor(minYf)), ye = Math.Min(y1 - 1, (int)Math.Ceiling(maxYf));
                for (int y = ys; y <= ye; y++)
                    for (int x = xs; x <= xe; x++)
                    {
                        float px = x + .5f, py = y + .5f;
                        float w0 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                        float w1 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                        float w2 = 1 - w0 - w1;
                        if (w0 < -1e-5f || w1 < -1e-5f || w2 < -1e-5f) continue;
                        float d = w0 * z[ia] + w1 * z[ib] + w2 * z[ic];
                        int at = y * W + x;
                        if (d >= depth[at]) continue;
                        var n = Vector3.Normalize(w0 * nor[ia] + w1 * nor[ib] + w2 * nor[ic]);
                        if (Vector3.Dot(n, view) < 0) n = -n; // inside faces of open bottoms
                        depth[at] = d; normalBuffer[at] = n;
                        var p = w0 * pos[ia] + w1 * pos[ib] + w2 * pos[ic];
                        var albedo = w0 * alb[ia] + w1 * alb[ib] + w2 * alb[ic];
                        float lit = shadow.Visibility(p + n * .02f);
                        float key = Math.Max(0, Vector3.Dot(n, toLight)) * lit;
                        float hemi = n.Y * .5f + .5f;
                        var ambient = Vector3.Lerp(ambientGround, ambientSky, hemi);
                        float fill = Math.Max(0, Vector3.Dot(n, fillDir)), rim = Math.Max(0, Vector3.Dot(n, rimDir));
                        var diffuse = albedo * (ambient + keyColour * key + fillColour * fill + rimColour * rim);
                        float spec = MathF.Pow(Math.Max(0, Vector3.Dot(n, half)), 60) * .55f * lit;
                        float fresnel = MathF.Pow(1 - Math.Max(0, Vector3.Dot(n, view)), 4) * .10f;
                        colour[at] = diffuse + new Vector3(spec + fresnel);
                    }
            }
        });

        // Toy-style outlines at silhouettes and creases, then downsample.
        var output = new byte[width * height * 3];
        Parallel.For(0, H, y =>
        {
            for (int x = 0; x < W; x++)
            {
                int at = y * W + x; if (depth[at] == float.MaxValue) continue;
                float edge = 0;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx * supersample / 2, ny = y + dy * supersample / 2;
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int other = ny * W + nx;
                    if (depth[other] == float.MaxValue || depth[other] - depth[at] > .25f) edge = Math.Max(edge, .55f);
                    else if (Vector3.Dot(normalBuffer[other], normalBuffer[at]) < .5f) edge = Math.Max(edge, .18f);
                }
                if (edge > 0) colour[at] *= 1 - edge;
            }
        });
        float inv = 1f / (supersample * supersample);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var sum = Vector3.Zero;
                for (int sy = 0; sy < supersample; sy++)
                    for (int sx = 0; sx < supersample; sx++)
                        sum += colour[(y * supersample + sy) * W + x * supersample + sx];
                var c = Tonemap(sum * inv);
                int o = (y * width + x) * 3;
                output[o] = c.r; output[o + 1] = c.g; output[o + 2] = c.b;
            }
        return output;
    }

    static (byte r, byte g, byte b) Tonemap(Vector3 linear)
    {
        byte Channel(float v)
        {
            v = v <= 0 ? 0 : v / (1 + Math.Max(0, v - .8f) * .6f); // soft shoulder
            float s = v <= .0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1 / 2.4f) - .055f;
            return (byte)Math.Clamp((int)MathF.Round(s * 255), 0, 255);
        }
        return (Channel(linear.X), Channel(linear.Y), Channel(linear.Z));
    }

    // Orthographic depth map from the key light with 3x3 PCF.
    sealed class ShadowMap
    {
        readonly int size; readonly float[] depth; readonly Vector3 dir, right, up; readonly float scale, cx, cy;
        public ShadowMap(Scene scene, Vector3 lightForward, int size)
        {
            this.size = size; dir = Vector3.Normalize(lightForward); Basis(dir, out right, out up);
            depth = new float[size * size]; Array.Fill(depth, float.MaxValue);
            var extent = scene.Max - scene.Min; var centre = (scene.Min + scene.Max) * .5f;
            float radius = extent.Length() * .5f + 1;
            cx = Vector3.Dot(centre, right); cy = Vector3.Dot(centre, up); scale = size / (2 * radius);
            var pos = scene.Positions; var idx = scene.Indices;
            var s = new Vector2[pos.Count]; var z = new float[pos.Count];
            for (int i = 0; i < pos.Count; i++) { s[i] = Project(pos[i]); z[i] = Vector3.Dot(pos[i], dir); }
            int bands = Environment.ProcessorCount * 4, bandHeight = (size + bands - 1) / bands;
            Parallel.For(0, bands, band =>
            {
                int y0 = band * bandHeight, y1 = Math.Min(size, y0 + bandHeight);
                for (int t = 0; t < idx.Count; t += 3)
                {
                    var a = s[idx[t]]; var b = s[idx[t + 1]]; var c = s[idx[t + 2]];
                    float minY = Math.Min(a.Y, Math.Min(b.Y, c.Y)), maxY = Math.Max(a.Y, Math.Max(b.Y, c.Y));
                    if (maxY < y0 || minY >= y1) continue;
                    float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    if (Math.Abs(area) < 1e-9f) continue;
                    int xs = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), xe = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
                    int ys = Math.Max(y0, (int)minY), ye = Math.Min(y1 - 1, (int)Math.Ceiling(maxY));
                    for (int y = ys; y <= ye; y++)
                        for (int x = xs; x <= xe; x++)
                        {
                            float px = x + .5f, py = y + .5f;
                            float w0 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                            float w1 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                            float w2 = 1 - w0 - w1;
                            if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                            float d = w0 * z[idx[t]] + w1 * z[idx[t + 1]] + w2 * z[idx[t + 2]];
                            int at = y * size + x; if (d < depth[at]) depth[at] = d;
                        }
                }
            });
        }
        Vector2 Project(Vector3 p) => new Vector2((Vector3.Dot(p, right) - cx) * scale + size * .5f, size * .5f - (Vector3.Dot(p, up) - cy) * scale);
        public float Visibility(Vector3 p)
        {
            var s = Project(p); float d = Vector3.Dot(p, dir) - .03f; int lit = 0, total = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = (int)s.X + dx, y = (int)s.Y + dy; total++;
                    if (x < 0 || y < 0 || x >= size || y >= size || depth[y * size + x] >= d) lit++;
                }
            return lit / (float)total;
        }
    }
}

internal static class Png
{
    public static void Write(string path, byte[] rgb, int width, int height)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        using var file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var header = new byte[13];
        WriteInt(header, 0, width); WriteInt(header, 4, height); header[8] = 8; header[9] = 2;
        Chunk(file, "IHDR", header);
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Optimal, true))
            for (int y = 0; y < height; y++) { z.WriteByte(0); z.Write(rgb, y * width * 3, width * 3); }
        Chunk(file, "IDAT", raw.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
    }
    static void WriteInt(byte[] b, int at, int v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }
    static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4]; WriteInt(len, 0, data.Length); s.Write(len);
        var body = new byte[4 + data.Length]; for (int i = 0; i < 4; i++) body[i] = (byte)type[i]; data.CopyTo(body, 4);
        s.Write(body); var crc = new byte[4]; WriteInt(crc, 0, (int)Crc(body)); s.Write(crc);
    }
    static readonly uint[] Table = BuildTable();
    static uint[] BuildTable() { var t = new uint[256]; for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[n] = c; } return t; }
    static uint Crc(byte[] data) { uint c = 0xFFFFFFFFu; foreach (byte b in data) c = Table[(c ^ b) & 0xFF] ^ (c >> 8); return c ^ 0xFFFFFFFFu; }
}
