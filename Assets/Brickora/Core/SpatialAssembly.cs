using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    // Immutable world-space snapshot of one part. Geometry and connector
    // transforms are supplied by the catalog/pose layer.
    public sealed class SpatialPart
    {
        public int Id {get;}
        public SpatialPartDefinition Definition {get;}
        public Ink Ink {get;}
        public SpatialPose Pose {get;}
        public IReadOnlyList<SpatialBounds> Bounds {get;}
        public IReadOnlyList<SpatialConnector> Connectors {get;}
        // Ports plus non-connecting marks, for comparing how parts look.
        internal IEnumerable<SpatialConnector> Features()
        {
            foreach(var port in Connectors)yield return port;
            if(Definition!=null)foreach(var mark in Definition.Marks)
            {
                var turned=Pose.Orientation.Transform(mark);
                yield return new SpatialConnector(turned.Position+Pose.Position,turned.Face,turned.Kind);
            }
        }
        public SpatialPart(int id,IEnumerable<SpatialBounds> bounds,IEnumerable<SpatialConnector> connectors)
            :this(id,bounds,connectors,null,default,default) {}
        internal SpatialPart(int id,IEnumerable<SpatialBounds> bounds,IEnumerable<SpatialConnector> connectors,SpatialPartDefinition definition,Ink ink,SpatialPose pose)
        {
            if(id<=0)throw new ArgumentOutOfRangeException(nameof(id));
            Id=id;Definition=definition;Ink=ink;Pose=pose;
            Bounds=new List<SpatialBounds>(bounds??throw new ArgumentNullException(nameof(bounds))).AsReadOnly();
            Connectors=new List<SpatialConnector>(connectors??throw new ArgumentNullException(nameof(connectors))).AsReadOnly();
        }
    }

    public sealed class SpatialAssembly
    {
        // Large figures are assembled from up to 1024 parts.
        public const int MaxParts=1024, HistoryLimit=256;
        readonly List<SpatialPart[]> undo=new List<SpatialPart[]>(),redo=new List<SpatialPart[]>();
        public bool CanUndo=>undo.Count!=0;
        public bool CanRedo=>redo.Count!=0;
        SpatialPart[] parts=Array.Empty<SpatialPart>();
        IReadOnlyList<SpatialPart> view=Array.AsReadOnly(Array.Empty<SpatialPart>());
        SpatialConnectivity graph;
        public SpatialAssembly()
        {
            SpatialConnectivity.TryBuild(Array.Empty<IReadOnlyList<SpatialConnector>>(),out graph);
        }
        public IReadOnlyList<SpatialPart> Parts=>view;
        public SpatialConnectivity Graph=>graph;

        // Full validation for snapshots of unknown provenance (restore, undo,
        // redo). Sweep-and-prune on X keeps collision checks near-linear for
        // large figures instead of testing every pair of volumes.
        static bool Validate(SpatialPart[] candidate,out SpatialConnectivity result)
        {
            result=null;
            if(candidate.Length>MaxParts)return false;
            var ids=new HashSet<int>();
            var volumes=new List<(SpatialBounds bounds,int part)>(candidate.Length);
            for(int i=0;i<candidate.Length;i++){
                var a=candidate[i];
                if(a==null||!ids.Add(a.Id)||a.Bounds.Count==0)return false;
                foreach(var volume in a.Bounds){
                    if(!volume.IsValid)return false;
                    volumes.Add((volume,i));
                }
            }
            volumes.Sort((a,b)=>a.bounds.Min.X.CompareTo(b.bounds.Min.X));
            for(int i=0;i<volumes.Count;i++){
                var a=volumes[i];
                for(int j=i+1;j<volumes.Count&&volumes[j].bounds.Min.X<a.bounds.Max.X;j++)
                    if(volumes[j].part!=a.part&&a.bounds.Intersects(volumes[j].bounds))return false;
            }
            return Connected(candidate,out result);
        }
        // The rest of the snapshot is already known to be valid: only the
        // changed part needs collision tests, then connectivity is rebuilt.
        static bool ValidateChanged(SpatialPart[] candidate,int changed,out SpatialConnectivity result)
        {
            result=null;
            if(candidate.Length>MaxParts||(uint)changed>=(uint)candidate.Length)return false;
            var part=candidate[changed];
            if(part==null||part.Bounds.Count==0)return false;
            for(int i=0;i<candidate.Length;i++){
                if(i==changed)continue;
                var other=candidate[i];
                if(other.Id==part.Id)return false;
                if(Collides(part,other))return false;
            }
            foreach(var volume in part.Bounds)if(!volume.IsValid)return false;
            return Connected(candidate,out result);
        }
        internal static bool Collides(SpatialPart a,SpatialPart b)
        {
            foreach(var volume in a.Bounds)
                foreach(var other in b.Bounds)
                    if(volume.Intersects(other))return true;
            return false;
        }
        // A model is held together when it is one connected piece, or when
        // every separate piece stands on the floor: the level of the lowest
        // part. That lets bricks stand side by side on the floor before a
        // later brick bridges them, as with real bricks on a table.
        static bool Connected(SpatialPart[] candidate,out SpatialConnectivity result)
        {
            var connectors=new IReadOnlyList<SpatialConnector>[candidate.Length];
            for(int i=0;i<candidate.Length;i++)connectors[i]=candidate[i].Connectors;
            if(!SpatialConnectivity.TryBuild(connectors,out result))return false;
            return result.IsConnected||Grounded(candidate,result);
        }
        internal static long Bottom(SpatialPart part)
        {
            long y=long.MaxValue;
            foreach(var volume in part.Bounds)y=Math.Min(y,volume.Min.Y);
            return y;
        }
        static bool Grounded(SpatialPart[] candidate,SpatialConnectivity graph)
        {
            long floor=long.MaxValue;
            var bottoms=new long[candidate.Length];
            for(int i=0;i<candidate.Length;i++){bottoms[i]=Bottom(candidate[i]);floor=Math.Min(floor,bottoms[i]);}
            var standing=new HashSet<int>();
            for(int i=0;i<candidate.Length;i++)if(bottoms[i]==floor)standing.Add(graph.ComponentOf(i));
            for(int i=0;i<candidate.Length;i++)if(!standing.Contains(graph.ComponentOf(i)))return false;
            return true;
        }
        void Apply(SpatialPart[] candidate,SpatialConnectivity next)
        {
            parts=candidate;view=Array.AsReadOnly(parts);graph=next;
            freeCache=null;freeCacheMoving=int.MinValue;
        }
        List<SpatialConnector> freeCache;
        int freeCacheMoving=int.MinValue;
        // Open connectors of the current snapshot, excluding one part (the
        // dragged one, -1 for none). Joints incident to that part are opened.
        // Cached per snapshot so a drag does not rebuild it every frame.
        internal IReadOnlyList<SpatialConnector> FreeConnectors(int moving)
        {
            if(freeCache!=null&&freeCacheMoving==moving)return freeCache;
            var blocked=new HashSet<(int,int)>();
            foreach(var joint in graph.Joints)
                if(joint.PartA!=moving&&joint.PartB!=moving)
                {
                    blocked.Add((joint.PartA,joint.ConnectorA));
                    blocked.Add((joint.PartB,joint.ConnectorB));
                }
            var world=new List<SpatialConnector>();
            for(int i=0;i<parts.Length;i++)
                if(i!=moving)
                    for(int j=0;j<parts[i].Connectors.Count;j++)
                        if(!blocked.Contains((i,j)))world.Add(parts[i].Connectors[j]);
            freeCache=world;freeCacheMoving=moving;
            return world;
        }
        // Cheap broad test used by drag previews before full validation.
        internal bool CollidesWithOthers(SpatialPart part,int ignoreIndex)
        {
            for(int i=0;i<parts.Length;i++)
                if(i!=ignoreIndex&&Collides(part,parts[i]))return true;
            return false;
        }
        static void Push(List<SpatialPart[]> stack,SpatialPart[] state)
        {
            if(stack.Count==HistoryLimit)stack.RemoveAt(0);
            stack.Add(state);
        }
        // changed: index of the only new/moved part; -2 means a removal from
        // a valid snapshot (no collision possible); -1 means full validation.
        bool Commit(SpatialPart[] candidate,int changed=-1)
        {
            SpatialConnectivity next;
            bool ok=changed>=0?ValidateChanged(candidate,changed,out next)
                :changed==-2?Connected(candidate,out next):Validate(candidate,out next);
            if(!ok)return false;
            Push(undo,parts);redo.Clear();Apply(candidate,next);return true;
        }
        bool Travel(List<SpatialPart[]> source,List<SpatialPart[]> destination)
        {
            if(source.Count==0)return false;
            var target=source[source.Count-1];
            if(!Validate(target,out var next))return false;
            source.RemoveAt(source.Count-1);Push(destination,parts);Apply(target,next);return true;
        }
        public bool Undo()=>Travel(undo,redo);
        public bool Redo()=>Travel(redo,undo);
        public bool Reset()=>parts.Length!=0&&Commit(Array.Empty<SpatialPart>());
        int Find(int id)=>Array.FindIndex(parts,p=>p.Id==id);
        SpatialPart[] Added(SpatialPart part)
        {
            var next=new SpatialPart[parts.Length+1];
            Array.Copy(parts,next,parts.Length);next[parts.Length]=part;return next;
        }
        SpatialPart[] Replaced(int index,SpatialPart part)
        {
            var next=(SpatialPart[])parts.Clone();next[index]=part;return next;
        }
        SpatialPart[] Removed(int index)
        {
            var next=new SpatialPart[parts.Length-1];
            Array.Copy(parts,0,next,0,index);
            Array.Copy(parts,index+1,next,index,parts.Length-index-1);return next;
        }
        public bool CanPlace(SpatialPart part)=>parts.Length<MaxParts&&part!=null&&ValidateChanged(Added(part),parts.Length,out _);
        public bool Place(SpatialPart part)=>parts.Length<MaxParts&&part!=null&&Commit(Added(part),parts.Length);
        bool ValidReplacement(int index,SpatialPart replacement)
        {
            if(index<0||replacement==null)return false;
            var original=parts[index];
            if(original.Id!=replacement.Id||ReferenceEquals(original,replacement))return false;
            if(original.Definition==null)return replacement.Definition==null;
            return ReferenceEquals(original.Definition,replacement.Definition)&&original.Ink==replacement.Ink&&!original.Pose.Equals(replacement.Pose);
        }
        public bool CanMove(int id,SpatialPose pose)
        {
            int index=Find(id);
            return index>=0&&parts[index].Definition!=null&&parts[index].Definition.TryCreate(id,parts[index].Ink,pose,out var replacement)&&CanMove(id,replacement);
        }
        public bool Move(int id,SpatialPose pose)
        {
            int index=Find(id);
            return index>=0&&parts[index].Definition!=null&&parts[index].Definition.TryCreate(id,parts[index].Ink,pose,out var replacement)&&Move(id,replacement);
        }
        public bool CanMove(int id,SpatialPart replacement)
        {
            int index=Find(id);
            return ValidReplacement(index,replacement)&&ValidateChanged(Replaced(index,replacement),index,out _);
        }
        public bool Move(int id,SpatialPart replacement)
        {
            int index=Find(id);
            return ValidReplacement(index,replacement)&&Commit(Replaced(index,replacement),index);
        }
        public bool CanRemove(int id)
        {
            int index=Find(id);return index>=0&&Connected(Removed(index),out _);
        }
        public bool Remove(int id)
        {
            int index=Find(id);return index>=0&&Commit(Removed(index),-2);
        }
        // Restore validates the complete model, independent of insertion order.
        public bool TryRestore(IEnumerable<SpatialPart> snapshot)
        {
            if(snapshot==null)return false;
            var staged=new List<SpatialPart>();
            foreach(var part in snapshot){
                if(staged.Count==MaxParts)return false;
                staged.Add(part);
            }
            var candidate=staged.ToArray();
            if(!Validate(candidate,out var next))return false;
            Apply(candidate,next);undo.Clear();redo.Clear();return true;
        }
    }
}
