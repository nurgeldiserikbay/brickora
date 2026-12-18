using Brickora.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Brickora
{
    // Original procedural toy geometry. One mesh per part shape and footprint,
    // shared by every colour and instance. No internal physics bodies. The
    // shapes themselves live in Core/BrickMeshes so the license-free preview
    // renderer and checks draw exactly what the game draws.
    public static class BrickGeometry
    {
        public const float Gap=BrickMeshes.Gap, LayerHeight=BrickMeshes.LayerHeight;
        // Round-feature segment counts: full detail for normal levels, lite
        // for large figures where hundreds of bricks share the screen.
        public const int FullSegments=BrickMeshes.FullSegments, LiteSegments=BrickMeshes.LiteSegments;
        public static Mesh Create(int width,int depth,int layers)=>Create(width,depth,layers,FullSegments);
        public static Mesh Create(int width,int depth,int layers,int segments)
            =>ToMesh(BrickMeshes.Brick(width,depth,layers,segments),$"Brick {width}x{depth}x{layers}"+(segments<FullSegments?" lite":""));
        public static Mesh Create(Part part,int turn,int segments)
        {
            var data=BrickMeshes.Create(part,turn,segments);
            return ToMesh(data,data.Name);
        }
        public static Mesh RoundedBox(Vector3 size,float radius)
            =>ToMesh(BrickMeshes.RoundedBox(new System.Numerics.Vector3(size.x,size.y,size.z),radius),"Rounded shell");
        static Mesh ToMesh(BrickMesh data,string name)
        {
            int count=data.VertexCount;
            var vertices=new Vector3[count];var normals=new Vector3[count];
            for(int i=0;i<count;i++){
                var p=data.Positions[i];var n=data.Normals[i];
                vertices[i]=new Vector3(p.X,p.Y,p.Z);normals[i]=new Vector3(n.X,n.Y,n.Z);
            }
            var mesh=new Mesh{name=name};
            if(count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=vertices;mesh.normals=normals;
            mesh.SetTriangles(data.Indices,0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
