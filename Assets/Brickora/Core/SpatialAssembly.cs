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
        // Commits use this; previews use the quicker Fits, which agrees.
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
            whole=null;without=null;
        }

        // What a placement check needs to know about the snapshot without
        // one part (the dragged one; -1 for none): where its connectors are
        // and which are taken, its separate pieces and which of them stand
        // on the floor, and its volumes sorted along X. Built once per
        // snapshot and drag, so a candidate pose only looks at itself.
        sealed class Surroundings
        {
            public int Excluded,Count,Pieces,Floating;
            public long Floor=long.MaxValue;
            public SpatialConnectivity Graph;
            public Dictionary<SpatialPoint,int> Head;
            public int[] Next,Owner,Index;
            public SpatialConnector[] Entry;
            public bool[] Stands;
            public HashSet<int> Ids;
            public SpatialBounds[] Volumes;
            public long[] VolumeMinX;
            public long Widest;
            public bool Sorted;
            public readonly List<int> Joined=new List<int>();
            // Does q overlap any volume? Only the slab of volumes that can
            // reach q along X is tested.
            public bool Hits(SpatialBounds q)
            {
                int start=0;
                if(Sorted)
                {
                    long from;
                    try{from=checked(q.Min.X-Widest);}catch(OverflowException){from=long.MinValue;}
                    int lo=0,hi=VolumeMinX.Length;
                    while(lo<hi){int mid=(lo+hi)>>1;if(VolumeMinX[mid]<from)lo=mid+1;else hi=mid;}
                    start=lo;
                }
                for(int i=start;i<Volumes.Length;i++)
                {
                    if(Sorted&&VolumeMinX[i]>=q.Max.X)break;
                    if(q.Intersects(Volumes[i]))return true;
                }
                return false;
            }
        }
        Surroundings whole,without;
        Surroundings Around(int excluded)
        {
            var cached=excluded<0?whole:without;
            if(cached!=null&&cached.Excluded==excluded)return cached;
            var graphOf=graph;
            if(excluded>=0)
            {
                // The dragged part keeps its slot without connectors, so part
                // indices stay those of the snapshot; it is a piece of its own.
                var lists=new IReadOnlyList<SpatialConnector>[parts.Length];
                for(int i=0;i<parts.Length;i++)lists[i]=i==excluded?(IReadOnlyList<SpatialConnector>)Array.Empty<SpatialConnector>():parts[i].Connectors;
                if(!SpatialConnectivity.TryBuild(lists,out graphOf))return null;
            }
            var s=new Surroundings{Excluded=excluded,Graph=graphOf,Count=parts.Length-(excluded>=0?1:0),
                Pieces=graphOf.ComponentCount-(excluded>=0?1:0),Ids=new HashSet<int>(),Stands=new bool[parts.Length]};
            var bottoms=new long[parts.Length];
            int connectors=0;
            var volumes=new List<SpatialBounds>();
            for(int i=0;i<parts.Length;i++)
            {
                if(i==excluded)continue;
                var part=parts[i];
                s.Ids.Add(part.Id);
                bottoms[i]=Bottom(part);s.Floor=Math.Min(s.Floor,bottoms[i]);
                connectors+=part.Connectors.Count;
                volumes.AddRange(part.Bounds);
            }
            for(int i=0;i<parts.Length;i++)if(i!=excluded&&bottoms[i]==s.Floor)s.Stands[graphOf.ComponentOf(i)]=true;
            var counted=new bool[parts.Length];
            for(int i=0;i<parts.Length;i++)
            {
                if(i==excluded)continue;
                int piece=graphOf.ComponentOf(i);
                if(counted[piece])continue;
                counted[piece]=true;
                if(!s.Stands[piece])s.Floating++;
            }
            s.Head=new Dictionary<SpatialPoint,int>(connectors);
            s.Next=new int[connectors];s.Owner=new int[connectors];s.Index=new int[connectors];s.Entry=new SpatialConnector[connectors];
            int k=0;
            for(int i=0;i<parts.Length;i++)
            {
                if(i==excluded)continue;
                var list=parts[i].Connectors;
                for(int j=0;j<list.Count;j++,k++)
                {
                    var c=list[j];
                    s.Owner[k]=i;s.Index[k]=j;s.Entry[k]=c;
                    s.Next[k]=s.Head.TryGetValue(c.Position,out int head)?head:-1;
                    s.Head[c.Position]=k;
                }
            }
            volumes.Sort((a,b)=>a.Min.X.CompareTo(b.Min.X));
            s.Volumes=volumes.ToArray();
            s.VolumeMinX=new long[s.Volumes.Length];
            s.Sorted=true;
            for(int i=0;i<s.Volumes.Length;i++)
            {
                s.VolumeMinX[i]=s.Volumes[i].Min.X;
                try{s.Widest=Math.Max(s.Widest,checked(s.Volumes[i].Max.X-s.Volumes[i].Min.X));}
                catch(OverflowException){s.Sorted=false;}
            }
            if(excluded<0)whole=s;else without=s;
            return s;
        }
        // The same answer as ValidateChanged on the snapshot with the part
        // added (or put in place of the excluded one), without rebuilding the
        // connections of the whole figure: the rest is known to be valid, so
        // only the new part's own connectors, volumes and pieces matter.
        bool Fits(SpatialPart part,int excluded)
        {
            if(part==null||part.Bounds.Count==0)return false;
            var s=Around(excluded);
            if(s==null)return ValidateChanged(excluded<0?Added(part):Replaced(excluded,part),excluded<0?parts.Length:excluded,out _);
            if(s.Count+1>MaxParts||s.Ids.Contains(part.Id))return false;
            foreach(var volume in part.Bounds)if(!volume.IsValid||s.Hits(volume))return false;
            var own=part.Connectors;
            for(int i=0;i<own.Count;i++)
            {
                var c=own[i];
                if(!c.IsValid)return false;
                for(int j=0;j<i;j++)
                {
                    var o=own[j];
                    if(o.Face==c.Face&&o.Kind==c.Kind&&o.Position.Equals(c.Position))return false;
                }
            }
            // A connector takes at most one mate, and only a free one.
            var joined=s.Joined;joined.Clear();
            for(int i=0;i<own.Count;i++)
            {
                var c=own[i];
                if(!s.Head.TryGetValue(c.Position,out int k))continue;
                int mate=-1;
                for(;k>=0;k=s.Next[k])
                {
                    if(!c.Mates(s.Entry[k]))continue;
                    if(mate>=0)return false;
                    mate=k;
                }
                if(mate<0)continue;
                if(s.Graph.IsOccupied(s.Owner[mate],s.Index[mate]))return false;
                int piece=s.Graph.ComponentOf(s.Owner[mate]);
                if(!joined.Contains(piece))joined.Add(piece);
            }
            // The new part joins the pieces it touches into one.
            if(s.Pieces-joined.Count+1<=1)return true;
            // Otherwise every piece must stand on the floor (see Grounded).
            long bottom=Bottom(part);
            if(bottom<s.Floor)return false;
            int floating=0;bool standing=false;
            foreach(int piece in joined)if(s.Stands[piece])standing=true;else floating++;
            return floating==s.Floating&&(bottom==s.Floor||standing);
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
        public bool CanPlace(SpatialPart part)=>parts.Length<MaxParts&&part!=null&&Fits(part,-1);
        // The full rebuild Fits stands in for; kept to check one against the other.
        internal bool CanPlaceFull(SpatialPart part)=>parts.Length<MaxParts&&part!=null&&ValidateChanged(Added(part),parts.Length,out _);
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
            return ValidReplacement(index,replacement)&&Fits(replacement,index);
        }
        internal bool CanMoveFull(int id,SpatialPart replacement)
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
