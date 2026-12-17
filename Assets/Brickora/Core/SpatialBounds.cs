using System;

namespace Brickora.Core
{
    // Half-open solid volume on the common integer lattice. Touching faces
    // are legal; positive-volume overlap is not. Connector protrusions are
    // represented separately by the connector contract.
    public readonly struct SpatialBounds
    {
        public readonly SpatialPoint Min, Max;
        public SpatialBounds(SpatialPoint min,SpatialPoint max)
        {
            if(min.X>=max.X||min.Y>=max.Y||min.Z>=max.Z)
                throw new ArgumentException("Bounds must have positive extent.");
            Min=min;Max=max;
        }
        public bool IsValid=>Min.X<Max.X&&Min.Y<Max.Y&&Min.Z<Max.Z;
        public bool Intersects(SpatialBounds other)=>
            IsValid&&other.IsValid&&Min.X<other.Max.X&&other.Min.X<Max.X
            &&Min.Y<other.Max.Y&&other.Min.Y<Max.Y
            &&Min.Z<other.Max.Z&&other.Min.Z<Max.Z;
        public SpatialBounds Transform(SpatialOrientation orientation,SpatialPoint translation)
        {
            if(!IsValid)throw new InvalidOperationException("Invalid bounds.");
            // Signed axis permutations map opposite corners to opposite corners.
            var a=orientation.Transform(Min)+translation;
            var b=orientation.Transform(Max)+translation;
            return new SpatialBounds(
                new SpatialPoint(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Min(a.Z,b.Z)),
                new SpatialPoint(Math.Max(a.X,b.X),Math.Max(a.Y,b.Y),Math.Max(a.Z,b.Z)));
        }
    }
}
