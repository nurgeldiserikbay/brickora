using System;
using System.Collections.Generic;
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
    // level by level. Each figure is one combined mesh, so even a big scene
    // costs a few draw calls.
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
        readonly Dictionary<int,(Mesh mesh,Ink[] inks,Bounds box)> figureMeshes=new Dictionary<int,(Mesh,Ink[],Bounds)>();
        Bounds sceneBounds;
        // After a level, the scene shows where the new figure goes.
        Action sceneThen;

        int ShownWorld=>sceneOpen&&sceneWorld>=0?sceneWorld:CurrentWorld;
        int SceneBuilt(int world)=>BuiltInWorld(world);
        bool SceneComplete(int world)=>BuiltInWorld(world)==Worlds.Length(world,catalogCount);

        // ---------------------------------------------------------------
        // The figures
        // ---------------------------------------------------------------
        // One mesh per figure, one submesh per colour.
        (Mesh mesh,Ink[] inks,Bounds box) FigureMesh(int index)
        {
            if(figureMeshes.TryGetValue(index,out var cached))return cached;
            SpatialPuzzle.TryFromLegacy(levels[index],out var spatial);
            var groups=new SortedDictionary<Ink,List<CombineInstance>>();
            var box=new Bounds();bool first=true;
            if(spatial!=null)foreach(var part in spatial.Target)
            {
                var visual=VisualPart(part);var key=(visual.Shape,0,true);
                if(!brickMeshes.TryGetValue(key,out var brick)){brick=BrickGeometry.Create(visual,0,BrickGeometry.LiteSegments);brickMeshes.Add(key,brick);}
                if(!groups.TryGetValue(part.Ink,out var list))groups.Add(part.Ink,list=new List<CombineInstance>());
                list.Add(new CombineInstance{mesh=brick,transform=Matrix4x4.TRS(SpatialDragProjection.LocalPosition(part.Pose),SpatialDragProjection.LocalRotation(part.Pose),Vector3.one)});
                foreach(var b in part.Bounds){var lo=PointVector(b.Min);var hi=PointVector(b.Max);if(first){box=new Bounds((lo+hi)*.5f,hi-lo);first=false;}else{box.Encapsulate(lo);box.Encapsulate(hi);}}
            }
            var mesh=new Mesh{name="Scene figure "+levels[index].Name,indexFormat=IndexFormat.UInt32};
            var inks=new List<Ink>();var parts=new List<CombineInstance>();
            foreach(var g in groups)
            {
                var sub=new Mesh{indexFormat=IndexFormat.UInt32};sub.CombineMeshes(g.Value.ToArray(),true,true);
                parts.Add(new CombineInstance{mesh=sub,transform=Matrix4x4.identity});inks.Add(g.Key);
            }
            if(parts.Count>0)mesh.CombineMeshes(parts.ToArray(),false,false);
            foreach(var p in parts)Destroy(p.mesh);
            mesh.RecalculateBounds();var result=(mesh,inks.ToArray(),box);figureMeshes[index]=result;return result;
        }
        void ForgetFigures(){foreach(var f in figureMeshes.Values)if(f.mesh!=null)Destroy(f.mesh);figureMeshes.Clear();}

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
            if(sceneWorld!=world)ForgetFigures();
            sceneWorld=world;sceneBuiltKey=key;
            foreach(Transform t in sceneRoot){t.gameObject.SetActive(false);Destroy(t.gameObject);}
            foreach(var o in sceneGarbage)if(o!=null)Destroy(o);sceneGarbage.Clear();sceneSpots.Clear();
            var p=PaletteOf(world);
            var shadow=Color.Lerp(Color.Lerp(p.Rock,p.Ground,.4f),Color.white,.42f);shadow.a=1;sceneShadowMaterial.color=shadow;
            var ground=Color.Lerp(p.Near,p.Ground,.45f);ground.a=1;sceneGroundMaterial.color=ground;
            var edge=Color.Lerp(p.Rock,p.Trunk,.35f);edge.a=1;sceneEdgeMaterial.color=edge;

            var sizes=new (double w,double d)[count];var figures=new (Mesh mesh,Ink[] inks,Bounds box)[count];
            for(int i=0;i<count;i++){figures[i]=FigureMesh(start+i);sizes[i]=(figures[i].box.size.x,figures[i].box.size.z);}
            var places=SceneLayout.Arrange(sizes);
            var all=new Bounds(Vector3.zero,Vector3.zero);
            for(int i=0;i<count;i++)
            {
                var f=figures[i];bool built=IsCollected(start+i);
                var spot=new SceneSpot{level=start+i,built=built,box=f.box};
                var holder=new GameObject(levels[start+i].Name);holder.layer=SceneLayer;holder.transform.SetParent(sceneRoot,false);
                spot.at=new Vector3((float)places[i].x-f.box.center.x,-f.box.min.y,(float)places[i].z-f.box.center.z);holder.transform.localPosition=spot.at;spot.view=holder.transform;
                var materials=new Material[f.inks.Length];for(int m=0;m<materials.Length;m++)materials[m]=built?this.materials[f.inks[m]]:sceneShadowMaterial;
                if(f.mesh.vertexCount>0)SceneObject("Figure",f.mesh,materials,holder.transform);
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
            CancelAllPointers();sceneOpen=true;sceneThen=then;sceneArrival=arrival;sceneArrivalAt=Time.unscaledTime+.45f;sceneOpened=-1;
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
        int sceneCelebrated=-1;
        // After the first figure ever, and when a world's scene is whole, the
        // way to the next level passes the scene once.
        bool SceneOnTheWay()
        {
            if(!completed||!finishGained||level>=catalogCount||sceneOpen)return false;
            int world=CurrentWorld;bool teach=PlayerPrefs.GetInt("Brickora.SceneSeen.v1",0)==0,whole=SceneComplete(world)&&sceneCelebrated!=world;
            if(!teach&&!whole)return false;
            sceneCelebrated=world;PlayerPrefs.SetInt("Brickora.SceneSeen.v1",1);PlayerPrefs.Save();OpenScene(world,level,PlayNextLevel);return true;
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
