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
            if (assembly == null || definition == null || id <= 0 || (uint)ink > (uint)Ink.Black ||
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
            var blocked = new HashSet<(int, int)>();
            foreach (var joint in assembly.Graph.Joints)
                if (joint.PartA != moving && joint.PartB != moving)
                {
                    blocked.Add((joint.PartA, joint.ConnectorA));
                    blocked.Add((joint.PartB, joint.ConnectorB));
                }

            var world = new List<SpatialConnector>();
            for (int i = 0; i < assembly.Parts.Count; i++)
                if (i != moving)
                    for (int j = 0; j < assembly.Parts[i].Connectors.Count; j++)
                        if (!blocked.Contains((i, j))) world.Add(assembly.Parts[i].Connectors[j]);

            var local = new List<SpatialConnector>(definition.Connectors.Count);
            try
            {
                foreach (var connector in definition.Connectors)
                    local.Add(desired.Orientation.Transform(connector));
            }
            catch (OverflowException) { return false; }

            // Generate exact poses only from compatible ports, discard out-of-range
            // targets before full model validation, then test nearest first.
            double limit = maxDistance * maxDistance;
            var candidates = new List<(SpatialPoint position, double distance)>();
            foreach (var position in SpatialConnections.SnapTranslations(world, local))
            {
                double distance = DistanceSquared(position, desired.Position);
                if (distance <= limit) candidates.Add((position, distance));
            }
            candidates.Sort((a, b) =>
            {
                int c = a.distance.CompareTo(b.distance);
                if (c != 0) return c;
                c = a.position.X.CompareTo(b.position.X);
                if (c != 0) return c;
                c = a.position.Y.CompareTo(b.position.Y);
                return c != 0 ? c : a.position.Z.CompareTo(b.position.Z);
            });

            foreach (var candidate in candidates)
            {
                var pose = new SpatialPose(candidate.position, desired.OrientationIndex);
                if (original != null && original.Pose.Equals(pose))
                { preview = original; return true; }
                if (!definition.TryCreate(id, ink, pose, out var part)) continue;
                if (moving < 0 ? assembly.CanPlace(part) : assembly.CanMove(id, part))
                { preview = part; return true; }
            }
            return false;
        }

        static double DistanceSquared(SpatialPoint a, SpatialPoint b)
        {
            // Subtract in decimal before conversion: no signed overflow or
            // loss of short-distance precision at extreme lattice coordinates.
            double x = (double)((decimal)a.X - b.X);
            double y = (double)((decimal)a.Y - b.Y);
            double z = (double)((decimal)a.Z - b.Z);
            return x*x + y*y + z*z;
        }
    }
}
