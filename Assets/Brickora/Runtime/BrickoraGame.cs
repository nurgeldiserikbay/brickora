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
        const float LayerHeight=.32f, Gap=.026f;
        static readonly Vector3 ReferenceOrigin=new Vector3(-20,0,0);
        readonly Dictionary<Ink,Material> materials=new Dictionary<Ink,Material>();
        readonly Dictionary<Vector3,Mesh> meshes=new Dictionary<Vector3,Mesh>();
        readonly Dictionary<Vector3Int,Mesh> brickMeshes=new Dictionary<Vector3Int,Mesh>();
        readonly Dictionary<Part,RenderTexture> thumbnails=new Dictionary<Part,RenderTexture>();
        Camera thumbnailCamera;
        readonly Dictionary<int,RenderTexture> modelThumbnails=new Dictionary<int,RenderTexture>();
        int pendingModelThumbnail=-1;
        readonly HashSet<int> failedModelThumbnails=new HashSet<int>();
        int removeIndex=-1;
        bool removeMode;
        Material removalMaterial;
        readonly List<GameObject> placed=new List<GameObject>();
        Camera referenceCamera, buildCamera, menuCamera;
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
        Puzzle[] levels;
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
        readonly Dictionary<string,Texture2D> controlIcons=new Dictionary<string,Texture2D>();
        PanelSettings homePanel;
        Texture2D homeBackdrop,plasticShade,cardShade,connectionDot,connectionSelected,victoryMedal;
        VisualElement victoryHeading;
        Label victoryCaption;
        Texture2D PlasticShade(bool card)
        {
            var cached=card?cardShade:plasticShade;if(cached!=null)return cached;
            const int n=64;var t=new Texture2D(n,n,TextureFormat.RGBA32,false){name=card?"Brickora satin card":"Brickora molded button",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var data=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float v=y/(float)(n-1),u=x/(float)(n-1);
                float light=Mathf.Clamp01(.18f+.78f*v+.12f*Mathf.Sin(Mathf.PI*u));
                float shade=card?Mathf.Lerp(.72f,1f,light):Mathf.Lerp(.54f,1f,light);
                float rim=Mathf.Min(x,n-1-x);shade*=Mathf.Lerp(.82f,1f,Mathf.Clamp01(rim/5f));
                if(y>=n-3&&y<n-1)shade=1;
                // Alpha is the strength of a neutral black/white overlay over the live state color.
                float highlight=v>.78f?(v-.78f)*.32f:0;
                data[y*n+x]=highlight>0?new Color(1,1,1,highlight):new Color(0,0,0,(1-shade)*.78f);
            }
            t.SetPixels32(data);t.Apply(false,true);if(card)cardShade=t;else plasticShade=t;return t;
        }
        void MoldedSurface(VisualElement e,bool card=false)
        {
            e.style.backgroundImage=new UnityEngine.UIElements.StyleBackground(PlasticShade(card));
            e.style.unityBackgroundImageTintColor=Color.white;
        }
        VisualElement homeWideRow,homeActions,homeProgressTrack,homeProgressBar,goalFooterContent,goalHeaderContent;
        Label homeLevelTag;
        VisualElement homeSafe, homeContent, homeHero, buildHud, hudHeader, hudFooter, hudProgressFill, hudTools, hudScene;
        Label hudLevel,hudName,hudCount,hudInstruction,hudCompleteTitle;
        UnityEngine.UIElements.Button hudUndo,hudRedo,hudRotate,hudRemove,hudCancel,hudConnect,hudHint,hudNext,hudAdmire;
        UnityEngine.UIElements.ScrollView hudTray;
        VisualElement hudActions,hudConfirmRow,hudCompletion;
        readonly Dictionary<Part,(UnityEngine.UIElements.Button button,Label count,UnityEngine.UIElements.Image image)> hudParts=new Dictionary<Part,(UnityEngine.UIElements.Button,Label,UnityEngine.UIElements.Image)>();
        int hudLevelIndex=-1, hudPointer=-1;
        bool retainedHudFailed;
        VisualElement goalHud, goalHeader, goalScene, goalFooter;
        Label goalTitle, goalSubtitle, goalLayers;
        UnityEngine.UIElements.Button goalPrev,goalAll,goalNext,goalBack;
        int goalPointer=-1;
        bool retainedGoalFailed;
        VisualElement libraryHud,libraryGrid,libraryFill,libraryContent,showcaseFooterContent;
        Label libraryTitle,libraryProgress;
        UnityEngine.UIElements.Button libraryLevelsTab,libraryCollectionTab;
        UnityEngine.UIElements.ScrollView retainedLibraryScroll;
        readonly Dictionary<int,(UnityEngine.UIElements.Button card,UnityEngine.UIElements.Image art,Label placeholder)> libraryCards=new Dictionary<int,(UnityEngine.UIElements.Button,UnityEngine.UIElements.Image,Label)>();
        bool retainedLibraryFailed,libraryDirty=true;
        VisualElement settingsHud,helpHud,settingsContent,helpContent;
        UnityEngine.UIElements.Button soundToggle,hapticToggle,motionToggle,soundTest,helpDone;
        UnityEngine.UIElements.Button volumeDown,volumeUp;
        VisualElement volumeTrack,volumeFill;
        Label volumeLabel;
        bool retainedSettingsFailed,retainedHelpFailed;
        VisualElement showcaseHud,showcaseHeader,showcaseScene,showcaseFooter;
        Label showcaseTitle,showcaseSubtitle;
        UnityEngine.UIElements.Button showcaseOrbitButton,showcaseNextButton;
        bool retainedShowcaseFailed;
        int showcasePointer=-1;
        float showcaseReturnYaw,showcaseReturnPitch;
        bool RetainedShowcaseActive=>!retainedHomeFailed&&!retainedShowcaseFailed&&showcaseHud!=null&&showcaseHud.panel!=null&&showcase&&!homeOpen&&!libraryOpen&&!settingsOpen&&!helpOpen;
        bool RetainedSettingsActive=>!retainedHomeFailed&&!retainedSettingsFailed&&settingsHud!=null&&settingsHud.panel!=null&&settingsOpen&&!helpOpen;
        bool RetainedHelpActive=>!retainedHomeFailed&&!retainedHelpFailed&&helpHud!=null&&helpHud.panel!=null&&helpOpen;
        int libraryColumns=-1,libraryUnlocked=-1,libraryCollected=-1;
        bool libraryMode;
        float libraryWidth=-1;
        bool RetainedLibraryActive=>!retainedHomeFailed&&!retainedLibraryFailed&&libraryHud!=null&&libraryHud.panel!=null&&libraryOpen&&!settingsOpen&&!helpOpen;
        bool RetainedGoalActive=>!retainedHomeFailed&&!retainedGoalFailed&&goalHud!=null&&goalHud.panel!=null&&viewingGoal&&!homeOpen&&!libraryOpen&&!settingsOpen&&!helpOpen;
        bool RetainedHudActive=>!retainedHomeFailed&&!retainedHudFailed&&buildHud!=null&&buildHud.panel!=null&&!homeOpen&&!libraryOpen&&!settingsOpen&&!helpOpen&&!showcase&&!viewingGoal;
        Label homeModelName, homeProgress, homeCollection;
        UnityEngine.UIElements.Image homeImage;
        UnityEngine.UIElements.Button homePlay;
        bool retainedHomeFailed;
        int retainedHomeLevel=-1, retainedHomeBricks=-1, retainedHomeCollected=-1;
        bool retainedHomeComplete;
        Rect retainedHomeArea;
        float retainedHomeScale=-1;
        GUIStyle settingLabel, settingDetail, instructionStyle;
        int retainedScreen=-1;
        float retainedScreenStart;
        int lastScreen=-1;
        float screenChangedAt;
        bool restartConfirm;
        Vector2 libraryScroll;
        int CompletedCount => Enumerable.Range(0,levels.Length).Count(IsCollected);
        string SaveKey(int index)=>"Brickora.Save.v1."+levels[index].Name;
        string CollectionKey(int index)=>"Brickora.Collected.v1."+levels[index].Name;
        bool IsCollected(int index)=>PlayerPrefs.GetInt(CollectionKey(index),0)!=0;
        float celebrationStart=-10;
        string message="Choose a brick, then tap a connection.";
        float previousPinch;
        Vector2 scroll;
        readonly Color backdrop=new Color(.91f,.94f,.97f);

        void Awake()
        {
            Application.targetFrameRate=60;
            QualitySettings.antiAliasing=4;
            QualitySettings.shadowDistance=45;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowResolution=ShadowResolution.High;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.62f,.65f,.71f);
            RenderSettings.reflectionIntensity=.75f;
            studioReflection=StudioLighting.CreateReflection();
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=studioReflection;
            var light=new GameObject("Soft key").AddComponent<Light>();
            light.type=LightType.Directional; light.intensity=1.18f; light.color=new Color(1f,.95f,.88f);
            light.shadows=LightShadows.Soft; light.shadowStrength=.55f;
            light.transform.rotation=Quaternion.Euler(48,-38,0);
            var fill=new GameObject("Fill").AddComponent<Light>();
            fill.type=LightType.Directional; fill.intensity=.42f; fill.color=new Color(.8f,.88f,1f);
            fill.transform.rotation=Quaternion.Euler(35,145,0);
            var rim=new GameObject("Studio rim").AddComponent<Light>();rim.type=LightType.Directional;rim.intensity=.32f;rim.color=new Color(1f,.91f,.82f);rim.transform.rotation=Quaternion.Euler(28,220,0);
            menuCamera=MakeCamera("Menu background",-2);menuCamera.cullingMask=0;menuCamera.backgroundColor=new Color(.12f,.20f,.38f);menuCamera.transform.SetParent(transform);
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
            removalMaterial=MakeMaterial(new Color(.94f,.24f,.19f),.48f);
            CreateBoard(ReferenceOrigin); CreateBoard(Vector3.zero);
            thumbnailCamera=MakeCamera("Part preview camera",-1);thumbnailCamera.enabled=false;thumbnailCamera.cullingMask=1<<10;
            thumbnailCamera.backgroundColor=new Color(0,0,0,0);thumbnailCamera.allowHDR=false;thumbnailCamera.orthographicSize=2.4f;
            referenceRoot=new GameObject("Reference model").transform; referenceRoot.position=ReferenceOrigin;referenceRoot.gameObject.layer=8;
            buildRoot=new GameObject("Player model").transform;buildRoot.gameObject.layer=9;
            audioSource=gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake=false;
            feedback=new FeedbackClips();feedback.Warmup();
            contactMaterial=ContactPulse.CreateMaterial();
            if(contactMaterial!=null){contactPulse=buildRoot.gameObject.AddComponent<ContactPulse>();contactPulse.Initialize(contactMaterial,9);completionHalo=buildRoot.gameObject.AddComponent<CompletionHalo>();completionHalo.Initialize(contactMaterial,9);}
            levels=LoadCatalog();
            var progress=CatalogProgress.Resolve(levels,PlayerPrefs.GetString("Brickora.UnlockedName.v1",""),PlayerPrefs.GetString("Brickora.ActiveLevelName.v1",""),PlayerPrefs.GetInt("Brickora.Unlocked",0),PlayerPrefs.GetInt("Brickora.ActiveLevel",0),name=>PlayerPrefs.GetInt("Brickora.Collected.v1."+name,0)!=0);
            unlocked=progress.unlocked;
            sound=PlayerPrefs.GetInt("Brickora.Sound",1)!=0;
            haptics=PlayerPrefs.GetInt("Brickora.Haptics",1)!=0;
            volume=Mathf.Clamp01(PlayerPrefs.GetFloat("Brickora.Volume",.65f));
            reducedMotion=PlayerPrefs.GetInt("Brickora.ReducedMotion",0)!=0;
            LoadLevel(progress.active);
            helpOpen=false;
        }

        static Puzzle[] LoadCatalog()
        {
            var extra=new List<Puzzle>();
            foreach(var asset in Resources.LoadAll<TextAsset>("BrickoraLevels").OrderBy(a=>a.name,StringComparer.Ordinal)){
                if(LevelFile.TryDecode(asset.text,out var puzzle,out var error))extra.Add(puzzle);
                else Debug.LogWarning("Invalid level "+asset.name+": "+error);
            }
            return LevelFile.Merge(Levels.All,extra);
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
            m.SetFloat("_Metallic",0); m.SetFloat("_Glossiness",smooth); return m;
        }
        static Color Colour(Ink ink)
        {
            switch(ink){
                case Ink.Red:return new Color(.83f,.065f,.085f);
                case Ink.Blue:return new Color(.055f,.32f,.82f);
                case Ink.Yellow:return new Color(1f,.72f,.055f);
                case Ink.Green:return new Color(.10f,.59f,.30f);
                case Ink.White:return new Color(.95f,.95f,.91f);
                case Ink.Orange:return new Color(1f,.33f,.06f);
                case Ink.Purple:return new Color(.53f,.22f,.82f);
                default:return new Color(.075f,.085f,.105f);
            }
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
            var source=GameObject.CreatePrimitive(PrimitiveType.Cylinder);source.SetActive(false);
            var cylinder=source.GetComponent<MeshFilter>().sharedMesh;var instances=new List<CombineInstance>();
            for(int x=0;x<Assembly.Size;x++)for(int z=0;z<Assembly.Size;z++)instances.Add(new CombineInstance{mesh=cylinder,transform=Matrix4x4.TRS(new Vector3(x+.5f,.0075f,z+.5f),Quaternion.identity,new Vector3(.3f,.0225f,.3f))});
            var mesh=new Mesh{name="Board grid"};mesh.CombineMeshes(instances.ToArray(),true,true);mesh.RecalculateBounds();meshes.Add(key,mesh);Destroy(source);return mesh;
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
            var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name="Stud";
            g.layer=parent.gameObject.layer;g.transform.SetParent(parent,false);g.transform.localPosition=pos+Vector3.up*height*.5f;
            g.transform.localScale=new Vector3(radius*2,height*.5f,radius*2);
            g.GetComponent<Renderer>().sharedMaterial=mat;Destroy(g.GetComponent<Collider>());
        }
        GameObject MakeBrick(Brick b,Transform parent,bool translucent=false)
        {
            var root=new GameObject(b.Part.ToString()); root.layer=parent.gameObject.layer; root.transform.SetParent(parent,false);
            root.transform.localPosition=new Vector3(b.X,b.Y*LayerHeight,b.Z);
            var mat=translucent?ghostMaterial:materials[b.Part.Ink];
            // Large figures use a lighter mesh (fewer stud/tube segments):
            // hundreds of parts are drawn twice (build + reference) plus shadows.
            bool lite=largeModel&&!translucent;
            var key=new Vector3Int(b.W,b.D,lite?-b.Part.Height:b.Part.Height);
            if(!brickMeshes.TryGetValue(key,out var mesh)){mesh=BrickGeometry.Create(b.W,b.D,b.Part.Height,lite?BrickGeometry.LiteSegments:BrickGeometry.FullSegments);brickMeshes.Add(key,mesh);}
            var shell=new GameObject("Molded brick");shell.layer=root.layer;shell.transform.SetParent(root.transform,false);
            shell.transform.localPosition=new Vector3(b.W*.5f,0,b.D*.5f);
            shell.AddComponent<MeshFilter>().sharedMesh=mesh;shell.AddComponent<MeshRenderer>().sharedMaterial=mat;
            if(translucent) foreach(var r in root.GetComponentsInChildren<Renderer>()){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
            return root;
        }
        RenderTexture Thumbnail(Part part)
        {
            if(thumbnails.TryGetValue(part,out var cached))return cached;
            var stage=new GameObject("Thumbnail stage");stage.layer=10;stage.transform.position=new Vector3(0,0,40);
            var b=new Brick(part,0,0,0);MakeBrick(b,stage.transform);
            var target=new RenderTexture(128,128,16,RenderTextureFormat.ARGB32){antiAliasing=2,name=part.ToString()};target.Create();
            var center=stage.transform.position+new Vector3(b.W*.5f,part.Height*LayerHeight*.5f,b.D*.5f);
            thumbnailCamera.transform.position=center+Quaternion.Euler(30,35,0)*new Vector3(0,0,-9);
            thumbnailCamera.transform.LookAt(center);thumbnailCamera.orthographicSize=Mathf.Max(1.0f,Mathf.Max(b.W,b.D)*.73f);
            thumbnailCamera.targetTexture=target;thumbnailCamera.Render();thumbnailCamera.targetTexture=null;
            stage.SetActive(false);Destroy(stage);thumbnails.Add(part,target);return target;
        }
        void CreateModelThumbnail(int index)
        {
            if(index<0||index>=levels.Length||modelThumbnails.ContainsKey(index))return;
            var stage=new GameObject("Model thumbnail stage");stage.layer=10;stage.transform.position=new Vector3(0,0,40);
            var model=levels[index].Target;
            var target=new RenderTexture(160,160,16,RenderTextureFormat.ARGB32){antiAliasing=2,name=levels[index].Name};
            try{
                SpatialPuzzle.TryFromLegacy(levels[index],out var thumbnailSpatial);
                if(thumbnailSpatial!=null)foreach(var p in thumbnailSpatial.Target)MakeSpatialBrick(p,stage.transform);
                else foreach(var b in model)MakeBrick(b,stage.transform);
                Vector3 center;float extent;
                if(thumbnailSpatial!=null){var bounds=SpatialModelBounds(thumbnailSpatial);center=stage.transform.position+bounds.center;extent=bounds.size.magnitude;}
                else{
                    float minX=model.Min(b=>b.X),maxX=model.Max(b=>b.X+b.W),minZ=model.Min(b=>b.Z),maxZ=model.Max(b=>b.Z+b.D),height=model.Max(b=>b.Top)*LayerHeight;
                    center=stage.transform.position+new Vector3((minX+maxX)*.5f,height*.5f,(minZ+maxZ)*.5f);
                    extent=Mathf.Sqrt(Mathf.Pow(maxX-minX,2)+Mathf.Pow(maxZ-minZ,2)+height*height);
                }
                float distance=Mathf.Max(14f,extent*1.2f);thumbnailCamera.farClipPlane=distance*2f+20f;
                thumbnailCamera.transform.position=center+Quaternion.Euler(30,35,0)*new Vector3(0,0,-distance);
                thumbnailCamera.transform.LookAt(center);
                thumbnailCamera.orthographicSize=Mathf.Max(1.2f,extent*.62f);
                target.Create();thumbnailCamera.targetTexture=target;thumbnailCamera.Render();modelThumbnails.Add(index,target);
            }catch(Exception e){failedModelThumbnails.Add(index);target.Release();Destroy(target);Debug.LogWarning("Model preview failed: "+e.Message);}
            finally{thumbnailCamera.targetTexture=null;stage.SetActive(false);Destroy(stage);}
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
            level=Mathf.Clamp(index,0,levels.Length-1);game=new Assembly(levels[level]);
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
            message="Hint: this brick fits the model. Tap Connect brick.";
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
        void ResetView(){yaw=42;pitch=36;zoom=4.0f;showcaseYaw=0;goalOrbit=false;if(SpatialMode&&!collectionPreview){FitSpatialView(viewingGoal||BuildCount==0?spatialPuzzle.Target:spatialBuild.Parts);spatialCameraInitialized=false;}}
        void Persist()
        {
            restartConfirm=false;
            if(SpatialMode)SaveSpatialProgress();
            else PlayerPrefs.SetString(SaveKey(level),AssemblySave.Encode(game.Bricks));
            PlayerPrefs.SetInt("Brickora.ActiveLevel",level);
            PlayerPrefs.SetString("Brickora.ActiveLevelName.v1",levels[level].Name);
            if(BuildComplete){
                PlayerPrefs.SetInt(CollectionKey(level),1);
                unlocked=Mathf.Max(unlocked,Mathf.Min(level+1,levels.Length-1));
            }
            PlayerPrefs.SetInt("Brickora.Unlocked",unlocked);
            PlayerPrefs.SetString("Brickora.UnlockedName.v1",levels[unlocked].Name);
            PlayerPrefs.Save();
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
        void Preview(Brick b){if(tutorialStep>=0)tutorialStep=2;ClearPreview();preview=b;ghost=MakeBrick(b,buildRoot,true);message="Preview ready. Tap Connect brick.";Play(false);}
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
        void Undo(){if(SpatialMode?spatialBuild.Undo():game.Undo()){CancelEffects();completed=BuildComplete;Persist();Rebuild();Play(false);message="Action undone.";}}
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
        }
        void Play(bool snap,Part part=default)
        {
            Cue(snap?FeedbackClips.ForSnap(part.Width,part.Depth,part.Height):FeedbackEnvelope.Cue.Select);
            if(haptics&&snap)HapticFeedback.Snap();
        }
        void CancelEffects()
        {
            SettleSnap(false);StopAllCoroutines();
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
            try{if(Input.GetKeyDown(KeyCode.Escape))BackNavigation();}catch(InvalidOperationException){}
            if((libraryOpen||homeOpen)&&!settingsOpen&&!helpOpen&&pendingModelThumbnail>=0){int index=pendingModelThumbnail;pendingModelThumbnail=-1;CreateModelThumbnail(index);}
            safeArea=Screen.safeArea;
            if(safeArea.width<1||safeArea.height<1)safeArea=new Rect(0,0,Screen.width,Screen.height);
            uiOrigin=new Vector2(safeArea.x,Screen.height-safeArea.yMax);
            bool portraitScreen=safeArea.width<safeArea.height;
            uiScale=Mathf.Max(.1f,Mathf.Min(safeArea.width/(portraitScreen?390f:850f),safeArea.height/(portraitScreen?700f:580f)));
            float w=safeArea.width/uiScale,h=safeArea.height/uiScale;
            float headerHeight=retainedHomeFailed||retainedHudFailed?90:76;
            float footerHeight=retainedHomeFailed||retainedHudFailed?210:completed?166:178;
            buildRect=new Rect(0,headerHeight,w,Mathf.Max(100,h-headerHeight-footerHeight));
            referenceRect=new Rect(0,90,w,Mathf.Max(100,h-90-120));
            bool sceneVisible=!homeOpen&&!libraryOpen&&!settingsOpen&&!helpOpen;
            if(viewingGoal&&goalOrbit&&sceneVisible&&!reducedMotion){float elapsed=Time.unscaledTime-goalOrbitStart;if(elapsed<2.4f)yaw=Mathf.Repeat(yaw+Time.unscaledDeltaTime*25,360);else goalOrbit=false;}
            if(showcase&&autoOrbit&&!reducedMotion&&sceneVisible)showcaseYaw=(showcaseYaw+Time.unscaledDeltaTime*22)%360;
            referenceCamera.enabled=sceneVisible&&(viewingGoal||collectionPreview);buildCamera.enabled=sceneVisible&&!collectionPreview&&!viewingGoal;
            menuCamera.enabled=true;
            if(showcase){buildRect=new Rect(0,78,w,Mathf.Max(100,h-78-112));if(collectionPreview)referenceRect=buildRect;}
            SetCamera(referenceCamera,referenceRect,ReferenceOrigin);SetCamera(buildCamera,buildRect,Vector3.zero);
            UpdateRetainedHome();
            UpdateRetainedHud(w,h);
            UpdateRetainedGoal(w,h);
            UpdateRetainedLibrary(w,h);
            UpdateRetainedSettings(w,h);
            UpdateRetainedHelp(w,h);
            UpdateRetainedShowcase(w,h);
            UpdateRetainedTransition();
            if(sceneVisible&&!showcase&&!viewingGoal&&!SpatialMode)UpdateMarkerCache();
            // Legacy touch input is optional; mouse/touch taps are also handled by IMGUI.
            try{
                if(Input.touchCount>=2&&sceneVisible){
                    var a=Input.GetTouch(0);var b=Input.GetTouch(1);float d=Vector2.Distance(a.position,b.position);
                    if(!pinching||previousPinch==0){
                        Vector2 p=TouchToUi(a.position),q=TouchToUi(b.position);
                        var activeRect=viewingGoal||collectionPreview?referenceRect:buildRect;
                        pinchRejected=(pinching&&pinchRejected)||!(activeRect.Contains(p)&&activeRect.Contains(q))||(!viewingGoal&&!showcase&&(BuildControls().Contains(p)||BuildControls().Contains(q)));
                        previousPinch=0;
                    }
                    if(!pinchRejected&&previousPinch>0&&d>1){zoom=Mathf.Clamp(zoom*previousPinch/d,2.5f,MaxZoom);autoOrbit=false;if(showcase){yaw=Mathf.Repeat(yaw+showcaseYaw,360);showcaseYaw=0;}}
                    if(!pinchRejected)goalOrbit=false;
                    previousPinch=d;pinching=true;dragging=false;CancelSpatialPointer();if(hudPointer>=0)CancelHudPointer();if(goalPointer>=0)CancelGoalPointer();if(showcasePointer>=0)CancelShowcasePointer();
                }else if(Input.touchCount==0||!sceneVisible){pinching=false;pinchRejected=false;previousPinch=0;}
                else if(pinching){previousPinch=0;}
            }catch(InvalidOperationException){}
        }
        void BackNavigation()
        {
            CancelAllPointers();restartConfirm=false;
            if(helpOpen){CloseHelp();return;}
            if(settingsOpen){CloseSettings();return;}
            if(libraryOpen){libraryOpen=false;return;}
            if(viewingGoal){CloseGoal();return;}
            if(showcase){ExitShowcase();return;}
            if(homeOpen)return;
            if(HasPreview){ClearPreview();message=SpatialMode?"Drag a brick into the scene.":"Choose another connection.";return;}
            if(removeMode){removeMode=false;removeIndex=-1;RestoreMaterials();message="Choose a brick, then tap a connection.";return;}
            homeOpen=true;
        }
        void OnApplicationPause(bool paused){if(paused){CancelAllPointers();pinching=false;pinchRejected=false;previousPinch=0;CancelEffects();if(audioSource!=null)audioSource.Stop();if(game!=null){foreach(var pair in displayedBricks.Select((brick,i)=>(brick,i))){var b=pair.brick;placed[pair.i].transform.localPosition=new Vector3(b.X,b.Y*LayerHeight,b.Z);}}PlayerPrefs.Save();}}
        Vector2 TouchToUi(Vector2 p)=>new Vector2((p.x-uiOrigin.x)/uiScale,(Screen.height-p.y-uiOrigin.y)/uiScale);
        void SetCamera(Camera c,Rect r,Vector3 origin)
        {
            c.rect=new Rect((uiOrigin.x+r.x*uiScale)/Screen.width,1-(uiOrigin.y+r.yMax*uiScale)/Screen.height,r.width*uiScale/Screen.width,r.height*uiScale/Screen.height);
            c.orthographicSize=zoom*Mathf.Max(1,1.05f/(r.width/Mathf.Max(r.height,1)));
            var center=origin+new Vector3(3,modelCenterHeight,3);
            if(collectionPreview&&spatialCollectionModel!=null&&c==referenceCamera)center=origin+SpatialModelBounds(spatialCollectionModel).center;
            else if(SpatialMode&&!collectionPreview)center=origin+(c==referenceCamera?SpatialCenter(true):SpatialBuildCameraCenter());
            else if((viewingGoal&&c==referenceCamera)||(showcase&&((collectionPreview&&c==referenceCamera)||(!collectionPreview&&c==buildCamera)))){
                IEnumerable<Brick> model=viewingGoal?game.Puzzle.Target:collectionPreview?levels[collectionPreviewIndex].Target:game.Bricks;float x0=model.Min(b=>b.X),x1=model.Max(b=>b.X+b.W),z0=model.Min(b=>b.Z),z1=model.Max(b=>b.Z+b.D);
                center=origin+new Vector3((x0+x1)*.5f,model.Max(b=>b.Top)*LayerHeight*.5f,(z0+z1)*.5f);
            }
            c.farClipPlane=CameraDistance*2f+20f;
            c.transform.position=center+Quaternion.Euler(pitch,yaw+(showcase?showcaseYaw:0),0)*new Vector3(0,0,-CameraDistance);
            c.transform.LookAt(center);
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
            if(pinching||homeOpen||libraryOpen||settingsOpen||helpOpen)return;
            bool over=(viewingGoal||collectionPreview?referenceRect:buildRect).Contains(e.mousePosition);
            // Leave camera/layer controls to GUI buttons rather than capturing their pointer events.
            if(!showcase&&!viewingGoal&&BuildControls().Contains(e.mousePosition))over=false;
            if(e.type==EventType.ScrollWheel&&over){goalOrbit=false;zoom=Mathf.Clamp(zoom+e.delta.y*.36f*ZoomStep,2.5f,MaxZoom);e.Use();}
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
        Rect ReferenceControls()=>new Rect(referenceRect.x+5,referenceRect.yMax-34,Mathf.Min(referenceRect.width-10,220),30);
        Rect BuildControls()=>completed&&RetainedHudActive?new Rect(0,0,0,0):new Rect(buildRect.x+12,buildRect.y+(RetainedHudActive?8:12),RetainedHudActive?216:276,44);
        void OnGUI()
        {
            if(game==null||referenceCamera==null||safeArea.width<1)return;InitGui();GUI.matrix=Matrix4x4.TRS(new Vector3(uiOrigin.x,uiOrigin.y,0),Quaternion.identity,new Vector3(uiScale,uiScale,1));
            float w=safeArea.width/uiScale,h=safeArea.height/uiScale;
            int screen=helpOpen?1:settingsOpen?2:libraryOpen?3:homeOpen?4:showcase?5:viewingGoal?6:0;
            if(screen!=lastScreen){lastScreen=screen;screenChangedAt=Time.unscaledTime;}
            if(helpOpen){if(!RetainedHelpActive)DrawHelp(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(settingsOpen){if(!RetainedSettingsActive)DrawSettings(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(libraryOpen){if(!RetainedLibraryActive)DrawLibrary(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(homeOpen){if(homeDocument==null||retainedHomeFailed||homeSafe==null||homeSafe.panel==null)DrawHome(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(RetainedHudActive){if(Event.current.type==EventType.Repaint){if(!SpatialMode)DrawBuildMarkers();if(completed&&!reducedMotion)DrawCelebration();}GUI.matrix=Matrix4x4.identity;return;}
            if(SpatialMode&&!viewingGoal&&!showcase){DrawSpatialFallback(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(!RetainedGoalActive&&!RetainedShowcaseActive)HandlePointer(Event.current);
            if(viewingGoal){if(!RetainedGoalActive)DrawGoal(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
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
            if(goalPending)OpenGoal(true);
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
            GUI.Label(new Rect(70,8,w-174,25),"LEVEL "+(level+1),smallNote);
            GUI.Label(new Rect(70,32,w-174,28),game.Puzzle.Name,cardName);
            GUI.DrawTexture(new Rect(16,66,w-32,5),trackTex);
            GUI.DrawTexture(new Rect(16,66,(w-32)*BuildCount/(float)TargetCount,5),progressTex);
            GUI.Label(new Rect(16,72,w-32,18),$"{BuildCount} / {TargetCount}",smallNote);
            var c=BuildControls();
            if(Btn(new Rect(c.x,c.y,64,44),"Hint",!completed))ShowHint();
            if(Btn(new Rect(c.x+68,c.y,64,44),"Reset view"))ResetView();
            if(Btn(new Rect(c.x+136,c.y,44,44),"−"))zoom=Mathf.Min(MaxZoom,zoom+ZoomStep);
            if(Btn(new Rect(c.x+184,c.y,44,44),"+"))zoom=Mathf.Max(2.5f,zoom-ZoomStep);
            if(Btn(new Rect(c.x+232,c.y,44,44),"Menu",true,secondary)){settingsScroll=Vector2.zero;settingsOpen=true;dragging=false;}
            DrawBuildMarkers();
            float y=h-210;
            GUI.Box(new Rect(0,y,w,210),"",panel);
            GUI.Label(new Rect(12,y+3,w-24,28),completed?"Beautiful work!":restartConfirm?"Tap Restart? again to clear this level":removeIndex>=0?"Return selected brick to tray?":HasPreview?"Ready to connect":removeMode?"Tap a brick to remove":RemainingPart(selected)>0&&candidates.Length==0?"Rotate or choose another brick":message,instructionStyle);
            if(completed){
                if(!reducedMotion)DrawCelebration();
                GUI.Label(new Rect(12,y+28,w-24,42),"Creation complete!",completionTitle);
                GUI.Label(new Rect(12,y+68,w-24,25),"Added to your collection",mutedNote);
                if(Btn(new Rect(12,y+101,w-24,55),level+1<levels.Length?"Next level":"Collection",true,primary)){if(level+1<levels.Length){LoadLevel(level+1);EnterBuild();}else OpenLibrary(true);}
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
                GUI.Label(new Rect(r.x,r.y+47,r.width,18),$"{p.Width}×{p.Depth}",header);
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
                else{restartConfirm=false;CancelEffects();if(SpatialMode)spatialBuild.Reset();else game.Reset();completed=false;Persist();Rebuild();OpenGoal(true);}
            }
            if(Btn(new Rect(20+small,y+161,w-32-small,44),removeIndex>=0?"Confirm removal":"Connect brick",removeIndex>=0||HasPreview,primary)){if(removeIndex>=0)Remove();else Place();}
        }
        void OpenLibrary(bool collectedOnly)
        {
            CancelAllPointers();collectionOnly=collectedOnly;libraryScroll=Vector2.zero;libraryOpen=true;libraryDirty=true;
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
            label.style.unityFontStyleAndWeight=bold?FontStyle.Bold:FontStyle.Normal;
            label.style.whiteSpace=WhiteSpace.Normal;
            label.pickingMode=PickingMode.Ignore;return label;
        }
        UnityEngine.UIElements.Button HomeButton(string text,Action action,bool main=false)
        {
            var b=new UnityEngine.UIElements.Button(action){text=text};
            b.style.height=main?62:54;b.style.minHeight=main?62:54;b.style.flexShrink=0;b.style.flexGrow=0;b.style.marginBottom=10;
            b.style.unityTextAlign=TextAnchor.MiddleCenter;b.style.alignItems=Align.Center;b.style.justifyContent=Justify.Center;b.style.paddingLeft=8;b.style.paddingRight=8;b.style.paddingTop=0;b.style.paddingBottom=3;
            b.style.marginTop=0;b.style.marginLeft=0;b.style.marginRight=0;
            b.style.fontSize=main?23:16;b.style.unityFontStyleAndWeight=FontStyle.Bold;
            b.style.color=main?new Color(.04f,.20f,.16f):Color.white;
            b.style.backgroundColor=main?new Color(.43f,.89f,.37f):new Color(.24f,.39f,.65f);
            b.style.borderBottomWidth=5;b.style.borderBottomColor=main?new Color(.18f,.53f,.20f):new Color(.07f,.12f,.19f);
            b.style.borderTopWidth=1;b.style.borderTopColor=new Color(1,1,1,.28f);
            b.style.borderLeftWidth=1;b.style.borderRightWidth=1;b.style.borderLeftColor=new Color(1,1,1,.13f);b.style.borderRightColor=new Color(0,0,0,.19f);RoundElement(b,16);MoldedSurface(b);
            b.RegisterCallback<PointerDownEvent>(_=>{if(!reducedMotion)b.style.scale=new UnityEngine.UIElements.Scale(new Vector3(.95f,.94f,1));});
            b.RegisterCallback<PointerUpEvent>(_=>b.style.scale=new UnityEngine.UIElements.Scale(Vector3.one));
            b.RegisterCallback<PointerLeaveEvent>(_=>b.style.scale=new UnityEngine.UIElements.Scale(Vector3.one));
            b.RegisterCallback<PointerCaptureOutEvent>(_=>b.style.scale=new UnityEngine.UIElements.Scale(Vector3.one));
            b.RegisterCallback<UnityEngine.UIElements.PointerCancelEvent>(_=>b.style.scale=new UnityEngine.UIElements.Scale(Vector3.one));
            return b;
        }
        Texture2D CreateHomeBackdrop()
        {
            const int n=128;var texture=new Texture2D(n,n,TextureFormat.RGBA32,false);
            texture.name="Brickora blue studio gradient";texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=x/(float)(n-1),v=y/(float)(n-1);
                float glow=Mathf.Clamp01(1-Vector2.Distance(new Vector2(u,v),new Vector2(.5f,.72f))*1.5f);
                pixels[y*n+x]=Color.Lerp(new Color(.10f,.19f,.40f),new Color(.24f,.43f,.78f),glow*glow);
            }
            texture.SetPixels32(pixels);texture.Apply(false,true);return texture;
        }
        void CreateRetainedHome()
        {
            homePanel=ScriptableObject.CreateInstance<PanelSettings>();
            homePanel.name="Brickora runtime menu";homePanel.scaleMode=PanelScaleMode.ConstantPixelSize;homePanel.scale=uiScale;
            var host=new GameObject("Brickora retained home");host.SetActive(false);host.transform.SetParent(transform,false);
            homeDocument=host.AddComponent<UIDocument>();homeDocument.panelSettings=homePanel;host.SetActive(true);
            var root=homeDocument.rootVisualElement;root.style.flexGrow=1;root.pickingMode=PickingMode.Ignore;
            homeSafe=new VisualElement();homeSafe.style.position=Position.Absolute;
            homeSafe.style.backgroundColor=new Color(.12f,.20f,.38f);homeSafe.style.alignItems=Align.Center;homeSafe.style.justifyContent=Justify.Center;
            root.Add(homeSafe);
            homeBackdrop=CreateHomeBackdrop();
            var background=new UnityEngine.UIElements.Image{image=homeBackdrop,scaleMode=ScaleMode.StretchToFill};background.pickingMode=PickingMode.Ignore;background.style.position=Position.Absolute;background.style.left=0;background.style.right=0;background.style.top=0;background.style.bottom=0;homeSafe.Add(background);
            homeContent=new VisualElement();homeContent.style.flexShrink=0;homeSafe.Add(homeContent);
            var brandBlock=new VisualElement();brandBlock.style.height=58;brandBlock.style.flexShrink=0;homeContent.Add(brandBlock);
            var brandShadow=HomeLabel("BRICKORA",44,new Color(.06f,.13f,.30f),true);brandShadow.style.position=Position.Absolute;brandShadow.style.left=0;brandShadow.style.right=0;brandShadow.style.top=4;brandShadow.style.height=54;brandBlock.Add(brandShadow);
            var brand=HomeLabel("BRICKORA",44,new Color(1f,.96f,.78f),true);brand.style.position=Position.Absolute;brand.style.left=0;brand.style.right=0;brand.style.top=0;brand.style.height=54;brandBlock.Add(brand);
            var tagline=HomeLabel("Build something wonderful",15,new Color(.84f,.92f,1f));tagline.style.height=26;tagline.style.flexShrink=0;homeContent.Add(tagline);
            homeWideRow=new VisualElement();homeWideRow.style.marginTop=14;homeWideRow.style.alignItems=Align.Stretch;homeContent.Add(homeWideRow);
            homeHero=new VisualElement();homeHero.style.flexShrink=0;homeHero.style.backgroundColor=new Color(.23f,.40f,.69f);
            homeHero.style.borderBottomWidth=6;homeHero.style.borderBottomColor=new Color(.10f,.23f,.47f);
            homeHero.style.borderTopWidth=2;homeHero.style.borderTopColor=new Color(.47f,.64f,.92f);RoundElement(homeHero,24);MoldedSurface(homeHero,true);
            homeHero.style.paddingLeft=14;homeHero.style.paddingRight=14;homeHero.style.paddingTop=10;homeHero.style.paddingBottom=12;homeWideRow.Add(homeHero);
            homeLevelTag=HomeLabel("",13,new Color(.86f,.95f,1f),true);homeLevelTag.style.height=25;homeLevelTag.style.flexShrink=0;homeLevelTag.style.alignSelf=Align.Center;homeLevelTag.style.paddingLeft=16;homeLevelTag.style.paddingRight=16;homeLevelTag.style.backgroundColor=new Color(.14f,.27f,.50f);RoundElement(homeLevelTag,12);homeHero.Add(homeLevelTag);
            homeImage=new UnityEngine.UIElements.Image();homeImage.scaleMode=ScaleMode.ScaleToFit;homeImage.style.flexGrow=1;homeImage.style.minHeight=60;homeImage.pickingMode=PickingMode.Ignore;
            var modelStage=new VisualElement();modelStage.style.flexGrow=1;modelStage.style.flexBasis=0;modelStage.style.minHeight=60;modelStage.style.marginTop=4;modelStage.style.marginBottom=4;modelStage.style.backgroundColor=new Color(.17f,.32f,.59f);RoundElement(modelStage,18);MoldedSurface(modelStage,true);modelStage.pickingMode=PickingMode.Ignore;homeHero.Add(modelStage);modelStage.Add(homeImage);
            homeModelName=HomeLabel("",22,Color.white,true);homeModelName.style.height=32;homeModelName.style.flexShrink=0;homeHero.Add(homeModelName);
            homeProgress=HomeLabel("",12,new Color(.87f,.94f,1f));homeProgress.style.height=20;homeProgress.style.flexShrink=0;homeHero.Add(homeProgress);
            homeProgressTrack=new VisualElement();homeProgressTrack.style.height=7;homeProgressTrack.style.flexShrink=0;homeProgressTrack.style.marginTop=5;homeProgressTrack.style.marginLeft=16;homeProgressTrack.style.marginRight=16;homeProgressTrack.style.backgroundColor=new Color(.11f,.25f,.48f);RoundElement(homeProgressTrack,4);homeHero.Add(homeProgressTrack);
            homeProgressBar=new VisualElement();homeProgressBar.style.height=7;homeProgressBar.style.backgroundColor=new Color(.67f,.95f,.32f);MoldedSurface(homeProgressBar);RoundElement(homeProgressBar,4);homeProgressTrack.Add(homeProgressBar);
            homeActions=new VisualElement();homeActions.style.flexShrink=0;homeActions.style.justifyContent=Justify.Center;homeWideRow.Add(homeActions);
            homePlay=HomeButton("Play",()=>{EnterBuild();if(completed)EnterShowcase();},true);homePlay.style.height=66;homePlay.style.minHeight=66;homePlay.style.marginBottom=14;homePlay.style.fontSize=25;homeActions.Add(homePlay);
            var nav=HudRow();nav.style.height=66;nav.style.flexShrink=0;homeActions.Add(nav);
            var levelsButton=HomeButton("Levels",()=>OpenLibrary(false));levelsButton.style.flexGrow=1;levelsButton.style.flexBasis=0;levelsButton.style.minWidth=0;levelsButton.style.marginRight=5;nav.Add(levelsButton);DecorateHomeTile(levelsButton,"Levels",new Color(.20f,.61f,.93f));
            var collectionButton=HomeButton("Collection",()=>OpenLibrary(true));collectionButton.style.flexGrow=1;collectionButton.style.flexBasis=0;collectionButton.style.minWidth=0;collectionButton.style.marginLeft=5;nav.Add(collectionButton);DecorateHomeTile(collectionButton,"Collection",new Color(.89f,.56f,.14f));
            var extras=HudRow();extras.style.height=58;extras.style.flexShrink=0;homeActions.Add(extras);
            var settings=HomeButton("Settings",()=>{settingsScroll=Vector2.zero;settingsOpen=true;});settings.style.flexGrow=1;settings.style.flexBasis=0;settings.style.minWidth=0;settings.style.marginRight=5;extras.Add(settings);DecorateHomeTile(settings,"Settings",new Color(.29f,.46f,.74f),true);
            var help=HomeButton("How to play",()=>helpOpen=true);help.style.flexGrow=1;help.style.flexBasis=0;help.style.minWidth=0;help.style.marginLeft=5;extras.Add(help);DecorateHomeTile(help,"How to play",new Color(.48f,.36f,.81f),true);
            foreach(var utility in extras.Children()){utility.style.height=46;utility.style.minHeight=46;utility.style.backgroundColor=new Color(.17f,.31f,.56f);utility.style.borderBottomWidth=3;utility.style.fontSize=14;}
            homeCollection=HomeLabel("",13,new Color(.85f,.93f,1f));homeCollection.style.height=24;homeActions.Add(homeCollection);
        }
        static VisualElement HudRow()
        {
            var e=new VisualElement();e.style.flexDirection=FlexDirection.Row;return e;
        }
        Texture2D ControlIcon(string name)
        {
            if(controlIcons.TryGetValue(name,out var cached))return cached;
            const int n=48;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Brickora UI "+name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[n*n];
            // Analytic antialiased strokes: no font glyph or external asset dependency.
            float Distance(Vector2 p,Vector2 a,Vector2 b){
                var d=b-a;float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(.0001f,d.sqrMagnitude));
                return Vector2.Distance(p,a+d*t);
            }
            var lines=new List<(Vector2 a,Vector2 b)>();
            void Line(float x,float y,float xx,float yy)=>lines.Add((new Vector2(x,y),new Vector2(xx,yy)));
            void Arc(float x,float y,float radius,float start,float end,int steps=18){
                for(int i=0;i<steps;i++){float a=Mathf.Lerp(start,end,i/(float)steps)*Mathf.Deg2Rad,b=Mathf.Lerp(start,end,(i+1)/(float)steps)*Mathf.Deg2Rad;Line(x+radius*Mathf.Cos(a),y+radius*Mathf.Sin(a),x+radius*Mathf.Cos(b),y+radius*Mathf.Sin(b));}
            }
            switch(name){
                case "Home":Line(8,24,24,38);Line(24,38,40,24);Line(12,27,12,10);Line(12,10,20,10);Line(20,10,20,21);Line(20,21,28,21);Line(28,21,28,10);Line(28,10,36,10);Line(36,10,36,27);break;
                case "Peek":Arc(24,24,9,0,360);Arc(24,24,3,0,360,12);Line(5,24,13,31);Line(13,31,24,34);Line(24,34,35,31);Line(35,31,43,24);Line(43,24,35,17);Line(35,17,24,14);Line(24,14,13,17);Line(13,17,5,24);break;
                case "Undo":case "Redo":{
                    bool reverse=name=="Redo";float X(float x)=>reverse?48-x:x;
                    Line(X(8),28,X(19),38);Line(X(8),28,X(19),18);Line(X(8),28,X(28),28);Line(X(28),28,X(36),24);Line(X(36),24,X(38),17);Line(X(38),17,X(34),11);break;}
                case "Rotate":Arc(24,24,14,35,315);Line(36,34,38,23);Line(36,34,25,34);break;
                case "Remove":Line(12,32,36,32);Line(17,38,31,38);Line(17,38,17,32);Line(31,38,31,32);Line(15,29,18,10);Line(18,10,30,10);Line(30,10,33,29);break;
                case "Hint":Arc(24,28,10,0,360);Line(20,18,20,12);Line(28,18,28,12);Line(20,12,28,12);Line(22,7,26,7);break;
                case "Settings":Arc(24,24,10,0,360);Arc(24,24,4,0,360);for(int i=0;i<8;i++){float a=i*Mathf.PI/4;Line(24+10*Mathf.Cos(a),24+10*Mathf.Sin(a),24+16*Mathf.Cos(a),24+16*Mathf.Sin(a));}break;
                case "Reset view":Line(9,17,9,9);Line(9,9,17,9);Line(31,9,39,9);Line(39,9,39,17);Line(39,31,39,39);Line(39,39,31,39);Line(17,39,9,39);Line(9,39,9,31);Arc(24,24,6,0,360);break;
                case "Levels":for(int x=0;x<2;x++)for(int y=0;y<2;y++){float a=9+x*18,b=9+y*18;Line(a,b,a+12,b);Line(a+12,b,a+12,b+12);Line(a+12,b+12,a,b+12);Line(a,b+12,a,b);}break;
                case "Collection":Line(7,26,24,36);Line(24,36,41,26);Line(41,26,24,16);Line(24,16,7,26);Line(7,26,7,12);Line(7,12,24,3);Line(24,3,41,12);Line(41,12,41,26);Line(24,16,24,3);break;
                case "How to play":Arc(24,31,8,0,180);Line(32,31,32,26);Line(32,26,24,19);Line(24,19,24,14);Line(24,7,24,8);break;
                case "Play":Line(16,8,37,24);Line(37,24,16,40);Line(16,40,16,8);break;
                case "−":Line(12,24,36,24);break;
                case "+":Line(12,24,36,24);Line(24,12,24,36);break;
                default:Line(12,24,36,24);break;
            }
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){float d=100;var p=new Vector2(x+.5f,y+.5f);foreach(var l in lines)d=Mathf.Min(d,Distance(p,l.a,l.b));pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(255*Mathf.Clamp01(2.9f-d)));}
            tex.SetPixels32(pixels);tex.Apply(false,true);controlIcons[name]=tex;return tex;
        }
        void DecorateHomeTile(UnityEngine.UIElements.Button button,string label,Color accent,bool compact=false)
        {
            button.text="";button.tooltip=label;button.style.flexDirection=FlexDirection.Row;button.style.justifyContent=Justify.Center;
            var badge=new VisualElement();badge.style.width=compact?26:34;badge.style.height=compact?26:34;badge.style.flexShrink=0;badge.style.marginRight=7;badge.style.backgroundColor=accent;RoundElement(badge,10);MoldedSurface(badge);badge.pickingMode=PickingMode.Ignore;
            var icon=new UnityEngine.UIElements.Image{image=ControlIcon(label),scaleMode=ScaleMode.ScaleToFit};icon.style.flexGrow=1;icon.style.marginLeft=4;icon.style.marginRight=4;icon.style.marginTop=4;icon.style.marginBottom=4;icon.pickingMode=PickingMode.Ignore;badge.Add(icon);button.Add(badge);
            var caption=HomeLabel(label,compact?13:16,Color.white,true);caption.style.flexShrink=1;caption.style.minWidth=0;button.Add(caption);
        }
        void AddControlIcon(UnityEngine.UIElements.Button button,string label,bool main)
        {
            var image=new UnityEngine.UIElements.Image{image=ControlIcon(label),scaleMode=ScaleMode.ScaleToFit};
            image.pickingMode=PickingMode.Ignore;image.tintColor=main?new Color(.04f,.20f,.16f):Color.white;
            image.style.width=19;image.style.height=19;image.style.flexShrink=0;
            button.style.flexDirection=FlexDirection.Row;button.style.alignItems=Align.Center;button.style.justifyContent=Justify.Center;
            button.text="";button.tooltip=label;button.Add(image);
            if(label!="+"&&label!="−"){
                var caption=HomeLabel(label,11,main?new Color(.04f,.20f,.16f):Color.white,true);
                caption.style.marginLeft=3;caption.style.flexShrink=1;caption.style.minWidth=0;button.Add(caption);
            }
        }
        UnityEngine.UIElements.Button HudButton(VisualElement parent,string label,Action action,bool main=false,float width=0)
        {
            var b=HomeButton(label,action,main);b.style.height=44;b.style.minHeight=44;b.style.fontSize=14;b.style.marginBottom=0;b.style.marginRight=4;
            if(width>0){b.style.width=width;b.style.flexShrink=0;}else if(parent.style.flexDirection.value==FlexDirection.Row){b.style.flexGrow=1;b.style.flexBasis=0;b.style.minWidth=0;}else{b.style.flexGrow=0;b.style.flexBasis=44;b.style.alignSelf=Align.Stretch;}
            if(label=="Home"||label=="Peek"||label=="Hint"||label=="Reset view"||label=="Settings"||label=="Undo"||label=="Redo"||label=="Rotate"||label=="+"||label=="−")AddControlIcon(b,label,main);
            parent.Add(b);return b;
        }
        static void HudPosition(VisualElement e,float x,float y,float w,float h)
        {
            e.style.position=Position.Absolute;e.style.left=x;e.style.top=y;e.style.width=w;e.style.height=h;
        }
        Texture2D VictoryMedal()
        {
            if(victoryMedal!=null)return victoryMedal;
            const int n=96;var texture=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Brickora completion medal",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[n*n];
            var star=new Vector2[10];for(int i=0;i<10;i++){float a=(90+i*36)*Mathf.Deg2Rad,r=i%2==0?24:11;star[i]=new Vector2(Mathf.Cos(a)*r,Mathf.Sin(a)*r);}
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                var p=new Vector2(x+.5f-n*.5f,y+.5f-n*.5f);float d=p.magnitude;
                float alpha=Mathf.Clamp01(43.5f-d);Color c=d>38?new Color(.61f,.32f,.08f):d>32?Color.Lerp(new Color(.91f,.53f,.12f),new Color(1f,.91f,.47f),y/(float)n):Color.Lerp(new Color(.89f,.43f,.10f),new Color(1f,.73f,.23f),y/(float)n);
                bool inside=false;float edge=100;
                for(int i=0,j=9;i<10;j=i++){
                    var a=star[j];var b=star[i];var ab=b-a;edge=Mathf.Min(edge,Vector2.Distance(p,a+ab*Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude)));
                    if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
                }
                float mix=Mathf.Clamp01(.5f+(inside?edge:-edge));c=Color.Lerp(c,new Color(1f,.98f,.76f),mix);c.a=alpha;pixels[y*n+x]=c;
            }
            texture.SetPixels32(pixels);texture.Apply(false,true);victoryMedal=texture;return texture;
        }
        void CreateRetainedHud()
        {
            buildHud=new VisualElement();buildHud.pickingMode=PickingMode.Ignore;buildHud.style.position=Position.Absolute;
            homeDocument.rootVisualElement.Add(buildHud);
            var dark=new Color(.12f,.20f,.38f);
            hudHeader=new VisualElement();hudHeader.style.backgroundColor=dark;MoldedSurface(hudHeader,true);buildHud.Add(hudHeader);
            var top=HudRow();top.style.height=48;top.style.flexShrink=0;top.style.alignItems=Align.Center;top.style.paddingLeft=12;top.style.paddingRight=8;hudHeader.Add(top);
            HudButton(top,"Home",()=>{CancelAllPointers();homeOpen=true;},false,70);
            var names=new VisualElement();names.style.flexGrow=1;names.style.flexBasis=0;top.Add(names);
            hudLevel=HomeLabel("",12,new Color(.75f,.84f,.91f));hudLevel.style.height=17;names.Add(hudLevel);
            hudName=HomeLabel("",17,Color.white,true);hudName.style.height=26;names.Add(hudName);
            HudButton(top,"Peek",()=>OpenGoal(false),true,84);
            var progress=new VisualElement();progress.style.height=5;progress.style.marginLeft=16;progress.style.marginRight=16;progress.style.backgroundColor=new Color(.23f,.30f,.38f);RoundElement(progress,3);hudHeader.Add(progress);
            hudProgressFill=new VisualElement();hudProgressFill.style.height=5;hudProgressFill.style.backgroundColor=new Color(.67f,.95f,.32f);MoldedSurface(hudProgressFill);RoundElement(hudProgressFill,3);progress.Add(hudProgressFill);
            hudCount=HomeLabel("",12,Color.white);hudCount.style.height=20;hudHeader.Add(hudCount);
            hudScene=new VisualElement();buildHud.Add(hudScene);
            hudScene.RegisterCallback<PointerDownEvent>(e=>{
                if(!RetainedHudActive||pinching||e.button!=0||hudPointer>=0||spatialPointer>=0)return;
                hudPointer=e.pointerId;PointerCaptureHelper.CapturePointer(hudScene,e.pointerId);
                if(SpatialMode&&BeginSpatialScene(e.pointerId,buildRect.position+new Vector2(e.localPosition.x,e.localPosition.y))){e.StopPropagation();return;}
                dragging=true;moved=false;restartConfirm=false;startPointer=lastPointer=new Vector2(e.localPosition.x,e.localPosition.y);
                e.StopPropagation();
            });
            hudScene.RegisterCallback<UnityEngine.UIElements.PointerMoveEvent>(e=>{
                if(hudPointer!=e.pointerId||pinching)return;
                if(SpatialMode&&spatialPointer==e.pointerId){UpdateSpatialPointer(e.pointerId,buildRect.position+new Vector2(e.localPosition.x,e.localPosition.y));e.StopPropagation();return;}
                if(!dragging)return;
                var p=new Vector2(e.localPosition.x,e.localPosition.y);var d=p-lastPointer;lastPointer=p;
                if(Vector2.Distance(p,startPointer)>9)moved=true;
                if(moved){yaw=Mathf.Repeat(yaw+d.x*.65f,360);pitch=Mathf.Clamp(pitch+d.y*.45f,15,78);}
                e.StopPropagation();
            });
            hudScene.RegisterCallback<PointerUpEvent>(e=>{
                if(hudPointer!=e.pointerId)return;
                if(SpatialMode&&spatialPointer==e.pointerId){EndSpatialPointer(e.pointerId,buildRect.position+new Vector2(e.localPosition.x,e.localPosition.y));CancelHudPointer();e.StopPropagation();return;}
                var p=new Vector2(e.localPosition.x,e.localPosition.y);
                bool tap=dragging&&!pinching&&!moved&&Vector2.Distance(p,startPointer)<=9;
                CancelHudPointer();
                p+=buildRect.position;
                if(tap&&buildRect.Contains(p)&&!BuildControls().Contains(p))PickBuildPosition(p);
                e.StopPropagation();
            });
            hudScene.RegisterCallback<PointerCaptureOutEvent>(_=>{if(spatialPointer==hudPointer)CancelSpatialPointer();hudPointer=-1;dragging=false;});
            hudScene.RegisterCallback<UnityEngine.UIElements.PointerCancelEvent>(_=>CancelHudPointer());
            hudScene.RegisterCallback<UnityEngine.UIElements.WheelEvent>(e=>{if(spatialPointer>=0){e.StopPropagation();return;}zoom=Mathf.Clamp(zoom+e.delta.y*.36f*ZoomStep,2.5f,MaxZoom);e.StopPropagation();});
            hudTools=HudRow();hudTools.style.alignItems=Align.Center;buildHud.Add(hudTools);
            hudHint=HudButton(hudTools,"Hint",ShowHint,false,44);
            HudButton(hudTools,"Reset view",ResetView,false,44);
            HudButton(hudTools,"−",()=>zoom=Mathf.Min(MaxZoom,zoom+ZoomStep),false,36);
            HudButton(hudTools,"+",()=>zoom=Mathf.Max(2.5f,zoom-ZoomStep),false,36);
            HudButton(hudTools,"Settings",()=>{settingsScroll=Vector2.zero;settingsOpen=true;CancelAllPointers();},false,36);
            foreach(var tool in hudTools.Children()){
                if(tool is UnityEngine.UIElements.Button b){
                    for(int i=b.childCount-1;i>=0;i--)if(b[i] is Label)b.RemoveAt(i);
                    b.style.paddingLeft=0;b.style.paddingRight=0;b.style.height=44;b.style.minHeight=44;
                }
            }
            hudFooter=new VisualElement();hudFooter.style.backgroundColor=new Color(.17f,.31f,.55f);MoldedSurface(hudFooter,true);hudFooter.style.borderTopWidth=1;hudFooter.style.borderTopColor=new Color(.40f,.58f,.84f);hudFooter.style.paddingLeft=12;hudFooter.style.paddingRight=12;buildHud.Add(hudFooter);
            hudInstruction=HomeLabel("",13,Color.white);hudInstruction.style.height=24;hudInstruction.style.flexShrink=0;hudInstruction.style.unityFontStyleAndWeight=FontStyle.Bold;hudFooter.Add(hudInstruction);
            hudTray=new UnityEngine.UIElements.ScrollView(UnityEngine.UIElements.ScrollViewMode.Horizontal);
            hudTray.style.height=64;hudTray.style.flexShrink=0;hudTray.contentContainer.style.flexDirection=FlexDirection.Row;
            hudTray.horizontalScrollerVisibility=UnityEngine.UIElements.ScrollerVisibility.Hidden;
            hudTray.verticalScrollerVisibility=UnityEngine.UIElements.ScrollerVisibility.Hidden;
            var trayRow=HudRow();trayRow.style.height=64;trayRow.style.flexShrink=0;hudFooter.Add(trayRow);
            HudButton(trayRow,"‹",()=>hudTray.scrollOffset+=new Vector2(-160,0),false,36);
            hudTray.style.flexGrow=1;hudTray.style.flexBasis=0;hudTray.style.minWidth=0;trayRow.Add(hudTray);
            HudButton(trayRow,"›",()=>hudTray.scrollOffset+=new Vector2(160,0),false,36);
            hudActions=HudRow();hudActions.style.marginTop=2;hudActions.style.height=38;hudActions.style.flexShrink=0;hudFooter.Add(hudActions);
            hudUndo=HudButton(hudActions,"Undo",Undo);hudRedo=HudButton(hudActions,"Redo",Redo);
            hudRotate=HudButton(hudActions,"Rotate",Rotate);
            hudTilt=HudButton(hudActions,"Tilt",()=>RotateSpatial(true));
            hudRemove=HudButton(hudActions,"Remove",()=>{if(removeMode){removeMode=false;removeIndex=-1;RestoreMaterials();}else Remove();});
            foreach(var action in hudActions.Children()){action.style.height=36;action.style.minHeight=36;}
            hudConfirmRow=HudRow();hudConfirmRow.style.marginTop=2;hudConfirmRow.style.height=44;hudConfirmRow.style.flexShrink=0;hudFooter.Add(hudConfirmRow);
            hudCancel=HudButton(hudConfirmRow,"Restart",CancelOrRestart,false,100);
            hudConnect=HudButton(hudConfirmRow,"Connect brick",()=>{if(SpatialMode)ConfirmSpatialAction();else if(removeIndex>=0)Remove();else Place();},true);
            hudCompletion=new VisualElement();hudCompletion.style.flexShrink=0;hudCompletion.style.alignSelf=Align.Center;hudCompletion.style.paddingLeft=10;hudCompletion.style.paddingRight=10;hudFooter.Add(hudCompletion);
            victoryHeading=HudRow();victoryHeading.style.height=56;victoryHeading.style.flexShrink=0;victoryHeading.style.alignItems=Align.Center;victoryHeading.style.justifyContent=Justify.Center;hudCompletion.Add(victoryHeading);
            var medal=new UnityEngine.UIElements.Image{image=VictoryMedal(),scaleMode=ScaleMode.ScaleToFit};medal.style.width=52;medal.style.height=52;medal.style.flexShrink=0;medal.style.marginRight=8;medal.pickingMode=PickingMode.Ignore;victoryHeading.Add(medal);
            var victoryWords=new VisualElement();victoryWords.style.flexGrow=1;victoryWords.style.minWidth=0;victoryHeading.Add(victoryWords);
            hudCompleteTitle=HomeLabel("Level complete!",25,new Color(1f,.92f,.53f),true);hudCompleteTitle.style.height=31;hudCompleteTitle.style.flexShrink=0;hudCompleteTitle.style.unityTextAlign=TextAnchor.MiddleLeft;victoryWords.Add(hudCompleteTitle);
            victoryCaption=HomeLabel("",13,new Color(.86f,.94f,1f));victoryCaption.style.height=21;victoryCaption.style.unityTextAlign=TextAnchor.MiddleLeft;victoryWords.Add(victoryCaption);
            hudNext=HudButton(hudCompletion,"Next level",()=>{if(level+1<levels.Length){LoadLevel(level+1);EnterBuild();}else OpenLibrary(true);},true);hudNext.style.marginTop=5;hudNext.style.marginBottom=5;hudNext.style.height=48;hudNext.style.minHeight=48;hudNext.style.flexBasis=48;hudNext.style.fontSize=19;
            hudAdmire=HudButton(hudCompletion,"Admire your creation",EnterShowcase);hudAdmire.style.height=44;hudAdmire.style.minHeight=44;hudAdmire.style.flexBasis=44;
        }
        void CancelAllPointers()
        {
            CancelSpatialPointer();
            if(hudPointer>=0)CancelHudPointer();
            if(goalPointer>=0)CancelGoalPointer();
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
            if(completed||BuildControls().Contains(p))return;
            if(SpatialMode){TapSpatial(p);return;}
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
            restartConfirm=false;CancelEffects();if(SpatialMode)spatialBuild.Reset();else game.Reset();completed=false;Persist();Rebuild();OpenGoal(true);
        }
        void RebuildHudTray()
        {
            hudTray.Clear();hudParts.Clear();hudLevelIndex=level;
            foreach(var part in trayParts){
                var p=part;var b=HomeButton("",()=>Select(p));b.style.width=78;b.style.height=60;b.style.minHeight=60;b.style.flexShrink=0;b.style.marginRight=6;b.style.marginBottom=0;
                var art=new UnityEngine.UIElements.Image();art.image=thumbnails[p];art.scaleMode=ScaleMode.ScaleToFit;art.style.width=48;art.style.height=40;art.style.position=Position.Absolute;art.style.left=5;art.style.top=2;art.pickingMode=PickingMode.Ignore;b.Add(art);
                var count=HomeLabel("",12,Color.white,true);HudPosition(count,48,5,24,22);count.style.backgroundColor=new Color(.10f,.22f,.43f);RoundElement(count,10);b.Add(count);
                var size=HomeLabel($"{p.Width}×{p.Depth}",12,Color.white);HudPosition(size,0,41,78,15);b.Add(size);
                hudTray.Add(b);hudParts[p]=(b,count,art);if(SpatialMode)RegisterSpatialTray(b,p);
            }
            hudTray.scrollOffset=Vector2.zero;
        }
        void UpdateRetainedHud(float w,float h)
        {
            if(retainedHomeFailed||retainedHudFailed)return;
            if(homeOpen||libraryOpen||settingsOpen||helpOpen||showcase||viewingGoal){if(buildHud!=null)buildHud.style.display=DisplayStyle.None;if(spatialPointer>=0)CancelSpatialPointer();if(hudPointer>=0)CancelHudPointer();return;}
            try{
                if(homeDocument==null)CreateRetainedHome();
                homeSafe.style.display=DisplayStyle.None;homePanel.scale=uiScale;
                if(buildHud==null)CreateRetainedHud();
                buildHud.style.display=DisplayStyle.Flex;HudPosition(buildHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
                HudPosition(hudHeader,0,0,w,76);HudPosition(hudScene,buildRect.x,buildRect.y,buildRect.width,buildRect.height);
                HudPosition(hudTools,12,84,216,44);float footerHeight=completed?166:178;HudPosition(hudFooter,0,h-footerHeight,w,footerHeight);
                hudLevel.text=StagedLevel?("LEVEL "+(level+1)+" · "+StageCaption().ToUpperInvariant()):"LEVEL "+(level+1);hudName.text=game.Puzzle.Name;
                hudCount.text=StagedLevel&&!completed?$"{BuildCount} / {TargetCount} · {StageProgress()}":$"{BuildCount} / {TargetCount}";
                hudProgressFill.style.width=UnityEngine.UIElements.Length.Percent(100f*BuildCount/TargetCount);
                hudInstruction.text=SpatialMode&&!completed?restartConfirm?"Tap Restart? again to clear this level":message:completed?"Beautiful work!":restartConfirm?"Tap Restart? again to clear this level":removeIndex>=0?"Return selected brick to tray?":HasPreview?"Ready to connect":removeMode?"Tap a brick to remove":RemainingPart(selected)>0&&candidates.Length==0?"Rotate or choose another brick":message;
                hudInstruction.style.color=HasPreview?new Color(.82f,1f,.59f):removeMode||restartConfirm?new Color(1f,.82f,.62f):Color.white;
                hudHint.SetEnabled(!completed);
                hudTray.parent.style.display=completed?DisplayStyle.None:DisplayStyle.Flex;hudActions.style.display=completed?DisplayStyle.None:DisplayStyle.Flex;hudConfirmRow.style.display=completed?DisplayStyle.None:DisplayStyle.Flex;
                hudCompletion.style.display=completed?DisplayStyle.Flex:DisplayStyle.None;hudCompletion.style.width=Mathf.Min(w-24,440);hudTools.style.display=completed?DisplayStyle.None:DisplayStyle.Flex;
                hudNext.text=level+1<levels.Length?"Next level":"Collection";
                hudInstruction.style.display=completed?DisplayStyle.None:DisplayStyle.Flex;
                if(completed){
                    victoryCaption.text=$"{BuildCount} bricks · {CompletedCount}/{levels.Length} collected";
                    float t=reducedMotion?1f:Mathf.Clamp01((Time.unscaledTime-celebrationStart)/.36f);float eased=1f-Mathf.Pow(1f-t,3f);
                    victoryHeading.style.opacity=Mathf.Lerp(.65f,1f,eased);victoryHeading.style.scale=new UnityEngine.UIElements.Scale(new Vector3(Mathf.Lerp(.94f,1f,eased),Mathf.Lerp(.90f,1f,eased),1f));
                    hudNext.style.opacity=Mathf.Lerp(.65f,1f,eased);hudAdmire.style.opacity=Mathf.Lerp(.65f,1f,eased);return;
                }
                if(hudLevelIndex!=level)RebuildHudTray();
                foreach(var pair in hudParts){
                    var p=pair.Key;var item=pair.Value;int count=RemainingPart(p);
                    item.button.SetEnabled(count>0);item.button.style.display=count>0?DisplayStyle.Flex:DisplayStyle.None;item.button.style.opacity=1f;item.count.text="×"+count;
                    item.image.style.opacity=count>0?1f:.35f;
                    item.image.image=SpatialMode?SpatialThumbnail(p):thumbnails[p];
                    bool chosen=p.Equals(selected);item.button.style.backgroundColor=chosen?new Color(.24f,.48f,.68f):new Color(.24f,.39f,.65f);
                    item.button.style.borderTopColor=chosen?new Color(.69f,.98f,.42f):new Color(1,1,1,.28f);item.button.style.borderTopWidth=chosen?3:1;item.button.style.borderLeftColor=chosen?new Color(.69f,.98f,.42f):new Color(1,1,1,.13f);item.button.style.borderRightColor=chosen?new Color(.69f,.98f,.42f):new Color(0,0,0,.19f);
                }
                if(spatialPointer<0&&trayReveal&&hudParts.TryGetValue(selected,out var selectedItem)){hudTray.ScrollTo(selectedItem.button);trayReveal=false;}
                hudUndo.SetEnabled(BuildCanUndo);hudRedo.SetEnabled(BuildCanRedo);hudUndo.style.opacity=BuildCanUndo?1f:.4f;hudRedo.style.opacity=BuildCanRedo?1f:.4f;
                hudRotate.SetEnabled(CanRotatePart&&spatialPointer<0);hudRotate.style.opacity=CanRotatePart?1f:.4f;
                hudTilt.style.display=SpatialMode?DisplayStyle.Flex:DisplayStyle.None;hudTilt.SetEnabled(SpatialMode&&CanRotatePart&&spatialPointer<0);
                hudRemove.SetEnabled(BuildCount>0);hudRemove.text=removeMode?"Exit remove":"Remove";hudRemove.style.backgroundColor=removeMode?new Color(.67f,.31f,.25f):new Color(.24f,.39f,.65f);
                hudCancel.SetEnabled(removeMode||HasPreview||BuildCount>0);hudCancel.text=removeMode||HasPreview?"Cancel":restartConfirm?"Restart?":"Restart";
                hudCancel.style.backgroundColor=restartConfirm?new Color(.76f,.33f,.25f):new Color(.24f,.39f,.65f);
                bool canConfirm=removeIndex>=0||HasPreview||(SpatialMode&&!removeMode);
                hudConnect.SetEnabled(canConfirm&&spatialPointer<0);hudConnect.text=removeIndex>=0?"Confirm removal":HasPreview?"Connect brick":SpatialMode?(spatialOrbitMode?"Move bricks":"Orbit view"):"Tap a connection";hudConnect.style.opacity=canConfirm?1f:.55f;
                hudConnect.style.backgroundColor=removeIndex>=0?new Color(.96f,.48f,.30f):HasPreview?new Color(.43f,.89f,.37f):new Color(.24f,.39f,.65f);
                hudConnect.style.color=HasPreview||removeIndex>=0?new Color(.08f,.20f,.16f):Color.white;
                hudConnect.style.borderBottomColor=removeIndex>=0?new Color(.60f,.23f,.13f):HasPreview?new Color(.18f,.53f,.20f):new Color(.10f,.22f,.43f);
            }catch(Exception error){retainedHudFailed=true;CancelSpatialPointer();CancelHudPointer();if(buildHud!=null)buildHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained HUD unavailable; using legacy build. "+error.Message);}
        }
        void CreateRetainedGoal()
        {
            goalHud=new VisualElement();goalHud.pickingMode=PickingMode.Ignore;goalHud.style.position=Position.Absolute;
            homeDocument.rootVisualElement.Add(goalHud);
            var dark=new Color(.12f,.20f,.38f);
            goalHeader=new VisualElement();goalHeader.style.backgroundColor=dark;MoldedSurface(goalHeader,true);goalHeader.style.alignItems=Align.Center;goalHud.Add(goalHeader);
            goalHeaderContent=new VisualElement();goalHeaderContent.style.flexShrink=0;goalHeader.Add(goalHeaderContent);
            goalSubtitle=HomeLabel("",13,new Color(.75f,.84f,.91f));goalSubtitle.style.height=30;goalHeaderContent.Add(goalSubtitle);
            goalTitle=HomeLabel("",27,Color.white,true);goalTitle.style.height=44;goalHeaderContent.Add(goalTitle);
            goalScene=new VisualElement();goalHud.Add(goalScene);
            goalScene.RegisterCallback<PointerDownEvent>(e=>{
                if(!RetainedGoalActive||pinching||e.button!=0||goalPointer>=0)return;
                goalOrbit=false;goalPointer=e.pointerId;PointerCaptureHelper.CapturePointer(goalScene,e.pointerId);
                dragging=true;lastPointer=new Vector2(e.localPosition.x,e.localPosition.y);e.StopPropagation();
            });
            goalScene.RegisterCallback<UnityEngine.UIElements.PointerMoveEvent>(e=>{
                if(goalPointer!=e.pointerId||!dragging||pinching)return;
                var p=new Vector2(e.localPosition.x,e.localPosition.y);var d=p-lastPointer;lastPointer=p;
                yaw=Mathf.Repeat(yaw+d.x*.65f,360);pitch=Mathf.Clamp(pitch+d.y*.45f,15,78);e.StopPropagation();
            });
            goalScene.RegisterCallback<PointerUpEvent>(e=>{if(goalPointer==e.pointerId){CancelGoalPointer();e.StopPropagation();}});
            goalScene.RegisterCallback<PointerCaptureOutEvent>(_=>{goalPointer=-1;dragging=false;});
            goalScene.RegisterCallback<UnityEngine.UIElements.PointerCancelEvent>(_=>CancelGoalPointer());
            goalScene.RegisterCallback<UnityEngine.UIElements.WheelEvent>(e=>{goalOrbit=false;zoom=Mathf.Clamp(zoom+e.delta.y*.36f*ZoomStep,2.5f,MaxZoom);e.StopPropagation();});
            goalFooter=new VisualElement();goalFooter.style.backgroundColor=new Color(.17f,.31f,.55f);MoldedSurface(goalFooter,true);goalFooter.style.alignItems=Align.Center;goalHud.Add(goalFooter);
            goalFooterContent=new VisualElement();goalFooterContent.style.flexShrink=0;goalFooterContent.style.paddingLeft=8;goalFooterContent.style.paddingRight=8;goalFooter.Add(goalFooterContent);
            goalLayers=HomeLabel("",12,new Color(.75f,.84f,.91f));goalLayers.style.height=22;goalFooterContent.Add(goalLayers);
            var row=HudRow();row.style.height=44;row.style.flexShrink=0;goalFooterContent.Add(row);
            goalPrev=HudButton(row,"Layer −",()=>StepReferenceLayer(-1));
            goalAll=HudButton(row,"All layers",()=>SetReferenceLayer(maxReferenceLayer));
            goalNext=HudButton(row,"Layer +",()=>StepReferenceLayer(1));
            goalBack=HudButton(goalFooterContent,"Start building",CloseGoal,true);goalBack.style.fontSize=18;goalBack.style.marginTop=5;goalBack.style.flexGrow=0;goalBack.style.flexBasis=44;
        }
        void CancelGoalPointer()
        {
            int pointer=goalPointer;goalPointer=-1;dragging=false;
            if(pointer>=0&&goalScene!=null&&PointerCaptureHelper.HasPointerCapture(goalScene,pointer))PointerCaptureHelper.ReleasePointer(goalScene,pointer);
        }
        void UpdateRetainedGoal(float w,float h)
        {
            if(retainedHomeFailed||retainedGoalFailed)return;
            if(!viewingGoal||homeOpen||libraryOpen||settingsOpen||helpOpen){
                if(goalHud!=null)goalHud.style.display=DisplayStyle.None;
                if(goalPointer>=0)CancelGoalPointer();return;
            }
            try{
                if(homeDocument==null)CreateRetainedHome();
                homeSafe.style.display=DisplayStyle.None;homePanel.scale=uiScale;
                if(goalHud==null)CreateRetainedGoal();
                goalHud.style.display=DisplayStyle.Flex;HudPosition(goalHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
                HudPosition(goalHeader,0,0,w,90);goalHeaderContent.style.width=Mathf.Min(480,w-24);
                HudPosition(goalScene,referenceRect.x,referenceRect.y,referenceRect.width,referenceRect.height);
                HudPosition(goalFooter,0,h-120,w,120);goalFooterContent.style.width=Mathf.Min(430,w-24);
                goalSubtitle.text=levelIntro?"YOUR NEXT CREATION":StagedLevel&&!completed?StageCaption().ToUpperInvariant():"THE FINISHED MODEL";
                goalTitle.text=game.Puzzle.Name;
                int layerIndex=Array.IndexOf(referenceLayers,referenceLayer);
                goalLayers.text=referenceLayer==maxReferenceLayer?"Full model":$"Layer {layerIndex+1} of {referenceLayers.Length}";
                goalPrev.SetEnabled(referenceLayer>referenceLayers[0]);goalAll.SetEnabled(referenceLayer<maxReferenceLayer);goalNext.SetEnabled(referenceLayer<maxReferenceLayer);
                goalBack.text=levelIntro?"Start building":"Back to build";
            }catch(Exception error){retainedGoalFailed=true;CancelGoalPointer();if(goalHud!=null)goalHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained goal unavailable; using legacy preview. "+error.Message);}
        }
        void CreateRetainedLibrary()
        {
            libraryHud=new VisualElement();libraryHud.style.position=Position.Absolute;
            libraryHud.style.backgroundColor=new Color(.12f,.20f,.38f);MoldedSurface(libraryHud,true);libraryHud.style.alignItems=Align.Center;homeDocument.rootVisualElement.Add(libraryHud);
            libraryContent=new VisualElement();libraryContent.style.flexGrow=1;libraryContent.style.minHeight=0;libraryContent.style.flexBasis=0;libraryHud.Add(libraryContent);
            var top=HudRow();top.style.height=62;top.style.flexShrink=0;top.style.alignItems=Align.Center;top.style.paddingLeft=16;top.style.paddingRight=12;libraryContent.Add(top);
            libraryTitle=HomeLabel("Choose a level",24,Color.white,true);libraryTitle.style.flexGrow=1;libraryTitle.style.flexBasis=0;libraryTitle.style.unityTextAlign=TextAnchor.MiddleLeft;top.Add(libraryTitle);
            HudButton(top,"Back",()=>libraryOpen=false,false,76);
            var tabs=HudRow();tabs.style.height=48;tabs.style.flexShrink=0;tabs.style.marginLeft=16;tabs.style.marginRight=12;libraryContent.Add(tabs);
            libraryLevelsTab=HudButton(tabs,"Levels",()=>ChangeLibraryMode(false),true);
            libraryCollectionTab=HudButton(tabs,"Collection",()=>ChangeLibraryMode(true));
            libraryProgress=HomeLabel("",13,new Color(.75f,.84f,.91f));libraryProgress.style.height=29;libraryProgress.style.flexShrink=0;libraryContent.Add(libraryProgress);
            var track=new VisualElement();track.style.height=7;track.style.flexShrink=0;track.style.marginLeft=20;track.style.marginRight=20;track.style.backgroundColor=new Color(.23f,.30f,.38f);RoundElement(track,3);libraryContent.Add(track);
            libraryFill=new VisualElement();libraryFill.style.height=7;libraryFill.style.backgroundColor=new Color(.67f,.95f,.32f);MoldedSurface(libraryFill);RoundElement(libraryFill,3);track.Add(libraryFill);
            retainedLibraryScroll=new UnityEngine.UIElements.ScrollView(UnityEngine.UIElements.ScrollViewMode.Vertical);
            retainedLibraryScroll.style.flexGrow=1;retainedLibraryScroll.style.minHeight=0;retainedLibraryScroll.style.flexBasis=0;retainedLibraryScroll.style.marginTop=10;retainedLibraryScroll.style.marginLeft=12;retainedLibraryScroll.style.marginRight=12;retainedLibraryScroll.style.marginBottom=12;
            retainedLibraryScroll.horizontalScrollerVisibility=UnityEngine.UIElements.ScrollerVisibility.Hidden;
            retainedLibraryScroll.verticalScrollerVisibility=UnityEngine.UIElements.ScrollerVisibility.Auto;
            libraryContent.Add(retainedLibraryScroll);
            libraryGrid=new VisualElement();libraryGrid.style.flexDirection=FlexDirection.Row;libraryGrid.style.justifyContent=Justify.Center;libraryGrid.style.flexWrap=UnityEngine.UIElements.Wrap.Wrap;retainedLibraryScroll.Add(libraryGrid);
        }
        void ChangeLibraryMode(bool collected)
        {
            if(collectionOnly==collected)return;
            collectionOnly=collected;libraryDirty=true;libraryScroll=Vector2.zero;
            retainedLibraryScroll.scrollOffset=Vector2.zero;
        }
        void RebuildRetainedLibrary(float w,int columns,int collected)
        {
            libraryGrid.Clear();libraryCards.Clear();
            libraryColumns=columns;libraryWidth=w;libraryUnlocked=unlocked;libraryCollected=collected;libraryMode=collectionOnly;libraryDirty=false;
            float cardWidth=Mathf.Floor((w-60)/columns)-8;
            float cardHeight=Mathf.Clamp(cardWidth+64,195,290);
            for(int i=0;i<levels.Length;i++){
                int index=i;bool done=IsCollected(i),open=i<=unlocked||done;
                if(collectionOnly&&!done)continue;
                var card=HomeButton("",()=>{if(collectionOnly)EnterCollectionPreview(index);else{LoadLevel(index);EnterBuild();}});
                card.style.width=cardWidth;card.style.height=cardHeight;card.style.minHeight=cardHeight;card.style.marginLeft=4;card.style.marginRight=4;card.style.marginBottom=10;
                card.style.paddingLeft=6;card.style.paddingRight=6;card.style.paddingTop=5;card.style.paddingBottom=6;
                card.SetEnabled(open);card.style.alignItems=Align.Stretch;card.style.justifyContent=Justify.FlexStart;card.style.backgroundColor=done?new Color(.24f,.42f,.61f):open?new Color(.25f,.43f,.73f):new Color(.17f,.28f,.48f);card.style.borderTopWidth=2;card.style.borderTopColor=done?new Color(.67f,.95f,.32f):open?new Color(.52f,.70f,.96f):new Color(.26f,.39f,.59f);card.style.borderBottomWidth=5;RoundElement(card,20);MoldedSurface(card,true);
                var status=HomeLabel(done?$"LEVEL {i+1} · COLLECTED":open?$"LEVEL {i+1}":$"LEVEL {i+1} · LOCKED",11,done?new Color(.79f,1f,.47f):new Color(.84f,.92f,1f),true);status.style.height=25;status.style.flexShrink=0;card.Add(status);
                var stage=new VisualElement();stage.style.flexGrow=1;stage.style.flexBasis=0;stage.style.minHeight=60;stage.style.marginLeft=4;stage.style.marginRight=4;stage.style.backgroundColor=open?new Color(.18f,.32f,.56f):new Color(.13f,.23f,.41f);RoundElement(stage,12);MoldedSurface(stage,true);stage.pickingMode=PickingMode.Ignore;card.Add(stage);
                var art=new UnityEngine.UIElements.Image();art.scaleMode=ScaleMode.ScaleToFit;art.style.flexGrow=1;art.style.minHeight=0;art.pickingMode=PickingMode.Ignore;stage.Add(art);
                var placeholder=HomeLabel(open?"Loading creation…":"Coming next",12,new Color(.75f,.84f,.91f));placeholder.style.position=Position.Absolute;placeholder.style.left=0;placeholder.style.right=0;placeholder.style.top=0;placeholder.style.bottom=0;stage.Add(placeholder);
                var name=HomeLabel(levels[i].Name,15,Color.white,true);name.style.height=36;name.style.flexShrink=0;name.style.whiteSpace=WhiteSpace.Normal;card.Add(name);
                var caption=HomeLabel(done?(collectionOnly?"View creation":"Open level"):open?$"{levels[i].PartCount} bricks":"Unlock in order",12,new Color(.84f,.92f,1f));caption.style.height=20;caption.style.flexShrink=0;card.Add(caption);
                libraryGrid.Add(card);libraryCards[i]=(card,art,placeholder);
            }
            if(libraryCards.Count==0){
                var empty=new VisualElement();empty.style.width=w-48;empty.style.paddingTop=24;empty.style.paddingLeft=10;empty.style.paddingRight=10;libraryGrid.Add(empty);
                var heading=HomeLabel("Your display shelf is waiting.",25,Color.white,true);heading.style.height=65;empty.Add(heading);
                var detail=HomeLabel("Finish a level to add your first creation.",15,new Color(.75f,.84f,.91f));detail.style.height=60;empty.Add(detail);
                empty.Add(HomeButton("Find a level",()=>ChangeLibraryMode(false),true));
            }
        }
        void UpdateRetainedLibrary(float w,float h)
        {
            if(retainedHomeFailed||retainedLibraryFailed)return;
            if(!libraryOpen||settingsOpen||helpOpen){if(libraryHud!=null)libraryHud.style.display=DisplayStyle.None;return;}
            try{
                if(homeDocument==null)CreateRetainedHome();
                homeSafe.style.display=DisplayStyle.None;homePanel.scale=uiScale;
                if(libraryHud==null)CreateRetainedLibrary();
                libraryHud.style.display=DisplayStyle.Flex;HudPosition(libraryHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
                float galleryWidth=Mathf.Min(w,1000);libraryContent.style.width=galleryWidth;
                int collected=CompletedCount,columns=galleryWidth<650?2:galleryWidth<900?3:4;
                bool reset=libraryDirty;
                if(reset||libraryColumns!=columns||!Mathf.Approximately(libraryWidth,galleryWidth)||libraryUnlocked!=unlocked||libraryCollected!=collected||libraryMode!=collectionOnly){
                    RebuildRetainedLibrary(galleryWidth,columns,collected);
                    if(reset)retainedLibraryScroll.scrollOffset=Vector2.zero;
                }
                libraryTitle.text=collectionOnly?"Your collection":"Choose a level";
                libraryProgress.text=$"{collected} of {levels.Length} creations collected";
                libraryFill.style.width=UnityEngine.UIElements.Length.Percent(100f*collected/levels.Length);
                libraryLevelsTab.style.backgroundColor=collectionOnly?new Color(.24f,.39f,.65f):new Color(.43f,.89f,.37f);
                libraryLevelsTab.style.color=collectionOnly?Color.white:new Color(.04f,.20f,.16f);
                libraryLevelsTab.style.borderBottomColor=collectionOnly?new Color(.07f,.12f,.19f):new Color(.18f,.53f,.20f);
                libraryCollectionTab.style.backgroundColor=collectionOnly?new Color(.43f,.89f,.37f):new Color(.24f,.39f,.65f);
                libraryCollectionTab.style.color=collectionOnly?new Color(.04f,.20f,.16f):Color.white;
                libraryCollectionTab.style.borderBottomColor=collectionOnly?new Color(.18f,.53f,.20f):new Color(.07f,.12f,.19f);
                var viewport=retainedLibraryScroll.contentViewport.worldBound;
                foreach(var pair in libraryCards){
                    int index=pair.Key;var item=pair.Value;
                    if(index>unlocked&&!IsCollected(index))continue;
                    if(modelThumbnails.TryGetValue(index,out var image)){
                        if(item.art.image!=image)item.art.image=image;
                        item.placeholder.style.display=DisplayStyle.None;
                    }else if(failedModelThumbnails.Contains(index)){item.placeholder.text="Preview unavailable";}
                    else if(pendingModelThumbnail<0&&viewport.width>0&&viewport.height>0&&item.card.worldBound.width>0&&item.card.worldBound.Overlaps(viewport))pendingModelThumbnail=index;
                }
            }catch(Exception error){
                retainedLibraryFailed=true;if(libraryHud!=null)libraryHud.style.display=DisplayStyle.None;
                Debug.LogWarning("Brickora retained gallery unavailable; using legacy gallery. "+error.Message);
            }
        }
        VisualElement CreateModal(string heading,Action close,out VisualElement content)
        {
            var root=new VisualElement();root.style.position=Position.Absolute;root.style.backgroundColor=new Color(.12f,.20f,.38f);MoldedSurface(root,true);
            homeDocument.rootVisualElement.Add(root);
            var top=HudRow();top.style.height=64;top.style.flexShrink=0;top.style.paddingLeft=20;top.style.paddingRight=12;top.style.alignItems=Align.Center;root.Add(top);
            var titleLabel=HomeLabel(heading,25,Color.white,true);titleLabel.style.flexGrow=1;titleLabel.style.flexBasis=0;titleLabel.style.unityTextAlign=TextAnchor.MiddleLeft;top.Add(titleLabel);
            HudButton(top,"Done",close,true,78);
            var scrollView=new UnityEngine.UIElements.ScrollView(UnityEngine.UIElements.ScrollViewMode.Vertical);
            scrollView.style.flexGrow=1;scrollView.style.minHeight=0;scrollView.style.flexBasis=0;scrollView.style.marginBottom=12;scrollView.horizontalScrollerVisibility=UnityEngine.UIElements.ScrollerVisibility.Hidden;
            root.Add(scrollView);content=new VisualElement();content.style.alignSelf=Align.Center;content.style.paddingTop=8;scrollView.Add(content);
            return root;
        }
        VisualElement SettingCard(VisualElement parent,string heading,string detail)
        {
            var card=new VisualElement();card.style.flexShrink=0;card.style.backgroundColor=new Color(.23f,.39f,.66f);RoundElement(card,18);MoldedSurface(card,true);
            card.style.borderBottomWidth=4;card.style.borderBottomColor=new Color(.06f,.11f,.18f);
            card.style.paddingLeft=14;card.style.paddingRight=12;card.style.paddingTop=10;card.style.paddingBottom=10;card.style.marginBottom=12;
            var label=HomeLabel(heading,17,Color.white,true);label.style.unityTextAlign=TextAnchor.MiddleLeft;label.style.minHeight=24;card.Add(label);
            if(!string.IsNullOrEmpty(detail)){var description=HomeLabel(detail,13,new Color(.75f,.84f,.91f));description.style.unityTextAlign=TextAnchor.MiddleLeft;description.style.minHeight=32;description.style.whiteSpace=WhiteSpace.Normal;description.style.flexShrink=0;card.Add(description);}
            parent.Add(card);return card;
        }
        void ToggleMotion()
        {
            reducedMotion=!reducedMotion;
            if(reducedMotion){goalOrbit=false;autoOrbit=false;SettleSnap(false);if(contactPulse!=null)contactPulse.Cancel();if(completionHalo!=null)completionHalo.Cancel();}
            SaveSettings();
        }
        void CloseSettings(){settingsOpen=false;SaveSettings();}
        void CloseHelp(){helpOpen=false;if(!homeOpen&&!completed&&PlayerPrefs.GetInt("Brickora.TutorialSeen",0)==0)tutorialStep=0;}
        UnityEngine.UIElements.Button SettingSwitch(string heading,string detail,Action toggle)
        {
            var card=SettingCard(settingsContent,heading,detail);
            card.style.flexDirection=FlexDirection.Row;card.style.alignItems=Align.Center;
            var words=new VisualElement();words.style.flexGrow=1;words.style.flexBasis=0;words.style.minWidth=0;words.style.marginRight=12;
            while(card.childCount>0){var child=card[0];child.RemoveFromHierarchy();words.Add(child);}
            card.Add(words);
            var button=HomeButton("",toggle);button.style.width=76;button.style.height=46;button.style.minHeight=46;button.style.marginBottom=0;button.style.borderBottomWidth=3;button.style.fontSize=15;
            RoundElement(button,23);card.Add(button);return button;
        }
        void ChangeVolume(float next,bool save)
        {
            volume=Mathf.Clamp01(next);
            if(volume<=0&&audioSource!=null)audioSource.Stop();
            PlayerPrefs.SetFloat("Brickora.Volume",volume);
            if(save)PlayerPrefs.Save();
        }
        void CreateRetainedSettings()
        {
            settingsHud=CreateModal("Settings",CloseSettings,out settingsContent);
            var heading=HomeLabel("SOUND & TOUCH",13,new Color(.84f,.92f,1f),true);heading.style.height=28;heading.style.flexShrink=0;settingsContent.Add(heading);
            soundToggle=SettingSwitch("Brick sounds","Hear the plastic clicks.",()=>{sound=!sound;if(!sound&&audioSource!=null)audioSource.Stop();SaveSettings();});
            var volumeCard=SettingCard(settingsContent,"Effects volume","");
            var row=HudRow();row.style.height=48;row.style.flexShrink=0;row.style.alignItems=Align.Center;volumeCard.Add(row);
            volumeDown=HudButton(row,"−",()=>ChangeVolume(volume-.1f,true),false,44);
            var meter=new VisualElement();meter.style.flexGrow=1;meter.style.flexBasis=0;meter.style.minWidth=0;meter.style.marginLeft=6;meter.style.marginRight=6;row.Add(meter);
            volumeLabel=HomeLabel("",14,Color.white,true);volumeLabel.style.height=22;meter.Add(volumeLabel);
            volumeTrack=new VisualElement();volumeTrack.style.height=12;volumeTrack.style.backgroundColor=new Color(.11f,.23f,.45f);RoundElement(volumeTrack,6);meter.Add(volumeTrack);
            volumeFill=new VisualElement();volumeFill.style.height=12;volumeFill.style.backgroundColor=new Color(.67f,.95f,.32f);RoundElement(volumeFill,6);volumeTrack.Add(volumeFill);
            volumeUp=HudButton(row,"+",()=>ChangeVolume(volume+.1f,true),false,44);
            soundTest=HudButton(volumeCard,"Play test sound",()=>Play(false));soundTest.style.marginTop=8;
            hapticToggle=SettingSwitch("Haptics","Feel each connection.",()=>{haptics=!haptics;SaveSettings();});
            var comfort=HomeLabel("COMFORT",13,new Color(.84f,.92f,1f),true);comfort.style.height=28;comfort.style.flexShrink=0;settingsContent.Add(comfort);
            motionToggle=SettingSwitch("Reduced motion","Skip decorative movement.",ToggleMotion);
        }
        static void UpdateToggle(UnityEngine.UIElements.Button b,bool enabled)
        {
            b.text=enabled?"On":"Off";
            b.style.backgroundColor=enabled?new Color(.43f,.89f,.37f):new Color(.16f,.29f,.50f);
            b.style.color=enabled?new Color(.04f,.20f,.16f):Color.white;
            b.style.borderBottomColor=enabled?new Color(.18f,.53f,.20f):new Color(.08f,.15f,.29f);
        }
        void UpdateRetainedSettings(float w,float h)
        {
            if(retainedHomeFailed||retainedSettingsFailed)return;
            if(!settingsOpen||helpOpen){if(settingsHud!=null)settingsHud.style.display=DisplayStyle.None;return;}
            try{
                if(homeDocument==null)CreateRetainedHome();
                homeSafe.style.display=DisplayStyle.None;homePanel.scale=uiScale;
                if(settingsHud==null)CreateRetainedSettings();
                settingsHud.style.display=DisplayStyle.Flex;HudPosition(settingsHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
                settingsContent.style.width=Mathf.Min(520,w-40);
                UpdateToggle(soundToggle,sound);UpdateToggle(hapticToggle,haptics);UpdateToggle(motionToggle,reducedMotion);
                volumeDown.SetEnabled(sound&&volume>.001f);volumeUp.SetEnabled(sound&&volume<.999f);volumeFill.style.width=UnityEngine.UIElements.Length.Percent(volume*100f);volumeTrack.style.opacity=sound?1f:.45f;
                volumeLabel.text=Mathf.RoundToInt(volume*100)+"%";soundTest.SetEnabled(sound&&volume>0);soundTest.style.opacity=sound&&volume>0?1f:.45f;
            }catch(Exception error){retainedSettingsFailed=true;if(settingsHud!=null)settingsHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained settings unavailable; using legacy settings. "+error.Message);}
        }
        void CreateRetainedHelp()
        {
            helpHud=CreateModal("How to build",CloseHelp,out helpContent);
            string[] names={"Study the model","Drag a brick","Find a connection","Release to connect","Keep creating"};
            string[] details={"Rotate the finished creation and tap Start building.","Drag a part from the tray. Rotate it if needed.","Move near an open connection. Red means the drop is invalid.","Release to connect. Drag an installed piece to move it. Peek opens the model.","Undo or remove mistakes. Hint shows the next brick or marks the ones that do not match. Big models are built step by step. No timer, no lives."};
            for(int i=0;i<names.Length;i++){
                var card=SettingCard(helpContent,(i+1)+".  "+names[i],details[i]);
                card.style.minHeight=80;
            }
            helpDone=HomeButton("Let's build",CloseHelp,true);helpContent.Add(helpDone);
        }
        void UpdateRetainedHelp(float w,float h)
        {
            if(retainedHomeFailed||retainedHelpFailed)return;
            if(!helpOpen){if(helpHud!=null)helpHud.style.display=DisplayStyle.None;return;}
            try{
                if(homeDocument==null)CreateRetainedHome();
                homeSafe.style.display=DisplayStyle.None;homePanel.scale=uiScale;
                if(helpHud==null)CreateRetainedHelp();
                helpHud.style.display=DisplayStyle.Flex;HudPosition(helpHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
                helpContent.style.width=Mathf.Min(560,w-40);helpDone.text=homeOpen?"Back to menu":"Let's build";
            }catch(Exception error){retainedHelpFailed=true;if(helpHud!=null)helpHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained help unavailable; using legacy help. "+error.Message);}
        }
        void StopShowcaseOrbit()
        {
            yaw=Mathf.Repeat(yaw+showcaseYaw,360);showcaseYaw=0;autoOrbit=false;
        }
        void CancelShowcasePointer()
        {
            int pointer=showcasePointer;showcasePointer=-1;dragging=false;
            if(pointer>=0&&showcaseScene!=null&&PointerCaptureHelper.HasPointerCapture(showcaseScene,pointer))PointerCaptureHelper.ReleasePointer(showcaseScene,pointer);
        }
        void ShowcaseNext()
        {
            bool wasCollection=collectionPreview;ExitShowcase();
            if(!wasCollection){if(level+1<levels.Length){LoadLevel(level+1);EnterBuild();}else OpenLibrary(true);}
        }
        void ResetShowcaseView()
        {
            autoOrbit=false;ResetView();FitShowcase(collectionPreview?levels[collectionPreviewIndex].Target:game.Bricks);
        }
        void CreateRetainedShowcase()
        {
            showcaseHud=new VisualElement();showcaseHud.style.position=Position.Absolute;showcaseHud.pickingMode=PickingMode.Ignore;
            homeDocument.rootVisualElement.Add(showcaseHud);
            var dark=new Color(.12f,.20f,.38f);
            showcaseHeader=new VisualElement();showcaseHeader.style.backgroundColor=dark;MoldedSurface(showcaseHeader,true);showcaseHeader.style.paddingLeft=12;showcaseHeader.style.paddingRight=8;showcaseHud.Add(showcaseHeader);
            showcaseSubtitle=HomeLabel("YOUR CREATION",12,new Color(1f,.91f,.53f),true);showcaseSubtitle.style.height=23;showcaseHeader.Add(showcaseSubtitle);
            showcaseTitle=HomeLabel("",24,Color.white,true);showcaseTitle.style.height=45;showcaseHeader.Add(showcaseTitle);
            showcaseScene=new VisualElement();showcaseHud.Add(showcaseScene);
            showcaseScene.RegisterCallback<PointerDownEvent>(e=>{
                if(!RetainedShowcaseActive||pinching||e.button!=0||showcasePointer>=0)return;
                StopShowcaseOrbit();showcasePointer=e.pointerId;PointerCaptureHelper.CapturePointer(showcaseScene,e.pointerId);
                dragging=true;lastPointer=new Vector2(e.localPosition.x,e.localPosition.y);e.StopPropagation();
            });
            showcaseScene.RegisterCallback<UnityEngine.UIElements.PointerMoveEvent>(e=>{
                if(showcasePointer!=e.pointerId||!dragging||pinching)return;
                var p=new Vector2(e.localPosition.x,e.localPosition.y);var d=p-lastPointer;lastPointer=p;
                yaw=Mathf.Repeat(yaw+d.x*.65f,360);pitch=Mathf.Clamp(pitch+d.y*.45f,15,78);e.StopPropagation();
            });
            showcaseScene.RegisterCallback<PointerUpEvent>(e=>{if(showcasePointer==e.pointerId){CancelShowcasePointer();e.StopPropagation();}});
            showcaseScene.RegisterCallback<PointerCaptureOutEvent>(_=>{showcasePointer=-1;dragging=false;});
            showcaseScene.RegisterCallback<UnityEngine.UIElements.PointerCancelEvent>(_=>CancelShowcasePointer());
            showcaseScene.RegisterCallback<UnityEngine.UIElements.WheelEvent>(e=>{StopShowcaseOrbit();zoom=Mathf.Clamp(zoom+e.delta.y*.36f*ZoomStep,2.5f,MaxZoom);e.StopPropagation();});
            showcaseFooter=new VisualElement();showcaseFooter.style.backgroundColor=new Color(.17f,.31f,.55f);MoldedSurface(showcaseFooter,true);showcaseFooter.style.alignItems=Align.Center;showcaseHud.Add(showcaseFooter);
            showcaseFooterContent=new VisualElement();showcaseFooterContent.style.paddingLeft=8;showcaseFooterContent.style.paddingRight=8;showcaseFooterContent.style.flexShrink=0;showcaseFooter.Add(showcaseFooterContent);
            var tools=HudRow();tools.style.marginTop=4;tools.style.height=44;tools.style.flexShrink=0;showcaseFooterContent.Add(tools);
            showcaseOrbitButton=HudButton(tools,"Pause",()=>{if(autoOrbit)StopShowcaseOrbit();else if(!reducedMotion)autoOrbit=true;});
            HudButton(tools,"Reset view",ResetShowcaseView);
            HudButton(tools,"−",()=>{StopShowcaseOrbit();zoom=Mathf.Min(MaxZoom,zoom+ZoomStep);},false,44);
            HudButton(tools,"+",()=>{StopShowcaseOrbit();zoom=Mathf.Max(2.5f,zoom-ZoomStep);},false,44);
            var actions=HudRow();actions.style.marginTop=8;actions.style.height=44;actions.style.flexShrink=0;showcaseFooterContent.Add(actions);
            HudButton(actions,"Back",ExitShowcase,false,92);
            showcaseNextButton=HudButton(actions,"Next level",ShowcaseNext,true);
        }
        void UpdateRetainedShowcase(float w,float h)
        {
            if(retainedHomeFailed||retainedShowcaseFailed)return;
            if(!showcase||homeOpen||libraryOpen||settingsOpen||helpOpen){
                if(showcaseHud!=null)showcaseHud.style.display=DisplayStyle.None;
                if(showcasePointer>=0)CancelShowcasePointer();return;
            }
            try{
                if(homeDocument==null)CreateRetainedHome();
                homeSafe.style.display=DisplayStyle.None;homePanel.scale=uiScale;
                if(showcaseHud==null)CreateRetainedShowcase();
                showcaseHud.style.display=DisplayStyle.Flex;HudPosition(showcaseHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
                HudPosition(showcaseHeader,0,0,w,78);
                HudPosition(showcaseScene,buildRect.x,buildRect.y,buildRect.width,buildRect.height);
                HudPosition(showcaseFooter,0,h-112,w,112);showcaseFooterContent.style.width=Mathf.Min(w-24,440);
                showcaseTitle.text=collectionPreview?levels[collectionPreviewIndex].Name:game.Puzzle.Name;
                showcaseSubtitle.text=collectionPreview?"FROM YOUR COLLECTION":"CREATION COMPLETE";
                showcaseOrbitButton.text=autoOrbit?"Pause":"Orbit";showcaseOrbitButton.SetEnabled(!reducedMotion);
                showcaseNextButton.text=collectionPreview||level+1>=levels.Length?"Collection":"Next level";
            }catch(Exception error){retainedShowcaseFailed=true;CancelShowcasePointer();if(showcaseHud!=null)showcaseHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained showcase unavailable; using legacy showcase. "+error.Message);}
        }
        void UpdateRetainedTransition()
        {
            int screen=helpOpen?1:settingsOpen?2:libraryOpen?3:homeOpen?4:showcase?5:viewingGoal?6:0;
            if(screen!=retainedScreen){retainedScreen=screen;retainedScreenStart=Time.unscaledTime;}
            VisualElement active=screen==1?helpHud:screen==2?settingsHud:screen==3?libraryHud:screen==4?homeSafe:screen==5?showcaseHud:screen==6?goalHud:buildHud;
            if(active==null)return;
            float t=reducedMotion?1:Mathf.Clamp01((Time.unscaledTime-retainedScreenStart)/.18f);
            active.style.opacity=screen==0||screen==5||screen==6?Mathf.Lerp(.78f,1f,t*(2-t)):1f;
        }
        void UpdateRetainedHome()
        {
            if(retainedHomeFailed)return;
            bool visible=homeOpen&&!libraryOpen&&!settingsOpen&&!helpOpen;
            if(!visible){if(homeSafe!=null)homeSafe.style.display=DisplayStyle.None;return;}
            try{
                if(homeDocument==null)CreateRetainedHome();
                homeSafe.style.display=DisplayStyle.Flex;
                if(retainedHomeArea!=safeArea||!Mathf.Approximately(retainedHomeScale,uiScale)){
                    retainedHomeArea=safeArea;retainedHomeScale=uiScale;homePanel.scale=uiScale;
                    float w=safeArea.width/uiScale,h=safeArea.height/uiScale;
                    homeSafe.style.left=uiOrigin.x/uiScale;homeSafe.style.top=uiOrigin.y/uiScale;homeSafe.style.width=w;homeSafe.style.height=h;
                    bool wide=w>=650;
                    homeContent.style.width=Mathf.Min(wide?820:400,w-44);
                    homeWideRow.style.flexDirection=wide?FlexDirection.Row:FlexDirection.Column;
                    homeHero.style.width=wide?new UnityEngine.UIElements.Length(Mathf.Min(420,(w-70)*.52f)):UnityEngine.UIElements.Length.Percent(100);
                    homeHero.style.height=wide?Mathf.Clamp(h-160,260,420):Mathf.Clamp(h-365,235,390);
                    homeHero.style.marginRight=wide?22:0;homeHero.style.marginBottom=wide?0:16;
                    homeActions.style.width=wide?new UnityEngine.UIElements.Length(Mathf.Min(355,(w-70)*.44f)):UnityEngine.UIElements.Length.Percent(100);
                }
                int collected=CompletedCount,bricks=BuildCount;
                if(retainedHomeLevel!=level||retainedHomeBricks!=bricks||retainedHomeCollected!=collected||retainedHomeComplete!=completed){
                    retainedHomeLevel=level;retainedHomeBricks=bricks;retainedHomeCollected=collected;retainedHomeComplete=completed;
                    homeModelName.text=game.Puzzle.Name;
                    homeLevelTag.text=$"LEVEL {level+1}";homeProgress.text=$"{bricks} / {TargetCount} bricks";
                    homeProgressBar.style.width=UnityEngine.UIElements.Length.Percent(100f*bricks/TargetCount);
                    homePlay.text=completed?"View creation":bricks==0?"Play":"Continue";
                    homeCollection.text=$"{collected} of {levels.Length} creations collected";
                }
                if(modelThumbnails.TryGetValue(level,out var image)){if(homeImage.image!=image)homeImage.image=image;}
                else{homeImage.image=null;if(!failedModelThumbnails.Contains(level)&&pendingModelThumbnail<0)pendingModelThumbnail=level;}
            }catch(Exception error){
                retainedHomeFailed=true;if(homeDocument!=null)homeDocument.gameObject.SetActive(false);
                Debug.LogWarning("Brickora retained menu unavailable; using legacy menu. "+error.Message);
            }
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
            GUI.Label(new Rect(x+12,top+hero-30,width-24,22),$"Level {level+1}   •   {BuildCount}/{TargetCount} bricks",smallNote);
            float actions=top+hero+14;
            if(Btn(new Rect(x,actions,width,62),completed?"View creation":BuildCount==0?"Play":"Continue",true,primary))EnterBuild();
            if(Btn(new Rect(x,actions+74,(width-12)*.5f,58),"Levels",true,secondary))OpenLibrary(false);
            if(Btn(new Rect(x+(width+12)*.5f,actions+74,(width-12)*.5f,58),$"Collection {CompletedCount}/{levels.Length}",true,secondary))OpenLibrary(true);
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
            if(index<0||index>=levels.Length||!IsCollected(index))return;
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
            zoom=Mathf.Clamp(Mathf.Sqrt(width*width+depth*depth+height*height)*.62f,2.5f,MaxZoom);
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
            if(Btn(new Rect(w-110,12,44,40),"+")){zoom=Mathf.Max(2.5f,zoom-ZoomStep);autoOrbit=false;}
            if(Btn(new Rect(w-60,12,44,40),"-")){zoom=Mathf.Min(MaxZoom,zoom+ZoomStep);autoOrbit=false;}
            if(Btn(new Rect(9+2*width,h-51,width-4,41),"Reset view")){ResetView();FitShowcase(collectionPreview?levels[collectionPreviewIndex].Target:game.Bricks);}
            if(Btn(new Rect(9+3*width,h-51,width-4,41),collectionPreview?"Collection":level+1<levels.Length?"Next level":"Collection",true,primary)){
                bool wasCollection=collectionPreview;ExitShowcase();if(!wasCollection){if(level+1<levels.Length){LoadLevel(level+1);EnterBuild();}else OpenLibrary(true);}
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
            settingsScroll=GUI.BeginScrollView(new Rect(x,70,width,h-82),settingsScroll,new Rect(0,0,width-18,474));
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
            GUI.Label(new Rect(6,438,cw-12,28),"Your pace. Your creations.",mutedNote);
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
            if(Btn(new Rect(24+tabWidth,59,tabWidth,45),"Collection",true,collectionOnly?primary:secondary)){collectionOnly=true;libraryScroll=Vector2.zero;}
            GUI.Label(new Rect(16,110,w-32,24),$"{CompletedCount} of {levels.Length} creations collected",mutedNote);
            GUI.DrawTexture(new Rect(20,137,w-40,5),trackTex);
            GUI.DrawTexture(new Rect(20,137,(w-40)*CompletedCount/(float)levels.Length,5),progressTex);
            var indices=Enumerable.Range(0,levels.Length).Where(i=>!collectionOnly||IsCollected(i)).ToArray();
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
            if(homeDocument!=null){homeDocument.gameObject.SetActive(false);Destroy(homeDocument.gameObject);}
            if(homePanel!=null)Destroy(homePanel);
            if(homeBackdrop!=null)Destroy(homeBackdrop);
            if(plasticShade!=null)Destroy(plasticShade);if(cardShade!=null)Destroy(cardShade);
            if(connectionDot!=null)Destroy(connectionDot);if(connectionSelected!=null)Destroy(connectionSelected);if(victoryMedal!=null)Destroy(victoryMedal);
            foreach(var icon in controlIcons.Values)if(icon!=null)Destroy(icon);
            controlIcons.Clear();
            if(studioReflection!=null){if(RenderSettings.customReflectionTexture==studioReflection)RenderSettings.customReflectionTexture=null;Destroy(studioReflection);}
            foreach(var m in materials.Values)if(m!=null)Destroy(m);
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
