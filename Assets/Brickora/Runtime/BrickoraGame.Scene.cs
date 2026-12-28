using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Brickora.Core;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;
using UiImage = UnityEngine.UIElements.Image;

namespace Brickora
{
    // Every world is one scene: its twelve figures stand together on a toy
    // ground, each at its own place. A figure that is built stands there in
    // colour, one still to build only as a pale shadow, so the scene fills up
    // level by level. Each figure is a few combined meshes, one per colour,
    // so even a big scene costs a few draw calls.
    public sealed partial class BrickoraGame
    {
        const int SceneLayer=12;
        Camera sceneCamera;Transform sceneRoot;
        bool sceneOpen;int sceneWorld=-1,sceneBuiltKey=-1,sceneArrival=-1;float sceneArrivalAt,sceneOpened=-1;
        float sceneYaw=24,scenePitch=30,sceneZoom=1,sceneSpin;bool sceneTouched;
        readonly Dictionary<int,Vector2> sceneFingers=new Dictionary<int,Vector2>();
        sealed class SceneSpot{public int level;public Transform view;public Vector3 at;public Bounds box;public bool built;}
        readonly List<SceneSpot> sceneSpots=new List<SceneSpot>();
        readonly List<UnityEngine.Object> sceneGarbage=new List<UnityEngine.Object>();
        Bounds sceneBounds;
        // After a level, the scene shows where the new figure goes.
        Action sceneThen;

        int ShownWorld=>sceneOpen&&sceneWorld>=0?sceneWorld:CurrentWorld;
        int SceneBuilt(int world)=>BuiltInWorld(world);
        bool SceneComplete(int world)=>BuiltInWorld(world)==Worlds.Length(world,catalogCount);

        // ---------------------------------------------------------------
        // The figures
        // ---------------------------------------------------------------
        // A figure is a few meshes of one colour each, none bigger than a
        // phone combines in a few milliseconds: a scene can be made a piece
        // a frame while the player looks at something else.
        sealed class Figure
        {
            public readonly List<(Mesh mesh,Ink ink)> pieces=new List<(Mesh,Ink)>();
            public Bounds box;public SpatialPart[] parts;public int next;
            public bool Done=>parts==null||next>=parts.Length;
        }
        readonly Dictionary<int,Figure> figures=new Dictionary<int,Figure>();
        const int PieceVertices=32000;
        Figure FigureOf(int index)
        {
            if(figures.TryGetValue(index,out var f))return f;
            f=new Figure();figures[index]=f;
            SpatialPuzzle.TryFromLegacy(levels[index],out var spatial);
            // Sorted by colour, so each piece holds one.
            if(spatial!=null&&spatial.Target.Count>0){f.parts=spatial.Target.OrderBy(p=>p.Ink).ToArray();f.box=SpatialBoundsOf(f.parts);}
            return f;
        }
        // Combines the next piece; true once the figure is whole.
        bool StepFigure(Figure f)
        {
            if(f.Done)return true;
            var ink=f.parts[f.next].Ink;var list=new List<CombineInstance>();int vertices=0;
            while(f.next<f.parts.Length&&f.parts[f.next].Ink==ink)
            {
                var part=f.parts[f.next];var visual=VisualPart(part);var key=(visual.Shape,0,true);
                if(!brickMeshes.TryGetValue(key,out var brick)){brick=BrickGeometry.Create(visual,0,BrickGeometry.LiteSegments);brickMeshes.Add(key,brick);}
                int count=brick.vertexCount;if(list.Count>0&&vertices+count>PieceVertices)break;
                list.Add(new CombineInstance{mesh=brick,transform=Matrix4x4.TRS(SpatialDragProjection.LocalPosition(part.Pose),SpatialDragProjection.LocalRotation(part.Pose),Vector3.one)});
                vertices+=count;f.next++;
            }
            var mesh=new Mesh{name="Scene figure piece",indexFormat=vertices>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.CombineMeshes(list.ToArray(),true,true);mesh.RecalculateBounds();f.pieces.Add((mesh,ink));
            if(f.Done)f.parts=null;
            return f.Done;
        }
        Figure FigureNow(int index){var f=FigureOf(index);while(!StepFigure(f)){}return f;}
        // Pieces for a world, as many as fit a few milliseconds; true once
        // every figure of it is whole.
        readonly System.Diagnostics.Stopwatch figureClock=new System.Diagnostics.Stopwatch();
        bool StepWorldFigures(int world,float budget)
        {
            int start=Worlds.Start(world),count=Worlds.Length(world,catalogCount);figureClock.Restart();
            for(int i=start;i<start+count;i++)
            {
                var f=FigureOf(i);
                while(!f.Done){StepFigure(f);if(figureClock.Elapsed.TotalMilliseconds>budget)return false;}
            }
            return true;
        }
        // Only the figures of the world played and of the last one asked for
        // stay: a big world holds tens of megabytes of them.
        void KeepFigures(int world)
        {
            List<int> drop=null;
            foreach(var k in figures.Keys){int w=Worlds.Of(k);if(w!=world&&w!=CurrentWorld)(drop??=new List<int>()).Add(k);}
            if(drop==null)return;
            foreach(var k in drop){foreach(var p in figures[k].pieces)if(p.mesh!=null)Destroy(p.mesh);figures.Remove(k);if(Worlds.Of(k)==sceneWorld)sceneBuiltKey=-1;}
        }
        void ForgetFigures(){foreach(var f in figures.Values)foreach(var p in f.pieces)if(p.mesh!=null)Destroy(p.mesh);figures.Clear();sceneBuiltKey=-1;}
        // The figures of the world played wait ready, so its scene opens at
        // once after a level; besides them only the last scene's stay.
        void WarmFigures()
        {
            int world=CurrentWorld;if(world<0||world>=Worlds.Count(catalogCount))return;
            KeepFigures(sceneWorld);StepWorldFigures(world,2f);
        }

        Material sceneShadowMaterial,sceneGroundMaterial,sceneEdgeMaterial;
        void EnsureSceneStage()
        {
            if(sceneCamera!=null)return;
            sceneCamera=MakeCamera("Scene camera",0);sceneCamera.cullingMask=1<<SceneLayer;sceneCamera.clearFlags=CameraClearFlags.Depth;sceneCamera.enabled=false;
            sceneRoot=new GameObject("World scene").transform;sceneRoot.position=new Vector3(0,0,-80);sceneRoot.gameObject.layer=SceneLayer;
            sceneShadowMaterial=MakeMaterial(Color.white,.2f);sceneShadowMaterial.name="Brickora scene shadow";
            sceneGroundMaterial=MakeMaterial(Color.white,.18f);sceneGroundMaterial.name="Brickora scene ground";
            sceneEdgeMaterial=MakeMaterial(Color.white,.18f);sceneEdgeMaterial.name="Brickora scene edge";
        }
        GameObject SceneObject(string name,Mesh mesh,Material[] materials,Transform parent)
        {
            var g=new GameObject(name);g.layer=SceneLayer;g.transform.SetParent(parent,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=g.AddComponent<MeshRenderer>();r.sharedMaterials=materials;r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return g;
        }

        // Builds the scene of a world; cheap to call, it only rebuilds when
        // the world or what is built in it changed.
        void BuildScene(int world)
        {
            EnsureSceneStage();int start=Worlds.Start(world),count=Worlds.Length(world,catalogCount);
            int key=world*4096;for(int i=0;i<count;i++)if(IsCollected(start+i))key+=1<<i;
            if(key==sceneBuiltKey&&sceneSpots.Count==count)return;
            KeepFigures(world);
            sceneWorld=world;sceneBuiltKey=key;
            foreach(Transform t in sceneRoot){t.gameObject.SetActive(false);Destroy(t.gameObject);}
            foreach(var o in sceneGarbage)if(o!=null)Destroy(o);sceneGarbage.Clear();sceneSpots.Clear();
            var p=PaletteOf(world);
            var shadow=Color.Lerp(Color.Lerp(p.Rock,p.Ground,.4f),Color.white,.42f);shadow.a=1;sceneShadowMaterial.color=shadow;
            var ground=Color.Lerp(p.Near,p.Ground,.45f);ground.a=1;sceneGroundMaterial.color=ground;
            var edge=Color.Lerp(p.Rock,p.Trunk,.35f);edge.a=1;sceneEdgeMaterial.color=edge;

            var sizes=new (double w,double d)[count];var shown=new Figure[count];
            for(int i=0;i<count;i++){shown[i]=FigureNow(start+i);sizes[i]=(shown[i].box.size.x,shown[i].box.size.z);}
            var places=SceneLayout.Arrange(sizes);
            var all=new Bounds(Vector3.zero,Vector3.zero);
            for(int i=0;i<count;i++)
            {
                var f=shown[i];bool built=IsCollected(start+i);
                var spot=new SceneSpot{level=start+i,built=built,box=f.box};
                var holder=new GameObject(levels[start+i].Name);holder.layer=SceneLayer;holder.transform.SetParent(sceneRoot,false);
                spot.at=new Vector3((float)places[i].x-f.box.center.x,-f.box.min.y,(float)places[i].z-f.box.center.z);holder.transform.localPosition=spot.at;spot.view=holder.transform;
                foreach(var piece in f.pieces)SceneObject("Figure",piece.mesh,new[]{built?materials[piece.ink]:sceneShadowMaterial},holder.transform);
                all.Encapsulate(new Bounds(new Vector3((float)places[i].x,f.box.size.y*.5f,(float)places[i].z),new Vector3(f.box.size.x,f.box.size.y,f.box.size.z)));
                sceneSpots.Add(spot);
            }
            // The ground: a thick toy plate with a darker rim.
            float margin=3.2f,width=all.size.x+margin*2,depth=all.size.z+margin*2;
            var slab=RoundedBox(new Vector3(width,.7f,depth),.45f);sceneGarbage.Add(slab);
            SceneObject("Ground",slab,new[]{sceneGroundMaterial},sceneRoot).transform.localPosition=new Vector3(all.center.x,-.36f,all.center.z);
            var rim=RoundedBox(new Vector3(width+.5f,.9f,depth+.5f),.5f);sceneGarbage.Add(rim);
            SceneObject("Ground rim",rim,new[]{sceneEdgeMaterial},sceneRoot).transform.localPosition=new Vector3(all.center.x,-.75f,all.center.z);
            all.Encapsulate(new Bounds(new Vector3(all.center.x,-.5f,all.center.z),new Vector3(width,1,depth)));
            sceneBounds=all;
        }

        // ---------------------------------------------------------------
        // The scene screen
        // ---------------------------------------------------------------
        VisualElement sceneHud,sceneSheet;Label sceneTitle,sceneCount,sceneLine,sceneHint;UiButton sceneGo;VisualElement sceneFill;
        const float SceneSheetHeight=150;

        void OpenScene(int world,int arrival=-1,Action then=null)
        {
            if(world<0||world>=Worlds.Count(catalogCount))return;
            CancelAllPointers();sceneOpen=true;sceneThen=then;if(arrival>=0&&arrival==level)finishLanded=true;sceneArrival=arrival;sceneArrivalAt=Time.unscaledTime+.45f;sceneOpened=-1;
            sceneYaw=24;scenePitch=30;sceneZoom=1;sceneSpin=0;sceneTouched=false;sceneFingers.Clear();
            BuildScene(world);Curtain(.35f);
            if(arrival>=0&&SceneComplete(world))Voice("fanfare",.4f);
        }
        void CloseScene()
        {
            if(!sceneOpen)return;
            sceneOpen=false;sceneThen=null;sceneArrival=-1;sceneFingers.Clear();if(sceneCamera!=null)sceneCamera.enabled=false;Curtain(.3f);
        }
        // The button under the scene: go on where the player came from, or
        // build the next figure of this world.
        void SceneGo()
        {
            var then=sceneThen;int next=NextInWorld(sceneWorld);CloseScene();
            if(then!=null){then();return;}
            if(next>=0){LoadLevel(next);EnterBuild();}else OpenLibrary(false);
        }
        // Every new figure lands in its scene on the way to the next level: once,
        // and not again if the player already watched it from the result. The
        // way on is always a tap, as an ad break may follow.
        bool SceneOnTheWay()
        {
            if(!completed||!finishGained||finishLanded||level>=catalogCount||sceneOpen)return false;
            OpenScene(CurrentWorld,level,PlayNextLevel);return true;
        }
        // The first figure of the world still to build that the player may play.
        int NextInWorld(int world)
        {
            int start=Worlds.Start(world),count=Worlds.Length(world,catalogCount);
            for(int i=start;i<start+count;i++)if(!IsCollected(i)&&i<=unlocked)return i;
            return -1;
        }

        void CreateSceneScreen()
        {
            sceneHud=new VisualElement();sceneHud.style.position=Position.Absolute;sceneHud.style.display=DisplayStyle.None;homeDocument.rootVisualElement.Add(sceneHud);
            var spin=new VisualElement();Fill(spin,0,0,0,0);sceneHud.Add(spin);RegisterSceneSpin(spin);
            var back=Press(sceneHud,null,"Back",()=>{Play(false);CloseScene();},Kit.Cream,50,50);back.tooltip="Back";HudPosition(back,Kit.Edge,9,50,50);
            var head=new VisualElement{pickingMode=PickingMode.Ignore};head.style.position=Position.Absolute;head.style.left=70;head.style.right=70;head.style.top=8;head.style.alignItems=Align.Center;sceneHud.Add(head);
            sceneTitle=OnSky(ToyLabel("",30,Color.white));sceneTitle.style.height=40;head.Add(sceneTitle);
            sceneCount=OnSky(Text("",15,Color.white));sceneCount.style.height=20;head.Add(sceneCount);
            sceneHint=OnSky(Text("Drag to look around",14,Color.white));sceneHint.style.position=Position.Absolute;sceneHint.style.left=0;sceneHint.style.right=0;sceneHint.style.height=20;sceneHud.Add(sceneHint);
            sceneSheet=new VisualElement();sceneSheet.style.position=Position.Absolute;sceneSheet.style.paddingLeft=24;sceneSheet.style.paddingRight=24;sceneSheet.style.paddingTop=16;sceneSheet.style.alignItems=Align.Center;sceneHud.Add(sceneSheet);
            Sheet(sceneSheet,30).style.bottom=-320;sceneSheet.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            sceneLine=Text("",16,Kit.Ink);sceneLine.style.height=24;sceneSheet.Add(sceneLine);
            var track=Track(sceneSheet,10,out sceneFill);track.style.width=Length.Percent(100);track.style.maxWidth=330;track.style.marginTop=6;sceneFill.style.backgroundColor=Kit.Sun;
            sceneGo=Press(sceneSheet,"Play","Play",SceneGo,Kit.Sun,0,62,27,24);sceneGo.style.width=Length.Percent(100);sceneGo.style.maxWidth=330;sceneGo.style.marginTop=14;
        }

        // One finger turns the scene, two fingers zoom it.
        void RegisterSceneSpin(VisualElement area)
        {
            Vector2 At(IPointerEvent e)=>new Vector2(e.position.x,e.position.y);
            area.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0||sceneFingers.Count>=2)return;
                sceneFingers[e.pointerId]=At(e);PointerCaptureHelper.CapturePointer(area,e.pointerId);sceneTouched=true;sceneSpin=0;e.StopPropagation();
            });
            area.RegisterCallback<PointerMoveEvent>(e=>{
                if(!sceneFingers.TryGetValue(e.pointerId,out var before))return;var now=At(e);var d=now-before;
                if(sceneFingers.Count==1){sceneYaw=Mathf.Repeat(sceneYaw+d.x*.5f,360);scenePitch=Mathf.Clamp(scenePitch+d.y*.35f,12,70);sceneSpin=Mathf.Lerp(sceneSpin,d.x*.5f/Mathf.Max(.005f,Time.unscaledDeltaTime),.35f);}
                else foreach(var other in sceneFingers)if(other.Key!=e.pointerId)
                {
                    float a=Vector2.Distance(before,other.Value),b=Vector2.Distance(now,other.Value);if(b>1)sceneZoom=Mathf.Clamp(sceneZoom*a/b,.35f,1.4f);break;
                }
                sceneFingers[e.pointerId]=now;e.StopPropagation();
            });
            void Release(int id){if(sceneFingers.Remove(id)&&PointerCaptureHelper.HasPointerCapture(area,id))PointerCaptureHelper.ReleasePointer(area,id);}
            area.RegisterCallback<PointerUpEvent>(e=>{Release(e.pointerId);e.StopPropagation();});
            area.RegisterCallback<PointerCaptureOutEvent>(e=>sceneFingers.Remove(e.pointerId));
            area.RegisterCallback<WheelEvent>(e=>{sceneZoom=Mathf.Clamp(sceneZoom*(1f+e.delta.y*.06f),.35f,1.4f);e.StopPropagation();});
        }

        Rect SceneArea(float w,float h)=>w>h?new Rect(0,64,w,h-64-SceneSheetHeight*.2f):new Rect(0,70,w,Mathf.Max(120,h-70-SceneSheetHeight-24));

        void UpdateScene(float w,float h)
        {
            if(!sceneOpen||retainedHomeFailed)
            {
                if(sceneHud!=null)sceneHud.style.display=DisplayStyle.None;if(sceneCamera!=null)sceneCamera.enabled=false;
                if(sceneOpen&&retainedHomeFailed)sceneOpen=false;return;
            }
            if(homeDocument==null)CreateRetainedHome();if(sceneHud==null)CreateSceneScreen();
            BuildScene(sceneWorld);
            sceneHud.style.display=DisplayStyle.Flex;HudPosition(sceneHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
            float k=Entrance(ref sceneOpened,true,.4f);
            int count=Worlds.Length(sceneWorld,catalogCount),built=SceneBuilt(sceneWorld);bool whole=built==count;
            sceneTitle.text=Worlds.Name(sceneWorld);sceneCount.text=whole?"Scene complete!":$"{built} of {count} in place";
            int next=NextInWorld(sceneWorld);
            sceneLine.text=whole?"Every figure is home. Well built!":built==0?"Build its figures to fill the scene":next>=0?$"Next: {levels[next].Name}":"Finish the world before to go on";
            sceneFill.style.width=Length.Percent(100f*built/Mathf.Max(1,count));
            Caption(sceneGo,sceneThen!=null?"Continue":next>=0?"Build "+levels[next].Name:"Levels");
            float sheetW=Mathf.Min(w,560);HudPosition(sceneSheet,(w-sheetW)*.5f,h-SceneSheetHeight+(1-Mathf.Min(1,k))*SceneSheetHeight,sheetW,SceneSheetHeight);
            sceneHint.style.bottom=SceneSheetHeight+10;sceneHint.style.opacity=sceneTouched?0:.95f;

            // The camera: orthographic like the build, turning slowly by itself.
            float idle=reducedMotion?0:5f;sceneSpin=sceneFingers.Count>0?sceneSpin:Mathf.Lerp(sceneSpin,idle,1f-Mathf.Exp(-1.6f*Time.unscaledDeltaTime));
            if(sceneFingers.Count==0)sceneYaw=Mathf.Repeat(sceneYaw+Time.unscaledDeltaTime*sceneSpin,360);
            var area=SceneArea(w,h);var b=sceneBounds;var center=sceneRoot.position+b.center;
            float r=new Vector2(b.extents.x,b.extents.z).magnitude,rad=scenePitch*Mathf.Deg2Rad,high=b.extents.y*Mathf.Cos(rad)+r*Mathf.Sin(rad),distance=b.size.magnitude*2f+14f;
            float aspect=area.width/Mathf.Max(1,area.height);
            sceneCamera.enabled=true;View(sceneCamera,area,center,Quaternion.Euler(scenePitch,sceneYaw,0),Mathf.Max(high/.9f,r/(.95f*aspect),2f)*sceneZoom,distance);
            QualitySettings.shadowDistance=distance+b.size.magnitude;

            // The new figure drops into its place.
            foreach(var spot in sceneSpots)
            {
                float y=0;
                if(spot.level==sceneArrival&&!reducedMotion)
                {
                    float t=Mathf.Clamp01((Time.unscaledTime-sceneArrivalAt)/.7f);y=(1-EaseOutBounce(t))*Mathf.Max(6f,spot.box.size.y*1.5f);
                    if(t>=1){sceneArrival=-1;Play(true);if(haptics)HapticFeedback.Snap();}
                }
                spot.view.localPosition=spot.at+Vector3.up*y;
            }
        }
        static float EaseOutBounce(float t)
        {
            const float n=7.5625f,d=2.75f;
            if(t<1/d)return n*t*t;if(t<2/d){t-=1.5f/d;return n*t*t+.75f;}if(t<2.5f/d){t-=2.25f/d;return n*t*t+.9375f;}t-=2.625f/d;return n*t*t+.984375f;
        }

        // ---------------------------------------------------------------
        // A picture of a scene for the level list
        // ---------------------------------------------------------------
        readonly Dictionary<int,(RenderTexture image,int key)> scenePictures=new Dictionary<int,(RenderTexture,int)>();
        int pendingScenePicture=-1;
        int ScenePictureKey(int world){int start=Worlds.Start(world),count=Worlds.Length(world,catalogCount),key=world*4096;for(int i=0;i<count;i++)if(IsCollected(start+i))key+=1<<i;return key;}
        Texture ScenePicture(int world)=>scenePictures.TryGetValue(world,out var p)&&p.image!=null&&p.key==ScenePictureKey(world)?p.image:null;
        // A piece of the way to a world's picture: its figures a few pieces a
        // frame, then the picture in a frame of its own. True once drawn.
        bool StepScenePicture(int world)
        {
            if(world<0||world>=Worlds.Count(catalogCount)||sceneOpen)return true;
            KeepFigures(world);if(!StepWorldFigures(world,3f))return false;
            if(figureClock.Elapsed.TotalMilliseconds>1f)return false;
            CreateScenePicture(world);return true;
        }
        void CreateScenePicture(int world)
        {
            if(world<0||sceneOpen)return;
            try
            {
                BuildScene(world);
                if(!scenePictures.TryGetValue(world,out var picture)||picture.image==null)
                {
                    var image=new RenderTexture(640,320,0,RenderTextureFormat.ARGB32){name="Scene "+Worlds.Name(world)};image.Create();picture=(image,0);
                }
                var b=sceneBounds;var turn=Quaternion.Euler(30,24,0);var center=sceneRoot.position+b.center;
                float r=new Vector2(b.extents.x,b.extents.z).magnitude,high=b.extents.y*Mathf.Cos(30*Mathf.Deg2Rad)+r*Mathf.Sin(30*Mathf.Deg2Rad),distance=b.size.magnitude*2f+14f;
                if(worldPainted<0)PaintWorld(CurrentWorld);
                int mask=thumbnailCamera.cullingMask;var clear=thumbnailCamera.backgroundColor;float shadows=QualitySettings.shadowDistance;
                thumbnailCamera.cullingMask=1<<SceneLayer;thumbnailCamera.backgroundColor=new Color(1,1,1,0);
                thumbnailCamera.transform.rotation=turn;thumbnailCamera.transform.position=center-turn*Vector3.forward*distance;thumbnailCamera.farClipPlane=distance*2f+20f;
                thumbnailCamera.orthographicSize=Mathf.Max(high*1.02f,r/2f*1.02f,2f);QualitySettings.shadowDistance=distance+b.size.magnitude;
                RenderSmooth(picture.image);
                thumbnailCamera.cullingMask=mask;thumbnailCamera.backgroundColor=clear;QualitySettings.shadowDistance=shadows;
                scenePictures[world]=(picture.image,ScenePictureKey(world));
            }
            catch(Exception e){Debug.LogWarning("Scene picture failed: "+e.Message);}
            finally{thumbnailCamera.targetTexture=null;}
        }

        void DestroyScene()
        {
            ForgetFigures();foreach(var o in sceneGarbage)if(o!=null)Destroy(o);
            foreach(var m in new UnityEngine.Object[]{sceneShadowMaterial,sceneGroundMaterial,sceneEdgeMaterial})if(m!=null)Destroy(m);
            foreach(var p in scenePictures.Values)if(p.image!=null){p.image.Release();Destroy(p.image);}
        }
    }
}
