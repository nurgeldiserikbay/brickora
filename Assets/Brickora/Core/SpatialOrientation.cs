using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    // Right-handed signed axis permutations. Identity is index zero.
    public readonly struct SpatialOrientation
    {
        readonly ConnectorFace x,y,z;
        readonly bool initialized;
        SpatialOrientation(ConnectorFace x,ConnectorFace y,ConnectorFace z)
        {this.x=x;this.y=y;this.z=z;initialized=true;}
        public static SpatialOrientation Identity=>default;
        public ConnectorFace X=>initialized?x:ConnectorFace.PositiveX;
        public ConnectorFace Y=>initialized?y:ConnectorFace.PositiveY;
        public ConnectorFace Z=>initialized?z:ConnectorFace.PositiveZ;
        public static IReadOnlyList<SpatialOrientation> All {get;}=Build();
        static IReadOnlyList<SpatialOrientation> Build()
        {
            var list=new List<SpatialOrientation>(24);
            for(int i=0;i<6;i++)for(int j=0;j<6;j++){
                int a=i/2,b=j/2;
                if(a==b)continue;
                int c=3-a-b;
                int sign=((i^j)&1)^((a+1)%3==b?0:1);
                list.Add(new SpatialOrientation((ConnectorFace)i,(ConnectorFace)j,(ConnectorFace)(2*c+sign)));
            }
            return list.AsReadOnly();
        }
        public ConnectorFace Transform(ConnectorFace face)
        {
            if((uint)face>5)throw new ArgumentOutOfRangeException(nameof(face));
            var axis= ((int)face/2) switch {0=>X,1=>Y,_=>Z};
            return (ConnectorFace)((int)axis^((int)face&1));
        }
        public SpatialPoint Transform(SpatialPoint p)
        {
            long[] v=new long[3];
            Set(v,X,p.X);Set(v,Y,p.Y);Set(v,Z,p.Z);
            return new SpatialPoint(v[0],v[1],v[2]);
        }
        static void Set(long[] v,ConnectorFace face,long value)
        {int f=(int)face;v[f/2]=(f&1)==0?value:checked(-value);}
        public SpatialConnector Transform(SpatialConnector connector)
        {
            if(!connector.IsValid)throw new ArgumentException("Invalid connector",nameof(connector));
            return new SpatialConnector(Transform(connector.Position),Transform(connector.Face),connector.Kind);
        }
        public SpatialOrientation Inverse()
        {
            foreach(var candidate in All)
                if(candidate.Transform(X)==ConnectorFace.PositiveX&&candidate.Transform(Y)==ConnectorFace.PositiveY&&candidate.Transform(Z)==ConnectorFace.PositiveZ)return candidate;
            throw new InvalidOperationException("Invalid orientation");
        }
    }
}
