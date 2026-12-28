using System.Collections.Generic;
using UnityEngine;

namespace Brickora
{
    // Builds the distant toy world out of simple brick shapes. Light and haze
    // are baked into vertex colours, so a whole world is one cheap draw call
    // plus a few moving things. The ring repeats every 120 degrees: the camera
    // turns a third as fast as the model and never meets a seam.
    internal sealed class ToyScenery
    {
        public sealed class Palette
        {
            public Color Top,Horizon,Ground,Near,Leaf,Leaf2,Trunk,Wall,Roof,Rock,Cloud,Accent,Accent2;
        }
        // Same order as the styles in Brickora.Core.WorldPlan.
        public enum Kind { Meadow, Seaside, Sunset, Candy, Forest, Snow, Night, Farm, Safari, Kingdom, Reef, Sweets, Dino, Spooky }

        static readonly Vector3 sun=new Vector3(-.45f,.8f,-.4f).normalized;
        readonly List<Vector3> vertices=new List<Vector3>();readonly List<Color> colors=new List<Color>();readonly List<int> triangles=new List<int>();
        readonly Palette palette;readonly System.Random random;
        float haze;
        public ToyScenery(Palette palette,int seed){this.palette=palette;random=new System.Random(seed);}
        public int VertexCount=>vertices.Count;
        float Range(float a,float b)=>a+(b-a)*(float)random.NextDouble();

        public Mesh Build(string name)
        {
            var mesh=new Mesh{name=name};if(vertices.Count>65000)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            vertices.Clear();colors.Clear();triangles.Clear();return mesh;
        }

        // -------- primitives; `at` is the centre of the bottom face --------
        Color Shade(Color c,Vector3 n)
        {
            float key=Mathf.Clamp01(Vector3.Dot(n,sun)*.75f+.25f),up=n.y*.5f+.5f;
            var lit=c*(Mathf.Lerp(.50f,.68f,up)+.42f*key);
            lit=Color.Lerp(lit,palette.Horizon,haze);lit.a=1;return lit;
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
        {
            var shade=Shade(color,Vector3.Cross(b-a,d-a).normalized);int s=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);for(int i=0;i<4;i++)colors.Add(shade);
            triangles.Add(s);triangles.Add(s+1);triangles.Add(s+2);triangles.Add(s);triangles.Add(s+2);triangles.Add(s+3);
        }
        public void Box(Vector3 at,Vector3 size,Color c,float turn=0,int studsX=0,int studsZ=0)
        {
            var q=Quaternion.Euler(0,turn,0);float x=size.x*.5f,y=size.y,z=size.z*.5f;
            Vector3 P(float px,float py,float pz)=>at+q*new Vector3(px,py,pz);
            Quad(P(-x,y,-z),P(-x,y,z),P(x,y,z),P(x,y,-z),c);
            Quad(P(-x,0,-z),P(-x,y,-z),P(x,y,-z),P(x,0,-z),c);Quad(P(x,0,z),P(x,y,z),P(-x,y,z),P(-x,0,z),c);
            Quad(P(-x,0,z),P(-x,y,z),P(-x,y,-z),P(-x,0,-z),c);Quad(P(x,0,-z),P(x,y,-z),P(x,y,z),P(x,0,z),c);
            for(int i=0;i<studsX;i++)for(int k=0;k<studsZ;k++)
            {
                float r=Mathf.Min(size.x/studsX,size.z/studsZ)*.29f;
                Lathe(P((i+.5f)/studsX*size.x-x,y,(k+.5f)/studsZ*size.z-z),c,8,new Vector2(r,0),new Vector2(r,r*.55f),new Vector2(0,r*.55f));
            }
        }
        // Profile (radius, height), bottom to top.
        public void Lathe(Vector3 at,Color c,int segments,params Vector2[] profile)
        {
            for(int p=0;p+1<profile.Length;p++)
            {
                var a=profile[p];var b=profile[p+1];var slope=new Vector2(b.y-a.y,a.x-b.x).normalized;int s=vertices.Count;
                for(int i=0;i<=segments;i++)
                {
                    float t=i*Mathf.PI*2f/segments;var d=new Vector3(Mathf.Cos(t),0,Mathf.Sin(t));var shade=Shade(c,(d*slope.x+Vector3.up*slope.y).normalized);
                    vertices.Add(at+d*a.x+Vector3.up*a.y);vertices.Add(at+d*b.x+Vector3.up*b.y);colors.Add(shade);colors.Add(shade);
                }
                for(int i=0;i<segments;i++){int v=s+i*2;triangles.Add(v);triangles.Add(v+1);triangles.Add(v+2);triangles.Add(v+1);triangles.Add(v+3);triangles.Add(v+2);}
            }
        }
        public void Drum(Vector3 at,float r,float h,Color c,int segments=14)=>Lathe(at,c,segments,new Vector2(0,0),new Vector2(r,0),new Vector2(r,h*.92f),new Vector2(r*.94f,h),new Vector2(0,h));
        public void Cone(Vector3 at,float r,float h,Color c,int segments=14)=>Lathe(at,c,segments,new Vector2(0,0),new Vector2(r,0),new Vector2(r,h*.08f),new Vector2(r*.12f,h),new Vector2(0,h));
        public void Ball(Vector3 at,float r,Color c,bool half=false,float squash=1f,int segments=14)
        {
            var profile=new List<Vector2>();int steps=half?5:8;
            for(int i=0;i<=steps;i++){float t=(half?0:-Mathf.PI*.5f)+(half?Mathf.PI*.5f:Mathf.PI)*i/steps;profile.Add(new Vector2(r*Mathf.Cos(t),(half?0:r*squash)+r*squash*Mathf.Sin(t)));}
            Lathe(at,c,segments,profile.ToArray());
        }
        // A round sweet in bands of two colours.
        void Striped(Vector3 at,float r,Color a,Color b,int bands=6)
        {
            for(int i=0;i<bands;i++)
            {
                float t0=-Mathf.PI*.5f+Mathf.PI*i/bands,t1=-Mathf.PI*.5f+Mathf.PI*(i+1)/bands,tm=(t0+t1)*.5f;
                Lathe(at,i%2==0?a:b,14,new Vector2(r*Mathf.Cos(t0),r+r*Mathf.Sin(t0)),new Vector2(r*Mathf.Cos(tm),r+r*Mathf.Sin(tm)),new Vector2(r*Mathf.Cos(t1),r+r*Mathf.Sin(t1)));
            }
        }
        void Pumpkin(Vector3 at,float r,bool simple=false)
        {
            Ball(at,r*.85f,palette.Accent,false,.8f,simple?9:12);
            if(!simple)for(int i=0;i<4;i++){float a=(i*90f+45f)*Mathf.Deg2Rad;Ball(at+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r*.38f,r*.62f,palette.Accent,false,.85f,9);}
            Drum(at+Vector3.up*r*1.25f,r*.12f,r*.42f,palette.Leaf2,6);
        }
        // Sloped roof brick: ridge along local X.
        void Roof(Vector3 at,Vector3 size,Color c,float turn)
        {
            var q=Quaternion.Euler(0,turn,0);float x=size.x*.5f,y=size.y,z=size.z*.5f,r=size.z*.12f;
            Vector3 P(float px,float py,float pz)=>at+q*new Vector3(px,py,pz);
            Quad(P(-x,0,-z),P(-x,y,-r),P(x,y,-r),P(x,0,-z),c);Quad(P(x,0,z),P(x,y,r),P(-x,y,r),P(-x,0,z),c);
            Quad(P(-x,y,-r),P(-x,y,r),P(x,y,r),P(x,y,-r),c);
            Quad(P(-x,0,z),P(-x,y,r),P(-x,y,-r),P(-x,0,-z),c);Quad(P(x,0,-z),P(x,y,-r),P(x,y,r),P(x,0,z),c);
        }

        // -------- things --------
        void Tree(Vector3 at,float s,Kind kind)
        {
            var leaf=random.Next(2)==0?palette.Leaf:palette.Leaf2;
            switch(kind)
            {
                case Kind.Forest:case Kind.Snow:
                    Drum(at,.28f*s,.9f*s,palette.Trunk,10);
                    for(int i=0;i<3;i++)Cone(at+Vector3.up*(.7f+i*.85f)*s,(1.25f-.32f*i)*s,1.35f*s,kind==Kind.Snow&&i==2?palette.Cloud:leaf);
                    break;
                case Kind.Seaside:
                    for(int i=0;i<5;i++)Drum(at+new Vector3(.05f*i*i*s*.6f,.55f*i*s,0),.2f*s,.6f*s,palette.Trunk,9);
                    var crown=at+new Vector3(.05f*16*s*.6f+.1f*s,2.8f*s,0);
                    for(int i=0;i<6;i++){float a=i*60f;var d=Quaternion.Euler(0,a,0)*Vector3.forward;Box(crown+d*.75f*s-Vector3.up*.12f*s,new Vector3(.5f*s,.16f*s,1.35f*s),i%2==0?palette.Leaf:palette.Leaf2,a);Box(crown+d*1.45f*s-Vector3.up*.42f*s,new Vector3(.42f*s,.16f*s,.6f*s),leaf,a);}
                    Drum(crown,.35f*s,.25f*s,palette.Leaf);
                    break;
                case Kind.Candy:
                    Drum(at,.14f*s,2f*s,palette.Cloud,9);
                    var q=at+Vector3.up*1.7f*s;Ball(q,.95f*s,leaf);Drum(q+Vector3.up*.72f*s,.98f*s,.45f*s,palette.Cloud,16);
                    break;
                case Kind.Sunset:
                    Drum(at,.42f*s,2.3f*s,leaf);Ball(at+Vector3.up*2.1f*s,.42f*s,leaf);
                    Box(at+new Vector3(.6f*s,1.05f*s,0),new Vector3(.9f*s,.4f*s,.4f*s),leaf);Drum(at+new Vector3(.95f*s,1.05f*s,0),.27f*s,1f*s,leaf,10);
                    Box(at+new Vector3(-.55f*s,.65f*s,0),new Vector3(.8f*s,.38f*s,.38f*s),leaf);Drum(at+new Vector3(-.85f*s,.65f*s,0),.25f*s,.8f*s,leaf,10);
                    break;
                case Kind.Night:
                    for(int i=0;i<3;i++){float a=i*2.1f;Cone(at+new Vector3(Mathf.Cos(a)*.5f*s,0,Mathf.Sin(a)*.5f*s),.38f*s,(1.3f+.6f*i)*s,i==1?palette.Accent:leaf,6);}
                    break;
                case Kind.Reef:
                    if(random.Next(2)==0)
                    {
                        // Seaweed: a swaying stack of round leaves.
                        float sway=Range(0,6.28f);
                        for(int i=0;i<7;i++)Drum(at+new Vector3(Mathf.Sin(sway+i*.9f)*.25f*s,.48f*i*s,Mathf.Cos(sway+i*.7f)*.12f*s),(.32f-.025f*i)*s,.52f*s,i%2==0?palette.Leaf:palette.Leaf2,9);
                    }
                    else
                    {
                        // Coral: a short stem with round branches tipped in yellow.
                        var coral=random.Next(2)==0?palette.Roof:palette.Accent;
                        Drum(at,.34f*s,1f*s,coral,10);Ball(at+Vector3.up*.85f*s,.32f*s,palette.Accent2);
                        for(int i=0;i<4;i++){var d=Quaternion.Euler(0,i*90f+Range(10,80),0)*Vector3.forward*.6f*s;float h=(1.2f+.4f*(i%2))*s;Drum(at+d,.17f*s,h,coral,8);Ball(at+d+Vector3.up*(h-.1f*s),.25f*s,palette.Accent2);}
                    }
                    break;
                case Kind.Sweets:
                    if(random.Next(2)==0)
                    {
                        // Ice cream: a wafer cone, two scoops and a cherry.
                        Lathe(at,Color.Lerp(palette.Wall,palette.Cloud,.25f),12,new Vector2(0,0),new Vector2(.12f*s,0),new Vector2(.62f*s,1.6f*s),new Vector2(0,1.6f*s));
                        Ball(at+Vector3.up*1.35f*s,.66f*s,palette.Leaf);Ball(at+Vector3.up*2.2f*s,.5f*s,palette.Leaf2);Ball(at+Vector3.up*3.12f*s,.16f*s,palette.Accent);
                    }
                    else
                    {
                        // Lollipop: a white stick under a striped round sweet.
                        Drum(at,.1f*s,2.1f*s,palette.Cloud,8);Striped(at+Vector3.up*1.9f*s,.8f*s,leaf,palette.Cloud);
                    }
                    break;
                case Kind.Dino:
                    if(random.Next(3)==0)
                    {
                        // Horsetails: tall thin ringed stems.
                        for(int i=0;i<4;i++){float a=i*1.6f;var d=new Vector3(Mathf.Cos(a)*.45f*s,0,Mathf.Sin(a)*.45f*s);float h=(1.8f+.5f*i)*s;for(int k=0;k<4;k++)Drum(at+d+Vector3.up*h*k/4f,(.17f-.02f*k)*s,h/4f,k%2==0?leaf:palette.Leaf2,7);}
                    }
                    else
                    {
                        // Cycad: a thick ringed trunk under a crown of long fronds.
                        for(int i=0;i<3;i++)Drum(at+Vector3.up*.5f*i*s,(.42f-.05f*i)*s,.5f*s,i%2==0?palette.Trunk:Color.Lerp(palette.Trunk,palette.Rock,.4f),10);
                        var top=at+Vector3.up*1.5f*s;
                        for(int i=0;i<7;i++){float a=i*360f/7;var d=Quaternion.Euler(0,a,0)*Vector3.forward;Box(top+d*.8f*s,new Vector3(.42f*s,.18f*s,1.5f*s),i%2==0?palette.Leaf:palette.Leaf2,a);Box(top+d*1.7f*s-Vector3.up*.3f*s,new Vector3(.34f*s,.16f*s,.7f*s),leaf,a);}
                        Ball(top,.38f*s,palette.Leaf2,true);
                    }
                    break;
                case Kind.Spooky:
                {
                    // A bare crooked tree: a leaning trunk with stubby branches.
                    float lean=Range(0,360);var dir=Quaternion.Euler(0,lean,0)*Vector3.forward;
                    for(int i=0;i<4;i++)Drum(at+dir*(.12f*i*i*s)+Vector3.up*.6f*i*s,(.3f-.05f*i)*s,.65f*s,palette.Trunk,8);
                    for(int i=0;i<3;i++)
                    {
                        float a=lean+90+i*120+Range(-20,20);var d=Quaternion.Euler(0,a,0)*Vector3.forward;var from=at+dir*(.12f*(i+1)*(i+1)*s)+Vector3.up*(.9f+.55f*i)*s;
                        Box(from+d*.1f*s,new Vector3(.14f*s,.14f*s,.9f*s),palette.Trunk,a);Box(from+d*.5f*s,new Vector3(.12f*s,.5f*s,.12f*s),palette.Trunk,a);
                    }
                    if(random.Next(3)==0)Pumpkin(at+Quaternion.Euler(0,lean+150,0)*Vector3.forward*.8f*s,.4f*s);
                    break;
                }
                case Kind.Safari:
                    // Acacia: a thin trunk under a wide flat crown.
                    Drum(at,.2f*s,1.7f*s,palette.Trunk,9);Box(at+new Vector3(.35f*s,1.2f*s,0),new Vector3(.8f*s,.18f*s,.18f*s),palette.Trunk,0);
                    Drum(at+Vector3.up*1.6f*s,1.6f*s,.32f*s,leaf,16);Drum(at+Vector3.up*1.9f*s,1.15f*s,.3f*s,leaf,14);
                    break;
                default:
                    // Stacked round leaves with studs, the Brickora tree.
                    Drum(at,.3f*s,1.1f*s,palette.Trunk,10);
                    Drum(at+Vector3.up*1f*s,1.15f*s,.75f*s,leaf);Drum(at+Vector3.up*1.72f*s,.95f*s,.7f*s,leaf);Ball(at+Vector3.up*2.4f*s,.72f*s,leaf,true);
                    break;
            }
        }
        void House(Vector3 at,float s,float turn,Kind kind=Kind.Meadow)
        {
            if(kind==Kind.Kingdom)
            {
                // A round tower with a pointed roof and a flag.
                Drum(at,1.05f*s,3.4f*s,palette.Wall,14);Drum(at+Vector3.up*3.4f*s,1.25f*s,.4f*s,palette.Wall,14);
                Cone(at+Vector3.up*3.8f*s,1.3f*s,2.2f*s,random.Next(2)==0?palette.Roof:palette.Accent,14);
                Box(at+Vector3.up*5.9f*s,new Vector3(.08f*s,1f*s,.08f*s),palette.Trunk);Box(at+new Vector3(.35f*s,6.5f*s,0),new Vector3(.6f*s,.38f*s,.06f*s),palette.Accent2,turn);
                return;
            }
            if(kind==Kind.Safari)
            {
                // A round hut with a grass roof.
                Drum(at,1.1f*s,1.4f*s,palette.Wall,14);Cone(at+Vector3.up*1.3f*s,1.55f*s,1.5f*s,palette.Leaf2,14);
                Box(at+Quaternion.Euler(0,turn,0)*new Vector3(0,0,-1.08f*s),new Vector3(.6f*s,1f*s,.1f*s),palette.Trunk,turn);
                return;
            }
            var q=Quaternion.Euler(0,turn,0);
            if(kind==Kind.Reef)
            {
                // A round shell house: a dome roof, a porthole and a coral chimney.
                Drum(at,1.3f*s,1.5f*s,palette.Wall,16);Ball(at+Vector3.up*1.4f*s,1.38f*s,palette.Roof,true,.85f);
                Box(at+q*new Vector3(0,0,-1.27f*s),new Vector3(.62f*s,1.05f*s,.12f*s),palette.Trunk,turn);
                Box(at+q*new Vector3(Mathf.Sin(.62f)*1.28f*s,.55f*s,-Mathf.Cos(.62f)*1.28f*s),new Vector3(.48f*s,.48f*s,.1f*s),new Color(.62f,.85f,.96f),turn-35);
                Drum(at+q*new Vector3(-.5f*s,2f*s,.3f*s),.2f*s,1f*s,palette.Accent,9);
                return;
            }
            if(kind==Kind.Sweets&&random.Next(2)==0)
            {
                // A cupcake house: a fluted wrapper, icing and a cherry.
                Lathe(at,palette.Accent2,16,new Vector2(0,0),new Vector2(1.1f*s,0),new Vector2(1.35f*s,1.4f*s),new Vector2(0,1.4f*s));
                Ball(at+Vector3.up*1.3f*s,1.45f*s,palette.Cloud,true,.7f);Ball(at+Vector3.up*2.15f*s,.8f*s,palette.Leaf,true,.8f);Ball(at+Vector3.up*2.75f*s,.24f*s,palette.Accent);
                Box(at+q*new Vector3(0,0,-1.18f*s),new Vector3(.55f*s,.95f*s,.1f*s),palette.Trunk,turn);
                return;
            }
            if(kind==Kind.Dino)
            {
                if(random.Next(2)==0)
                {
                    // A cave in a round rock.
                    Ball(at-Vector3.up*.1f*s,1.7f*s,palette.Rock,true,.8f);Ball(at+q*new Vector3(.95f*s,-.05f*s,.7f*s),.85f*s,Color.Lerp(palette.Rock,palette.Ground,.3f),true);
                    Box(at+q*new Vector3(0,0,-1.45f*s),new Vector3(.9f*s,.75f*s,.5f*s),new Color(.24f,.2f,.19f),turn);
                }
                else
                {
                    // A stone hut with a grass roof.
                    Drum(at,1.15f*s,1.3f*s,palette.Wall,12);Cone(at+Vector3.up*1.2f*s,1.6f*s,1.4f*s,palette.Leaf2,12);
                    Box(at+q*new Vector3(0,0,-1.12f*s),new Vector3(.6f*s,.95f*s,.1f*s),palette.Trunk,turn);
                }
                return;
            }
            if(kind==Kind.Spooky)
            {
                // A tall haunted house with a pointed tower, lit windows and a pumpkin.
                Box(at,new Vector3(2.4f*s,2.8f*s,2.2f*s),palette.Wall,turn);
                Roof(at+Vector3.up*2.8f*s,new Vector3(2.9f*s,1.5f*s,2.7f*s),palette.Roof,turn);
                var tower=at+q*new Vector3(1.35f*s,0,.2f*s);Drum(tower,.55f*s,3.9f*s,palette.Wall,10);Cone(tower+Vector3.up*3.9f*s,.75f*s,1.6f*s,palette.Roof,10);
                Box(at+q*new Vector3(-.5f*s,0,-1.12f*s),new Vector3(.6f*s,1.1f*s,.1f*s),palette.Trunk,turn);
                Box(at+q*new Vector3(.5f*s,.8f*s,-1.12f*s),new Vector3(.5f*s,.5f*s,.1f*s),palette.Cloud,turn);
                Box(at+q*new Vector3(-.5f*s,1.75f*s,-1.12f*s),new Vector3(.5f*s,.5f*s,.1f*s),palette.Cloud,turn);
                Box(at+q*new Vector3(1.35f*s,2.7f*s,-.33f*s),new Vector3(.3f*s,.4f*s,.1f*s),palette.Cloud,turn);
                Pumpkin(at+q*new Vector3(.55f*s,0,-1.7f*s),.36f*s);
                return;
            }
            var wall=random.Next(3)==0?palette.Accent2:palette.Wall;var roof=random.Next(3)==0?palette.Accent:palette.Roof;
            Box(at,new Vector3(3.2f*s,2f*s,2.4f*s),wall,turn);
            Box(at+q*new Vector3(-.6f*s,0,-1.22f*s),new Vector3(.7f*s,1.2f*s,.1f*s),palette.Trunk,turn);
            Box(at+q*new Vector3(.75f*s,.75f*s,-1.22f*s),new Vector3(.75f*s,.7f*s,.1f*s),new Color(.62f,.85f,.96f),turn);
            Roof(at+Vector3.up*2f*s,new Vector3(3.7f*s,1.6f*s,3.1f*s),roof,turn);
            Drum(at+q*new Vector3(1f*s,2.6f*s,.6f*s),.24f*s,1.3f*s,palette.Rock,9);
        }
        void Mountain(Vector3 at,float s,Kind kind)
        {
            if(kind==Kind.Sweets)
            {
                // A layer cake: round tiers of sponge and chocolate under thick icing.
                for(int i=0;i<4;i++){float r=s*(.5f-.1f*i),h=s*.16f,y=s*.19f*i;Drum(at+Vector3.up*y,r,h,i%2==0?palette.Rock:palette.Wall,24);Drum(at+Vector3.up*(y+h),r*1.03f,s*.035f,palette.Cloud,24);}
                Ball(at+Vector3.up*s*.76f,s*.07f,palette.Accent);
                return;
            }
            // Stepped courses of big bricks; the top ones carry snow or icing.
            int steps=6;float turn=Range(0,90);
            if(kind==Kind.Dino&&random.Next(2)==0)
            {
                // A volcano: stepped rock with a glowing top and a puff of smoke.
                for(int i=0;i<steps;i++){float w=s*(1f-i/(steps+1.2f)),h=s*.17f;Box(at+Vector3.up*h*i,new Vector3(w,h,w*.86f),i==steps-1?palette.Accent:i%2==0?palette.Rock:Color.Lerp(palette.Rock,palette.Trunk,.3f),turn);}
                var smoke=Color.Lerp(palette.Cloud,palette.Rock,.25f);var top=at+Vector3.up*s*.17f*steps;
                Ball(top,s*.07f,smoke);Ball(top+new Vector3(s*.06f,s*.12f,0),s*.09f,smoke);
                return;
            }
            for(int i=0;i<steps;i++)
            {
                float w=s*(1f-i/(steps+.6f)),h=s*.19f;bool cap=i>=steps-2&&kind!=Kind.Sunset&&kind!=Kind.Safari&&kind!=Kind.Dino&&kind!=Kind.Spooky;if(kind==Kind.Seaside||kind==Kind.Farm){h*=.62f;if(i==steps-1)break;}
                var q=Quaternion.Euler(0,turn,0);var shift=q*new Vector3(Range(-.05f,.05f)*s,0,Range(-.05f,.05f)*s);
                Box(at+shift+Vector3.up*h*i,new Vector3(w,h,w*.82f),cap?kind==Kind.Seaside||kind==Kind.Farm||kind==Kind.Reef?palette.Leaf:palette.Cloud:i%2==0?palette.Rock:Color.Lerp(palette.Rock,palette.Ground,.25f),turn,i==steps-1?2:0,2);
            }
        }
        // The little things in front: flowers, or what fits the world.
        void Little(Vector3 p,float size,Kind kind)
        {
            var c=random.Next(2)==0?palette.Accent:palette.Accent2;
            switch(kind)
            {
                case Kind.Reef:Ball(p,size*.9f,c,true,.6f,9);break;
                case Kind.Sweets:Ball(p,size*1.1f,c,true,1.1f,9);break;
                case Kind.Dino:Drum(p,size*1.3f,size*.35f,palette.Trunk,9);Ball(p+Vector3.up*size*.2f,size*.75f,palette.Wall,false,1.3f,9);break;
                case Kind.Spooky:Pumpkin(p,size*1.1f,true);break;
                default:Drum(p,size*.45f,size*.9f,palette.Leaf,7);Drum(p+Vector3.up*size*.9f,size,size*.7f,c,8);break;
            }
        }
        void Hill(Vector3 at,float s)=>Ball(at-Vector3.up*s*.05f,s,Color.Lerp(palette.Ground,palette.Leaf,.35f),true,.34f);

        // One world: three equal sectors.
        public Mesh Ring(Kind kind)
        {
            var things=new List<(int what,Vector3 at,float size,float turn)>();
            Vector3 Polar(float angle,float radius)=>new Vector3(Mathf.Sin(angle*Mathf.Deg2Rad)*radius,0,Mathf.Cos(angle*Mathf.Deg2Rad)*radius);
            for(int i=0;i<4;i++)things.Add((3,Polar(8+i*30+Range(-6,6),Range(104,118)),kind==Kind.Seaside?Range(17,25):Range(24,38),0));
            for(int i=0;i<6;i++)things.Add((2,Polar(i*20+Range(-5,5),Range(80,92)),Range(10,17),0));
            for(int i=0;i<4;i++)things.Add((1,Polar(12+i*30+Range(-7,7),Range(56,70)),Range(1.2f,1.7f),Range(-35,35)));
            for(int i=0;i<15;i++)things.Add((0,Polar(i*8+Range(-3,3),Range(48,78)),Range(1.2f,2f),Range(0,360)));
            for(int i=0;i<4;i++)things.Add((0,Polar(i*30+10+(i%2)*14,Range(40,46)),Range(.9f,1.2f),Range(0,360)));
            for(int i=0;i<16;i++)things.Add((4,Polar(i*7.5f+Range(-3,3),Range(30,56)),Range(.2f,.36f),0));
            for(int sector=0;sector<3;sector++)
            {
                var spin=Quaternion.Euler(0,sector*120,0);var saved=random.Next();
                foreach(var (what,at,size,turn) in things)
                {
                    var p=spin*at;haze=Mathf.Clamp01((at.magnitude-24f)/105f);haze=.14f+.74f*Mathf.Pow(haze,.7f);
                    float facing=Mathf.Atan2(p.x,p.z)*Mathf.Rad2Deg;
                    // By the sea everything stands on its own little beach.
                    if(kind==Kind.Seaside&&what<=1)Drum(p-Vector3.up*.12f,size*(what==1?3.4f:1.9f),.34f,palette.Near,18);
                    if(what==3)Mountain(p,size,kind);
                    else if(what==2)Hill(p,size);
                    else if(what==1){if(kind==Kind.Night||kind==Kind.Seaside&&size<1.35f)Tree(p,size*1.4f,kind);else House(p,size,facing+turn,kind);}
                    else if(what==0)Tree(p,size,kind);
                    else Little(p,size,kind);
                }
            }
            return Build("Toy world");
        }
        public Mesh Cloud(int variant,Color? tint=null)
        {
            haze=.55f;var c=tint??palette.Cloud;
            Box(new Vector3(0,0,0),new Vector3(6.4f,1.5f,2.6f),c,0,4,2);
            Box(new Vector3(-.4f+variant*.5f,1.5f,0),new Vector3(3.8f,1.3f,2.2f),c,0,3,2);
            Drum(new Vector3(-3.3f,-.1f,0),1.1f,1.5f,c);Drum(new Vector3(3.4f,-.1f,0),1.25f,1.3f,c);
            if(variant%2==0)Ball(new Vector3(.9f,2.6f,0),.9f,c,true);
            return Build("Toy cloud");
        }
        public Mesh Balloon()
        {
            haze=.16f;var a=palette.Accent;var b=palette.Accent2;
            for(int i=0;i<7;i++)
            {
                float t0=-1.15f+i*.385f,t1=t0+.385f;
                Lathe(new Vector3(0,4.2f,0),i%2==0?a:b,16,new Vector2(2.1f*Mathf.Cos(t0),2.3f*Mathf.Sin(t0)),new Vector2(2.1f*Mathf.Cos(Mathf.Min(t1,1.57f)),2.3f*Mathf.Sin(Mathf.Min(t1,1.57f))));
            }
            foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})Box(new Vector3(x*.42f,.7f,z*.42f),new Vector3(.07f,1.5f,.07f),palette.Trunk);
            Box(Vector3.zero,new Vector3(1.15f,.8f,1.15f),palette.Trunk);return Build("Toy balloon");
        }
        public Mesh Plane()
        {
            haze=.14f;var a=palette.Accent;
            Box(Vector3.zero,new Vector3(1f,1f,4.2f),a);Box(new Vector3(0,.1f,.5f),new Vector3(5.6f,.25f,1.2f),palette.Cloud,0,6,1);
            Box(new Vector3(0,.8f,-1.75f),new Vector3(2f,.2f,.7f),palette.Cloud);Box(new Vector3(0,.9f,-1.75f),new Vector3(.25f,1f,.7f),palette.Accent2);
            Box(new Vector3(0,1f,.4f),new Vector3(.8f,.6f,1.1f),new Color(.62f,.85f,.96f));Drum(new Vector3(0,.2f,2.1f),.3f,.6f,palette.Accent2,8);Box(new Vector3(0,.42f,2.35f),new Vector3(2f,.16f,.1f),palette.Trunk,0);
            return Build("Toy plane");
        }
        public Mesh Island(Kind kind)
        {
            haze=.26f;
            for(int i=0;i<3;i++)Drum(new Vector3(.12f*i,-1.15f-.68f*i,0),3.3f-.95f*i,.7f,i%2==0?palette.Rock:Color.Lerp(palette.Rock,palette.Trunk,.35f),16);
            Drum(new Vector3(0,-.5f,0),3.9f,.7f,palette.Ground,18);
            Tree(new Vector3(-1.4f,.2f,.4f),1.05f,kind);Tree(new Vector3(1.9f,.2f,-.5f),.8f,kind);
            if(kind!=Kind.Night)House(new Vector3(.7f,.2f,.9f),.6f,160,kind);
            return Build("Floating island");
        }
        public Mesh Star()
        {
            haze=0;Ball(Vector3.zero,.32f,palette.Cloud);return Build("Toy star");
        }
        public Mesh Moon()
        {
            haze=.04f;Ball(Vector3.zero,5.5f,palette.Cloud,false,1f,24);return Build("Toy moon");
        }
        // Underwater: bubbles rise, fish swim round, jellyfish drift.
        public Mesh Bubble()
        {
            haze=.3f;Ball(Vector3.zero,.3f,palette.Cloud,false,1f,10);return Build("Toy bubble");
        }
        public Mesh Fish()
        {
            haze=.14f;var a=palette.Accent2;var b=palette.Accent;var eye=new Color(.16f,.16f,.22f);
            Box(Vector3.zero,new Vector3(.9f,1.4f,2.4f),a);Box(new Vector3(0,-.01f,.35f),new Vector3(.96f,1.42f,.36f),b);
            Box(new Vector3(0,.15f,-1.55f),new Vector3(.14f,1.1f,.8f),b);Box(new Vector3(0,1.4f,-.2f),new Vector3(.12f,.45f,.9f),b);
            foreach(int x in new[]{-1,1})Box(new Vector3(x*.46f,.85f,.8f),new Vector3(.06f,.24f,.24f),eye);
            return Build("Toy fish");
        }
        public Mesh Jelly()
        {
            haze=.18f;var c=Color.Lerp(palette.Roof,palette.Cloud,.4f);
            Ball(new Vector3(0,3.2f,0),1.6f,c,true,.75f);Drum(new Vector3(0,3.05f,0),1.62f,.22f,Color.Lerp(c,palette.Cloud,.35f),16);
            for(int i=0;i<6;i++){float t=i*60f*Mathf.Deg2Rad;Box(new Vector3(Mathf.Cos(t)*.9f,.6f+.3f*(i%2),Mathf.Sin(t)*.9f),new Vector3(.14f,2.5f-.3f*(i%2),.14f),c);}
            return Build("Toy jellyfish");
        }
        // Spooky night: friendly ghosts drift, bats flap round.
        public Mesh Ghost()
        {
            haze=.12f;var c=new Color(.95f,.94f,1f);var eye=new Color(.22f,.18f,.32f);
            Drum(new Vector3(0,.45f,0),1.2f,1.9f,c,14);Ball(new Vector3(0,2.1f,0),1.2f,c,true);
            for(int i=0;i<6;i++){float t=i*60f*Mathf.Deg2Rad;Lathe(new Vector3(Mathf.Cos(t)*.78f,0,Mathf.Sin(t)*.78f),c,8,new Vector2(0,0),new Vector2(.44f,.5f),new Vector2(0,.5f));}
            foreach(int x in new[]{-1,1})Box(new Vector3(x*.4f,2.25f,-1.13f),new Vector3(.26f,.42f,.12f),eye);
            Box(new Vector3(0,1.6f,-1.17f),new Vector3(.34f,.3f,.1f),eye);
            return Build("Toy ghost");
        }
        public Mesh Bat()
        {
            haze=.12f;var c=Color.Lerp(palette.Trunk,palette.Top,.25f);
            Ball(Vector3.zero,.45f,c,false,1f,10);
            foreach(int x in new[]{-1,1})
            {
                Box(new Vector3(x*1.05f,.45f,0),new Vector3(1.7f,.12f,.9f),c);Box(new Vector3(x*2.15f,.38f,-.12f),new Vector3(.8f,.12f,.62f),c);
                Cone(new Vector3(x*.18f,.8f,.08f),.13f,.36f,c,6);Box(new Vector3(x*.14f,.55f,.42f),new Vector3(.1f,.1f,.06f),palette.Cloud);
            }
            return Build("Toy bat");
        }
        // Dino valley: a pterosaur glides round.
        public Mesh Ptero()
        {
            haze=.14f;var c=palette.Roof;var w=Color.Lerp(palette.Roof,palette.Accent2,.35f);
            Box(Vector3.zero,new Vector3(.7f,.6f,2.2f),c);Box(new Vector3(0,.22f,1.45f),new Vector3(.45f,.42f,1.1f),c);
            Box(new Vector3(0,.3f,2.35f),new Vector3(.2f,.16f,.9f),palette.Accent2);Box(new Vector3(0,.62f,1.05f),new Vector3(.12f,.32f,.8f),palette.Accent);
            foreach(int x in new[]{-1,1}){Box(new Vector3(x*1.9f,.4f,.2f),new Vector3(3.2f,.1f,1.3f),w);Box(new Vector3(x*3.9f,.36f,-.1f),new Vector3(1f,.1f,.7f),w);}
            return Build("Toy pterosaur");
        }
    }
}
