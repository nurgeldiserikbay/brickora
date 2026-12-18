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
        public const int MaxParts=216, HistoryLimit=256;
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

        static bool Validate(SpatialPart[] candidate,out SpatialConnectivity result)
        {
            result=null;
            if(candidate.Length>MaxParts)return false;
            var ids=new HashSet<int>();
            var connectors=new List<IReadOnlyList<SpatialConnector>>(candidate.Length);
            for(int i=0;i<candidate.Length;i++){
                var a=candidate[i];
                if(a==null||!ids.Add(a.Id)||a.Bounds.Count==0)return false;
                foreach(var volume in a.Bounds){
                    if(!volume.IsValid)return false;
                    for(int j=0;j<i;j++)
                        foreach(var other in candidate[j].Bounds)
                            if(volume.Intersects(other))return false;
                }
                connectors.Add(a.Connectors);
            }
            return SpatialConnectivity.TryBuild(connectors,out result)&&result.IsConnected;
        }
        void Apply(SpatialPart[] candidate,SpatialConnectivity next)
        {
            parts=candidate;view=Array.AsReadOnly(parts);graph=next;
        }
        static void Push(List<SpatialPart[]> stack,SpatialPart[] state)
        {
            if(stack.Count==HistoryLimit)stack.RemoveAt(0);
            stack.Add(state);
        }
        bool Commit(SpatialPart[] candidate)
        {
            if(!Validate(candidate,out var next))return false;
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
        public bool CanPlace(SpatialPart part)=>parts.Length<MaxParts&&Validate(Added(part),out _);
        public bool Place(SpatialPart part)=>parts.Length<MaxParts&&Commit(Added(part));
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
            return ValidReplacement(index,replacement)&&Validate(Replaced(index,replacement),out _);
        }
        public bool Move(int id,SpatialPart replacement)
        {
            int index=Find(id);
            return ValidReplacement(index,replacement)&&Commit(Replaced(index,replacement));
        }
        public bool CanRemove(int id)
        {
            int index=Find(id);return index>=0&&Validate(Removed(index),out _);
        }
        public bool Remove(int id)
        {
            int index=Find(id);return index>=0&&Commit(Removed(index));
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
