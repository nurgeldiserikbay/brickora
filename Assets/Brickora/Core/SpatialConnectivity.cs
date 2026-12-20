using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    // Each list represents a distinct placed part, with world-space connectors.
    // Connector index pairs are stable for the lifetime of this snapshot.
    public readonly struct SpatialJoint
    {
        public readonly int PartA,ConnectorA,PartB,ConnectorB;
        public SpatialJoint(int partA,int connectorA,int partB,int connectorB)
        {PartA=partA;ConnectorA=connectorA;PartB=partB;ConnectorB=connectorB;}
    }

    public sealed class SpatialConnectivity
    {
        readonly IReadOnlyList<SpatialJoint> joints;
        readonly HashSet<(int,int)> occupied;
        readonly int[] components;
        readonly int[] connectorCounts;
        public IReadOnlyList<SpatialJoint> Joints=>joints;
        public int ComponentCount {get;}
        public bool IsConnected=>ComponentCount<=1;
        public int PartCount=>components.Length;

        SpatialConnectivity(List<SpatialJoint> joints,HashSet<(int,int)> occupied,int[] components,int[] connectorCounts,int count)
        {this.joints=joints.AsReadOnly();this.occupied=occupied;this.components=components;this.connectorCounts=connectorCounts;ComponentCount=count;}

        public bool IsOccupied(int part,int connector)
        {
            if(part<0||part>=PartCount||connector<0||connector>=connectorCounts[part])
                throw new ArgumentOutOfRangeException();
            return occupied.Contains((part,connector));
        }
        // Component label of a part (equal labels: same connected piece).
        public int ComponentOf(int part)
        {
            if(part<0||part>=PartCount)throw new ArgumentOutOfRangeException();
            return components[part];
        }
        public bool AreConnected(int a,int b)
        {
            if(a<0||b<0||a>=PartCount||b>=PartCount)throw new ArgumentOutOfRangeException();
            return components[a]==components[b];
        }

        // Reject invalid, duplicate or ambiguous connectors rather than choosing
        // a mate arbitrarily. A connector can have at most one mate.
        public static bool TryBuild(IReadOnlyList<IReadOnlyList<SpatialConnector>> parts,out SpatialConnectivity graph)
        {
            graph=null;
            if(parts==null)return false;
            var byPosition=new Dictionary<SpatialPoint,List<(int part,int index,SpatialConnector connector)>>();
            var counts=new int[parts.Count];
            for(int p=0;p<parts.Count;p++){
                var part=parts[p];
                if(part==null)return false;
                counts[p]=part.Count;
                var unique=new HashSet<(SpatialPoint,ConnectorFace,ConnectorKind)>();
                for(int i=0;i<part.Count;i++){
                    var c=part[i];
                    if(!c.IsValid||!unique.Add((c.Position,c.Face,c.Kind)))return false;
                    if(!byPosition.TryGetValue(c.Position,out var bucket)){
                        bucket=new List<(int,int,SpatialConnector)>();
                        byPosition.Add(c.Position,bucket);
                    }
                    bucket.Add((p,i,c));
                }
            }
            var joints=new List<SpatialJoint>();
            var occupied=new HashSet<(int,int)>();
            var parent=new int[parts.Count];
            for(int i=0;i<parent.Length;i++)parent[i]=i;
            int count=parent.Length;
            foreach(var bucket in byPosition.Values)
                for(int i=0;i<bucket.Count;i++)
                    for(int j=i+1;j<bucket.Count;j++){
                        var a=bucket[i];var b=bucket[j];
                        if(a.part==b.part||!a.connector.Mates(b.connector))continue;
                        if(!occupied.Add((a.part,a.index))||!occupied.Add((b.part,b.index)))return false;
                        joints.Add(new SpatialJoint(a.part,a.index,b.part,b.index));
                        int ra=Root(parent,a.part),rb=Root(parent,b.part);
                        if(ra!=rb){parent[rb]=ra;count--;}
                    }
            for(int i=0;i<parent.Length;i++)parent[i]=Root(parent,i);
            joints.Sort((a,b)=>{
                int c=a.PartA.CompareTo(b.PartA);if(c!=0)return c;
                c=a.ConnectorA.CompareTo(b.ConnectorA);if(c!=0)return c;
                c=a.PartB.CompareTo(b.PartB);return c!=0?c:a.ConnectorB.CompareTo(b.ConnectorB);
            });
            graph=new SpatialConnectivity(joints,occupied,parent,counts,count);
            return true;
        }

        // Rebuild a proposed graph after removing one part. No live state is
        // mutated; empty and single-part constructions are legal.
        public static bool CanDetach(IReadOnlyList<IReadOnlyList<SpatialConnector>> parts,int index)
        {
            if(parts==null||index<0||index>=parts.Count)return false;
            var remaining=new List<IReadOnlyList<SpatialConnector>>(parts.Count-1);
            for(int i=0;i<parts.Count;i++)if(i!=index)remaining.Add(parts[i]);
            return TryBuild(remaining,out var graph)&&graph.IsConnected;
        }
        static int Root(int[] parent,int i)
        {
            while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}
            return i;
        }
    }
}
