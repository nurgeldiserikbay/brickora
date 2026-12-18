using System.Collections.Generic;
using UnityEngine;

namespace Brickora
{
    // Original procedural toy geometry. One combined mesh per footprint/height,
    // shared by every colour and instance. No internal physics bodies.
    public static class BrickGeometry
    {
        public const float Gap=.026f, LayerHeight=.32f;
        // Round-feature segment counts: full detail for normal levels, lite
        // for large figures where hundreds of bricks share the screen.
        public const int FullSegments=24, LiteSegments=12;
        const float Wall=.12f, Roof=.12f;
        public static Mesh Create(int width,int depth,int layers)=>Create(width,depth,layers,FullSegments);
        public static Mesh Create(int width,int depth,int layers,int segments)
        {
            segments=Mathf.Clamp(segments,8,48);
            int small=Mathf.Max(8,segments*5/6);
            float w=width-Gap,d=depth-Gap,h=layers*LayerHeight-.014f;
            var result=new List<CombineInstance>();
            var temporary=new HashSet<Mesh>();
            void Add(Mesh mesh,Vector3 position)
            {
                temporary.Add(mesh);
                result.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.Translate(position)});
            }
            void Shell(float x,float y,float z,float sx,float sy,float sz,float radius)
                =>Add(RoundedBox(new Vector3(sx,sy,sz),radius),new Vector3(x,y,z));
            float wallHeight=h-Roof;
            // Open bottom, rounded outer lip, structural roof and interior ribs.
            Shell(0,h-Roof*.5f,0,w,Roof,d,.035f);
            Shell(-(w-Wall)*.5f,wallHeight*.5f,0,Wall,wallHeight,d,.025f);
            Shell((w-Wall)*.5f,wallHeight*.5f,0,Wall,wallHeight,d,.025f);
            Shell(0,wallHeight*.5f,-(d-Wall)*.5f,w-2*Wall,wallHeight,Wall,.025f);
            Shell(0,wallHeight*.5f,(d-Wall)*.5f,w-2*Wall,wallHeight,Wall,.025f);
            // Solid studs with a curved shoulder instead of primitive cylinders.
            var stud=Lathe(new[]{new Vector2(0,0),new Vector2(.274f,0),new Vector2(.30f,.026f),
                    new Vector2(.30f,.112f),new Vector2(.298f,.125f),new Vector2(.291f,.137f),
                    new Vector2(.280f,.146f),new Vector2(.266f,.15f),new Vector2(0,.15f)},segments);
            for(int x=0;x<width;x++)for(int z=0;z<depth;z++)
                Add(stud,new Vector3(x+.5f-width*.5f,h-.008f,z+.5f-depth*.5f));
            // Clutch tubes between studs. Keep them clear of the incoming studs.
            if(width>1&&depth>1){
                var tube=Tube(.28f,.205f,wallHeight,segments);
                for(int x=1;x<width;x++)for(int z=1;z<depth;z++)
                    Add(tube,new Vector3(x-width*.5f,0,z-depth*.5f));
            }else if(depth>1){
                var tube=Tube(.13f,.085f,wallHeight,small);
                for(int z=1;z<depth;z++) Add(tube,new Vector3(0,0,z-depth*.5f));
            }else if(width>1){
                var tube=Tube(.13f,.085f,wallHeight,small);
                for(int x=1;x<width;x++) Add(tube,new Vector3(x-width*.5f,0,0));
            }
            var mesh=new Mesh{name=$"Brick {width}x{depth}x{layers}"+(segments<FullSegments?" lite":"")};
            mesh.CombineMeshes(result.ToArray(),true,true);
            mesh.RecalculateBounds();
            foreach(var m in temporary) { if(Application.isPlaying)Object.Destroy(m);else Object.DestroyImmediate(m); }
            return mesh;
        }
        public static Mesh RoundedBox(Vector3 size,float radius)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var tris=new List<int>();
            var half=size*.5f;float r=Mathf.Min(radius,Mathf.Min(half.x,Mathf.Min(half.y,half.z))*.8f);
            var inner=half-Vector3.one*r;
            Vector3[] n={Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
            Vector3[] u={Vector3.up,Vector3.forward,Vector3.forward,Vector3.right,Vector3.right,Vector3.up};
            Vector3[] v={Vector3.forward,Vector3.up,Vector3.right,Vector3.forward,Vector3.up,Vector3.right};
            float[] Axis(float h)=>new[]{-h,-h+r*.35f,-h+r,h-r,h-r*.35f,h};
            float Half(Vector3 axis)=>Vector3.Dot(half,new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)));
            for(int f=0;f<6;f++){
                int offset=vertices.Count;
                foreach(float y in Axis(Half(v[f])))foreach(float x in Axis(Half(u[f]))){
                    Vector3 p=n[f]*Half(n[f])+u[f]*x+v[f]*y;
                    Vector3 q=new Vector3(Mathf.Clamp(p.x,-inner.x,inner.x),Mathf.Clamp(p.y,-inner.y,inner.y),Mathf.Clamp(p.z,-inner.z,inner.z));
                    Vector3 normal=(p-q).normalized;vertices.Add(q+normal*r);normals.Add(normal);
                }
                for(int y=0;y<5;y++)for(int x=0;x<5;x++){
                    int i=offset+y*6+x;tris.Add(i);tris.Add(i+1);tris.Add(i+6);tris.Add(i+1);tris.Add(i+7);tris.Add(i+6);
                }
            }
            var m=new Mesh{name="Rounded shell"};m.SetVertices(vertices);m.SetNormals(normals);m.SetTriangles(tris,0);m.RecalculateBounds();return m;
        }
        static Mesh Tube(float outer,float inner,float height,int segments)
            {
            // Molded lead-in lip on both sides of the open clutch tube.
            // Preserve the existing outer envelope and minimum bore.
            float bevel=Mathf.Min(.012f,Mathf.Min((outer-inner)*.24f,height*.2f));
            return Lathe(new[]{
                new Vector2(inner+bevel,0),new Vector2(outer-bevel,0),
                new Vector2(outer,bevel),new Vector2(outer,height),
                new Vector2(inner,height),new Vector2(inner,bevel),
                new Vector2(inner+bevel,0)},segments);
        }
        static Mesh Lathe(Vector2[] profile,int segments)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var tris=new List<int>();
            // Reuse rings across smooth profile joins; preserve distinct normals at creases.
            // No UV seam is needed for these solid-colour meshes.
            var rings=new Dictionary<(int,Vector2),int>();
            var directions=new Vector3[segments];
            for(int j=0;j<segments;j++){
                float angle=2*Mathf.PI*j/segments;
                directions[j]=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            }
            int Ring(int index,Vector2 normal)
            {
                var key=(index,normal);
                if(rings.TryGetValue(key,out int existing))return existing;
                int start=vertices.Count;
                var point=profile[index];
                foreach(var radial in directions){
                    vertices.Add(radial*point.x+Vector3.up*point.y);
                    normals.Add(radial*normal.x+Vector3.up*normal.y);
                }
                rings.Add(key,start);
                return start;
            }
            for(int p=0;p<profile.Length-1;p++){
                var a=profile[p];var b=profile[p+1];var direction=b-a;
                if(direction.sqrMagnitude<.000001f)continue;
                var normal=new Vector2(direction.y,-direction.x).normalized;
                Vector2 SmoothNormal(int at)
                {
                    // Smooth only gentle transitions; keep the roof and tube lips crisp.
                    if(at<=0||at>=profile.Length-1||profile[at].x<=0)return normal;
                    var before=profile[at]-profile[at-1];
                    var after=profile[at+1]-profile[at];
                    var aNormal=new Vector2(before.y,-before.x).normalized;
                    var bNormal=new Vector2(after.y,-after.x).normalized;
                    return Vector2.Dot(aNormal,bNormal)>.65f?(aNormal+bNormal).normalized:normal;
                }
                var normalA=SmoothNormal(p);var normalB=SmoothNormal(p+1);
                int ringA=Ring(p,normalA),ringB=Ring(p+1,normalB);
                for(int j=0;j<segments;j++){
                    int next=(j+1)%segments;
                    if(a.x>0){tris.Add(ringA+j);tris.Add(ringB+j);tris.Add(ringA+next);}
                    if(b.x>0){tris.Add(ringB+j);tris.Add(ringB+next);tris.Add(ringA+next);}
                }
            }
            var m=new Mesh{name="Molded circular detail"};m.SetVertices(vertices);m.SetNormals(normals);m.SetTriangles(tris,0);m.RecalculateBounds();return m;
        }
    }
}
