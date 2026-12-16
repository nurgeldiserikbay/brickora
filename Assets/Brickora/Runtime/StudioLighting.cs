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
            var keyPanel=new Panel(key,.36f,.20f);
            var fillPanel=new Panel(fill,.30f,.44f);
            var rimPanel=new Panel(rim,.15f,.42f);
            for(int face=0;face<6;face++){
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                    float u=2*(x+.5f)/size-1,v=2*(y+.5f)/size-1;
                    var dir=Direction((CubemapFace)face,u,v).normalized;
                    var color=Color.Lerp(new Color(.16f,.19f,.23f),new Color(.49f,.56f,.65f),Mathf.Clamp01(dir.y*.5f+.5f));
                    float a=keyPanel.Sample(dir);
                    float b=fillPanel.Sample(dir);
                    float c=rimPanel.Sample(dir);
                    color+=new Color(.9f,.84f,.74f)*a+new Color(.47f,.57f,.72f)*b+new Color(.65f,.62f,.56f)*c;
                    pixels[y*size+x]=SoftHighlight(color);
                }
                cube.SetPixels(pixels,(CubemapFace)face);
            }
            cube.Apply(true,true);
            return cube;
        }
        // Preserve warm/cool panel tint instead of clipping individual RGB channels.
        // An LDR shoulder keeps the cubemap compatible with mobile RGBA32 sampling.
        static Color SoftHighlight(Color color)
        {
            const float knee=.78f;
            float peak=Mathf.Max(color.r,Mathf.Max(color.g,color.b));
            if(peak>knee){
                float mapped=knee+(1f-knee)*(1f-Mathf.Exp(-(peak-knee)/(1f-knee)));
                float scale=mapped/peak;
                color.r*=scale;color.g*=scale;color.b*=scale;
            }
            color.a=1f;
            return color;
        }
        // Rounded rectangular light panels produce broad, readable plastic highlights.
        // Width and height are angular half extents expressed in tangent space.
        readonly struct Panel
        {
            readonly Vector3 center,right,up;
            readonly float width,height;
            public Panel(Vector3 center,float width,float height)
            {
                this.center=center;
                this.width=width;this.height=height;
                right=Vector3.Cross(Vector3.up,center).normalized;
                up=Vector3.Cross(center,right);
            }
            public float Sample(Vector3 ray)
            {
                float forward=Vector3.Dot(ray,center);
                if(forward<=0f)return 0f;
                float x=Vector3.Dot(ray,right)/(forward*width);
                float y=Vector3.Dot(ray,up)/(forward*height);
                float xx=x*x,yy=y*y;
                float edge=xx*xx+yy*yy;
                return 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.58f,1.5f,edge));
            }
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
