using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Brickora.Core;

namespace Brickora
{
    // The place a figure is built in. The figure stands free on a soft shadow;
    // behind it a toy world of brick trees, houses, mountains and clouds turns
    // slowly with the view. Every world of eight levels has its own light,
    // palette and decor.
    public sealed partial class BrickoraGame
    {
        const int BackdropLayer=11;
        static Color Rgb(int hex)=>Toy.Hex(hex);
        // Same order as Brickora.Core.Worlds names. Skies and floors stay
        // muted, so bricks of every colour stand out in front of them.
        static readonly ToyScenery.Palette[] palettes=
        {
            new ToyScenery.Palette{Top=Rgb(0x6fb4e8),Horizon=Rgb(0xe4f3f4),Ground=Rgb(0xb5d9a0),Near=Rgb(0xc9e4b4),Leaf=Rgb(0x6fb868),Leaf2=Rgb(0x92c96c),Trunk=Rgb(0xa27b5c),Wall=Rgb(0xfaf1dd),Roof=Rgb(0xe07a5f),Rock=Rgb(0x9db7c4),Cloud=Rgb(0xffffff),Accent=Rgb(0xf08a6c),Accent2=Rgb(0xf7cf6b)},
            new ToyScenery.Palette{Top=Rgb(0x58b8d6),Horizon=Rgb(0xe2f6f2),Ground=Rgb(0x8fd6d6),Near=Rgb(0xf2e3bd),Leaf=Rgb(0x5fb886),Leaf2=Rgb(0x8ccf7a),Trunk=Rgb(0xb58a62),Wall=Rgb(0xfdf6e6),Roof=Rgb(0x4f9fc9),Rock=Rgb(0xd9c49a),Cloud=Rgb(0xffffff),Accent=Rgb(0xf3836b),Accent2=Rgb(0xffe08a)},
            new ToyScenery.Palette{Top=Rgb(0xe88f7a),Horizon=Rgb(0xffe6bf),Ground=Rgb(0xe9b683),Near=Rgb(0xf0cba0),Leaf=Rgb(0x8aa86a),Leaf2=Rgb(0xa9b86c),Trunk=Rgb(0x9a6a50),Wall=Rgb(0xf9e3c4),Roof=Rgb(0xb9604f),Rock=Rgb(0xd08763),Cloud=Rgb(0xfff0da),Accent=Rgb(0x8f6fb0),Accent2=Rgb(0xf6c667)},
            new ToyScenery.Palette{Top=Rgb(0xd99ad6),Horizon=Rgb(0xffecf3),Ground=Rgb(0xf7c9dc),Near=Rgb(0xfbdde8),Leaf=Rgb(0xef8fb5),Leaf2=Rgb(0x8fd3c8),Trunk=Rgb(0xb98a78),Wall=Rgb(0xfff4e6),Roof=Rgb(0xb887d8),Rock=Rgb(0xe3b2dc),Cloud=Rgb(0xffffff),Accent=Rgb(0xf6a45f),Accent2=Rgb(0xfbe08b)},
            new ToyScenery.Palette{Top=Rgb(0x6fae9f),Horizon=Rgb(0xe3f0df),Ground=Rgb(0x9cc794),Near=Rgb(0xb7d6a6),Leaf=Rgb(0x4f9274),Leaf2=Rgb(0x6fa876),Trunk=Rgb(0x8a6a50),Wall=Rgb(0xd9b98c),Roof=Rgb(0x7d5a48),Rock=Rgb(0x93aaa4),Cloud=Rgb(0xf7fff4),Accent=Rgb(0xd9695a),Accent2=Rgb(0xf0c469)},
            new ToyScenery.Palette{Top=Rgb(0x86acd8),Horizon=Rgb(0xf0f7fc),Ground=Rgb(0xd9e8f3),Near=Rgb(0xe6f0f7),Leaf=Rgb(0x6b9d98),Leaf2=Rgb(0x86b3a6),Trunk=Rgb(0x8f7768),Wall=Rgb(0xe3c9a3),Roof=Rgb(0xc76a62),Rock=Rgb(0xa9bfd6),Cloud=Rgb(0xffffff),Accent=Rgb(0xe0705f),Accent2=Rgb(0xf5cf72)},
            new ToyScenery.Palette{Top=Rgb(0x2c2f6b),Horizon=Rgb(0x9a86cf),Ground=Rgb(0x7f78bd),Near=Rgb(0x958fcb),Leaf=Rgb(0x6f8fd6),Leaf2=Rgb(0x8f7ad6),Trunk=Rgb(0x6a5fa0),Wall=Rgb(0xb9b3e6),Roof=Rgb(0x7b63c4),Rock=Rgb(0x6d66ab),Cloud=Rgb(0xfff1c9),Accent=Rgb(0xf29bc0),Accent2=Rgb(0x8fe0e0)},
            // Farm: golden fields under a clear sky, red barn roofs.
            new ToyScenery.Palette{Top=Rgb(0x74bbe6),Horizon=Rgb(0xf4f6de),Ground=Rgb(0xd6d38c),Near=Rgb(0xe7dea6),Leaf=Rgb(0x78b55c),Leaf2=Rgb(0xb3c75a),Trunk=Rgb(0x9c7552),Wall=Rgb(0xfbefd8),Roof=Rgb(0xcf5a4b),Rock=Rgb(0xb4c49b),Cloud=Rgb(0xffffff),Accent=Rgb(0xe8664f),Accent2=Rgb(0xf6d25e)},
            // Safari: warm savanna, acacias and round huts.
            new ToyScenery.Palette{Top=Rgb(0x5aa9d6),Horizon=Rgb(0xfbe4b4),Ground=Rgb(0xe0c081),Near=Rgb(0xecd39e),Leaf=Rgb(0x96ad57),Leaf2=Rgb(0xc4b65c),Trunk=Rgb(0x8a6446),Wall=Rgb(0xf1dcb6),Roof=Rgb(0xc9875a),Rock=Rgb(0xc99b6c),Cloud=Rgb(0xfff6e8),Accent=Rgb(0xe9784f),Accent2=Rgb(0xf5c85a)},
            // Castle Kingdom: stone towers with purple roofs on green hills.
            new ToyScenery.Palette{Top=Rgb(0x8a9fe0),Horizon=Rgb(0xf0ebfa),Ground=Rgb(0xb7d1a5),Near=Rgb(0xd1e2c0),Leaf=Rgb(0x68a673),Leaf2=Rgb(0x92be74),Trunk=Rgb(0x8f6f5a),Wall=Rgb(0xe6dfd2),Roof=Rgb(0x7d6cc9),Rock=Rgb(0xa8aec6),Cloud=Rgb(0xffffff),Accent=Rgb(0xe06a7a),Accent2=Rgb(0xf3cd63)},
            // Underwater Reef: deep blue water over sand, seaweed and coral.
            new ToyScenery.Palette{Top=Rgb(0x2f7fb5),Horizon=Rgb(0xbfe6ea),Ground=Rgb(0xe3d3a4),Near=Rgb(0xeee0b8),Leaf=Rgb(0x4fae8c),Leaf2=Rgb(0x7cc796),Trunk=Rgb(0x9a7a62),Wall=Rgb(0xf7ecd9),Roof=Rgb(0xef8f86),Rock=Rgb(0x8fb3b9),Cloud=Rgb(0xf0fcff),Accent=Rgb(0xf47c62),Accent2=Rgb(0xffd66b)},
            // Candy Land: a baby-blue sky over mint and pink, cakes for hills.
            new ToyScenery.Palette{Top=Rgb(0x9fd4ec),Horizon=Rgb(0xfff1f6),Ground=Rgb(0xbfe9d6),Near=Rgb(0xfde2ec),Leaf=Rgb(0xf58fb4),Leaf2=Rgb(0xa7e3c8),Trunk=Rgb(0x8a5a44),Wall=Rgb(0xd29a68),Roof=Rgb(0xfff7f2),Rock=Rgb(0xf3b6cc),Cloud=Rgb(0xffffff),Accent=Rgb(0xf0607a),Accent2=Rgb(0xffd66e)},
            // Dino Valley: warm haze over ferns, stone huts and volcanoes.
            new ToyScenery.Palette{Top=Rgb(0x79b4c9),Horizon=Rgb(0xf6e9c8),Ground=Rgb(0xaac27a),Near=Rgb(0xc9d49a),Leaf=Rgb(0x4f9358),Leaf2=Rgb(0x8fb34e),Trunk=Rgb(0x86644a),Wall=Rgb(0xcdbb9c),Roof=Rgb(0xb5724f),Rock=Rgb(0x8c7a70),Cloud=Rgb(0xf7f1e6),Accent=Rgb(0xec6a3c),Accent2=Rgb(0xf6bf4f)},
            // Spooky Night: a friendly purple night, a big moon, pumpkins.
            new ToyScenery.Palette{Top=Rgb(0x261d45),Horizon=Rgb(0x8f72a8),Ground=Rgb(0x6e6488),Near=Rgb(0x847a9c),Leaf=Rgb(0x51466a),Leaf2=Rgb(0x7dbd6a),Trunk=Rgb(0x433857),Wall=Rgb(0x9a93b4),Roof=Rgb(0x4c3b6a),Rock=Rgb(0x5d5479),Cloud=Rgb(0xfff0c2),Accent=Rgb(0xf28a3a),Accent2=Rgb(0x9be08c)},
        };
        static int StyleIndex(int world)=>Worlds.Style(world)%palettes.Length;
        static ToyScenery.Palette PaletteOf(int world)=>palettes[StyleIndex(world)];
        // The daily figure shows its own world; free build the player's.
        int CurrentWorld=>Worlds.Of(DailyLevel&&dailySource>=0?dailySource:Special?Mathf.Clamp(campaignLevel,0,catalogCount-1):level);

        Camera backdropCamera;
        Transform backdropRoot;
        Material skyMaterial,sceneryMaterial;
        Mesh skyMesh,groundMesh;
        struct Drifter{public Transform view;public int kind;public float angle,radius,height,speed,phase;}
        // The scenery of two worlds stays built, the one played and the last
        // one looked at: a scene of another world opens and closes without
        // making its trees, houses and clouds again.
        sealed class Scenery{public int world;public Transform root;public readonly List<Drifter> drifters=new List<Drifter>();public readonly List<Mesh> meshes=new List<Mesh>();}
        readonly List<Scenery> sceneries=new List<Scenery>();
        static readonly List<Drifter> noDrifters=new List<Drifter>();
        Scenery shownScenery;
        List<Drifter> drifters=>shownScenery!=null?shownScenery.drifters:noDrifters;
        int worldPainted=-1;
        // The soft shadow a model stands on: one for the build, one for the sample.
        sealed class Floor{public Transform view;public Material material;public Texture2D map;public Vector3 at;public float radius;public IReadOnlyList<SpatialPart> parts;public Vector4 frame;}
        Floor buildFloor,modelFloor;
        Vector3 islandPosition;float islandRadius;bool islandPlaced;

        void CreateWorld()
        {
            backdropRoot=new GameObject("Toy world").transform;backdropRoot.position=new Vector3(0,-400,0);
            backdropCamera=new GameObject("Backdrop camera").AddComponent<Camera>();backdropCamera.transform.SetParent(backdropRoot,false);backdropCamera.transform.localPosition=new Vector3(0,6.2f,0);
            backdropCamera.depth=-1.5f;backdropCamera.cullingMask=1<<BackdropLayer;backdropCamera.clearFlags=CameraClearFlags.SolidColor;backdropCamera.fieldOfView=40;
            backdropCamera.nearClipPlane=.5f;backdropCamera.farClipPlane=260;backdropCamera.allowHDR=false;backdropCamera.allowMSAA=true;
            skyMaterial=new Material(Resources.Load<Shader>("BrickoraSky")){name="Brickora sky"};
            sceneryMaterial=new Material(Resources.Load<Shader>("BrickoraScenery")){name="Brickora scenery"};
            // Sky box around the backdrop camera; the shader paints by direction.
            skyMesh=new Mesh{name="Sky"};var corners=new Vector3[8];for(int i=0;i<8;i++)corners[i]=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)*120f;
            skyMesh.vertices=corners;skyMesh.triangles=new[]{0,1,3,0,3,2,4,6,7,4,7,5,0,2,6,0,6,4,1,5,7,1,7,3,2,3,7,2,7,6,0,4,5,0,5,1};skyMesh.RecalculateBounds();
            Backdrop("Sky",skyMesh,skyMaterial).localPosition=backdropCamera.transform.localPosition;
            groundMesh=new Mesh{name="Floor shadow"};
            groundMesh.vertices=new[]{new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1)};groundMesh.normals=new[]{Vector3.up,Vector3.up,Vector3.up,Vector3.up};
            groundMesh.uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};groundMesh.triangles=new[]{0,1,2,0,2,3};groundMesh.RecalculateBounds();
            buildFloor=MakeFloor(9);modelFloor=MakeFloor(8);
        }
        Floor MakeFloor(int layer)
        {
            var f=new Floor{material=new Material(Resources.Load<Shader>("BrickoraGround")){name="Brickora floor shadow"},map=new Texture2D(ContactSize,ContactSize,TextureFormat.R8,false,true){name="Contact shadow",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear}};
            f.view=new GameObject("Floor shadow").transform;f.view.gameObject.layer=layer;f.view.gameObject.AddComponent<MeshFilter>().sharedMesh=groundMesh;f.material.mainTexture=f.map;
            var r=f.view.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=f.material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;f.view.gameObject.SetActive(false);return f;
        }
        Transform Backdrop(string name,Mesh mesh,Material material,Transform parent=null)
        {
            var g=new GameObject(name);g.layer=BackdropLayer;g.transform.SetParent(parent!=null?parent:backdropRoot,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return g.transform;
        }

        void PaintWorld(int world)
        {
            worldPainted=world;var p=PaletteOf(world);var kind=(ToyScenery.Kind)StyleIndex(world);
            skyMaterial.SetColor("_Top",p.Top);skyMaterial.SetColor("_Horizon",p.Horizon);skyMaterial.SetColor("_Ground",p.Ground);skyMaterial.SetColor("_Near",p.Near);
            backdropCamera.backgroundColor=p.Horizon;buildCamera.backgroundColor=p.Horizon;
            // The world tints the bounce light a little, never the bricks' identity.
            Shader.SetGlobalColor("_ToySky",Color.Lerp(new Color(.44f,.48f,.55f),p.Top,.10f));
            Shader.SetGlobalColor("_ToyBounce",Color.Lerp(new Color(.25f,.235f,.23f),p.Ground*.45f,.35f));
            bool night=kind==ToyScenery.Kind.Night||kind==ToyScenery.Kind.Spooky,warm=kind==ToyScenery.Kind.Sunset||kind==ToyScenery.Kind.Safari||kind==ToyScenery.Kind.Dino;
            bool sea=kind==ToyScenery.Kind.Reef,spooky=kind==ToyScenery.Kind.Spooky;InkSky(night);
            Shader.SetGlobalColor("_ToyKey",night?new Color(.74f,.72f,.78f):warm?new Color(.84f,.72f,.58f):sea?new Color(.74f,.79f,.80f):new Color(.80f,.755f,.69f));
            var tint=p.Ground*.32f;tint.a=1;buildFloor.material.color=modelFloor.material.color=Color.Lerp(tint,new Color(.08f,.10f,.18f,1),.45f);

            // The scenery itself is the same every time for a world.
            shownScenery=sceneries.Find(x=>x.world==world);
            foreach(var s in sceneries)s.root.gameObject.SetActive(s==shownScenery);
            if(shownScenery!=null)return;
            int played=CurrentWorld;
            foreach(var s in sceneries.FindAll(x=>x.world!=played))ForgetScenery(s);
            var set=shownScenery=new Scenery{world=world,root=new GameObject("Scenery "+(world+1)).transform};sceneries.Add(set);
            set.root.gameObject.layer=BackdropLayer;set.root.SetParent(backdropRoot,false);
            Mesh Keep(Mesh m){set.meshes.Add(m);return m;}
            var maker=new ToyScenery(p,37+world*11);var random=new System.Random(world*7+3);float R(float a,float b)=>a+(b-a)*(float)random.NextDouble();
            Backdrop("Scenery",Keep(maker.Ring(kind)),sceneryMaterial,set.root);
            void Add(int type,Mesh mesh,float angle,float radius,float height,float speed,float scale)
            {
                var view=Backdrop(mesh.name,mesh,sceneryMaterial,set.root);view.localScale=Vector3.one*scale;
                set.drifters.Add(new Drifter{view=view,kind=type,angle=angle,radius=radius,height=height,speed=speed,phase=R(0,6.28f)});
            }
            if(night)
            {
                var star=Keep(maker.Star());for(int i=0;i<60;i++)Add(4,star,i*6+R(-2,2),R(90,110),R(14,58),0,R(.7f,1.9f));
                if(spooky){var moon=Keep(maker.Moon());for(int i=0;i<3;i++)Add(4,moon,i*120+38,108,27,0,1f);}
            }
            else if(sea)
            {
                // Under water bubbles rise from the sand instead of clouds.
                var bubble=Keep(maker.Bubble());for(int i=0;i<44;i++)Add(5,bubble,i*8.2f+R(-3,3),R(38,96),R(-2,4),R(1.4f,2.8f),R(.6f,1.7f));
            }
            else
            {
                var a=Keep(maker.Cloud(0));var b=Keep(maker.Cloud(1,kind==ToyScenery.Kind.Sweets?Color.Lerp(p.Cloud,p.Leaf,.35f):(Color?)null));
                for(int i=0;i<15;i++)Add(0,i%2==0?a:b,i*24+R(-6,6),R(58,96),R(20,42),R(.25f,.5f),R(1f,2f));
            }
            if(!sea){var island=Keep(maker.Island(kind));for(int i=0;i<3;i++)Add(1,island,i*120+20+R(-4,4),88,17+i*2f,0,1.35f);}
            var balloon=Keep(sea?maker.Jelly():spooky?maker.Ghost():maker.Balloon());for(int i=0;i<3;i++)Add(2,balloon,i*120+74+R(-6,6),70,17f+i*2.5f,.35f,1.05f);
            if(sea){var fish=Keep(maker.Fish());for(int i=0;i<4;i++)Add(3,fish,i*90+R(-20,20),R(56,84),R(12,30),R(2.2f,3.8f),R(.8f,1.3f));}
            else if(spooky){var bat=Keep(maker.Bat());for(int i=0;i<3;i++)Add(3,bat,i*120+R(-20,20),R(50,76),R(16,30),R(3f,4.4f),R(.8f,1.1f));}
            else if(kind==ToyScenery.Kind.Dino){var ptero=Keep(maker.Ptero());for(int i=0;i<2;i++)Add(3,ptero,i*180,R(62,80),R(22,30),R(2.6f,3.4f),R(.9f,1.2f));}
            else if(!night)Add(3,Keep(maker.Plane()),0,72,25,3.4f,.9f);
        }
        void ForgetScenery(Scenery s)
        {
            if(s.root!=null){s.root.gameObject.SetActive(false);Destroy(s.root.gameObject);}
            foreach(var m in s.meshes)if(m!=null)Destroy(m);sceneries.Remove(s);if(shownScenery==s)shownScenery=null;
        }

        void UpdateBackdrop()
        {
            // The world stands behind every screen; sheets and lists float on it.
            bool stage=homeOpen||libraryOpen||ModelOnStage;buildCamera.clearFlags=CameraClearFlags.Depth;
            referenceCamera.clearFlags=referenceCamera.targetTexture!=null?CameraClearFlags.SolidColor:CameraClearFlags.Depth;
            if(worldPainted!=ShownWorld)PaintWorld(ShownWorld);
            float time=reducedMotion?0:Time.unscaledTime,view=sceneOpen?sceneYaw:stage?modelYaw:yaw+(showcase?showcaseYaw:0),tilt=sceneOpen?scenePitch:stage?modelPitch:pitch,down=sceneOpen?Mathf.Clamp(6f+(tilt-30f)*.3f,2f,18f):homeOpen||libraryOpen?5f:Mathf.Clamp(9f+(tilt-34f)*.35f,2f,24f);
            backdropCamera.fieldOfView=Screen.width>Screen.height?34:46;
            backdropCamera.transform.localRotation=Quaternion.Euler(down,view/3f,0);
            foreach(var d in drifters)
            {
                // Bubbles (kind 5) wobble and rise, then start again at the sand.
                float angle=d.kind==5?d.angle+Mathf.Sin(time*.3f+d.phase)*1.5f:d.angle+time*d.speed,bob=d.kind==1||d.kind==2?Mathf.Sin(time*.5f+d.phase)*.7f:0;
                if(d.kind==5)bob=Mathf.Repeat(time*d.speed+d.phase*9f,62f);
                d.view.localPosition=new Vector3(Mathf.Sin(angle*Mathf.Deg2Rad)*d.radius,d.height+bob,Mathf.Cos(angle*Mathf.Deg2Rad)*d.radius);
                d.view.localRotation=Quaternion.Euler(d.kind==3?-4+3*Mathf.Sin(time*.6f):0,d.kind==3?angle+90:angle,d.kind==3?-10:0);
            }
        }

        float islandSnapLevel=-1;
        // Runs after SetCamera, before the frame renders.
        void UpdateWorld()
        {
            if(backdropRoot==null)return;
            UpdateBackdrop();
            bool sample=referenceCamera.enabled&&referenceCamera.targetTexture==null&&SpatialMode&&!collectionPreview;
            modelFloor.view.gameObject.SetActive(sample);
            if(sample)
            {
                var box=spatialTargetBounds;modelFloor.at=new Vector3(box.center.x,box.min.y,box.center.z);modelFloor.radius=Reach(box,box.center)+3.2f;
                modelFloor.view.position=referenceRoot.TransformPoint(modelFloor.at)+Vector3.down*.012f;modelFloor.view.localScale=Vector3.one*modelFloor.radius;
                QualitySettings.shadowDistance=spatialModelExtent*3f+CameraDistance;PaintContact(modelFloor,ReferenceParts());
            }
            bool shown=buildCamera.enabled&&SpatialMode;
            buildFloor.view.gameObject.SetActive(shown);
            if(!shown)return;
            // The floor stays under the lowest brick and never jumps while a
            // finger holds one; it only sinks to make room below the model.
            var target=spatialTargetBounds;var build=BuildCount>0?spatialBuildBounds:target;
            float floor=BuildCount>0?spatialBuildBounds.min.y:target.min.y;
            if(ghost!=null&&spatialGhostPart!=null&&spatialGhostValid)floor=Mathf.Min(floor,Bottom(spatialGhostPart)*.01f);
            float radius=Mathf.Max(Reach(target,target.center),Reach(build,build.center))+3.2f;
            var goal=new Vector3(build.center.x,floor,build.center.z);
            bool hold=spatialPointer>=0&&islandPlaced;
            if(hold){goal.x=islandPosition.x;goal.z=islandPosition.z;}
            float k=!islandPlaced||islandSnapLevel!=level||reducedMotion?1f:1f-Mathf.Exp(-11f*Time.unscaledDeltaTime);
            islandPosition=Vector3.Lerp(islandPosition,goal,k);islandRadius=Mathf.Lerp(islandRadius,radius,k);islandPlaced=true;islandSnapLevel=level;
            buildFloor.at=islandPosition;buildFloor.radius=islandRadius;
            // A model that drives takes its shadow along; one that flies leaves it.
            var under=buildRoot.TransformPoint(islandPosition);float up=Mathf.Max(0,under.y-islandPosition.y);under.y=islandPosition.y;
            buildFloor.view.position=under+Vector3.down*.012f;buildFloor.view.rotation=Quaternion.Euler(0,buildRoot.eulerAngles.y,0);buildFloor.view.localScale=Vector3.one*islandRadius*Mathf.Lerp(1f,.4f,up/12f);
            QualitySettings.shadowDistance=CameraDistance+spatialModelExtent+4f;
            PaintContact(buildFloor,spatialBuild.Parts);
        }
        static float Reach(Bounds b,Vector3 from)=>new Vector2(b.extents.x+Mathf.Abs(b.center.x-from.x),b.extents.z+Mathf.Abs(b.center.z-from.z)).magnitude;

        // Contact shadow: the footprint of the bricks near the floor, blurred.
        // Redrawn only when the build or the floor moves.
        const int ContactSize=64;
        readonly byte[] contactPixels=new byte[ContactSize*ContactSize];
        readonly float[] contactMap=new float[ContactSize*ContactSize],contactBlur=new float[ContactSize*ContactSize];
        void PaintContact(Floor f,IReadOnlyList<SpatialPart> parts)
        {
            var frame=new Vector4(f.at.x,f.at.y,f.at.z,f.radius);
            if(ReferenceEquals(f.parts,parts)&&(frame-f.frame).sqrMagnitude<.0004f)return;
            f.parts=parts;f.frame=frame;var at0=f.at;System.Array.Clear(contactMap,0,contactMap.Length);
            float scale=ContactSize*.5f/f.radius;
            foreach(var part in parts)foreach(var b in part.Bounds)
            {
                var lo=PointVector(b.Min);var hi=PointVector(b.Max);float strength=Mathf.Clamp01(1f-(lo.y-at0.y)/1.5f);if(strength<=0)continue;
                float x0=(lo.x-at0.x)*scale+ContactSize*.5f,x1=(hi.x-at0.x)*scale+ContactSize*.5f,z0=(lo.z-at0.z)*scale+ContactSize*.5f,z1=(hi.z-at0.z)*scale+ContactSize*.5f;
                for(int z=Mathf.Max(0,Mathf.FloorToInt(z0));z<Mathf.Min(ContactSize,Mathf.CeilToInt(z1));z++)for(int x=Mathf.Max(0,Mathf.FloorToInt(x0));x<Mathf.Min(ContactSize,Mathf.CeilToInt(x1));x++)
                {
                    float cover=Mathf.Clamp01(Mathf.Min(x+1,x1)-Mathf.Max(x,x0))*Mathf.Clamp01(Mathf.Min(z+1,z1)-Mathf.Max(z,z0));int at=z*ContactSize+x;
                    contactMap[at]=Mathf.Max(contactMap[at],strength*strength*cover);
                }
            }
            int reach=Mathf.Clamp(Mathf.RoundToInt(scale*.42f),1,6);for(int pass=0;pass<2;pass++){Blur(contactMap,contactBlur,reach,1,ContactSize);Blur(contactBlur,contactMap,reach,ContactSize,1);}
            for(int i=0;i<contactMap.Length;i++)contactPixels[i]=(byte)(Mathf.Clamp01(contactMap[i])*255);
            f.map.LoadRawTextureData(contactPixels);f.map.Apply(false);
        }
        static void Blur(float[] from,float[] to,int reach,int step,int line)
        {
            float weight=1f/(reach*2+1);
            for(int l=0;l<ContactSize;l++)
            {
                float sum=0;for(int i=0;i<=reach;i++)sum+=from[l*line+i*step];
                for(int i=0;i<ContactSize;i++)
                {
                    to[l*line+i*step]=sum*weight;
                    if(i+reach+1<ContactSize)sum+=from[l*line+(i+reach+1)*step];
                    if(i-reach>=0)sum-=from[l*line+(i-reach)*step];
                }
            }
        }

        // Before anything stands on the floor, bricks are held on it.
        bool TryIslandPose(Vector2 point,int orientation,out SpatialPose pose)
        {
            pose=default;
            if(!islandPlaced||!spatialProjection.TryPoseOnFloor(SpatialScreen(point),orientation,islandPosition.y,out var raw))return false;
            if(!spatialPuzzle.Catalog.TryCreate(spatialHeld.Shape.ToString(),1,spatialHeld.Ink,raw,out var part))return false;
            long floor=(long)System.Math.Round(islandPosition.y*SpatialCatalog.UnitsPerStud);var p=raw.Position;
            // The first brick stays on the island: near the horizon the floor
            // point runs far off, so hold it at the island's edge.
            var off=new Vector2(p.X*.01f-islandPosition.x,p.Z*.01f-islandPosition.z);float reach=Mathf.Max(.5f,islandRadius-1f);
            if(off.magnitude>reach){off=off.normalized*reach;p=new SpatialPoint((long)Mathf.Round((islandPosition.x+off.x)*100f),p.Y,(long)Mathf.Round((islandPosition.z+off.y)*100f));}
            pose=new SpatialPose(new SpatialPoint(p.X,p.Y+floor-Bottom(part),p.Z),orientation);return true;
        }

        void DestroyWorld()
        {
            foreach(var o in new Object[]{skyMaterial,sceneryMaterial,skyMesh,groundMesh,buildFloor?.material,buildFloor?.map,modelFloor?.material,modelFloor?.map})if(o!=null)Destroy(o);
            foreach(var s in sceneries)foreach(var m in s.meshes)if(m!=null)Destroy(m);
        }
    }
}
