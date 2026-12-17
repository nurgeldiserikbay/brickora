using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    // Coordinates use a shared integer lattice; callers define its physical unit.
    public readonly struct SpatialPoint : IEquatable<SpatialPoint>
    {
        public readonly long X,Y,Z;
        public SpatialPoint(long x,long y,long z){X=x;Y=y;Z=z;}
        public bool Equals(SpatialPoint p)=>X==p.X&&Y==p.Y&&Z==p.Z;
        public override bool Equals(object obj)=>obj is SpatialPoint p&&Equals(p);
        public override int GetHashCode()=>unchecked((X.GetHashCode()*397^Y.GetHashCode())*397^Z.GetHashCode());
        public static SpatialPoint operator +(SpatialPoint a,SpatialPoint b)=>new SpatialPoint(checked(a.X+b.X),checked(a.Y+b.Y),checked(a.Z+b.Z));
        public static SpatialPoint operator -(SpatialPoint a,SpatialPoint b)=>new SpatialPoint(checked(a.X-b.X),checked(a.Y-b.Y),checked(a.Z-b.Z));
    }
    public enum ConnectorFace { PositiveX, NegativeX, PositiveY, NegativeY, PositiveZ, NegativeZ }
    public enum ConnectorKind { Stud, Socket }
    public readonly struct SpatialConnector
    {
        public readonly SpatialPoint Position;
        public readonly ConnectorFace Face;
        public readonly ConnectorKind Kind;
        public SpatialConnector(SpatialPoint position,ConnectorFace face,ConnectorKind kind)
        {Position=position;Face=face;Kind=kind;}
        public bool IsValid=>(uint)Face<=5&&(uint)Kind<=1;
        public bool Compatible(SpatialConnector other)=>IsValid&&other.IsValid&&Kind!=other.Kind&&((int)Face^1)==(int)other.Face;
        public bool Mates(SpatialConnector other)=>Compatible(other)&&Position.Equals(other.Position);
    }
    public static class SpatialConnections
    {
        // Input connectors are already oriented, in world and local coordinates respectively.
        // Return distinct translations that align at least one complementary pair.
        // Collision and occupancy checks belong to the assembly layer, not this primitive.
        public static IEnumerable<SpatialPoint> SnapTranslations(IReadOnlyList<SpatialConnector> world,IReadOnlyList<SpatialConnector> local)
        {
            if(world==null)throw new ArgumentNullException(nameof(world));
            if(local==null)throw new ArgumentNullException(nameof(local));
            var seen=new HashSet<SpatialPoint>();
            foreach(var a in world)
                foreach(var b in local)
                    if(a.Compatible(b)){
                        SpatialPoint delta;
                        try{delta=a.Position-b.Position;}catch(OverflowException){continue;}
                        if(seen.Add(delta))yield return delta;
                    }
        }
    }
}
