using UnityEngine;

namespace Brickora
{
    // Small, original procedural studio environment. No external texture downloads.
    internal static class StudioLighting
    {
        public static Cubemap CreateReflection()
        {
            const int size=64;
            var cube=new Cubemap(size,TextureFormat.RGBA32,true){name="Brickora studio reflection",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            var pixels=new Color[size*size];
            var key=new Vector3(-.55f,.8f,-.5f).normalized;
            var fill=new Vector3(.8f,.45f,.2f).normalized;
            var rim=new Vector3(.1f,.55f,.9f).normalized;
            for(int face=0;face<6;face++){
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                    float u=2*(x+.5f)/size-1,v=2*(y+.5f)/size-1;
                    var dir=Direction((CubemapFace)face,u,v).normalized;
                    var color=Color.Lerp(new Color(.16f,.19f,.23f),new Color(.49f,.56f,.65f),Mathf.Clamp01(dir.y*.5f+.5f));
                    float a=Mathf.Pow(Mathf.Max(0,Vector3.Dot(dir,key)),28);
                    float b=Mathf.Pow(Mathf.Max(0,Vector3.Dot(dir,fill)),14);
                    float c=Mathf.Pow(Mathf.Max(0,Vector3.Dot(dir,rim)),36);
                    color+=new Color(.9f,.84f,.74f)*a+new Color(.47f,.57f,.72f)*b+new Color(.65f,.62f,.56f)*c;
                    pixels[y*size+x]=new Color(Mathf.Clamp01(color.r),Mathf.Clamp01(color.g),Mathf.Clamp01(color.b),1);
                }
                cube.SetPixels(pixels,(CubemapFace)face);
            }
            cube.Apply(true,true);
            return cube;
        }
        static Vector3 Direction(CubemapFace face,float u,float v)
        {
            switch(face){
                case CubemapFace.PositiveX:return new Vector3(1,-v,-u);
                case CubemapFace.NegativeX:return new Vector3(-1,-v,u);
                case CubemapFace.PositiveY:return new Vector3(u,1,v);
                case CubemapFace.NegativeY:return new Vector3(u,-1,-v);
                case CubemapFace.PositiveZ:return new Vector3(u,-v,1);
                default:return new Vector3(-u,-v,-1);
            }
        }
    }
}
