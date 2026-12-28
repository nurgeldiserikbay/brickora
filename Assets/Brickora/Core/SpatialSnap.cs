using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    // Side-effect-free drag preview. The caller keeps the chosen orientation
    // and supplies a maximum snap distance in lattice units.
    public static class SpatialSnap
    {
        public static bool TryPlace(SpatialAssembly assembly, SpatialPartDefinition definition, int id, Ink ink,
            SpatialPose desired, double maxDistance, out SpatialPart preview)
        {
            preview = null;
            if (assembly == null || definition == null || id <= 0 || !PartRange.ValidInk(ink) ||
                !ValidDistance(maxDistance) || assembly.Parts.Count >= SpatialAssembly.MaxParts) return false;
            foreach (var part in assembly.Parts)
                if (part.Id == id) return false;
            return Find(assembly, definition, id, ink, desired, maxDistance, -1, out preview);
        }

        // An unchanged original pose is a legal preview, even though Move
        // deliberately rejects no-op commits. Returning it prevents jumping.
        public static bool TryMove(SpatialAssembly assembly, int id, SpatialPose desired,
            double maxDistance, out SpatialPart preview)
        {
            preview = null;
            if (assembly == null || !ValidDistance(maxDistance)) return false;
            for (int i = 0; i < assembly.Parts.Count; i++)
            {
                var part = assembly.Parts[i];
                if (part.Id == id && part.Definition != null)
                    return Find(assembly, part.Definition, id, part.Ink, desired, maxDistance, i, out preview);
            }
            return false;
        }

        static bool ValidDistance(double d) => d >= 0 && !double.IsInfinity(d) && !double.IsNaN(d);

        static bool Find(SpatialAssembly assembly, SpatialPartDefinition definition, int id, Ink ink,
            SpatialPose desired, double maxDistance, int moving, out SpatialPart preview)
        {
            preview = null;
            var original = moving < 0 ? null : assembly.Parts[moving];
            if (assembly.Parts.Count == (moving < 0 ? 0 : 1))
            {
                if (original != null && original.Pose.Equals(desired)) { preview = original; return true; }
                if (!definition.TryCreate(id, ink, desired, out var free)) return false;
                if (moving < 0 ? assembly.CanPlace(free) : assembly.CanMove(id, free))
                { preview = free; return true; }
                return false;
            }

            // Ignore joints incident to the dragged part: its old mates become
            // available during preview, but all other occupied ports stay closed.
            var world = assembly.FreeConnectors(moving);

            var local = new List<SpatialConnector>(definition.Connectors.Count);
            long minX = long.MaxValue, minY = long.MaxValue, minZ = long.MaxValue;
            long maxX = long.MinValue, maxY = long.MinValue, maxZ = long.MinValue;
            try
            {
                foreach (var connector in definition.Connectors)
                {
                    var c = desired.Orientation.Transform(connector);
                    local.Add(c);
                    minX = Math.Min(minX, c.Position.X); maxX = Math.Max(maxX, c.Position.X);
                    minY = Math.Min(minY, c.Position.Y); maxY = Math.Max(maxY, c.Position.Y);
                    minZ = Math.Min(minZ, c.Position.Z); maxZ = Math.Max(maxZ, c.Position.Z);
                }
            }
            catch (OverflowException) { return false; }
            if (local.Count == 0) return false;

            // A translation a-b lies within maxDistance of the desired position
            // only if the world port a lies within maxDistance of the desired
            // local port box. Reject distant ports before pairing them, so a
            // drag over a 1000-part figure only considers nearby connectors.
            double limit = maxDistance * maxDistance;
            long reach = maxDistance >= long.MaxValue / 4 ? long.MaxValue / 4 : (long)Math.Ceiling(maxDistance);
            var d = desired.Position;
            var candidates = new List<(SpatialPoint position, double distance)>();
            var seen = new HashSet<SpatialPoint>();
            bool open = Window(d.X, minX, maxX, reach, out long lowX, out long highX) &
                Window(d.Y, minY, maxY, reach, out long lowY, out long highY) &
                Window(d.Z, minZ, maxZ, reach, out long lowZ, out long highZ);
            for (int w = 0; open && w < world.Count; w++)
            {
                var a = world[w];
                if (a.Position.X < lowX || a.Position.X > highX || a.Position.Y < lowY || a.Position.Y > highY ||
                    a.Position.Z < lowZ || a.Position.Z > highZ) continue;
                foreach (var b in local)
                {
                    if (!a.Compatible(b)) continue;
                    SpatialPoint position;
                    try { position = a.Position - b.Position; } catch (OverflowException) { continue; }
                    if (!seen.Add(position)) continue;
                    double distance = DistanceSquared(position, d);
                    if (distance <= limit) candidates.Add((position, distance));
                }
            }
            AddFloorCandidate(assembly, definition, id, ink, desired, moving, limit, seen, candidates);
            candidates.Sort((x, y) =>
            {
                int c = x.distance.CompareTo(y.distance);
                if (c != 0) return c;
                c = x.position.X.CompareTo(y.position.X);
                if (c != 0) return c;
                c = x.position.Y.CompareTo(y.position.Y);
                return c != 0 ? c : x.position.Z.CompareTo(y.position.Z);
            });

            foreach (var candidate in candidates)
            {
                var pose = new SpatialPose(candidate.position, desired.OrientationIndex);
                if (original != null && original.Pose.Equals(pose))
                { preview = original; return true; }
                if (!definition.TryCreate(id, ink, pose, out var part)) continue;
                // Collisions, mates and connectivity, checked against what the
                // assembly keeps about the rest of the figure for this drag.
                if (moving < 0 ? assembly.CanPlace(part) : assembly.CanMove(id, part))
                { preview = part; return true; }
            }
            return false;
        }

        // A pose standing on the floor (the bottom of the lowest other part),
        // on the stud grid of the parts already there, nearest the finger.
        // This is what lets a brick go beside another one on the floor.
        static void AddFloorCandidate(SpatialAssembly assembly, SpatialPartDefinition definition, int id, Ink ink,
            SpatialPose desired, int moving, double limit, HashSet<SpatialPoint> seen,
            List<(SpatialPoint position, double distance)> candidates)
        {
            long floor = long.MaxValue, gridX = 0, gridZ = 0; bool haveGrid = false;
            for (int i = 0; i < assembly.Parts.Count; i++)
            {
                if (i == moving) continue;
                var other = assembly.Parts[i];
                long bottom = SpatialAssembly.Bottom(other);
                if (bottom < floor) floor = bottom;
                if (!haveGrid && other.Bounds.Count > 0)
                {
                    gridX = Mod(other.Bounds[0].Min.X, SpatialCatalog.UnitsPerStud);
                    gridZ = Mod(other.Bounds[0].Min.Z, SpatialCatalog.UnitsPerStud);
                    haveGrid = true;
                }
            }
            if (!haveGrid || floor == long.MaxValue) return;
            try
            {
                if (!definition.TryCreate(id, ink, desired, out var probe) || probe.Bounds.Count == 0) return;
                long minX = long.MaxValue, minY = long.MaxValue, minZ = long.MaxValue;
                foreach (var volume in probe.Bounds)
                { minX = Math.Min(minX, volume.Min.X); minY = Math.Min(minY, volume.Min.Y); minZ = Math.Min(minZ, volume.Min.Z); }
                long step = SpatialCatalog.UnitsPerStud;
                long snapX = (long)Math.Round((double)(minX - gridX) / step) * step + gridX;
                long snapZ = (long)Math.Round((double)(minZ - gridZ) / step) * step + gridZ;
                var d = desired.Position;
                var position = new SpatialPoint(checked(d.X + snapX - minX), checked(d.Y + floor - minY), checked(d.Z + snapZ - minZ));
                if (!seen.Add(position)) return;
                double distance = DistanceSquared(position, d);
                // A real stud connection at about the same distance wins.
                const double preferStuds = (double)SpatialCatalog.UnitsPerLayer * SpatialCatalog.UnitsPerLayer;
                if (distance <= limit) candidates.Add((position, distance + preferStuds));
            }
            catch (OverflowException) { }
        }
        static long Mod(long value, long step) { long m = value % step; return m < 0 ? m + step : m; }

        // The world coordinates w with desired+lo-reach <= w <= desired+hi+reach,
        // as a range of longs. Computed once per search, in decimal so extreme
        // lattice coordinates cannot overflow; false when no long is inside.
        static bool Window(long desired, long lo, long hi, long reach, out long low, out long high)
        {
            decimal from = (decimal)desired + lo - reach, to = (decimal)desired + hi + reach;
            low = long.MinValue; high = long.MaxValue;
            if (from > to || from > long.MaxValue || to < long.MinValue) return false;
            if (from > long.MinValue) low = (long)from;
            if (to < long.MaxValue) high = (long)to;
            return true;
        }

        static double DistanceSquared(SpatialPoint a, SpatialPoint b)
        {
            double x = Difference(a.X, b.X), y = Difference(a.Y, b.Y), z = Difference(a.Z, b.Z);
            return x*x + y*y + z*z;
        }
        // a-b as a double. Within 2^53 the long difference is exact; beyond
        // that, or on signed overflow, subtract in decimal before converting.
        const long Exact = 1L << 53;
        static double Difference(long a, long b)
        {
            long d = unchecked(a - b);
            bool overflow = ((a ^ b) & (a ^ d)) < 0;
            if (!overflow && d > -Exact && d < Exact) return d;
            return (double)((decimal)a - b);
        }
    }
}
