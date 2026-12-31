using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using PointerCaptureHelper = UnityEngine.UIElements.PointerCaptureHelper;
using UIDocument = UnityEngine.UIElements.UIDocument;
using PanelSettings = UnityEngine.UIElements.PanelSettings;
using PanelScaleMode = UnityEngine.UIElements.PanelScaleMode;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using Position = UnityEngine.UIElements.Position;
using Align = UnityEngine.UIElements.Align;
using Justify = UnityEngine.UIElements.Justify;
using FlexDirection = UnityEngine.UIElements.FlexDirection;
using WhiteSpace = UnityEngine.UIElements.WhiteSpace;
using PickingMode = UnityEngine.UIElements.PickingMode;
using DisplayStyle = UnityEngine.UIElements.DisplayStyle;
using PointerDownEvent = UnityEngine.UIElements.PointerDownEvent;
using PointerUpEvent = UnityEngine.UIElements.PointerUpEvent;
using PointerLeaveEvent = UnityEngine.UIElements.PointerLeaveEvent;
using PointerCaptureOutEvent = UnityEngine.UIElements.PointerCaptureOutEvent;
using Brickora.Core;
using Brickora.ParallelFeedback;

namespace Brickora
{
    public sealed partial class BrickoraGame : MonoBehaviour
    {
        const float LayerHeight=.32f, Gap=.026f, GoalFooterHeight=136;
        static readonly Vector3 ReferenceOrigin=new Vector3(-20,0,0);
        readonly Dictionary<Ink,Material> materials=new Dictionary<Ink,Material>();
        readonly Dictionary<Vector3,Mesh> meshes=new Dictionary<Vector3,Mesh>();
        readonly Dictionary<(Shape shape,int turn,bool lite),Mesh> brickMeshes=new Dictionary<(Shape shape,int turn,bool lite),Mesh>();
        readonly Dictionary<Part,RenderTexture> thumbnails=new Dictionary<Part,RenderTexture>();
        Camera thumbnailCamera;
        readonly Dictionary<int,RenderTexture> modelThumbnails=new Dictionary<int,RenderTexture>();
        int pendingModelThumbnail=-1;
        readonly HashSet<int> failedModelThumbnails=new HashSet<int>();
        int removeIndex=-1;
        bool removeMode;
        Material removalMaterial;
        readonly List<GameObject> placed=new List<GameObject>();
        Camera referenceCamera, buildCamera;
        bool viewingGoal, levelIntro, goalPending;
        bool trayReveal;
        float goalOrbitStart;
        bool goalOrbit;
        float savedYaw,savedPitch,savedZoom;
        Transform referenceRoot, buildRoot;
        GameObject ghost;
        Material boardMaterial, studMaterial, ghostMaterial;
        Assembly game;
        Part selected;
        Brick? preview;
        Brick[] candidates=Array.Empty<Brick>();
        int level, turn;
        // The catalog first; after it only special puzzles (today's figure).
        Puzzle[] levels;int catalogCount;
        float yaw=42, pitch=36, zoom=4.0f, volume=.65f;
        AudioSource audioSource;
        FeedbackClips feedback;
        Coroutine activeSnap;
        Transform snapTransform;
        Brick snapBrick;
        Vector3 snapEnd;
        ContactPulse contactPulse;
        CompletionHalo completionHalo;
        Material contactMaterial;
        bool sound=true, haptics=false, dragging, moved, completed, pinching;
        Vector2 startPointer, lastPointer;
        float uiScale=1;
        Rect referenceRect, buildRect;
        GUIStyle header, title, note, button, selectedButton, marker, panel;
        Texture2D buttonTex, selectedTex, panelTex, markerTex, primaryTex, progressTex, trackTex, lightPanelTex;
        Cubemap studioReflection;
        readonly List<Brick> displayedBricks=new List<Brick>();
        readonly List<(Brick brick,Vector2 point)> visibleMarkers=new List<(Brick,Vector2)>();
        Matrix4x4 previousView,previousProjection;
        Vector2 previousOrigin;
        float previousScale=-1;
        Rect previousControls;
        Rect previousBuildRect;
        bool markerCacheDirty=true;
        Part[] trayParts=Array.Empty<Part>();
        int unlocked;
        bool libraryOpen, settingsOpen, reducedMotion;
        bool homeOpen=true, collectionOnly;
        int tutorialStep=-1;
        bool pinchRejected;
        float showcaseReturnZoom=5.2f;
        int collectionPreviewIndex=-1;
        bool collectionPreview, collectionReturnHome;
        readonly List<GameObject> collectionPreviewObjects=new List<GameObject>();
        bool helpOpen, showcase, autoOrbit;
        int referenceLayer=Assembly.MaxHeight;
        int maxReferenceLayer;
        int[] referenceLayers=Array.Empty<int>();
        float modelCenterHeight;
        float showcaseYaw;
        readonly List<(Brick brick,GameObject view)> referenceViews=new List<(Brick,GameObject)>();
        Rect safeArea;
        Vector2 uiOrigin;
        GUIStyle secondary, primary, leftNote, smallNote, brandTitle, mutedNote, cardName, cardCaption, completionTitle;
        Texture2D cardTex, shadowTex, primaryPressedTex, secondaryPressedTex, toggleOnTex, toggleOffTex, toggleKnobTex;
        Vector2 settingsScroll;
        UIDocument homeDocument;
        PanelSettings homePanel;
        Texture2D connectionDot,connectionSelected;
        VisualElement homeSafe,buildHud,hudHeader,hudFooter,hudScene,hudActions;
        Label hudName,hudInstruction;
        UnityEngine.UIElements.Button hudUndo,hudRedo,hudHint;
        TrayStrip hudTray;
        readonly Dictionary<Part,TrayItem> hudParts=new Dictionary<Part,TrayItem>();
        int hudLevelIndex=-1,hudPointer=-1,showcasePointer=-1;
        VisualElement libraryHud,settingsHud,helpHud,showcaseHud,showcaseScene;
        bool retainedHomeFailed,retainedHudFailed,retainedLibraryFailed,retainedSettingsFailed,retainedHelpFailed,retainedShowcaseFailed,libraryDirty=true;
        float showcaseReturnYaw,showcaseReturnPitch;
        bool RetainedShowcaseActive=>!retainedHomeFailed&&!retainedShowcaseFailed&&showcaseHud!=null&&showcaseHud.panel!=null&&showcase&&!homeOpen&&!libraryOpen&&!sceneOpen&&!settingsOpen&&!helpOpen;
        bool RetainedSettingsActive=>!retainedHomeFailed&&!retainedSettingsFailed&&settingsHud!=null&&settingsHud.panel!=null&&settingsOpen&&!helpOpen;
        bool RetainedHelpActive=>!retainedHomeFailed&&!retainedHelpFailed&&helpHud!=null&&helpHud.panel!=null&&helpOpen;
        bool RetainedLibraryActive=>!retainedHomeFailed&&!retainedLibraryFailed&&libraryHud!=null&&libraryHud.panel!=null&&libraryOpen&&!settingsOpen&&!helpOpen;
        bool RetainedHudActive=>SpatialMode&&!retainedHomeFailed&&!retainedHudFailed&&buildHud!=null&&buildHud.panel!=null&&!homeOpen&&!libraryOpen&&!sceneOpen&&!settingsOpen&&!helpOpen&&!showcase&&!viewingGoal;
        GUIStyle settingLabel, settingDetail, instructionStyle;
        int lastScreen=-1;
        float screenChangedAt;
        bool restartConfirm;
        Vector2 libraryScroll;
        // Counted from the saves once, then again only after a level is saved.
        int completedCache=-1;
        int CompletedCount => completedCache>=0?completedCache:(completedCache=Enumerable.Range(0,catalogCount).Count(IsCollected));
        string SaveKey(int index)=>"Brickora.Save.v1."+levels[index].Name;
        string CollectionKey(int index)=>"Brickora.Collected.v1."+levels[index].Name;
        bool IsCollected(int index)=>PlayerPrefs.GetInt(CollectionKey(index),0)!=0;
        float celebrationStart=-10;
        string message="Choose a brick, then tap a connection.";
        float previousPinch;
        Vector2 scroll;
        // Sky blue, matching the bottom of the build screen's sky gradient.
        readonly Color backdrop=new Color(.62f,.86f,1f);

        void Awake()
        {
            QualitySettings.shadowDistance=45;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowCascades=1;QualitySettings.shadowProjection=ShadowProjection.CloseFit;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.62f,.65f,.71f);
            RenderSettings.reflectionIntensity=.75f;
            studioReflection=StudioLighting.CreateReflection();
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=studioReflection;Shader.SetGlobalTexture("_ToyStudio",studioReflection);
            var light=new GameObject("Soft key").AddComponent<Light>();
            // One real light: its direction and shadow. The plastic shader adds
            // the fill, bounce and rim itself, in the same pass.
            light.type=LightType.Directional;light.intensity=1f;light.color=Color.white;
            light.shadows=LightShadows.Soft;light.shadowStrength=1f;light.shadowBias=.03f;light.shadowNormalBias=.25f;
            light.transform.rotation=Quaternion.Euler(50,14,0);
            referenceCamera=MakeCamera("Reference camera",0);
            buildCamera=MakeCamera("Build camera",1);
            buildCamera.gameObject.AddComponent<AudioListener>();
            boardMaterial=BrickoraFinish.Board();
            studMaterial=BrickoraFinish.Stud();
            ghostMaterial=MakeMaterial(new Color(.34f,.91f,.46f,.44f),.38f);
            ghostMaterial.SetFloat("_Mode",3);
            ghostMaterial.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
            ghostMaterial.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            ghostMaterial.SetInt("_ZWrite",0);
            ghostMaterial.DisableKeyword("_ALPHATEST_ON"); ghostMaterial.EnableKeyword("_ALPHABLEND_ON");
            ghostMaterial.renderQueue=3000;
            foreach(Ink ink in Enum.GetValues(typeof(Ink))) materials[ink]=BrickoraFinish.Plastic(ink);
            removalMaterial=MakeMaterial(new Color(.94f,.24f,.19f),.48f);removalMaterial.SetColor("_Glow",new Color(1f,.25f,.2f,.5f));
            CreateBoard(ReferenceOrigin); CreateBoard(Vector3.zero);
            thumbnailCamera=MakeCamera("Part preview camera",-1);thumbnailCamera.enabled=false;thumbnailCamera.cullingMask=1<<10;
            thumbnailCamera.backgroundColor=new Color(.8f,.84f,.9f,0);thumbnailCamera.allowHDR=false;thumbnailCamera.orthographicSize=2.4f;
            referenceRoot=new GameObject("Reference model").transform; referenceRoot.position=ReferenceOrigin;referenceRoot.gameObject.layer=8;
            buildRoot=new GameObject("Player model").transform;buildRoot.gameObject.layer=9;
            audioSource=gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake=false;
            feedback=new FeedbackClips();feedback.Warmup();
            contactMaterial=ContactPulse.CreateMaterial();
            if(contactMaterial!=null){contactPulse=buildRoot.gameObject.AddComponent<ContactPulse>();contactPulse.Initialize(contactMaterial,9);completionHalo=buildRoot.gameObject.AddComponent<CompletionHalo>();completionHalo.Initialize(contactMaterial,9);}
            CreateWorld();CreateJuice();CreateMusic();LoadQuality();
            levels=LoadCatalog();catalogCount=levels.Length;AddSpecials();
            var progress=CatalogProgress.Resolve(levels.Take(catalogCount).ToArray(),PlayerPrefs.GetString("Brickora.UnlockedName.v1",""),PlayerPrefs.GetString("Brickora.ActiveLevelName.v1",""),PlayerPrefs.GetInt("Brickora.Unlocked",0),PlayerPrefs.GetInt("Brickora.ActiveLevel",0),name=>PlayerPrefs.GetInt("Brickora.Collected.v1."+name,0)!=0);
            unlocked=progress.unlocked;
            sound=PlayerPrefs.GetInt("Brickora.Sound",1)!=0;
            haptics=PlayerPrefs.GetInt("Brickora.Haptics",1)!=0;
            volume=Mathf.Clamp01(PlayerPrefs.GetFloat("Brickora.Volume",.65f));
            reducedMotion=PlayerPrefs.GetInt("Brickora.ReducedMotion",0)!=0;
            LoadReminder();PlanReminders();
            LoadLevel(progress.active);
            // Coming back after a finished level: offer the next one, not the old one.
            if(completed&&HasNextLevel&&level<unlocked&&!IsCollected(level+1))LoadLevel(level+1);
            helpOpen=false;
        }

        static Puzzle[] LoadCatalog()
        {
            var extra=ReadLevels("BrickoraLevels");
            // Redrawn models take the place of the shipped level with the same name.
            // Worlds are themed scenes: the plan puts every figure in its world.
            return WorldPlan.Arrange(LevelFile.Upgrade(LevelFile.Merge(Levels.All,extra),ReadLevels("BrickoraRemakes")));
        }
        static List<Puzzle> ReadLevels(string folder)
        {
            var result=new List<Puzzle>();
            foreach(var asset in Resources.LoadAll<TextAsset>(folder).OrderBy(a=>a.name,StringComparer.Ordinal)){
                if(LevelFile.TryDecode(asset.text,out var puzzle,out var error))result.Add(puzzle);
                else Debug.LogWarning("Invalid level "+asset.name+": "+error);
            }
            return result;
        }
        Camera MakeCamera(string label,int depth)
        {
            var c=new GameObject(label).AddComponent<Camera>();
            c.clearFlags=CameraClearFlags.SolidColor; c.backgroundColor=backdrop;
            c.orthographic=true; c.nearClipPlane=.1f; c.farClipPlane=35; c.depth=depth;
            c.allowMSAA=true;
            c.cullingMask=depth==0?1<<8:1<<9;
            return c;
        }
        Material MakeMaterial(Color c,float smooth)
        {
            var template=Resources.Load<Material>("BrickoraPlastic");
            var m=template!=null?new Material(template):new Material(Shader.Find("Standard")); m.color=c;
            m.enableInstancing=true;
            m.SetFloat("_Glossiness",smooth); return m;
        }
        const int ArtScale=3;
        static Color Colour(Ink ink)=>BrickoraFinish.Palette(ink);
        // Built-in cylinder mesh without CreatePrimitive: that adds a CapsuleCollider,
        // whose class engine-code stripping removes from Android builds.
        Mesh cylinderMesh;
        Mesh CylinderMesh()=>cylinderMesh!=null?cylinderMesh:(cylinderMesh=Resources.GetBuiltinResource<Mesh>("Cylinder.fbx"));
        // Placement preview: an opaque, lighter tint of the brick's own colour.
        // The old shared transparent green showed missing faces on phones.
        readonly Dictionary<Ink,Material> ghostMaterials=new Dictionary<Ink,Material>();
        Material GhostMaterial(Ink ink)
        {
            if(ghostMaterials.TryGetValue(ink,out var m)&&m!=null)return m;
            m=MakeMaterial(Color.Lerp(Colour(ink),Color.white,.12f),.5f);m.SetColor("_Glow",new Color(.85f,1f,.9f,.55f));m.name="Brickora ghost "+ink;ghostMaterials[ink]=m;return m;
        }
        void CreateBoard(Vector3 origin)
        {
            var board=new GameObject("Build surface"); board.transform.position=origin;spatialBoards.Add(board);
            board.layer=origin==ReferenceOrigin?8:9;
            Box(board.transform,new Vector3(3,-.15f,3),new Vector3(6.22f,.27f,6.22f),.07f,boardMaterial);
            var grid=new GameObject("Combined board studs");grid.layer=board.layer;grid.transform.SetParent(board.transform,false);
            var mesh=BoardStudMesh();grid.AddComponent<MeshFilter>().sharedMesh=mesh;grid.AddComponent<MeshRenderer>().sharedMaterial=studMaterial;
        }
        Mesh BoardStudMesh()
        {
            var key=new Vector3(0,0,-1);
            if(meshes.TryGetValue(key,out var cached))return cached;
            var cylinder=CylinderMesh();var instances=new List<CombineInstance>();
            for(int x=0;x<Assembly.Size;x++)for(int z=0;z<Assembly.Size;z++)instances.Add(new CombineInstance{mesh=cylinder,transform=Matrix4x4.TRS(new Vector3(x+.5f,.0075f,z+.5f),Quaternion.identity,new Vector3(.3f,.0225f,.3f))});
            var mesh=new Mesh{name="Board grid"};mesh.CombineMeshes(instances.ToArray(),true,true);mesh.RecalculateBounds();meshes.Add(key,mesh);return mesh;
        }
        GameObject Box(Transform parent, Vector3 position,Vector3 size,float radius,Material mat)
        {
            var g=new GameObject("Beveled shell"); g.layer=parent.gameObject.layer; g.transform.SetParent(parent,false); g.transform.localPosition=position;
            if(!meshes.TryGetValue(size,out var mesh)){mesh=RoundedBox(size,radius);meshes.Add(size,mesh);}
            g.AddComponent<MeshFilter>().sharedMesh=mesh; g.AddComponent<MeshRenderer>().sharedMaterial=mat;
            return g;
        }
        void Stud(Transform parent,Vector3 pos,Material mat,float radius=.30f,float height=.15f)
        {
            var g=new GameObject("Stud");
            g.layer=parent.gameObject.layer;g.transform.SetParent(parent,false);g.transform.localPosition=pos+Vector3.up*height*.5f;
            g.transform.localScale=new Vector3(radius*2,height*.5f,radius*2);
            g.AddComponent<MeshFilter>().sharedMesh=CylinderMesh();g.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
        GameObject MakeBrick(Brick b,Transform parent,bool translucent=false)
        {
            var root=new GameObject(b.Part.ToString()); root.layer=parent.gameObject.layer; root.transform.SetParent(parent,false);
            root.transform.localPosition=new Vector3(b.X,b.Y*LayerHeight,b.Z);
            var mat=translucent?GhostMaterial(b.Part.Ink):materials[b.Part.Ink];
            // Large figures use a lighter mesh (fewer stud/tube segments):
            // hundreds of parts are drawn twice (build + reference) plus shadows.
            bool lite=largeModel&&!translucent;
            var key=(b.Part.Shape,b.Turn,lite);
            if(!brickMeshes.TryGetValue(key,out var mesh)){mesh=BrickGeometry.Create(b.Part,b.Turn,lite?BrickGeometry.LiteSegments:BrickGeometry.FullSegments);brickMeshes.Add(key,mesh);}
            var shell=new GameObject("Molded brick");shell.layer=root.layer;shell.transform.SetParent(root.transform,false);
            shell.transform.localPosition=new Vector3(b.W*.5f,0,b.D*.5f);
            shell.AddComponent<MeshFilter>().sharedMesh=mesh;shell.AddComponent<MeshRenderer>().sharedMaterial=mat;
            return root;
        }
        RenderTexture Thumbnail(Part part)
        {
            if(thumbnails.TryGetValue(part,out var cached))return cached;
            var stage=new GameObject("Thumbnail stage");stage.layer=10;stage.transform.position=new Vector3(0,0,40);
            var b=new Brick(part,0,0,0);MakeBrick(b,stage.transform);
            var target=new RenderTexture(256,256,0,RenderTextureFormat.ARGB32){name=part.ToString()};target.Create();
            FrameThumbnail(new Bounds(stage.transform.position+new Vector3(b.W*.5f,part.Height*LayerHeight*.5f+.05f,b.D*.5f),new Vector3(b.W,part.Height*LayerHeight+.1f,b.D)),1.13f,.98f);
            RenderSmooth(target);
            stage.SetActive(false);Destroy(stage);thumbnails.Add(part,target);return target;
        }
        // Pictures are drawn with 4x MSAA into a borrowed texture and kept
        // without it: kept with MSAA and depth, each cost about seven times
        // the memory, and the list of 120 levels holds a picture of every one.
        void RenderSmooth(RenderTexture target)
        {
            var smooth=RenderTexture.GetTemporary(target.width,target.height,16,target.format,RenderTextureReadWrite.Default,4);var active=RenderTexture.active;
            try{thumbnailCamera.targetTexture=smooth;thumbnailCamera.Render();thumbnailCamera.targetTexture=null;Graphics.Blit(smooth,target);}
            finally{thumbnailCamera.targetTexture=null;RenderTexture.active=active;RenderTexture.ReleaseTemporary(smooth);}
        }
        // Fits the projected box, so long and flat parts use the whole picture;
        // the smallest parts keep looking smaller than the big ones.
        void FrameThumbnail(Bounds b,float margin,float least)
        {
            if(worldPainted<0)PaintWorld(CurrentWorld); // sets the light, else the first pictures come out black

            var turn=Quaternion.Euler(30,35,0);var back=Quaternion.Inverse(turn);float half=0;var e=b.extents;
            for(int i=0;i<8;i++){var p=back*new Vector3((i&1)==0?-e.x:e.x,(i&2)==0?-e.y:e.y,(i&4)==0?-e.z:e.z);half=Mathf.Max(half,Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.y)));}
            float distance=Mathf.Max(9f,b.size.magnitude*1.2f);thumbnailCamera.farClipPlane=distance*2f+20f;thumbnailCamera.transform.rotation=turn;thumbnailCamera.transform.position=b.center-turn*Vector3.forward*distance;
            thumbnailCamera.orthographicSize=Mathf.Max(least,half*margin);
        }
        // Figure pictures reuse one set of brick views: making and destroying
        // hundreds of objects for each picture stalled the scrolling list.
        Transform thumbnailStage;
        readonly List<(GameObject view,MeshFilter filter,MeshRenderer renderer)> thumbnailBricks=new List<(GameObject,MeshFilter,MeshRenderer)>();
        void StageModel(IReadOnlyList<SpatialPart> parts,bool lite)
        {
            if(thumbnailStage==null){var stage=new GameObject("Model thumbnail stage");stage.layer=10;stage.transform.position=new Vector3(0,0,40);thumbnailStage=stage.transform;}
            thumbnailStage.gameObject.SetActive(true);
            while(thumbnailBricks.Count<parts.Count)
            {
                var view=new GameObject("Brick");view.layer=10;view.transform.SetParent(thumbnailStage,false);
                thumbnailBricks.Add((view,view.AddComponent<MeshFilter>(),view.AddComponent<MeshRenderer>()));
            }
            for(int i=0;i<thumbnailBricks.Count;i++)
            {
                var b=thumbnailBricks[i];
                if(i>=parts.Count){if(b.view.activeSelf)b.view.SetActive(false);continue;}
                var part=parts[i];var visual=VisualPart(part);var key=(visual.Shape,0,lite);
                if(!brickMeshes.TryGetValue(key,out var mesh)){mesh=BrickGeometry.Create(visual,0,lite?BrickGeometry.LiteSegments:BrickGeometry.FullSegments);brickMeshes.Add(key,mesh);}
                b.filter.sharedMesh=mesh;b.renderer.sharedMaterial=materials[part.Ink];
                b.view.transform.SetLocalPositionAndRotation(SpatialDragProjection.LocalPosition(part.Pose),SpatialDragProjection.LocalRotation(part.Pose));
                if(!b.view.activeSelf)b.view.SetActive(true);
            }
        }
        void CreateModelThumbnail(int index)
        {
            if(index<0||index>=levels.Length||modelThumbnails.ContainsKey(index))return;
            var origin=new Vector3(0,0,40);GameObject stage=null;
            var model=levels[index].Target;
            var target=new RenderTexture(320,320,0,RenderTextureFormat.ARGB32){name=levels[index].Name};
            try{
                SpatialPuzzle.TryFromLegacy(levels[index],out var thumbnailSpatial);
                Bounds box;
                if(thumbnailSpatial!=null){StageModel(thumbnailSpatial.Target,thumbnailSpatial.Target.Count>LargeModelParts);box=SpatialBoundsOf(thumbnailSpatial.Target);}
                else
                {
                    stage=new GameObject("Model thumbnail stage");stage.layer=10;stage.transform.position=origin;
                    foreach(var b in model)MakeBrick(b,stage.transform);
                    box=new Bounds(new Vector3(model[0].X,0,model[0].Z),Vector3.zero);
                    foreach(var b in model){box.Encapsulate(new Vector3(b.X,b.Y*LayerHeight,b.Z));box.Encapsulate(new Vector3(b.X+b.W,b.Top*LayerHeight,b.Z+b.D));}
                }
                box.center+=origin;FrameThumbnail(box,1.08f,1.2f);
                target.Create();RenderSmooth(target);modelThumbnails.Add(index,target);
            }catch(Exception e){failedModelThumbnails.Add(index);target.Release();Destroy(target);Debug.LogWarning("Model preview failed: "+e.Message);}
            finally{thumbnailCamera.targetTexture=null;if(thumbnailStage!=null)thumbnailStage.gameObject.SetActive(false);if(stage!=null){stage.SetActive(false);Destroy(stage);}}
        }
        // One picture a frame, or a few pieces of a scene's: the level list
        // asks for the ones in view first (UpdateRetainedLibrary). With
        // nothing to draw, the figures of the world played get ready.
        void DrawPictures()
        {
            if(settingsOpen||helpOpen)return;
            if(pendingModelThumbnail>=0&&(libraryOpen||homeOpen||FinishCardActive)){int index=pendingModelThumbnail;pendingModelThumbnail=-1;CreateModelThumbnail(index);}
            else if(pendingScenePicture>=0&&libraryOpen&&!sceneOpen){if(StepScenePicture(pendingScenePicture))pendingScenePicture=-1;}
            else if(!sceneOpen&&(homeOpen&&!libraryOpen||libraryOpen&&LibraryResting||FinishCardActive))WarmFigures();
        }
        static Mesh RoundedBox(Vector3 size,float radius)
        {
            var vertices=new List<Vector3>(); var normals=new List<Vector3>(); var tris=new List<int>();
            var half=size*.5f; float r=Mathf.Min(radius,Mathf.Min(half.x,Mathf.Min(half.y,half.z))*.8f);
            var inner=half-Vector3.one*r;
            Vector3[] n={Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
            Vector3[] u={Vector3.up,Vector3.forward,Vector3.forward,Vector3.right,Vector3.right,Vector3.up};
            Vector3[] v={Vector3.forward,Vector3.up,Vector3.right,Vector3.forward,Vector3.up,Vector3.right};
            float[] Axis(float h)=>new[]{-h,-h+r*.35f,-h+r,h-r,h-r*.35f,h};
            float Half(Vector3 axis)=>Vector3.Dot(half,new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)));
            for(int f=0;f<6;f++){
                var a=Axis(Half(u[f]));var b=Axis(Half(v[f]));int offset=vertices.Count;
                foreach(float y in b)foreach(float x in a){
                    Vector3 p=n[f]*Half(n[f])+u[f]*x+v[f]*y;
                    Vector3 q=new Vector3(Mathf.Clamp(p.x,-inner.x,inner.x),Mathf.Clamp(p.y,-inner.y,inner.y),Mathf.Clamp(p.z,-inner.z,inner.z));
                    Vector3 normal=(p-q).normalized; vertices.Add(q+normal*r); normals.Add(normal);
                }
                for(int y=0;y<5;y++)for(int x=0;x<5;x++){
                    int i=offset+y*6+x;tris.Add(i);tris.Add(i+1);tris.Add(i+6);tris.Add(i+1);tris.Add(i+7);tris.Add(i+6);
                }
            }
            var m=new Mesh{name="Rounded brick"};m.SetVertices(vertices);m.SetNormals(normals);m.SetTriangles(tris,0);m.RecalculateBounds();return m;
        }
        void LoadLevel(int index)
        {
            CancelEffects();if(audioSource!=null)audioSource.Stop();
            CancelAllPointers();pinching=false;pinchRejected=false;previousPinch=0;restartConfirm=false;goalOrbit=false;
            modelOverlayOpen=modelIntro=peekWhole=pauseOpen=false;brickMenuOpen=paletteOpen=false;trayPicked=orientationChosen=viewTouched=false;stageBoundsKey=-1;CloseConfirm();lastEditAt=Time.unscaledTime;
            modelOpened=pauseOpened=finishOpened=-1;combo=0;finishGained=finishLanded=starOffered=false;burst.Cancel();yaw=42;pitch=34;
            zoomTouched=false;zoomSnap=true;
            level=Mathf.Clamp(index,0,levels.Length-1);if(level<catalogCount)campaignLevel=level;paletteOpen=false;game=new Assembly(levels[level]);LoadHints();
            PrepareSpatialMode();if(TryLoadSpatialLevel())return;
            foreach(Transform t in referenceRoot){t.gameObject.SetActive(false);Destroy(t.gameObject);}
            referenceViews.Clear();
            foreach(var b in game.Puzzle.Target)referenceViews.Add((b,MakeBrick(b,referenceRoot)));
            modelCenterHeight=Mathf.Max(1.2f,game.Puzzle.Target.Max(b=>b.Top)*LayerHeight*.5f);
            referenceLayers=game.Puzzle.Target.Select(b=>b.Y).Distinct().OrderBy(y=>y).ToArray();
            maxReferenceLayer=referenceLayers[referenceLayers.Length-1];referenceLayer=maxReferenceLayer;
            showcase=false;autoOrbit=false;showcaseYaw=0;helpOpen=false;celebrationStart=-10;
            selected=game.Parts.First();turn=0;scroll=Vector2.zero;trayReveal=true;hudLevelIndex=-1;libraryOpen=false;settingsOpen=false;removeMode=false;removeIndex=-1;
            trayParts=game.Parts.ToArray();
            foreach(var p in trayParts)Thumbnail(p);
            string raw=PlayerPrefs.GetString(SaveKey(level),"1|");
            bool restored=AssemblySave.TryDecode(raw,game.Puzzle,out var saved)&&game.TryRestore(saved);
            completed=BuildComplete;goalPending=!completed&&BuildCount==0;viewingGoal=false;levelIntro=false;
            message=!restored?"Invalid save ignored. Start a new build.":completed?"Model complete.":BuildCount>0?"Welcome back! Continue your build.":"Choose a brick, then tap a connection.";
            Persist();Rebuild();
        }
        void ShowHint()
        {
            if(SpatialMode){ShowSpatialHint();return;}
            if(completed)return;
            if(!AssemblyHint.TryNext(game,out var next)){message="Compare your build with the reference. Undo or remove a mismatched brick.";return;}
            Select(next.Part);turn=next.Turn;RefreshCandidates();Preview(next);
            message="Hint: this brick fits the model. Tap BUILD!";
        }
        void SetReferenceLayer(int layer)
        {
            referenceLayer=Mathf.Clamp(layer,referenceLayers[0],maxReferenceLayer);
            ApplyReferenceVisibility();
        }
        void StepReferenceLayer(int delta)
        {
            int index=Array.IndexOf(referenceLayers,referenceLayer);
            SetReferenceLayer(referenceLayers[Mathf.Clamp(index+delta,0,referenceLayers.Length-1)]);
        }
        void ResetView(){zoomTouched=viewTouched=false;yaw=42;pitch=34;zoom=4.0f;showcaseYaw=0;goalOrbit=false;zoomSnap=false;if(SpatialMode&&!collectionPreview){if(showcase)FitSpatialView(spatialBuild.Parts);}}
        void Persist()
        {
            restartConfirm=false;
            if(SpatialMode)SaveSpatialProgress();
            else PlayerPrefs.SetString(SaveKey(level),AssemblySave.Encode(game.Bricks));
            // The daily figure and free build never move the place on the path.
            if(!Special)
            {
                PlayerPrefs.SetInt("Brickora.ActiveLevel",level);
                PlayerPrefs.SetString("Brickora.ActiveLevelName.v1",levels[level].Name);
            }
            starsDirty=true;completedCache=-1;
            bool fresh=false;
            if(BuildComplete){
                fresh=!IsCollected(level);
                if(fresh){finishGained=true;Policy.LevelFinished();if(DailyLevel)DailyFinished();}
                PlayerPrefs.SetInt(StarsKey(level),Mathf.Max(StarsOf(level),EarnedStars));
                PlayerPrefs.SetInt(CollectionKey(level),1);completedCache=-1;
                if(!Special)unlocked=Mathf.Max(unlocked,Mathf.Min(level+1,catalogCount-1));
            }
            PlayerPrefs.SetInt("Brickora.Unlocked",unlocked);
            PlayerPrefs.SetString("Brickora.UnlockedName.v1",levels[unlocked].Name);
            PlayerPrefs.Save();
            if(fresh)ConsiderReview();
        }
        void Rebuild()
        {
            if(SpatialMode){RebuildSpatial();return;}
            // Reuse meshes and objects; restore exact positions after interrupted placement animations.
            var old=new Dictionary<Brick,GameObject>();
            for(int i=0;i<displayedBricks.Count;i++)old.Add(displayedBricks[i],placed[i]);
            placed.Clear();displayedBricks.Clear();
            foreach(var b in game.Bricks){
                if(old.TryGetValue(b,out var g)){old.Remove(b);g.transform.localPosition=new Vector3(b.X,b.Y*LayerHeight,b.Z);foreach(var renderer in g.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=materials[b.Part.Ink];}
                else g=MakeBrick(b,buildRoot);
                placed.Add(g);displayedBricks.Add(b);
            }
            foreach(var g in old.Values){g.SetActive(false);Destroy(g);}
            removeIndex=-1;removeMode=false;ClearPreview(); RefreshCandidates();
        }
        void ClearPreview(){restartConfirm=false;preview=null;spatialPending=null;spatialGhostPart=null;if(ghost!=null){ghost.SetActive(false);Destroy(ghost);}ghost=null;}
        void RefreshCandidates()
        {
            if(RemainingPart(selected)==0){var next=game.Parts.Where(p=>RemainingPart(p)>0).ToArray();if(next.Length>0){selected=next[0];turn=0;trayReveal=true;}}
            candidates=game.Candidates(selected,turn).ToArray();markerCacheDirty=true;
        }
        void Select(Part p){if(SpatialMode){SelectSpatial(p);return;}if(RemainingPart(p)==0)return;restartConfirm=false;if(p.Equals(selected)&&!removeMode&&HasPreview)return; if(tutorialStep==0)tutorialStep=1;Play(false);if(haptics)HapticFeedback.Select();selected=p;turn=0;trayReveal=true;removeMode=false;removeIndex=-1;RestoreMaterials();ClearPreview();RefreshCandidates();message="Tap a connection to preview your brick.";}
        void Rotate(){if(SpatialMode){RotateSpatial();return;}if(selected.Width==selected.Depth||RemainingPart(selected)==0)return;removeMode=false;removeIndex=-1;RestoreMaterials();turn=(turn+1)%2;ClearPreview();RefreshCandidates();message=candidates.Length==0?"No connection here. Try another brick or rotation.":"Brick rotated. Tap a connection.";Cue(FeedbackEnvelope.Cue.Rotate);}
        void Preview(Brick b){if(tutorialStep>=0)tutorialStep=2;ClearPreview();preview=b;ghost=MakeBrick(b,buildRoot,true);message="Preview ready. Tap BUILD!";Play(false);}
        void Place()
        {
            if(SpatialMode){PlaceSpatial();return;}
            if(!HasPreview)return;
            var b=preview.Value;
            if(!game.Place(b)){ClearPreview();RefreshCandidates();message="That connection is no longer available. Choose another.";Cue(FeedbackEnvelope.Cue.Invalid);return;}
            if(tutorialStep>=0){tutorialStep=-1;PlayerPrefs.SetInt("Brickora.TutorialSeen",1);}
            SettleSnap(true);
            Rebuild();var placedObject=placed[placed.Count-1];
            completed=BuildComplete;Persist();
            if(reducedMotion){Contact(b);if(completed)StartCoroutine(CompletionSound());}
            else{
                snapTransform=placedObject.transform;snapBrick=b;snapEnd=snapTransform.localPosition;
                activeSnap=StartCoroutine(Snap(completed));
            }
            if(completed){
                celebrationStart=Time.unscaledTime;message="Beautiful work! Model complete.";
            }else message=BuildCount==TargetCount?"Not quite the same. Undo or remove a brick.":"Choose the next brick.";
        }
        System.Collections.IEnumerator Snap(bool finishesModel)
        {
            float time=0;
            while(snapTransform!=null&&snapTransform.gameObject.activeInHierarchy&&time<.13f){time+=Time.unscaledDeltaTime;float a=Mathf.Clamp01(time/.13f);snapTransform.localPosition=snapEnd+Vector3.up*(.23f*(1-a)*(1-a));yield return null;}
            bool contact=snapTransform!=null&&snapTransform.gameObject.activeInHierarchy;
            if(contact)snapTransform.localPosition=snapEnd;
            activeSnap=null;snapTransform=null;
            if(contact){Contact(snapBrick);if(finishesModel)StartCoroutine(CompletionSound());}
        }
        void SettleSnap(bool emitContact)
        {
            if(activeSnap!=null)StopCoroutine(activeSnap);
            activeSnap=null;
            if(snapTransform!=null){snapTransform.localPosition=snapEnd;if(emitContact&&snapTransform.gameObject.activeInHierarchy)Contact(snapBrick);}
            snapTransform=null;
        }
        System.Collections.IEnumerator CompletionSound()
        {
            yield return new WaitForSecondsRealtime(.10f);
            if(completed){Cue(FeedbackEnvelope.Cue.Complete);if(haptics)HapticFeedback.Complete();if(completionHalo!=null){var center=SpatialMode?SpatialCenter(false):new Vector3(3,.04f,3);float radius=SpatialMode?Mathf.Max(1f,SpatialBoundsOf(spatialBuild.Parts).size.magnitude*.55f):3.4f;completionHalo.Trigger(buildRoot.TransformPoint(center),radius,reducedMotion);}}
        }
        void Undo(){if(SpatialMode?spatialBuild.Undo():game.Undo()){combo=0;lastEditAt=Time.unscaledTime;CancelEffects();completed=BuildComplete;Persist();Rebuild();Play(false);message="Action undone.";}}
        void Redo(){if(SpatialMode?spatialBuild.Redo():game.Redo()){CancelEffects();completed=BuildComplete;Persist();Rebuild();Play(false);message=completed?"Model complete.":"Action restored.";}}
        void RestoreMaterials(){if(SpatialMode){RestoreSpatialMaterials();return;}for(int i=0;i<placed.Count;i++)foreach(var renderer in placed[i].GetComponentsInChildren<Renderer>())renderer.sharedMaterial=materials[game.Bricks[i].Part.Ink];}
        void Remove()
        {
            if(SpatialMode){RemoveSpatial();return;}
            if(removeIndex>=0&&game.Remove(removeIndex)){CancelEffects();completed=false;Persist();Rebuild();Cue(FeedbackEnvelope.Cue.Remove);if(haptics)HapticFeedback.Remove();removeMode=false;removeIndex=-1;message="Brick returned to the tray.";return;}
            removeMode=!removeMode;removeIndex=-1;RestoreMaterials();ClearPreview();message=removeMode?"Tap the brick you want to remove.":"Choose a brick, then tap a connection.";
        }
        int PickBrick(Vector2 p)
        {
            var ray=buildCamera.ScreenPointToRay(new Vector3(uiOrigin.x+p.x*uiScale,Screen.height-uiOrigin.y-p.y*uiScale,0));int result=-1;float nearest=float.PositiveInfinity;
            for(int i=0;i<BuildCount;i++){
                var b=game.Bricks[i];var bounds=new Bounds(new Vector3(b.X+b.W*.5f,b.Y*LayerHeight+b.Part.Height*LayerHeight*.5f,b.Z+b.D*.5f),new Vector3(b.W,b.Part.Height*LayerHeight+.1f,b.D));
                if(bounds.IntersectRay(ray,out float d)&&d<nearest){nearest=d;result=i;}
            }return result;
        }
        void SelectRemoval(Vector2 p)
        {
            if(SpatialMode){SelectSpatialRemoval(p);return;}
            int i=PickBrick(p);RestoreMaterials();removeIndex=-1;
            if(!game.CanRemove(i)){message="Choose an exposed brick to remove.";return;}
            removeIndex=i;foreach(var renderer in placed[i].GetComponentsInChildren<Renderer>())renderer.sharedMaterial=removalMaterial;
            message="Tap Confirm removal to return this brick.";
        }
        void Cue(FeedbackEnvelope.Cue cue)
        {
            feedback?.Play(audioSource,cue,sound,volume);
            if(cue==FeedbackEnvelope.Cue.Complete&&sound&&volume>0)DuckMusic(4.4f);
        }
        int lastClickFrame=-1;
        void Play(bool snap,Part part=default)
        {
            // A button clicks by itself; its action may ask for the same click.
            if(!snap){if(lastClickFrame==Time.frameCount)return;lastClickFrame=Time.frameCount;}
            Cue(snap?FeedbackClips.ForSnap(part.Width,part.Depth,part.Height):FeedbackEnvelope.Cue.Select);
            if(haptics&&snap)HapticFeedback.Snap();
        }
        void CancelEffects()
        {
            SettleSnap(false);StopAllCoroutines();StopAct();ClearPops();glides.Clear();
            if(contactPulse!=null)contactPulse.Cancel();
            if(completionHalo!=null)completionHalo.Cancel();
        }
        void Contact(Brick b)
        {
            Play(true,b.Part);
            if(contactPulse!=null)contactPulse.Trigger(buildRoot.TransformPoint(new Vector3(b.X+b.W*.5f,b.Y*LayerHeight,b.Z+b.D*.5f)),Mathf.Sqrt(b.W*b.W+b.D*b.D)*.5f,reducedMotion);
        }
        void Update()
        {
            try{if(Input.GetKeyDown(KeyCode.Escape))BackNavigation();else KeyboardShortcuts();}catch(InvalidOperationException){}
            FitOrientation();DrawPictures();UpdateReview();
            safeArea=Screen.safeArea;
            if(safeArea.width<1||safeArea.height<1)safeArea=new Rect(0,0,Screen.width,Screen.height);
            uiOrigin=new Vector2(safeArea.x,Screen.height-safeArea.yMax);
            bool portraitScreen=safeArea.width<safeArea.height;
            uiScale=Mathf.Max(.1f,Mathf.Min(safeArea.width/(portraitScreen?390f:850f),safeArea.height/(portraitScreen?700f:580f)));
            float w=safeArea.width/uiScale,h=safeArea.height/uiScale;
            bool legacy=retainedHomeFailed||retainedHudFailed||!SpatialMode;
            float headerHeight=legacy?90:completed?Mathf.Lerp(HudHeaderHeight,28,reducedMotion?1:Mathf.SmoothStep(0,1,(Time.unscaledTime-celebrationStart)/.45f)):HudHeaderHeight;
            float footerHeight=legacy?210:PlayfulFooterHeight;
            buildRect=new Rect(0,headerHeight,w,Mathf.Max(100,h-headerHeight-footerHeight));
            if(completed&&!legacy)buildRect.width-=FinishSideShown(w,h);
            referenceRect=new Rect(0,90,w,Mathf.Max(100,h-90-GoalFooterHeight));
            // Settings and help are sheets over the scene, so it stays in view.
            bool sceneShown=!homeOpen&&!libraryOpen&&!sceneOpen,sceneVisible=sceneShown&&!settingsOpen&&!helpOpen;
            if(viewingGoal&&goalOrbit&&sceneVisible&&!reducedMotion){float elapsed=Time.unscaledTime-goalOrbitStart;if(elapsed<2.4f)yaw=Mathf.Repeat(yaw+Time.unscaledDeltaTime*25,360);else goalOrbit=false;}
            if(showcase&&autoOrbit&&!reducedMotion&&sceneVisible)showcaseYaw=(showcaseYaw+Time.unscaledDeltaTime*22)%360;
            referenceCamera.enabled=sceneShown&&(viewingGoal||collectionPreview);buildCamera.enabled=sceneShown&&!collectionPreview&&!viewingGoal;
            if(showcase){buildRect=new Rect(0,78,w,Mathf.Max(100,h-78-ShowcaseFooterHeight));if(collectionPreview)referenceRect=buildRect;}
            UpdateAutoZoom();SetCamera(referenceCamera,referenceRect,ReferenceOrigin);SetCamera(buildCamera,buildRect,Vector3.zero);
            UpdateModelCamera(w,h);UpdateTurnTweens();UpdatePops();UpdateAct();UpdateDrag();UpdateHintGlow();UpdateWorld();UpdateMusic();UpdateBricko();
            if(homeOpen&&Special&&!sceneOpen)ReturnToCampaign();
            UpdateRetainedHome(w,h);
            UpdateRetainedHud(w,h);
            UpdateRetainedLibrary(w,h);
            UpdateRetainedSettings(w,h);
            UpdateRetainedHelp(w,h);
            UpdateScene(w,h);
            UpdateCurtain();
            if(sceneVisible&&!showcase&&!viewingGoal&&!SpatialMode)UpdateMarkerCache();
            // Legacy touch input is optional; mouse/touch taps are also handled by IMGUI.
            try{
                if(Input.touchCount>=2&&sceneVisible&&!modelOverlayOpen){
                    var a=Input.GetTouch(0);var b=Input.GetTouch(1);float d=Vector2.Distance(a.position,b.position);var middle=(a.position+b.position)*.5f;
                    if(!pinching||previousPinch==0){
                        Vector2 p=TouchToUi(a.position),q=TouchToUi(b.position);
                        var activeRect=viewingGoal||collectionPreview?referenceRect:buildRect;
                        pinchRejected=(pinching&&pinchRejected)||!(activeRect.Contains(p)&&activeRect.Contains(q))||(!viewingGoal&&!showcase&&(BuildControls().Contains(p)||BuildControls().Contains(q)))||!TouchOnScene(a.position)||!TouchOnScene(b.position);
                        previousPinch=0;
                    }
                    // A second finger on a button (Turn while dragging) is a tap, not a pinch.
                    if(pinchRejected&&!pinching){previousPinch=0;}
                    else{
                    if(!pinchRejected&&previousPinch>0&&d>1){zoomTouched=viewTouched=true;zoom=Mathf.Clamp(zoom*previousPinch/d,MinZoom,MaxZoom);
                        // Two fingers also turn the view: no brick can be moved by accident.
                        var slide=(middle-pinchMiddle)/uiScale;yaw=Mathf.Repeat(yaw+slide.x*.45f,360);pitch=Mathf.Clamp(pitch-slide.y*.30f,8,78);autoOrbit=false;if(showcase){yaw=Mathf.Repeat(yaw+showcaseYaw,360);showcaseYaw=0;}}
                    if(!pinchRejected)goalOrbit=false;
                    previousPinch=d;pinchMiddle=middle;pinching=true;dragging=false;CancelSpatialPointer();if(hudPointer>=0)CancelHudPointer();if(showcasePointer>=0)CancelShowcasePointer();
                    }
                }else if(Input.touchCount==0||!sceneVisible){pinching=false;pinchRejected=false;previousPinch=0;}
                else if(pinching){previousPinch=0;}
            }catch(InvalidOperationException){}
        }
        void BackNavigation()
        {
            CancelAllPointers();restartConfirm=false;
            if(ConfirmOpen){CloseConfirm();return;}
            if(NameOpen){CloseName();return;}
            if(sceneOpen){CloseScene();return;}
            if(Celebrating&&RetainedHudActive){SkipCelebration();return;}
            if(helpOpen){CloseHelp();return;}
            if(settingsOpen){CloseSettings();return;}
            if(libraryOpen){libraryOpen=false;return;}
            if(pauseOpen){ClosePause();return;}
            if(modelOverlayOpen){CloseModelCard();return;}
            if(viewingGoal){CloseGoal();return;}
            if(showcase){ExitShowcase();return;}
            if(homeOpen)return;
            if(brickMenuOpen){CloseBrickMenu();return;}
            if(paletteOpen&&Sandbox){paletteOpen=false;return;}
            if(HasPreview){ClearPreview();message=SpatialMode?"Drag a brick into the scene.":"Choose another connection.";return;}
            if(removeMode){removeMode=false;removeIndex=-1;RestoreMaterials();message="Choose a brick, then tap a connection.";return;}
            if(RetainedHudActive)OpenPause();else homeOpen=true;
        }
        void OnApplicationQuit()=>PlanReminders();
        void OnApplicationPause(bool paused){if(paused){PlanReminders();CancelAllPointers();pinching=false;pinchRejected=false;previousPinch=0;CancelEffects();if(audioSource!=null)audioSource.Stop();if(game!=null){foreach(var pair in displayedBricks.Select((brick,i)=>(brick,i))){var b=pair.brick;placed[pair.i].transform.localPosition=new Vector3(b.X,b.Y*LayerHeight,b.Z);}}PlayerPrefs.Save();}}
        Vector2 TouchToUi(Vector2 p)=>new Vector2((p.x-uiOrigin.x)/uiScale,(Screen.height-p.y-uiOrigin.y)/uiScale);
        const float MinZoom=1.5f;
        bool zoomTouched,zoomSnap=true;Vector2 pinchMiddle;
        // The view fits the figure (a big one: the steps so far) and stays put
        // while bricks go in. It moves only when a new step begins, and never
        // after the player has chosen a zoom.
        void UpdateAutoZoom()
        {
            if(!SpatialMode||zoomTouched||showcase||viewingGoal||collectionPreview||!buildCamera.enabled)return;
            float goal=Mathf.Clamp(FitZoom(FocusBounds(),buildRect),MinZoom,MaxZoom);
            zoom=zoomSnap||reducedMotion?goal:Mathf.Lerp(zoom,goal,1f-Mathf.Exp(-3.5f*Time.unscaledDeltaTime));zoomSnap=false;
        }
        int focusStage=-1;SpatialPuzzle focusPuzzle;Bounds focusBounds;
        Bounds FocusBounds()
        {
            if(!largeModel)return spatialTargetBounds;
            int stage=CurrentStage;if(focusPuzzle==spatialPuzzle&&focusStage==stage)return focusBounds;
            focusPuzzle=spatialPuzzle;focusStage=stage;var range=spatialPuzzle.Stages[stage];
            focusBounds=SpatialBoundsOf(spatialPuzzle.Target.Take(range.Start+range.Count));return focusBounds;
        }
        // Zoom at which the bounds fill about two thirds of the play area.
        float FitZoom(Bounds b,Rect area)
        {
            var turn=Quaternion.Inverse(Quaternion.Euler(34,42,0));float w=0,h=0;var e=b.extents;
            for(int i=0;i<4;i++){var p=turn*new Vector3((i&1)==0?-e.x:e.x,e.y,(i&2)==0?-e.z:e.z);w=Mathf.Max(w,Mathf.Abs(p.x));h=Mathf.Max(h,Mathf.Abs(p.y));}
            float aspect=Mathf.Max(.1f,area.width/Mathf.Max(area.height,1));
            return Mathf.Max(w/(.68f*aspect),h/.60f)/Mathf.Max(1,1.05f/aspect);
        }
        // The picture always covers the whole screen; only the lens shifts, so the
        // model sits in the middle of its area and nothing is cut at a panel edge.
        void View(Camera c,Rect area,Vector3 center,Quaternion turn,float half,float distance)
        {
            c.rect=new Rect(0,0,1,1);float pixels=Mathf.Max(1,area.height*uiScale);c.orthographicSize=half*Screen.height/pixels;c.farClipPlane=distance*2f+20f;
            float unit=2f*half/pixels,dx=uiOrigin.x+area.center.x*uiScale-Screen.width*.5f,dy=Screen.height*.5f-uiOrigin.y-area.center.y*uiScale;
            c.transform.rotation=turn;c.transform.position=center-turn*new Vector3(dx*unit,dy*unit,distance);
        }
        void SetCamera(Camera c,Rect r,Vector3 origin)
        {
            var center=origin+new Vector3(3,modelCenterHeight,3);
            if(collectionPreview&&spatialCollectionModel!=null&&c==referenceCamera)center=origin+SpatialModelBounds(spatialCollectionModel).center;
            else if(SpatialMode&&!collectionPreview)center=origin+(c==referenceCamera?SpatialCenter(true):SpatialBuildCameraCenter());
            else if((viewingGoal&&c==referenceCamera)||(showcase&&((collectionPreview&&c==referenceCamera)||(!collectionPreview&&c==buildCamera)))){
                IEnumerable<Brick> model=viewingGoal?game.Puzzle.Target:collectionPreview?levels[collectionPreviewIndex].Target:game.Bricks;float x0=model.Min(b=>b.X),x1=model.Max(b=>b.X+b.W),z0=model.Min(b=>b.Z),z1=model.Max(b=>b.Z+b.D);
                center=origin+new Vector3((x0+x1)*.5f,model.Max(b=>b.Top)*LayerHeight*.5f,(z0+z1)*.5f);
            }
            View(c,r,center,Quaternion.Euler(pitch,yaw+(showcase?showcaseYaw:0),0),zoom*Mathf.Max(1,1.05f/(r.width/Mathf.Max(r.height,1))),CameraDistance);
        }
        Vector2 Project(Brick b)
        {
            var v=buildCamera.WorldToScreenPoint(new Vector3(b.X+b.W*.5f,b.Y*LayerHeight+.09f,b.Z+b.D*.5f));
            return new Vector2((v.x-uiOrigin.x)/uiScale,(Screen.height-v.y-uiOrigin.y)/uiScale);
        }
        bool VisibleCandidate(Brick b)
        {
            var world=new Vector3(b.X+b.W*.5f,b.Y*LayerHeight+.09f,b.Z+b.D*.5f);
            var screen=buildCamera.WorldToScreenPoint(world);
            var ray=buildCamera.ScreenPointToRay(screen);
            float distance=Vector3.Dot(world-ray.origin,ray.direction);
            foreach(var a in game.Bricks){
                var bounds=new Bounds(new Vector3(a.X+a.W*.5f,a.Y*LayerHeight+a.Part.Height*LayerHeight*.5f,a.Z+a.D*.5f),new Vector3(a.W-.03f,a.Part.Height*LayerHeight-.015f,a.D-.03f));
                if(bounds.IntersectRay(ray,out float hit)&&hit<distance-.045f)return false;
            }
            return distance>0;
        }
        void UpdateMarkerCache()
        {
            var view=buildCamera.worldToCameraMatrix;var projection=buildCamera.projectionMatrix;
            if(!markerCacheDirty&&view==previousView&&projection==previousProjection&&previousOrigin==uiOrigin&&previousScale==uiScale&&previousBuildRect==buildRect&&previousControls==BuildControls())return;
            previousView=view;previousProjection=projection;previousOrigin=uiOrigin;previousScale=uiScale;previousBuildRect=buildRect;previousControls=BuildControls();markerCacheDirty=false;
            visibleMarkers.Clear();
            foreach(var b in candidates){var p=Project(b);if(buildRect.Contains(p)&&!BuildControls().Contains(p)&&VisibleCandidate(b))visibleMarkers.Add((b,p));}
        }
        void HandlePointer(Event e)
        {
            if(pinching||homeOpen||libraryOpen||settingsOpen||helpOpen||sceneOpen)return;
            bool over=(viewingGoal||collectionPreview?referenceRect:buildRect).Contains(e.mousePosition);
            // Leave camera/layer controls to GUI buttons rather than capturing their pointer events.
            if(!showcase&&!viewingGoal&&BuildControls().Contains(e.mousePosition))over=false;
            if(e.type==EventType.ScrollWheel&&over){goalOrbit=false;zoom=Mathf.Clamp(zoom+e.delta.y*.36f*ZoomStep,MinZoom,MaxZoom);e.Use();}
            if(e.type==EventType.MouseDown&&over&&e.button==0){goalOrbit=false;restartConfirm=false;dragging=true;moved=false;startPointer=lastPointer=e.mousePosition;e.Use();}
            if(e.type==EventType.MouseDrag&&dragging){var d=e.mousePosition-lastPointer;lastPointer=e.mousePosition;
                if(Vector2.Distance(e.mousePosition,startPointer)>9)moved=true;
                if(moved){autoOrbit=false;if(showcase){yaw+=showcaseYaw;showcaseYaw=0;}yaw=Mathf.Repeat(yaw+d.x*.65f,360);pitch=Mathf.Clamp(pitch+d.y*.45f,15,78);}e.Use();}
            if(e.type==EventType.MouseUp&&dragging){dragging=false;
                if(Vector2.Distance(e.mousePosition,startPointer)>9)moved=true;
                if(!moved&&!showcase&&!viewingGoal&&buildRect.Contains(e.mousePosition)&&!BuildControls().Contains(e.mousePosition))PickBuildPosition(e.mousePosition);
                e.Use();}
        }
        static Texture2D Texture(Color c,int radius=0){
            int size=radius>0?48:1;var t=new Texture2D(size,size,TextureFormat.RGBA32,false);t.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float dx=Mathf.Max(radius-x,x-(size-1-radius),0),dy=Mathf.Max(radius-y,y-(size-1-radius),0);
                var color=c;if(radius>0)color.a*=Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy));t.SetPixel(x,y,color);
            }t.Apply();return t;
        }
        static Texture2D RaisedTexture(Color top,Color bottom,Color edge,int radius=12,int relief=5)
        {
            const int size=64;var t=new Texture2D(size,size,TextureFormat.RGBA32,false);t.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float dx=Mathf.Max(radius-x,x-(size-1-radius),0),dy=Mathf.Max(radius-y,y-(size-1-radius),0);
                float alpha=Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy));
                var c=y<relief?edge:Color.Lerp(bottom,top,Mathf.Clamp01((y-relief)/(float)(size-relief-1)));
                if(y==size-3&&x>radius&&x<size-radius)c=Color.Lerp(c,Color.white,.18f);
                c.a*=alpha;t.SetPixel(x,y,c);
            }
            t.Apply();return t;
        }
        void InitGui()
        {
            if(header!=null)return;
            buttonTex=RaisedTexture(new Color(1,.99f,.98f),new Color(.86f,.90f,.94f),new Color(.61f,.69f,.78f));
            selectedTex=RaisedTexture(new Color(.84f,1,.93f),new Color(.54f,.85f,.74f),new Color(.23f,.57f,.47f));
            panelTex=Texture(new Color(.12f,.20f,.38f));markerTex=Texture(new Color(.12f,.57f,.76f,.94f),16);
            cardTex=RaisedTexture(new Color(.24f,.34f,.44f),new Color(.13f,.19f,.27f),new Color(.045f,.075f,.12f),16,5);
            shadowTex=Texture(new Color(0,0,0,.24f),12);
            primaryPressedTex=RaisedTexture(new Color(.12f,.65f,.49f),new Color(.07f,.49f,.36f),new Color(.06f,.36f,.27f),12,2);
            secondaryPressedTex=RaisedTexture(new Color(.25f,.36f,.46f),new Color(.15f,.24f,.34f),new Color(.09f,.13f,.20f),12,2);
            primaryTex=RaisedTexture(new Color(.26f,.84f,.63f),new Color(.08f,.58f,.42f),new Color(.04f,.34f,.26f));progressTex=Texture(new Color(.36f,.85f,.65f));trackTex=Texture(new Color(.23f,.30f,.38f));lightPanelTex=RaisedTexture(new Color(.28f,.38f,.48f),new Color(.15f,.24f,.34f),new Color(.07f,.12f,.20f));
            var dark=new Color(.12f,.20f,.30f);
            title=new GUIStyle(GUI.skin.label){fontSize=23,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};title.normal.textColor=Color.white;
            header=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};header.normal.textColor=dark;
            note=new GUIStyle(GUI.skin.label){fontSize=14,alignment=TextAnchor.MiddleCenter};note.normal.textColor=Color.white;
            button=new GUIStyle(GUI.skin.button){fontSize=14,fontStyle=FontStyle.Bold,wordWrap=true,alignment=TextAnchor.MiddleCenter};button.normal.background=buttonTex;button.normal.textColor=dark;button.hover.background=selectedTex;button.hover.textColor=dark;button.active.background=selectedTex;button.active.textColor=dark;
            button.border=new RectOffset(16,16,16,16);
            selectedButton=new GUIStyle(button);selectedButton.normal.background=selectedTex;
            primary=new GUIStyle(button);primary.normal.background=primaryTex;primary.normal.textColor=Color.white;primary.hover.background=primaryTex;primary.hover.textColor=Color.white;primary.active.background=primaryPressedTex;primary.active.textColor=Color.white;
            secondary=new GUIStyle(button);secondary.normal.background=lightPanelTex;secondary.normal.textColor=Color.white;secondary.hover.background=lightPanelTex;secondary.hover.textColor=Color.white;secondary.active.background=secondaryPressedTex;secondary.active.textColor=Color.white;
            leftNote=new GUIStyle(note){alignment=TextAnchor.MiddleLeft,fontSize=15};
            smallNote=new GUIStyle(note){fontSize=12};
            brandTitle=new GUIStyle(title){fontSize=42,alignment=TextAnchor.MiddleCenter};
            mutedNote=new GUIStyle(note){fontSize=13,wordWrap=true};mutedNote.normal.textColor=new Color(.72f,.80f,.86f);
            cardName=new GUIStyle(note){fontSize=17,fontStyle=FontStyle.Bold,wordWrap=true};
            cardCaption=new GUIStyle(smallNote);cardCaption.normal.textColor=new Color(.78f,.87f,.94f);
            completionTitle=new GUIStyle(brandTitle){fontSize=30};
            settingLabel=new GUIStyle(leftNote){fontSize=17,fontStyle=FontStyle.Bold};
            settingDetail=new GUIStyle(mutedNote){alignment=TextAnchor.MiddleLeft,fontSize=12};
            instructionStyle=new GUIStyle(note){wordWrap=true,fontSize=13};
            toggleOnTex=RaisedTexture(new Color(.25f,.78f,.58f),new Color(.08f,.52f,.38f),new Color(.04f,.32f,.24f),16,3);
            toggleOffTex=RaisedTexture(new Color(.32f,.40f,.49f),new Color(.20f,.28f,.36f),new Color(.09f,.15f,.22f),16,3);
            toggleKnobTex=RaisedTexture(Color.white,new Color(.82f,.88f,.94f),new Color(.55f,.64f,.73f),20,3);
            marker=new GUIStyle(GUI.skin.label){fontSize=15,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};marker.normal.textColor=Color.white;marker.normal.background=markerTex;
            panel=new GUIStyle(GUI.skin.box);panel.normal.background=panelTex;
        }
        bool Btn(Rect r,string text,bool active=true,GUIStyle style=null){bool prior=GUI.enabled;GUI.enabled=active;if(active&&Event.current.type==EventType.Repaint)GUI.DrawTexture(new Rect(r.x+1,r.y+4,r.width,r.height),shadowTex,ScaleMode.StretchToFill,true);bool hit=GUI.Button(r,text,style??button);GUI.enabled=prior;return hit;}
        Rect BuildControls()=>completed&&RetainedHudActive?new Rect(0,0,0,0):RetainedHudActive?PlayfulToolsRect:new Rect(buildRect.x+12,buildRect.y+12,276,44);
        void OnGUI()
        {
            if(game==null||referenceCamera==null||safeArea.width<1)return;InitGui();GUI.matrix=Matrix4x4.TRS(new Vector3(uiOrigin.x,uiOrigin.y,0),Quaternion.identity,new Vector3(uiScale,uiScale,1));
            float w=safeArea.width/uiScale,h=safeArea.height/uiScale;
            int screen=helpOpen?1:settingsOpen?2:libraryOpen?3:homeOpen?4:showcase?5:viewingGoal?6:0;
            if(screen!=lastScreen){lastScreen=screen;screenChangedAt=Time.unscaledTime;}
            if(helpOpen){if(!RetainedHelpActive)DrawHelp(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(settingsOpen){if(!RetainedSettingsActive)DrawSettings(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            // The world scene has its own screen: nothing of the level shows over it.
            if(sceneOpen&&!retainedHomeFailed){DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(libraryOpen){if(!RetainedLibraryActive)DrawLibrary(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(homeOpen){if(homeDocument==null||retainedHomeFailed||homeSafe==null||homeSafe.panel==null)DrawHome(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(RetainedHudActive){if(Event.current.type==EventType.Repaint){if(!SpatialMode)DrawBuildMarkers();}GUI.matrix=Matrix4x4.identity;return;}
            if(SpatialMode&&!viewingGoal&&!showcase){DrawSpatialFallback(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(!RetainedShowcaseActive)HandlePointer(Event.current);
            if(viewingGoal){DrawGoal(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(showcase){if(!RetainedShowcaseActive)DrawShowcase(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            DrawMobileBuild(w,h);
            DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;
        }
        void DrawScreenFade(float w,float h)
        {
            if(reducedMotion||Event.current.type!=EventType.Repaint)return;
            float alpha=.55f*(1-Mathf.Clamp01((Time.unscaledTime-screenChangedAt)/.18f));
            if(alpha<=0)return;
            var old=GUI.color;GUI.color=new Color(.075f,.115f,.16f,alpha);GUI.DrawTexture(new Rect(0,0,w,h),Texture2D.whiteTexture);GUI.color=old;
        }
        void EnterBuild()
        {
            CancelAllPointers();homeOpen=false;libraryOpen=false;
            helpOpen=false;
            tutorialStep=PlayerPrefs.GetInt("Brickora.TutorialSeen",0)==0?0:-1;
            if(goalPending)BeginLevelIntro();else lastEditAt=Time.unscaledTime;
        }
        void OpenGoal(bool intro)
        {
            CancelAllPointers();savedYaw=yaw;savedPitch=pitch;savedZoom=zoom;viewingGoal=true;levelIntro=intro;goalOrbit=intro&&!reducedMotion;goalOrbitStart=Time.unscaledTime;
            SetReferenceLayer(maxReferenceLayer);FitShowcase(game.Puzzle.Target);
        }
        void CloseGoal()
        {
            CancelAllPointers();viewingGoal=false;levelIntro=false;goalPending=false;goalOrbit=false;ApplyReferenceVisibility();
            yaw=savedYaw;pitch=savedPitch;zoom=savedZoom;markerCacheDirty=true;
        }
        void DrawGoal(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,90),"",panel);
            GUI.Label(new Rect(12,8,w-24,28),levelIntro?"YOUR NEXT CREATION":"THE FINISHED MODEL",mutedNote);
            GUI.Label(new Rect(12,36,w-24,42),game.Puzzle.Name,completionTitle);
            GUI.Box(new Rect(0,h-104,w,104),"",panel);
            float unit=(w-32)/3;
            if(Btn(new Rect(12,h-98,unit-4,42),"Layer -",referenceLayer>referenceLayers[0]))StepReferenceLayer(-1);
            if(Btn(new Rect(12+unit,h-98,unit-4,42),"All layers",referenceLayer<maxReferenceLayer))SetReferenceLayer(maxReferenceLayer);
            if(Btn(new Rect(12+unit*2,h-98,unit-4,42),"Layer +",referenceLayer<maxReferenceLayer))StepReferenceLayer(1);
            if(Btn(new Rect(12,h-50,w-24,44),levelIntro?"Start building":"Back to build",true,primary))CloseGoal();
        }
        static Texture2D CreateConnectionArt(bool selected)
        {
            const int n=48;var t=new Texture2D(n,n,TextureFormat.RGBA32,false){name=selected?"Selected connection":"Available connection",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float dx=x+.5f-n*.5f,dy=y+.5f-n*.5f,d=Mathf.Sqrt(dx*dx+dy*dy);
                float alpha=Mathf.Clamp01(20.5f-d);
                Color c;
                if(selected)c=d>16?new Color(.13f,.42f,.16f):d>13?new Color(.91f,1f,.72f):Color.Lerp(new Color(.30f,.75f,.19f),new Color(.73f,.98f,.42f),y/(float)n);
                else c=d>16?new Color(.08f,.24f,.43f):d>12?new Color(.85f,.96f,1f):new Color(.24f,.69f,.97f);
                c.a=alpha;pixels[y*n+x]=c;
            }
            t.SetPixels32(pixels);t.Apply(false,true);return t;
        }
        void DrawBuildMarkers()
        {
            if(completed||removeMode||Event.current.type!=EventType.Repaint)return;
            if(connectionDot==null)connectionDot=CreateConnectionArt(false);
            if(connectionSelected==null)connectionSelected=CreateConnectionArt(true);
            // Available connections stay small; selected placement is drawn last to remain visible.
            foreach(var candidate in visibleMarkers){
                if(HasPreview&&preview.Value.Equals(candidate.brick))continue;
                var p=candidate.point;float size=HasPreview?9:13;
                GUI.color=new Color(1,1,1,HasPreview?.25f:.88f);
                GUI.DrawTexture(new Rect(p.x-size*.5f,p.y-size*.5f,size,size),connectionDot);
            }
            GUI.color=Color.white;
            if(HasPreview){
                var p=Project(preview.Value);
                if(buildRect.Contains(p)&&!BuildControls().Contains(p)&&VisibleCandidate(preview.Value)){
                    const float size=28;
                    GUI.DrawTexture(new Rect(p.x-size*.5f,p.y-size*.5f,size,size),connectionSelected);
                }
            }

        }
        void DrawMobileBuild(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,90),"",panel);
            if(Btn(new Rect(12,10,54,46),"Home",true,secondary)){homeOpen=true;dragging=false;}
            if(Btn(new Rect(w-100,10,88,46),"Peek",true,primary))OpenGoal(false);
            GUI.Label(new Rect(70,8,w-174,25),LevelTag.ToUpperInvariant(),smallNote);
            GUI.Label(new Rect(70,32,w-174,28),game.Puzzle.Name,cardName);
            GUI.DrawTexture(new Rect(16,66,w-32,5),trackTex);
            GUI.DrawTexture(new Rect(16,66,(w-32)*BuildCount/(float)TargetCount,5),progressTex);
            GUI.Label(new Rect(16,72,w-32,18),$"{BuildCount} / {TargetCount}",smallNote);
            var c=BuildControls();
            if(Btn(new Rect(c.x,c.y,64,44),"Hint",!completed))ShowHint();
            if(Btn(new Rect(c.x+68,c.y,64,44),"Reset view"))ResetView();
            if(Btn(new Rect(c.x+136,c.y,44,44),"−"))zoom=Mathf.Min(MaxZoom,zoom+ZoomStep);
            if(Btn(new Rect(c.x+184,c.y,44,44),"+"))zoom=Mathf.Max(MinZoom,zoom-ZoomStep);
            if(Btn(new Rect(c.x+232,c.y,44,44),"Menu",true,secondary)){settingsScroll=Vector2.zero;settingsOpen=true;dragging=false;}
            DrawBuildMarkers();
            float y=h-210;
            GUI.Box(new Rect(0,y,w,210),"",panel);
            GUI.Label(new Rect(12,y+3,w-24,28),completed?"Beautiful work!":restartConfirm?"Tap Restart? again to clear this level":removeIndex>=0?"Return selected brick to tray?":HasPreview?"Ready to connect":removeMode?"Tap a brick to remove":RemainingPart(selected)>0&&candidates.Length==0?"Rotate or choose another brick":message,instructionStyle);
            if(completed){
                if(!reducedMotion)DrawCelebration();
                GUI.Label(new Rect(12,y+28,w-24,42),"Creation complete!",completionTitle);
                GUI.Label(new Rect(12,y+68,w-24,25),"Added to your collection",mutedNote);
                if(Btn(new Rect(12,y+101,w-24,55),level+1<catalogCount?"Next level":"Levels",true,primary)){if(level+1<catalogCount){LoadLevel(level+1);EnterBuild();}else OpenLibrary(true);}
                if(Btn(new Rect(12,y+162,w-24,43),"Admire your creation",true,secondary))EnterShowcase();
                return;
            }
            float cell=96;var parts=trayParts;
            if(trayReveal){
                int index=Array.IndexOf(parts,selected);
                float visibleWidth=w-26;
                if(index>=0){
                    if(index*cell<scroll.x)scroll.x=index*cell;
                    else if((index+1)*cell>scroll.x+visibleWidth)scroll.x=(index+1)*cell-visibleWidth;
                }
                scroll.x=Mathf.Clamp(scroll.x,0,Mathf.Max(0,parts.Length*cell-visibleWidth));
                trayReveal=false;
            }
            scroll=GUI.BeginScrollView(new Rect(12,y+32,w-24,82),scroll,new Rect(0,0,Mathf.Max(w-26,parts.Length*cell),68));
            for(int i=0;i<parts.Length;i++){
                var p=parts[i];int count=RemainingPart(p);var r=new Rect(i*cell,0,90,65);
                if(Btn(r,"",count>0,p.Equals(selected)?selectedButton:button))Select(p);
                var previousColor=GUI.color;if(count==0)GUI.color=new Color(1,1,1,.35f);
                GUI.DrawTexture(new Rect(r.x+4,r.y+2,49,49),thumbnails[p],ScaleMode.ScaleToFit,true);
                GUI.color=previousColor;
                GUI.Label(new Rect(r.x+49,r.y+12,33,24),"×"+count,header);
                GUI.Label(new Rect(r.x,r.y+47,r.width,18),p.TrayLabel,header);
            }
            GUI.EndScrollView();
            float bw=(w-24)/4;
            if(Btn(new Rect(12,y+115,bw-4,42),"Undo",BuildCanUndo,secondary))Undo();
            if(Btn(new Rect(12+bw,y+115,bw-4,42),"Redo",BuildCanRedo,secondary))Redo();
            if(Btn(new Rect(12+bw*2,y+115,bw-4,42),"Rotate",CanRotatePart,secondary))Rotate();
            if(Btn(new Rect(12+bw*3,y+115,bw-4,42),removeMode?"Cancel":"Remove",BuildCount>0,secondary)){if(removeMode){removeMode=false;removeIndex=-1;RestoreMaterials();if(SpatialMode)message="Drag a brick to build or move it.";}else Remove();}
            float small=Mathf.Min(100,(w-24)*.3f);
            if(Btn(new Rect(12,y+161,small,44),HasPreview?"Cancel":restartConfirm?"Confirm":"Restart",HasPreview||BuildCount>0,secondary)){
                if(HasPreview)ClearPreview();
                else if(!restartConfirm)restartConfirm=true;
                else{restartConfirm=false;CancelEffects();if(SpatialMode)spatialBuild.Reset();else game.Reset();completed=false;Persist();Rebuild();BeginLevelIntro();}
            }
            if(Btn(new Rect(20+small,y+161,w-32-small,44),removeIndex>=0?"Confirm removal":"BUILD!",removeIndex>=0||HasPreview,primary)){if(removeIndex>=0)Remove();else Place();}
        }
        void OpenLibrary(bool collectedOnly)
        {
            // The Collection menu was removed (user request): the library always lists levels.
            CancelAllPointers();collectionOnly=false;libraryScroll=Vector2.zero;libraryOpen=true;libraryDirty=true;buildsMode=false;
        }
        static void RoundElement(VisualElement e,float radius)
        {
            e.style.borderTopLeftRadius=radius;e.style.borderTopRightRadius=radius;
            e.style.borderBottomLeftRadius=radius;e.style.borderBottomRightRadius=radius;
        }
        static Label HomeLabel(string value,float size,Color color,bool bold=false)
        {
            var label=new Label(value);
            label.style.fontSize=size;label.style.color=color;
            label.style.unityTextAlign=TextAnchor.MiddleCenter;
            label.style.unityFontStyleAndWeight=FontStyle.Normal;
            label.style.whiteSpace=WhiteSpace.Normal;
            label.pickingMode=PickingMode.Ignore;return label;
        }

        static VisualElement HudRow()
        {
            var e=new VisualElement();e.style.flexDirection=FlexDirection.Row;return e;
        }
        static void HudPosition(VisualElement e,float x,float y,float w,float h)
        {
            e.style.position=Position.Absolute;e.style.left=x;e.style.top=y;e.style.width=w;e.style.height=h;
        }
        void CreateRetainedHud()
        {
            buildHud=new VisualElement();buildHud.pickingMode=PickingMode.Ignore;buildHud.style.position=Position.Absolute;
            homeDocument.rootVisualElement.Add(buildHud);
            CreatePlayfulHud();
        }
        void UpdateRetainedHud(float w,float h)
        {
            if(retainedHomeFailed||retainedHudFailed)return;
            if(homeOpen||libraryOpen||sceneOpen||settingsOpen||helpOpen||showcase||viewingGoal||!SpatialMode)
            {
                if(buildHud!=null){UpdateBrickBar();buildHud.style.display=DisplayStyle.None;}
                if(spatialPointer>=0)CancelSpatialPointer();if(hudPointer>=0)CancelHudPointer();return;
            }
            try
            {
                if(homeDocument==null)CreateRetainedHome();
                homePanel.scale=uiScale;if(buildHud==null)CreateRetainedHud();
                buildHud.style.display=DisplayStyle.Flex;HudPosition(buildHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);UpdatePlayfulHud(w,h);
            }
            catch(Exception error){retainedHudFailed=true;CancelSpatialPointer();CancelHudPointer();if(buildHud!=null)buildHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained HUD unavailable; using legacy build. "+error);}
        }
        void CancelAllPointers()
        {
            modelFingers.Clear();
            CancelSpatialPointer();
            if(hudPointer>=0)CancelHudPointer();
            if(showcasePointer>=0)CancelShowcasePointer();
            dragging=false;
        }
        void OnApplicationFocus(bool focused)
        {
            if(!focused){CancelAllPointers();pinching=false;pinchRejected=false;previousPinch=0;PlayerPrefs.Save();}
        }
        void CancelHudPointer()
        {
            if(spatialPointer==hudPointer)CancelSpatialPointer();
            int pointer=hudPointer;hudPointer=-1;dragging=false;
            if(pointer>=0&&hudScene!=null&&PointerCaptureHelper.HasPointerCapture(hudScene,pointer))PointerCaptureHelper.ReleasePointer(hudScene,pointer);
        }
        void PickBuildPosition(Vector2 p)
        {
            if(completed){if(Celebrating)SkipCelebration();return;}
            if(BuildControls().Contains(p))return;
            if(HintHit(p)){PlaceSpatial();return;}
            // Spatial levels build by drag and drop; a tap on empty space just drops the selection.
            if(SpatialMode){if(spatialActiveId>0||trayPicked||HasPreview)SelectSpatialPart(0);return;}
            if(removeMode){SelectRemoval(p);return;}
            UpdateMarkerCache();float best=32;Brick? pick=null;
            foreach(var candidate in visibleMarkers){float distance=Vector2.Distance(p,candidate.point);if(distance<best){best=distance;pick=candidate.brick;}}
            if(pick.HasValue){if(!HasPreview||!preview.Value.Equals(pick.Value))Preview(pick.Value);}
            else if(!HasPreview){message="Tap a connection on the board.";}
        }
        void CancelOrRestart()
        {
            if(removeMode){removeMode=false;removeIndex=-1;RestoreMaterials();message="Choose a brick, then tap a connection.";return;}
            if(HasPreview){ClearPreview();message=SpatialMode?"Drag a brick into the scene.":"Choose another connection.";return;}
            if(!restartConfirm){restartConfirm=true;return;}
            restartConfirm=false;combo=0;CancelEffects();if(SpatialMode)spatialBuild.Reset();else game.Reset();completed=false;SetHints(0);Persist();Rebuild();BeginLevelIntro();
        }
        void ToggleMotion()
        {
            reducedMotion=!reducedMotion;
            if(reducedMotion){goalOrbit=false;autoOrbit=false;SettleSnap(false);if(contactPulse!=null)contactPulse.Cancel();if(completionHalo!=null)completionHalo.Cancel();}
            SaveSettings();
        }
        void CloseSettings(){settingsOpen=false;SaveSettings();}
        void CloseHelp(){helpOpen=false;if(!homeOpen&&!completed&&PlayerPrefs.GetInt("Brickora.TutorialSeen",0)==0)tutorialStep=0;}
        void ChangeVolume(float next,bool save)
        {
            volume=Mathf.Clamp01(next);
            if(volume<=0&&audioSource!=null)audioSource.Stop();
            PlayerPrefs.SetFloat("Brickora.Volume",volume);
            if(save)PlayerPrefs.Save();
        }
        void CancelShowcasePointer()
        {
            int pointer=showcasePointer;showcasePointer=-1;dragging=false;
            if(pointer>=0&&showcaseScene!=null&&PointerCaptureHelper.HasPointerCapture(showcaseScene,pointer))PointerCaptureHelper.ReleasePointer(showcaseScene,pointer);
        }
        void DrawHome(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,h),"",panel);
            float width=Mathf.Min(440,w-40),x=(w-width)*.5f;
            float y=Mathf.Max(16,(h-620)*.5f),hero=Mathf.Clamp(h-400,145,245);
            GUI.Label(new Rect(x,y,width,60),"BRICKORA",brandTitle);
            GUI.Label(new Rect(x,y+54,width,28),"A little creation every day",mutedNote);
            float top=y+90;
            GUI.DrawTexture(new Rect(x,top,width,hero),cardTex,ScaleMode.StretchToFill,true);
            if(modelThumbnails.TryGetValue(level,out var image))
                GUI.DrawTexture(new Rect(x+10,top+8,width-20,hero-60),image,ScaleMode.ScaleToFit,true);
            else if(!failedModelThumbnails.Contains(level)&&pendingModelThumbnail<0&&Event.current.type==EventType.Repaint)pendingModelThumbnail=level;
            GUI.Label(new Rect(x+12,top+hero-56,width-24,28),game.Puzzle.Name,note);
            GUI.Label(new Rect(x+12,top+hero-30,width-24,22),$"{LevelTag}   •   {BuildCount}/{TargetCount} bricks",smallNote);
            float actions=top+hero+14;
            if(Btn(new Rect(x,actions,width,62),completed?"View creation":BuildCount==0?"Play":"Continue",true,primary))EnterBuild();
            if(Btn(new Rect(x,actions+74,(width-12)*.5f,58),"Levels",true,secondary))OpenLibrary(false);
            if(Btn(new Rect(x+(width+12)*.5f,actions+74,(width-12)*.5f,58),$"Levels {CompletedCount}/{catalogCount}",true,secondary))OpenLibrary(false);
            if(Btn(new Rect(x,actions+144,(width-12)*.5f,46),"Settings",true,secondary))settingsOpen=true;
            if(Btn(new Rect(x+(width+12)*.5f,actions+144,(width-12)*.5f,46),"How to play",true,secondary))helpOpen=true;
        }
        void DrawHelp(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,h),"",panel);GUI.Label(new Rect(24,12,w-48,40),"How to build",title);
            float width=Mathf.Min(620,w-48),x=(w-width)*.5f;
            string[] steps={"1. Study the finished model. Drag to rotate, then start building.","2. Drag a brick from the tray. Rotate it if needed.","3. Move it near a compatible connection.","4. Release to connect. Drag a placed brick to move it.","5. Use Undo or Remove to fix mistakes. Peek opens the model; Hint shows the next brick."};
            var stepStyle=new GUIStyle(leftNote){wordWrap=true};
            for(int i=0;i<steps.Length;i++)GUI.Label(new Rect(x,76+i*56,width,48),steps[i],stepStyle);
            GUI.Label(new Rect(x,365,width,30),"Build at your own pace. No timer and no lives.",note);
            if(Btn(new Rect(x,h-70,width,48),homeOpen?"Back to menu":"Let's build",true,primary)){helpOpen=false;if(!homeOpen&&!completed&&PlayerPrefs.GetInt("Brickora.TutorialSeen",0)==0)tutorialStep=0;}
        }
        void EnterCollectionPreview(int index)
        {
            if(index<0||index>=catalogCount||!IsCollected(index))return;
            collectionPreviewIndex=index;collectionPreview=true;collectionReturnHome=homeOpen;showcaseReturnZoom=zoom;showcaseReturnYaw=yaw;showcaseReturnPitch=pitch;
            foreach(var item in referenceViews)item.view.SetActive(false);
            SpatialPuzzle.TryFromLegacy(levels[index],out spatialCollectionModel);
            if(spatialCollectionModel!=null)foreach(var p in spatialCollectionModel.Target)collectionPreviewObjects.Add(MakeSpatialBrick(p,referenceRoot));
            else foreach(var b in levels[index].Target)collectionPreviewObjects.Add(MakeBrick(b,referenceRoot));
            homeOpen=false;libraryOpen=false;showcase=true;autoOrbit=!reducedMotion;dragging=false;showcaseYaw=0;
            FitShowcase(levels[index].Target);
        }
        void EnterShowcase()
        {
            if(!BuildComplete)return;
            showcaseReturnZoom=zoom;showcaseReturnYaw=yaw;showcaseReturnPitch=pitch;showcase=true;autoOrbit=!reducedMotion;dragging=false;showcaseYaw=0;
            FitShowcase(game.Bricks);
        }
        void FitShowcase(IEnumerable<Brick> model)
        {
            if(collectionPreview&&spatialCollectionModel!=null){FitSpatialView(spatialCollectionModel.Target);return;}
            if(SpatialMode&&!collectionPreview){FitSpatialView(viewingGoal||BuildCount==0?spatialPuzzle.Target:spatialBuild.Parts);return;}
            float width=model.Max(b=>b.X+b.W)-model.Min(b=>b.X),depth=model.Max(b=>b.Z+b.D)-model.Min(b=>b.Z),height=model.Max(b=>b.Top)*LayerHeight;
            zoom=Mathf.Clamp(Mathf.Sqrt(width*width+depth*depth+height*height)*.62f,MinZoom,MaxZoom);
        }
        void ExitShowcase()
        {
            CancelShowcasePointer();yaw=showcaseReturnYaw;pitch=showcaseReturnPitch;showcase=false;autoOrbit=false;showcaseYaw=0;zoom=showcaseReturnZoom;dragging=false;markerCacheDirty=true;
            if(collectionPreview){
                foreach(var item in collectionPreviewObjects){item.SetActive(false);Destroy(item);}
                collectionPreviewObjects.Clear();spatialCollectionModel=null;collectionPreview=false;collectionPreviewIndex=-1;SetReferenceLayer(referenceLayer);homeOpen=collectionReturnHome;OpenLibrary(true);
            }
        }
        void DrawShowcase(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,66),"",panel);GUI.Label(new Rect(16,5,w-136,32),collectionPreview?levels[collectionPreviewIndex].Name:game.Puzzle.Name,title);
            GUI.Label(new Rect(16,36,w-136,24),"MODEL COMPLETE",leftNote);
            GUI.Box(new Rect(0,h-62,w,62),"",panel);float width=(w-30)/4;
            if(Btn(new Rect(9,h-51,width-4,41),"Back"))ExitShowcase();
            if(Btn(new Rect(9+width,h-51,width-4,41),autoOrbit?"Pause":"Orbit",!reducedMotion)){autoOrbit=!autoOrbit;}
            if(Btn(new Rect(w-110,12,44,40),"+")){zoom=Mathf.Max(MinZoom,zoom-ZoomStep);autoOrbit=false;}
            if(Btn(new Rect(w-60,12,44,40),"-")){zoom=Mathf.Min(MaxZoom,zoom+ZoomStep);autoOrbit=false;}
            if(Btn(new Rect(9+2*width,h-51,width-4,41),"Reset view")){ResetView();FitShowcase(collectionPreview?levels[collectionPreviewIndex].Target:game.Bricks);}
            if(Btn(new Rect(9+3*width,h-51,width-4,41),collectionPreview?"Levels":level+1<catalogCount?"Next level":"Levels",true,primary)){
                bool wasCollection=collectionPreview;ExitShowcase();if(!wasCollection){if(level+1<catalogCount){LoadLevel(level+1);EnterBuild();}else OpenLibrary(true);}
            }
        }
        void DrawCelebration()
        {
            float elapsed=Time.unscaledTime-celebrationStart;if(elapsed<0||elapsed>1.4f)return;
            var old=GUI.color;
            for(int i=0;i<22;i++){
                float a=i*2.39996f;float spread=(45+i%5*9)*Mathf.Clamp01(elapsed*2.4f);
                float x=buildRect.center.x+Mathf.Cos(a)*spread*2,y=buildRect.center.y+Mathf.Sin(a)*spread+elapsed*elapsed*52;
                if(!buildRect.Contains(new Vector2(x,y)))continue;
                GUI.color=Colour((Ink)(i%8));GUI.color=new Color(GUI.color.r,GUI.color.g,GUI.color.b,Mathf.Clamp01((1.4f-elapsed)*2));
                GUI.DrawTexture(new Rect(x,y,5+i%3,5+i%4),Texture2D.whiteTexture);
            }GUI.color=old;
        }
        bool SettingToggle(Rect r,string name,string detail,bool value)
        {
            GUI.DrawTexture(r,cardTex,ScaleMode.StretchToFill,true);
            GUI.Label(new Rect(r.x+15,r.y+8,r.width-108,28),name,settingLabel);
            GUI.Label(new Rect(r.x+15,r.y+36,r.width-108,r.height-42),detail,settingDetail);
            var track=new Rect(r.xMax-78,r.center.y-16,62,32);
            GUI.DrawTexture(track,value?toggleOnTex:toggleOffTex,ScaleMode.StretchToFill,true);
            GUI.DrawTexture(new Rect(track.x+(value?31:3),track.y+3,26,26),toggleKnobTex,ScaleMode.StretchToFill,true);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        void DrawSettings(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,h),"",panel);
            GUI.Label(new Rect(20,12,w-120,42),"Settings",title);
            if(Btn(new Rect(w-94,10,78,46),"Done",true,primary)){settingsOpen=false;PlayerPrefs.Save();return;}
            float width=Mathf.Min(520,w-36),x=(w-width)*.5f;
            settingsScroll=GUI.BeginScrollView(new Rect(x,70,width,h-82),settingsScroll,new Rect(0,0,width-18,HasMusic?562:474));
            float cw=width-20;
            GUI.Label(new Rect(6,0,cw-12,25),"SOUND & TOUCH",cardCaption);
            if(SettingToggle(new Rect(2,30,cw-4,78),"Brick sounds","Hear the satisfying plastic clicks.",sound)){
                sound=!sound;if(!sound&&audioSource!=null)audioSource.Stop();SaveSettings();
            }
            GUI.DrawTexture(new Rect(2,118,cw-4,100),cardTex,ScaleMode.StretchToFill,true);
            GUI.Label(new Rect(17,124,cw-34,28),"Effects volume  "+Mathf.RoundToInt(volume*100)+"%",settingLabel);
            bool wasEnabled=GUI.enabled;GUI.enabled=wasEnabled&&sound;
            float value=GUI.HorizontalSlider(new Rect(18,166,cw-130,32),volume,0,1);GUI.enabled=wasEnabled;
            if(!Mathf.Approximately(value,volume)){volume=value;if(volume<=0&&audioSource!=null)audioSource.Stop();PlayerPrefs.SetFloat("Brickora.Volume",volume);}
            if(Btn(new Rect(cw-103,157,86,46),"Test",sound&&volume>0,secondary))Play(false);
            if(Event.current.type==EventType.MouseUp)PlayerPrefs.Save();
            if(SettingToggle(new Rect(2,228,cw-4,78),"Haptics","Feel each connection on supported phones.",haptics)){haptics=!haptics;SaveSettings();}
            GUI.Label(new Rect(6,316,cw-12,25),"COMFORT",cardCaption);
            if(SettingToggle(new Rect(2,346,cw-4,78),"Reduced motion","Skip decorative movement and effects.",reducedMotion)){
                reducedMotion=!reducedMotion;if(reducedMotion){goalOrbit=false;SettleSnap(false);if(contactPulse!=null)contactPulse.Cancel();if(completionHalo!=null)completionHalo.Cancel();}SaveSettings();
            }
            if(HasMusic&&SettingToggle(new Rect(2,434,cw-4,78),"Music","Soft tune while you build.",music))ToggleMusic();
            GUI.Label(new Rect(6,HasMusic?526:438,cw-12,28),"Your pace. Your creations.",mutedNote);
            GUI.EndScrollView();
        }
        void SaveSettings()
        {
            PlayerPrefs.SetInt("Brickora.Sound",sound?1:0);PlayerPrefs.SetFloat("Brickora.Volume",volume);PlayerPrefs.SetInt("Brickora.Haptics",haptics?1:0);PlayerPrefs.SetInt("Brickora.ReducedMotion",reducedMotion?1:0);PlayerPrefs.Save();
        }
        void DrawLibrary(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,h),"",panel);
            GUI.Label(new Rect(20,8,w-124,40),collectionOnly?"Your collection":"Choose a level",title);
            if(Btn(new Rect(w-92,10,76,44),"Back",true,secondary)){libraryOpen=false;return;}
            float tabWidth=(w-40)*.5f;
            if(Btn(new Rect(16,59,tabWidth,45),"Levels",true,collectionOnly?secondary:primary)){collectionOnly=false;libraryScroll=Vector2.zero;}
            
            GUI.Label(new Rect(16,110,w-32,24),$"{CompletedCount} of {catalogCount} creations collected",mutedNote);
            GUI.DrawTexture(new Rect(20,137,w-40,5),trackTex);
            GUI.DrawTexture(new Rect(20,137,(w-40)*CompletedCount/(float)catalogCount,5),progressTex);
            var indices=Enumerable.Range(0,catalogCount).Where(i=>!collectionOnly||IsCollected(i)).ToArray();
            if(indices.Length==0){
                GUI.Label(new Rect(24,170,w-48,54),"Your display shelf is waiting.",completionTitle);
                GUI.Label(new Rect(24,228,w-48,48),"Finish a level to add your first creation.",mutedNote);
                if(Btn(new Rect(24,290,w-48,54),"Find a level",true,primary)){collectionOnly=false;libraryScroll=Vector2.zero;}
                return;
            }
            int cols=w<650?2:w<1000?3:4;float cell=(w-52)/cols;
            float row=Mathf.Clamp(cell+52,185,260),viewHeight=h-166;
            libraryScroll=GUI.BeginScrollView(new Rect(16,154,w-32,viewHeight),libraryScroll,new Rect(0,0,w-50,Mathf.Max(viewHeight-2,Mathf.CeilToInt(indices.Length/(float)cols)*row)));
            for(int slot=0;slot<indices.Length;slot++){
                int i=indices[slot];bool open=i<=unlocked,collected=IsCollected(i);
                var box=new Rect((slot%cols)*cell+3,(slot/cols)*row+3,cell-9,row-10);
                bool visible=box.yMax>=libraryScroll.y&&box.y<=libraryScroll.y+viewHeight;
                if(!visible)continue;
                if(Btn(box,"",open,secondary)){if(collectionOnly)EnterCollectionPreview(i);else{LoadLevel(i);EnterBuild();}break;}
                var art=new Rect(box.x+9,box.y+27,box.width-18,box.height-90);
                GUI.Label(new Rect(box.x+8,box.y+4,box.width-16,22),collected?"COLLECTED":open?$"LEVEL {i+1}":"LOCKED",cardCaption);
                if(open&&modelThumbnails.TryGetValue(i,out var image))GUI.DrawTexture(art,image,ScaleMode.ScaleToFit,true);
                else{
                    if(open&&!failedModelThumbnails.Contains(i)&&pendingModelThumbnail<0&&Event.current.type==EventType.Repaint)pendingModelThumbnail=i;
                    GUI.Label(art,!open?"Coming next":failedModelThumbnails.Contains(i)?"Preview unavailable":"Loading creation…",mutedNote);
                }
                GUI.Label(new Rect(box.x+6,box.yMax-61,box.width-12,34),levels[i].Name,cardName);
                GUI.Label(new Rect(box.x+6,box.yMax-25,box.width-12,20),open?$"{levels[i].PartCount} bricks":$"Level {i+1}",cardCaption);
            }
            GUI.EndScrollView();
        }
        void OnDestroy()
        {
            DestroyScene();
            if(homeDocument!=null){homeDocument.gameObject.SetActive(false);Destroy(homeDocument.gameObject);}
            if(homePanel!=null)Destroy(homePanel);

            if(connectionDot!=null)Destroy(connectionDot);if(connectionSelected!=null)Destroy(connectionSelected);
            if(studioReflection!=null){if(RenderSettings.customReflectionTexture==studioReflection)RenderSettings.customReflectionTexture=null;Destroy(studioReflection);}
            foreach(var m in materials.Values)if(m!=null)Destroy(m);
            foreach(var m in ghostMaterials.Values)if(m!=null)Destroy(m);
            DestroyComfy();DestroyWorld();DestroyJuice();DestroyBricko();DestroyMistakes();
            foreach(var m in meshes.Values)if(m!=null)Destroy(m);
            foreach(var m in brickMeshes.Values)if(m!=null)Destroy(m);
            if(spatialOrientationThumbnail!=null){spatialOrientationThumbnail.Release();Destroy(spatialOrientationThumbnail);}
            foreach(var t in thumbnails.Values){t.Release();Destroy(t);}
            foreach(var t in modelThumbnails.Values){t.Release();Destroy(t);}
            foreach(var m in new[]{boardMaterial,studMaterial,ghostMaterial,removalMaterial})if(m!=null)Destroy(m);
            CancelEffects();if(audioSource!=null)audioSource.Stop();feedback?.Dispose();
            if(contactMaterial!=null)Destroy(contactMaterial);
            foreach(var t in new[]{buttonTex,selectedTex,panelTex,markerTex,primaryTex,progressTex,trackTex,lightPanelTex,cardTex,shadowTex,primaryPressedTex,secondaryPressedTex,toggleOnTex,toggleOffTex,toggleKnobTex})if(t!=null)Destroy(t);
        }
    }
}
