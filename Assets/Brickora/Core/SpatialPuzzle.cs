using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    // A playable spatial target is connected without a platform. Legacy levels
    // that fail this contract remain playable in their original V1 mode.
    public sealed class SpatialStage
    {
        public string Name { get; }
        // Range in SpatialPuzzle.Target.
        public int Start { get; }
        public int Count { get; }
        public SpatialStage(string name, int start, int count) { Name = name ?? string.Empty; Start = start; Count = count; }
    }

    public sealed class SpatialPuzzle
    {
        public string Name { get; }
        public SpatialCatalog Catalog { get; }
        public IReadOnlyList<SpatialPart> Target { get; }
        public IReadOnlyList<SpatialStock> Supply { get; }
        // Build steps, like pages of an instruction booklet. Target is ordered
        // stage by stage; every stage prefix is a connected construction.
        public IReadOnlyList<SpatialStage> Stages { get; }
        readonly int[] stageOf;
        readonly string[] targetKey;
        SpatialPuzzle(string name, SpatialCatalog catalog, SpatialPart[] ordered, IReadOnlyList<SpatialStock> supply, SpatialStage[] stages)
        {
            Name = name; Catalog = catalog; Target = Array.AsReadOnly(ordered); Supply = supply;
            Stages = Array.AsReadOnly(stages);
            stageOf = new int[ordered.Length];
            for (int s = 0; s < stages.Length; s++)
                for (int i = stages[s].Start; i < stages[s].Start + stages[s].Count; i++) stageOf[i] = s;
            targetKey = Key(Target, SpatialOrientation.Identity);
        }
        public int StageOf(int targetIndex) => stageOf[targetIndex];
        // The same model and steps under another name (the daily figure's copy).
        public SpatialPuzzle Renamed(string name) =>
            string.IsNullOrWhiteSpace(name) ? this : new SpatialPuzzle(name, Catalog, Target.ToArray(), Supply, Stages.ToArray());
        // A puzzle with its own supply around a single target part: free build.
        public static SpatialPuzzle Sandbox(string name, SpatialCatalog catalog, SpatialPart seed, IEnumerable<SpatialStock> supply)
        {
            if (string.IsNullOrWhiteSpace(name) || catalog == null || seed == null || supply == null) return null;
            if (!catalog.TryGet(seed.Definition.Key, out var definition) || !ReferenceEquals(definition, seed.Definition)) return null;
            SpatialBuild build;
            try { build = new SpatialBuild(catalog, supply); }
            catch (ArgumentException) { return null; }
            return new SpatialPuzzle(name, catalog, new[] { seed }, build.Supply, new[] { new SpatialStage(string.Empty, 0, 1) });
        }
        public SpatialBuild CreateBuild() => new SpatialBuild(Catalog, Supply);
        public bool IsComplete(SpatialBuild build)
        {
            if (build == null || !ReferenceEquals(build.Catalog, Catalog) || build.Parts.Count != Target.Count) return false;
            foreach (var orientation in SpatialOrientation.All)
                if (Key(build.Parts, orientation).SequenceEqual(targetKey)) return true;
            return false;
        }

        public static bool TryCreate(string name, SpatialCatalog catalog, IEnumerable<SpatialPart> target, out SpatialPuzzle puzzle)
        {
            puzzle = null;
            if (target == null) return false;
            return TryCreateStaged(name, catalog, new[] { (string.Empty, target) }, out puzzle);
        }

        // Each stage must attach to the construction of all earlier stages
        // (the first stage must itself be connected), so following the steps
        // in order never requires a floating part.
        public static bool TryCreateStaged(string name, SpatialCatalog catalog,
            IEnumerable<(string name, IEnumerable<SpatialPart> parts)> stages, out SpatialPuzzle puzzle)
        {
            puzzle = null;
            if (catalog == null || stages == null || string.IsNullOrWhiteSpace(name)) return false;
            var pieces = new List<SpatialPart>();
            var pieceStage = new List<int>();
            var names = new List<string>();
            var supply = new Dictionary<(string,Ink),int>();
            foreach (var stage in stages)
            {
                if (stage.parts == null || stage.name == null) return false;
                int before = pieces.Count;
                foreach (var part in stage.parts)
                {
                    if (pieces.Count >= SpatialAssembly.MaxParts || part == null || part.Definition == null ||
                        !catalog.TryGet(part.Definition.Key, out var definition) || !ReferenceEquals(definition, part.Definition)) return false;
                    var key = (definition.Key, part.Ink);
                    supply.TryGetValue(key, out int n);
                    supply[key] = n+1;
                    pieces.Add(part);
                    pieceStage.Add(names.Count);
                }
                if (pieces.Count == before) return false;
                names.Add(stage.name);
            }
            if (pieces.Count == 0) return false;
            var stock = supply.OrderBy(x=>x.Key.Item1,StringComparer.Ordinal).ThenBy(x=>x.Key.Item2)
                .Select(x=>new SpatialStock(x.Key.Item1,x.Key.Item2,x.Value)).ToArray();
            var build = new SpatialBuild(catalog, stock);
            if (!build.TryRestore(pieces)) return false;
            // BFS through actual joints, not the original V1 insertion order.
            // Every prefix connects to its predecessor construction.
            var neighbors = new List<int>[pieces.Count];
            for(int i=0;i<neighbors.Length;i++) neighbors[i]=new List<int>();
            foreach(var j in build.Graph.Joints)
            { neighbors[j.PartA].Add(j.PartB); neighbors[j.PartB].Add(j.PartA); }
            foreach(var list in neighbors) list.Sort();
            var order = new List<SpatialPart>();
            var ranges = new SpatialStage[names.Count];
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            for (int s = 0; s < names.Count; s++)
            {
                int start = order.Count;
                // Seeds: the stage's parts that touch the earlier construction,
                // or its first part for the very first stage.
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (pieceStage[i] != s || seen.Contains(i)) continue;
                    bool seed = s == 0 ? order.Count == 0 && queue.Count == 0 : neighbors[i].Exists(n => seen.Contains(n) && pieceStage[n] < s);
                    if (seed && seen.Add(i)) queue.Enqueue(i);
                }
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue(); order.Add(pieces[i]);
                    foreach (int next in neighbors[i])
                        if (pieceStage[next] == s && seen.Add(next)) queue.Enqueue(next);
                }
                int count = order.Count - start;
                if (count != pieceStage.Count(x => x == s)) return false;
                ranges[s] = new SpatialStage(names[s], start, count);
            }
            if(order.Count!=pieces.Count)return false;
            puzzle = new SpatialPuzzle(name,catalog,order.ToArray(),build.Supply,ranges);
            return true;
        }

        public static bool TryFromLegacy(Puzzle legacy, out SpatialPuzzle puzzle)
        {
            puzzle = null;
            if (legacy?.Spatial != null) { puzzle = legacy.Spatial; return true; }
            if (legacy == null || legacy.Target.Count > SpatialAssembly.MaxParts) return false;
            var catalog = SpatialCatalog.Standard;
            int turned = Enumerable.Range(0,24).First(i=>SpatialOrientation.All[i].Y==ConnectorFace.PositiveY &&
                SpatialOrientation.All[i].Z==ConnectorFace.PositiveX);
            var pieces=new List<SpatialPart>();
            bool Append(Brick b)
            {
                if(!b.Part.IsValid)return false;
                long x=(long)b.X*SpatialCatalog.UnitsPerStud + b.W*SpatialCatalog.UnitsPerStud/2;
                long y=(long)b.Y*SpatialCatalog.UnitsPerLayer;
                long z=(long)b.Z*SpatialCatalog.UnitsPerStud + b.D*SpatialCatalog.UnitsPerStud/2;
                var pose=new SpatialPose(new SpatialPoint(x,y,z),b.Turn==0?0:turned);
                if(!catalog.TryCreate(b.Part.Shape.ToString(),pieces.Count+1,b.Part.Ink,pose,out var part))return false;
                pieces.Add(part);return true;
            }
            foreach(var b in legacy.Target)if(!Append(b))return false;
            if(TryCreate(legacy.Name,catalog,pieces,out puzzle))return true;
            // Only the exact three known disconnected legacy layouts receive
            // permanent structural connectors; no generic platform is added.
            var repairs=SpatialLevelRepairs.For(legacy);
            if(repairs.Length==0||repairs.Length>SpatialAssembly.MaxParts-pieces.Count)return false;
            foreach(var b in repairs)if(!Append(b))return false;
            return TryCreate(legacy.Name,catalog,pieces,out puzzle);
        }

        // Exact normalized geometry, including port directions and kinds.
        // IDs and insertion order do not matter; mirrored models are not
        // accepted unless a proper rotation actually makes them equivalent.
        // Decimal coordinates avoid overflow for the full Int64 lattice.
        static (decimal x,decimal y,decimal z) Rotate(SpatialPoint p, SpatialOrientation o)
        {
            var v=new decimal[3];
            Set(v,o.X,p.X);Set(v,o.Y,p.Y);Set(v,o.Z,p.Z);
            return(v[0],v[1],v[2]);
        }
        static void Set(decimal[] v,ConnectorFace f,long value)
        { int a=(int)f;v[a/2]=(a&1)==0?(decimal)value:-(decimal)value; }

        static (decimal x,decimal y,decimal z) Min((decimal x,decimal y,decimal z) a,(decimal x,decimal y,decimal z) b)
            =>(Math.Min(a.x,b.x),Math.Min(a.y,b.y),Math.Min(a.z,b.z));
        static (decimal x,decimal y,decimal z) Max((decimal x,decimal y,decimal z) a,(decimal x,decimal y,decimal z) b)
            =>(Math.Max(a.x,b.x),Math.Max(a.y,b.y),Math.Max(a.z,b.z));
        static string PointKey((decimal x,decimal y,decimal z) p,(decimal x,decimal y,decimal z) origin)
            =>FormattableString.Invariant($"{p.x-origin.x},{p.y-origin.y},{p.z-origin.z}");

        static string[] Key(IReadOnlyList<SpatialPart> parts, SpatialOrientation orientation)
        {
            var origin=(decimal.MaxValue,decimal.MaxValue,decimal.MaxValue);
            foreach(var part in parts)
                foreach(var b in part.Bounds)
                    origin=Min(origin,Min(Rotate(b.Min,orientation),Rotate(b.Max,orientation)));
            var entries=new string[parts.Count];
            for(int i=0;i<parts.Count;i++)
            {
                var part=parts[i];
                var volumes=part.Bounds.Select(b=>{
                    var a=Rotate(b.Min,orientation);var c=Rotate(b.Max,orientation);
                    return PointKey(Min(a,c),origin)+":"+PointKey(Max(a,c),origin);
                }).OrderBy(x=>x,StringComparer.Ordinal);
                var ports=part.Features().Select(c=>PointKey(Rotate(c.Position,orientation),origin)+":"+((int)orientation.Transform(c.Face))+":"+((int)c.Kind))
                    .OrderBy(x=>x,StringComparer.Ordinal);
                string id=part.Definition.Key;
                entries[i]=FormattableString.Invariant($"{id.Length}:{id}|{(int)part.Ink}|")+string.Join(";",volumes)+"|"+string.Join(";",ports);
            }
            Array.Sort(entries,StringComparer.Ordinal);
            return entries;
        }
    }
}
