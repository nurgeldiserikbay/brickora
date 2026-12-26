using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    // Result of comparing a partial build with the target model.
    public sealed class SpatialGuideState
    {
        // True when every built part sits where the target has the same part
        // (under one whole-model rotation and translation).
        public bool Aligned { get; internal set; }
        public int Matched { get; internal set; }
        // Built part IDs that do not fit the best alignment found.
        public IReadOnlyList<int> Misplaced { get; internal set; } = Array.Empty<int>();
        public int Stage { get; internal set; }
        public int StageMatched { get; internal set; }
        public int StageCount { get; internal set; }
        public bool HasAlignment { get; internal set; }
        internal bool[] TargetMatched;
        // Whether target part i (SpatialPuzzle.Target order) is already built.
        public bool IsMatched(int targetIndex) => TargetMatched[targetIndex];
        internal int Orientation;
        internal SpatialPoint Translation;
    }

    // Instruction-booklet helper: aligns the player's build to the target,
    // reports stage progress, and proposes the next legal part. Advisory only:
    // completion is still decided by SpatialPuzzle.IsComplete.
    public sealed class SpatialGuide
    {
        readonly SpatialPuzzle puzzle;
        readonly Signature[] targetSignatures;
        readonly Dictionary<Signature, int> targetIndex = new Dictionary<Signature, int>();
        readonly Dictionary<(string, Ink), List<int>> byKind = new Dictionary<(string, Ink), List<int>>();
        int lastOrientation = -1;
        SpatialPoint lastTranslation;
        // Upper bound on part comparisons for the partial (mismatch) search,
        // keeping Evaluate fast on 1000-part models.
        public int SearchBudget { get; set; } = 150000;

        public SpatialPuzzle Puzzle => puzzle;

        public SpatialGuide(SpatialPuzzle puzzle)
        {
            this.puzzle = puzzle ?? throw new ArgumentNullException(nameof(puzzle));
            targetSignatures = new Signature[puzzle.Target.Count];
            for (int i = 0; i < puzzle.Target.Count; i++)
            {
                var part = puzzle.Target[i];
                var signature = Sign(part, SpatialOrientation.Identity, default);
                targetSignatures[i] = signature;
                targetIndex[signature] = i;
                var kind = (part.Definition.Key, part.Ink);
                if (!byKind.TryGetValue(kind, out var list)) byKind.Add(kind, list = new List<int>());
                list.Add(i);
            }
        }

        public SpatialGuideState Evaluate(IReadOnlyList<SpatialPart> build)
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            var state = new SpatialGuideState { TargetMatched = new bool[puzzle.Target.Count] };
            if (build.Count == 0)
            {
                state.Aligned = true;
                state.HasAlignment = false;
                FillStage(state);
                return state;
            }
            // 1. The previous alignment usually still holds after one edit.
            if (lastOrientation >= 0 && Count(build, lastOrientation, lastTranslation, null, int.MaxValue) == build.Count)
                return Finish(state, build, lastOrientation, lastTranslation);
            // 2. Exhaustive search anchored on the rarest built part.
            int anchor = -1, fewest = int.MaxValue;
            for (int i = 0; i < build.Count; i++)
            {
                int n = byKind.TryGetValue((build[i].Definition?.Key, build[i].Ink), out var list) ? list.Count : 0;
                if (n < fewest) { fewest = n; anchor = i; }
            }
            if (fewest > 0)
                foreach (var (o, t) in Candidates(build[anchor]))
                    if (Count(build, o, t, null, int.MaxValue) == build.Count)
                        return Finish(state, build, o, t);
            // 3. No exact fit: find the alignment that explains most parts, so
            // the misplaced ones can be pointed out.
            int best = 0, bestO = -1, budget = SearchBudget;
            SpatialPoint bestT = default;
            for (int a = 0; a < build.Count && budget > 0; a++)
                foreach (var (o, t) in Candidates(build[a]))
                {
                    if (budget <= 0) break;
                    budget -= build.Count;
                    int n = Count(build, o, t, null, int.MaxValue);
                    if (n > best) { best = n; bestO = o; bestT = t; }
                }
            if (bestO >= 0) return Finish(state, build, bestO, bestT);
            state.Misplaced = Ids(build);
            FillStage(state);
            return state;
        }

        // Proposes the next part to add, in the build's own frame, following
        // the stage order. Returns false when nothing can be placed (e.g. the
        // build has misplaced parts consuming the needed stock).
        public bool TryHint(SpatialBuild build, SpatialGuideState state, out SpatialPart hint)
        {
            hint = null;
            if (build == null || state == null) return false;
            int id = build.NextId;
            if (id == 0) return false;
            if (build.Parts.Count == 0)
            {
                var first = puzzle.Target[0];
                return build.Catalog.TryCreate(first.Definition.Key, id, first.Ink, first.Pose, out hint) && build.CanPlace(hint);
            }
            if (!state.HasAlignment) return false;
            var inverse = SpatialOrientation.All[state.Orientation].Inverse();
            int inverseIndex = IndexOf(inverse);
            int tested = 0;
            for (int i = 0; i < puzzle.Target.Count && tested < 96; i++)
            {
                if (state.TargetMatched[i]) continue;
                var target = puzzle.Target[i];
                if (build.Remaining(target.Definition.Key, target.Ink) <= 0) continue;
                tested++;
                SpatialPoint position;
                try { position = Rotate(inverse, target.Pose.Position - state.Translation); }
                catch (OverflowException) { continue; }
                var pose = new SpatialPose(position, Compose(inverseIndex, target.Pose.OrientationIndex));
                if (build.Catalog.TryCreate(target.Definition.Key, id, target.Ink, pose, out var part) && build.CanPlace(part))
                { hint = part; return true; }
            }
            return false;
        }

        // Every spot, in the build's own frame, where the model still needs a
        // part of this kind. Empty until the build follows the model (no
        // misplaced parts), so it never pulls toward a wrong alignment.
        public List<SpatialPose> MissingPoses(SpatialGuideState state, string key, Ink ink)
        {
            var poses = new List<SpatialPose>();
            if (state == null || !state.HasAlignment || !state.Aligned || !byKind.TryGetValue((key, ink), out var list)) return poses;
            var inverse = SpatialOrientation.All[state.Orientation].Inverse();
            int inverseIndex = IndexOf(inverse);
            foreach (int i in list)
            {
                if (state.TargetMatched[i]) continue;
                var target = puzzle.Target[i];
                try { poses.Add(new SpatialPose(Rotate(inverse, target.Pose.Position - state.Translation), Compose(inverseIndex, target.Pose.OrientationIndex))); }
                catch (OverflowException) { }
            }
            return poses;
        }

        // Orientation, in the build's own frame, that the next unbuilt part of
        // this kind needs; -1 when the model needs no more of them.
        public int NeededOrientation(SpatialGuideState state, string key, Ink ink)
        {
            if (state == null || !byKind.TryGetValue((key, ink), out var list)) return -1;
            foreach (int i in list)
                if (!state.TargetMatched[i]) return Compose(FacingOf(state), puzzle.Target[i].Pose.OrientationIndex);
            return -1;
        }

        // How the whole model is turned in the build: index of the rotation
        // from the target's frame to the build's.
        public int FacingOf(SpatialGuideState state) => IndexOf(state != null && state.HasAlignment
            ? SpatialOrientation.All[state.Orientation].Inverse() : SpatialOrientation.Identity);

        SpatialGuideState Finish(SpatialGuideState state, IReadOnlyList<SpatialPart> build, int o, SpatialPoint t)
        {
            var misplaced = new List<int>();
            state.Matched = Count(build, o, t, state.TargetMatched, int.MaxValue, misplaced);
            state.Misplaced = misplaced;
            state.Aligned = misplaced.Count == 0;
            state.HasAlignment = true;
            state.Orientation = o; state.Translation = t;
            if (state.Aligned) { lastOrientation = o; lastTranslation = t; }
            FillStage(state);
            return state;
        }

        void FillStage(SpatialGuideState state)
        {
            var stages = puzzle.Stages;
            for (int s = 0; s < stages.Count; s++)
            {
                int done = 0;
                for (int i = stages[s].Start; i < stages[s].Start + stages[s].Count; i++)
                    if (state.TargetMatched[i]) done++;
                state.Stage = s; state.StageMatched = done; state.StageCount = stages[s].Count;
                if (done < stages[s].Count) return;
            }
        }

        static IReadOnlyList<int> Ids(IReadOnlyList<SpatialPart> build)
        {
            var ids = new int[build.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = build[i].Id;
            return ids;
        }

        // Whole-model transforms that put this built part onto a target part
        // of the same kind.
        IEnumerable<(int orientation, SpatialPoint translation)> Candidates(SpatialPart part)
        {
            if (part.Definition == null || !byKind.TryGetValue((part.Definition.Key, part.Ink), out var targets)) yield break;
            for (int o = 0; o < SpatialOrientation.All.Count; o++)
            {
                var rotated = Sign(part, SpatialOrientation.All[o], default);
                foreach (int index in targets)
                {
                    var target = targetSignatures[index];
                    SpatialPoint translation;
                    try { translation = target.Min - rotated.Min; } catch (OverflowException) { continue; }
                    yield return (o, translation);
                }
            }
        }

        int Count(IReadOnlyList<SpatialPart> build, int o, SpatialPoint t, bool[] matched, int stopAfterMisses,
            List<int> misplaced = null)
        {
            var orientation = SpatialOrientation.All[o];
            int count = 0, misses = 0;
            bool[] used = matched ?? new bool[targetSignatures.Length];
            foreach (var part in build)
            {
                bool hit = false;
                if (part.Definition != null)
                {
                    Signature signature;
                    try { signature = Sign(part, orientation, t); }
                    catch (OverflowException) { signature = default; }
                    if (signature.Key != null && targetIndex.TryGetValue(signature, out int index) && !used[index])
                    { used[index] = true; hit = true; count++; }
                }
                if (!hit)
                {
                    misplaced?.Add(part.Id);
                    if (++misses > stopAfterMisses) break;
                }
            }
            return count;
        }

        // Geometry fingerprint: kind, colour, overall box and an
        // order-independent hash of every volume and port.
        readonly struct Signature : IEquatable<Signature>
        {
            public readonly string Key;
            public readonly Ink Ink;
            public readonly SpatialPoint Min, Max;
            public readonly long Hash;
            public Signature(string key, Ink ink, SpatialPoint min, SpatialPoint max, long hash)
            { Key = key; Ink = ink; Min = min; Max = max; Hash = hash; }
            public bool Equals(Signature o) => Key == o.Key && Ink == o.Ink && Min.Equals(o.Min) && Max.Equals(o.Max) && Hash == o.Hash;
            public override bool Equals(object obj) => obj is Signature s && Equals(s);
            public override int GetHashCode() => unchecked(((Key?.GetHashCode() ?? 0) * 397 ^ (int)Ink) * 397 ^ Min.GetHashCode() ^ (int)Hash);
        }

        static Signature Sign(SpatialPart part, SpatialOrientation o, SpatialPoint t)
        {
            long minX = long.MaxValue, minY = long.MaxValue, minZ = long.MaxValue;
            long maxX = long.MinValue, maxY = long.MinValue, maxZ = long.MinValue;
            long hash = 0;
            foreach (var volume in part.Bounds)
            {
                var a = Rotate(o, volume.Min) + t;
                var b = Rotate(o, volume.Max) + t;
                var lo = new SpatialPoint(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));
                var hi = new SpatialPoint(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));
                minX = Math.Min(minX, lo.X); minY = Math.Min(minY, lo.Y); minZ = Math.Min(minZ, lo.Z);
                maxX = Math.Max(maxX, hi.X); maxY = Math.Max(maxY, hi.Y); maxZ = Math.Max(maxZ, hi.Z);
                unchecked { hash += Mix(Mix(lo.X, lo.Y, lo.Z, 1), hi.X, hi.Y, hi.Z); }
            }
            foreach (var c in part.Features())
            {
                var p = Rotate(o, c.Position) + t;
                unchecked { hash += Mix(p.X, p.Y, p.Z, (long)o.Transform(c.Face) * 2 + (long)c.Kind + 17); }
            }
            return new Signature(part.Definition?.Key, part.Ink,
                new SpatialPoint(minX, minY, minZ), new SpatialPoint(maxX, maxY, maxZ), hash);
        }

        static long Mix(long a, long b, long c, long d)
        {
            unchecked
            {
                ulong h = 1469598103934665603UL;
                h = (h ^ (ulong)a) * 1099511628211UL; h ^= h >> 29;
                h = (h ^ (ulong)b) * 1099511628211UL; h ^= h >> 31;
                h = (h ^ (ulong)c) * 1099511628211UL; h ^= h >> 27;
                h = (h ^ (ulong)d) * 1099511628211UL; h ^= h >> 33;
                return (long)(h * 0x9E3779B97F4A7C15UL);
            }
        }

        // Allocation-free equivalent of SpatialOrientation.Transform(point).
        internal static SpatialPoint Rotate(SpatialOrientation o, SpatialPoint p)
        {
            long x = 0, y = 0, z = 0;
            Put(ref x, ref y, ref z, o.X, p.X);
            Put(ref x, ref y, ref z, o.Y, p.Y);
            Put(ref x, ref y, ref z, o.Z, p.Z);
            return new SpatialPoint(x, y, z);
        }
        static void Put(ref long x, ref long y, ref long z, ConnectorFace face, long value)
        {
            int f = (int)face;
            long v = (f & 1) == 0 ? value : checked(-value);
            switch (f / 2) { case 0: x = v; break; case 1: y = v; break; default: z = v; break; }
        }

        static int IndexOf(SpatialOrientation o)
        {
            for (int i = 0; i < SpatialOrientation.All.Count; i++)
            {
                var c = SpatialOrientation.All[i];
                if (c.X == o.X && c.Y == o.Y && c.Z == o.Z) return i;
            }
            throw new InvalidOperationException("Unknown orientation");
        }

        static int[,] composition;
        // Index of the orientation "first b, then a".
        internal static int Compose(int a, int b)
        {
            if (composition == null)
            {
                var table = new int[24, 24];
                for (int i = 0; i < 24; i++)
                    for (int j = 0; j < 24; j++)
                    {
                        var A = SpatialOrientation.All[i]; var B = SpatialOrientation.All[j];
                        var x = A.Transform(B.Transform(ConnectorFace.PositiveX));
                        var y = A.Transform(B.Transform(ConnectorFace.PositiveY));
                        var z = A.Transform(B.Transform(ConnectorFace.PositiveZ));
                        table[i, j] = -1;
                        for (int k = 0; k < 24; k++)
                        {
                            var C = SpatialOrientation.All[k];
                            if (C.X == x && C.Y == y && C.Z == z) { table[i, j] = k; break; }
                        }
                    }
                composition = table;
            }
            return composition[a, b];
        }
    }
}
