#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using Brickora.Core;

namespace Brickora.Editor
{
    public static class GeometryAudit
    {
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
        [MenuItem("Brickora/Validate brick geometry")]
        public static void Validate()
        {
            int checkedMeshes=0,peakVertices=0,peakTriangles=0;
            foreach(Shape shape in Enum.GetValues(typeof(Shape)))
            for(int turn=0;turn<2;turn++){
                if(turn==1&&shape>PartRange.LastClassicShape)continue;
                var brick=new Brick(new Part(shape,Ink.Red),0,0,0,turn);
                var mesh=BrickGeometry.Create(brick.Part,brick.Turn,BrickGeometry.FullSegments);
                try{
                    var v=mesh.vertices;var n=mesh.normals;var t=mesh.triangles;
                    if(v.Length==0||v.Length!=n.Length||t.Length==0||t.Length%3!=0||mesh.subMeshCount!=1)
                        throw new Exception("Invalid mesh structure: "+shape);
                    var bounds=mesh.bounds;
                    if(!Finite(bounds.min)||!Finite(bounds.max)||Mathf.Abs(bounds.size.x-(brick.W-BrickGeometry.Gap))>.002f||
                       Mathf.Abs(bounds.size.z-(brick.D-BrickGeometry.Gap))>.002f||
                       bounds.min.y<-.002f||bounds.max.y>brick.Part.Height*BrickGeometry.LayerHeight+.16f)
                        throw new Exception("Invalid footprint: "+shape);
                    for(int i=0;i<v.Length;i++){
                        if(!Finite(v[i])||!Finite(n[i])||Mathf.Abs(n[i].magnitude-1)>.02f)
                            throw new Exception("Invalid vertex or normal: "+shape);
                    }
                    for(int i=0;i<t.Length;i+=3){
                        var a=t[i];var b=t[i+1];var c=t[i+2];
                        if(a<0||b<0||c<0||a>=v.Length||b>=v.Length||c>=v.Length)
                            throw new Exception("Invalid triangle index: "+shape);
                        var normal=Vector3.Cross(v[b]-v[a],v[c]-v[a]);
                        if(normal.sqrMagnitude>1e-12f&&Vector3.Dot(normal,n[a]+n[b]+n[c])<-.000001f)
                            throw new Exception("Reversed triangle: "+shape);
                    }
                    peakVertices=Math.Max(peakVertices,v.Length);peakTriangles=Math.Max(peakTriangles,t.Length/3);
                    checkedMeshes++;
                }finally{UnityEngine.Object.DestroyImmediate(mesh);}
            }
            Debug.Log("Brickora geometry audit passed: "+checkedMeshes+" meshes; peak "+peakVertices+" vertices, "+peakTriangles+" triangles per mesh.");
        }
    }
}
#endif
