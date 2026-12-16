using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Brickora.Core;

namespace Brickora
{
    public sealed class BrickoraGame : MonoBehaviour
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
        Camera referenceCamera, buildCamera;
        Transform referenceRoot, buildRoot;
        GameObject ghost;
        Material boardMaterial, studMaterial, ghostMaterial;
        Assembly game;
        Part selected;
        Brick? preview;
        Brick[] candidates=Array.Empty<Brick>();
        int level, turn;
        Puzzle[] levels;
        float yaw=42, pitch=36, zoom=5.2f, volume=.65f;
        AudioSource audioSource;
        AudioClip[] clicks, heavyClicks, plateClicks;
        AudioClip uiClick;
        int previousClick=-1;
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
        GUIStyle secondary, primary, leftNote, smallNote, brandTitle, mutedNote;
        Texture2D cardTex;
        int lastScreen=-1;
        float screenChangedAt;
        bool restartConfirm;
        Vector2 libraryScroll;
        AudioClip victory;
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
            referenceCamera=MakeCamera("Reference camera",0);
            buildCamera=MakeCamera("Build camera",1);
            buildCamera.gameObject.AddComponent<AudioListener>();
            boardMaterial=MakeMaterial(new Color(.78f,.82f,.87f),.32f);
            studMaterial=MakeMaterial(new Color(.85f,.88f,.92f),.36f);
            ghostMaterial=MakeMaterial(new Color(.25f,.72f,1f,.38f),.38f);
            ghostMaterial.SetFloat("_Mode",3);
            ghostMaterial.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
            ghostMaterial.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            ghostMaterial.SetInt("_ZWrite",0);
            ghostMaterial.DisableKeyword("_ALPHATEST_ON"); ghostMaterial.EnableKeyword("_ALPHABLEND_ON");
            ghostMaterial.renderQueue=3000;
            foreach(Ink ink in Enum.GetValues(typeof(Ink))) materials[ink]=MakeMaterial(Colour(ink),.54f);
            removalMaterial=MakeMaterial(new Color(.98f,.48f,.19f),.48f);
            CreateBoard(ReferenceOrigin); CreateBoard(Vector3.zero);
            thumbnailCamera=MakeCamera("Part preview camera",-1);thumbnailCamera.enabled=false;thumbnailCamera.cullingMask=1<<10;
            thumbnailCamera.backgroundColor=new Color(0,0,0,0);thumbnailCamera.allowHDR=false;thumbnailCamera.orthographicSize=2.4f;
            referenceRoot=new GameObject("Reference model").transform; referenceRoot.position=ReferenceOrigin;referenceRoot.gameObject.layer=8;
            buildRoot=new GameObject("Player model").transform;buildRoot.gameObject.layer=9;
            audioSource=gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake=false;
            clicks=Enumerable.Range(0,6).Select(i=>MakeClick(i,0)).ToArray();
            heavyClicks=Enumerable.Range(0,6).Select(i=>MakeClick(i,1)).ToArray();
            plateClicks=Enumerable.Range(0,6).Select(i=>MakeClick(i,2)).ToArray();
            uiClick=MakeClick(0,3);
            victory=MakeVictory();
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
            var board=new GameObject("Build surface"); board.transform.position=origin;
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
            var key=new Vector3Int(b.W,b.D,b.Part.Height);
            if(!brickMeshes.TryGetValue(key,out var mesh)){mesh=BrickGeometry.Create(b.W,b.D,b.Part.Height);brickMeshes.Add(key,mesh);}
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
                foreach(var b in model)MakeBrick(b,stage.transform);
                float minX=model.Min(b=>b.X),maxX=model.Max(b=>b.X+b.W),minZ=model.Min(b=>b.Z),maxZ=model.Max(b=>b.Z+b.D),height=model.Max(b=>b.Top)*LayerHeight;
                var center=stage.transform.position+new Vector3((minX+maxX)*.5f,height*.5f,(minZ+maxZ)*.5f);
                thumbnailCamera.transform.position=center+Quaternion.Euler(30,35,0)*new Vector3(0,0,-14);
                thumbnailCamera.transform.LookAt(center);
                thumbnailCamera.orthographicSize=Mathf.Max(1.2f,Mathf.Sqrt(Mathf.Pow(maxX-minX,2)+Mathf.Pow(maxZ-minZ,2)+height*height)*.62f);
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
            StopAllCoroutines();if(audioSource!=null)audioSource.Stop();
            dragging=false;pinching=false;previousPinch=0;restartConfirm=false;
            level=Mathf.Clamp(index,0,levels.Length-1);game=new Assembly(levels[level]);
            foreach(Transform t in referenceRoot){t.gameObject.SetActive(false);Destroy(t.gameObject);}
            referenceViews.Clear();
            foreach(var b in game.Puzzle.Target)referenceViews.Add((b,MakeBrick(b,referenceRoot)));
            modelCenterHeight=Mathf.Max(1.2f,game.Puzzle.Target.Max(b=>b.Top)*LayerHeight*.5f);
            referenceLayers=game.Puzzle.Target.Select(b=>b.Y).Distinct().OrderBy(y=>y).ToArray();
            maxReferenceLayer=referenceLayers[referenceLayers.Length-1];referenceLayer=maxReferenceLayer;
            showcase=false;autoOrbit=false;showcaseYaw=0;helpOpen=false;celebrationStart=-10;
            selected=game.Parts.First();turn=0;scroll=Vector2.zero;libraryOpen=false;settingsOpen=false;removeMode=false;removeIndex=-1;
            trayParts=game.Parts.ToArray();
            foreach(var p in trayParts)Thumbnail(p);
            string raw=PlayerPrefs.GetString(SaveKey(level),"1|");
            bool restored=AssemblySave.TryDecode(raw,game.Puzzle,out var saved)&&game.TryRestore(saved);
            completed=game.Complete;
            message=!restored?"Invalid save ignored. Start a new build.":completed?"Model complete.":game.Bricks.Count>0?"Welcome back! Continue your build.":"Choose a brick, then tap a connection.";
            Persist();Rebuild();
        }
        void ShowHint()
        {
            if(completed)return;
            if(!AssemblyHint.TryNext(game,out var next)){message="Compare your build with the reference. Undo or remove a mismatched brick.";return;}
            Select(next.Part);turn=next.Turn;RefreshCandidates();Preview(next);
            message="Hint: this brick fits the model. Tap Place to connect.";
        }
        void SetReferenceLayer(int layer)
        {
            referenceLayer=Mathf.Clamp(layer,referenceLayers[0],maxReferenceLayer);
            foreach(var item in referenceViews)item.view.SetActive(item.brick.Y<=referenceLayer);
        }
        void StepReferenceLayer(int delta)
        {
            int index=Array.IndexOf(referenceLayers,referenceLayer);
            SetReferenceLayer(referenceLayers[Mathf.Clamp(index+delta,0,referenceLayers.Length-1)]);
        }
        void ResetView(){yaw=42;pitch=36;zoom=5.2f;showcaseYaw=0;}
        void Persist()
        {
            restartConfirm=false;
            PlayerPrefs.SetString(SaveKey(level),AssemblySave.Encode(game.Bricks));
            PlayerPrefs.SetInt("Brickora.ActiveLevel",level);
            PlayerPrefs.SetString("Brickora.ActiveLevelName.v1",levels[level].Name);
            if(game.Complete){
                PlayerPrefs.SetInt(CollectionKey(level),1);
                unlocked=Mathf.Max(unlocked,Mathf.Min(level+1,levels.Length-1));
            }
            PlayerPrefs.SetInt("Brickora.Unlocked",unlocked);
            PlayerPrefs.SetString("Brickora.UnlockedName.v1",levels[unlocked].Name);
            PlayerPrefs.Save();
        }
        void Rebuild()
        {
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
        void ClearPreview(){restartConfirm=false;preview=null;if(ghost!=null){ghost.SetActive(false);Destroy(ghost);}ghost=null;}
        void RefreshCandidates()
        {
            if(game.Remaining(selected)==0){var next=game.Parts.Where(p=>game.Remaining(p)>0).ToArray();if(next.Length>0){selected=next[0];turn=0;}}
            candidates=game.Candidates(selected,turn).ToArray();markerCacheDirty=true;
        }
        void Select(Part p){if(game.Remaining(p)==0)return; if(tutorialStep==0)tutorialStep=1;Play(false);selected=p;turn=0;removeMode=false;removeIndex=-1;RestoreMaterials();ClearPreview();RefreshCandidates();message="Tap a connection to preview your brick.";}
        void Rotate(){removeMode=false;removeIndex=-1;RestoreMaterials();turn=(turn+1)%2;ClearPreview();RefreshCandidates();Play(false);}
        void Preview(Brick b){if(tutorialStep>=0)tutorialStep=2;ClearPreview();preview=b;ghost=MakeBrick(b,buildRoot,true);message="Preview ready. Tap Place to connect.";Play(false);}
        void Place()
        {
            if(!preview.HasValue)return;
            var b=preview.Value;
            if(!game.Place(b)){ClearPreview();RefreshCandidates();message="That connection is no longer available. Choose another.";return;}
            if(tutorialStep>=0){tutorialStep=-1;PlayerPrefs.SetInt("Brickora.TutorialSeen",1);}
            Rebuild();var placedObject=placed[placed.Count-1];StartCoroutine(Snap(placedObject.transform,b.Part));
            completed=game.Complete;Persist();
            if(completed){
                StartCoroutine(CompletionSound());
                celebrationStart=Time.unscaledTime;message="Beautiful work! Model complete.";
            }else message=game.Bricks.Count==game.Puzzle.Target.Count?"Not quite the same. Undo or remove a brick.":"Choose the next brick.";
        }
        System.Collections.IEnumerator Snap(Transform t,Part part)
        {
            Vector3 end=t.localPosition;float time=0;
            if(reducedMotion){Play(true,part);yield break;}
            while(t!=null&&t.gameObject.activeInHierarchy&&time<.13f){time+=Time.unscaledDeltaTime;float a=Mathf.Clamp01(time/.13f);t.localPosition=end+Vector3.up*(.23f*(1-a)*(1-a));yield return null;}
            if(t!=null&&t.gameObject.activeInHierarchy){t.localPosition=end;Play(true,part);}
        }
        System.Collections.IEnumerator CompletionSound()
        {
            yield return new WaitForSecondsRealtime(.16f);
            if(completed&&sound)audioSource.PlayOneShot(victory,volume*.65f);
        }
        void Undo(){if(game.Undo()){StopAllCoroutines();completed=game.Complete;Persist();Rebuild();Play(false);message="Action undone.";}}
        void Redo(){if(game.Redo()){StopAllCoroutines();completed=game.Complete;Persist();Rebuild();Play(false);message=completed?"Model complete.":"Action restored.";}}
        void RestoreMaterials(){for(int i=0;i<placed.Count;i++)foreach(var renderer in placed[i].GetComponentsInChildren<Renderer>())renderer.sharedMaterial=materials[game.Bricks[i].Part.Ink];}
        void Remove()
        {
            if(removeIndex>=0&&game.Remove(removeIndex)){StopAllCoroutines();completed=false;Persist();Rebuild();Play(false);message="Brick returned to the tray.";return;}
            removeMode=!removeMode;removeIndex=-1;RestoreMaterials();ClearPreview();message=removeMode?"Tap the brick you want to remove.":"Choose a brick, then tap a connection.";
        }
        int PickBrick(Vector2 p)
        {
            var ray=buildCamera.ScreenPointToRay(new Vector3(uiOrigin.x+p.x*uiScale,Screen.height-uiOrigin.y-p.y*uiScale,0));int result=-1;float nearest=float.PositiveInfinity;
            for(int i=0;i<game.Bricks.Count;i++){
                var b=game.Bricks[i];var bounds=new Bounds(new Vector3(b.X+b.W*.5f,b.Y*LayerHeight+b.Part.Height*LayerHeight*.5f,b.Z+b.D*.5f),new Vector3(b.W,b.Part.Height*LayerHeight+.1f,b.D));
                if(bounds.IntersectRay(ray,out float d)&&d<nearest){nearest=d;result=i;}
            }return result;
        }
        void SelectRemoval(Vector2 p)
        {
            int i=PickBrick(p);RestoreMaterials();removeIndex=-1;
            if(!game.CanRemove(i)){message="Choose an exposed brick to remove.";return;}
            removeIndex=i;foreach(var renderer in placed[i].GetComponentsInChildren<Renderer>())renderer.sharedMaterial=removalMaterial;
            message="Tap Confirm to return this brick.";
        }
        static AudioClip MakeClick(int variation,int kind)
        {
            const int rate=44100; int length=rate/12;var data=new float[length];var random=new System.Random(917+variation+kind*100);float filtered=0;
            float frequency=kind==1?410:kind==2?1120:kind==3?1550:680;
            float decay=kind==1?85:kind==2?165:kind==3?260:125;
            for(int i=0;i<length;i++){
                float t=i/(float)rate;
                float noise=(float)(random.NextDouble()*2-1);
                filtered=.65f*filtered+.35f*noise;
                float body=Mathf.Sin(2*Mathf.PI*(frequency+variation*34)*t)*Mathf.Exp(-t*decay);
                float snap=(noise-filtered*.45f)*Mathf.Exp(-t*260);
                float tail=Mathf.Sin(2*Mathf.PI*(frequency*2.73f)*t)*Mathf.Exp(-t*(decay+50));
                float second=Mathf.Max(0,t-.009f);
                float contact=t>.009f?Mathf.Sin(2*Mathf.PI*frequency*.82f*second)*Mathf.Exp(-second*280)*.12f:0;
                float gain=kind==3?.45f:1;
                data[i]=gain*(.23f*snap+.33f*body+.12f*tail+contact)*Mathf.Min(1,i/18f)*Mathf.Clamp01((length-i)/100f);
            }
            var c=AudioClip.Create("Plastic click "+kind+" / "+variation,length,1,rate,false);c.SetData(data,0);return c;
        }
        static AudioClip MakeVictory()
        {
            const int rate=44100;var data=new float[rate];float[] frequencies={523.25f,659.25f,783.99f,1046.50f};
            for(int n=0;n<frequencies.Length;n++)for(int i=0;i<rate/2;i++){
                int index=n*rate/8+i;if(index>=data.Length)break;
                float t=i/(float)rate;float envelope=Mathf.Min(t/.016f,1)*Mathf.Exp(-t*9)*Mathf.Clamp01((.5f-t)*30);
                data[index]+=.18f*envelope*(Mathf.Sin(2*Mathf.PI*frequencies[n]*t)+.18f*Mathf.Sin(4*Mathf.PI*frequencies[n]*t));
            }
            var c=AudioClip.Create("Completion chime",data.Length,1,rate,false);c.SetData(data,0);return c;
        }
        void Play(bool snap,Part part=default)
        {
            if(sound){
                audioSource.pitch=1f;
                if(snap){
                    var bank=part.Height==1?plateClicks:part.Width*part.Depth>=6?heavyClicks:clicks;
                    int index=UnityEngine.Random.Range(0,previousClick<0?bank.Length:bank.Length-1);
                    if(index>=previousClick&&previousClick>=0)index++;
                    previousClick=index;audioSource.PlayOneShot(bank[index],volume);
                }else audioSource.PlayOneShot(uiClick,volume*.4f);
            }
            if(haptics&&snap)HapticFeedback.Snap();
        }
        void Update()
        {
            try{if(Input.GetKeyDown(KeyCode.Escape))BackNavigation();}catch(InvalidOperationException){}
            if(libraryOpen&&pendingModelThumbnail>=0){int index=pendingModelThumbnail;pendingModelThumbnail=-1;CreateModelThumbnail(index);}
            safeArea=Screen.safeArea;
            if(safeArea.width<1||safeArea.height<1)safeArea=new Rect(0,0,Screen.width,Screen.height);
            uiOrigin=new Vector2(safeArea.x,Screen.height-safeArea.yMax);
            bool portraitScreen=safeArea.width<safeArea.height;
            uiScale=Mathf.Max(.1f,Mathf.Min(safeArea.width/(portraitScreen?390f:850f),safeArea.height/(portraitScreen?700f:580f)));
            float w=safeArea.width/uiScale,h=safeArea.height/uiScale;
            bool portrait=w<h;
            if(portrait){referenceRect=new Rect(12,78,w-24,(h-278)*.34f);buildRect=new Rect(12,referenceRect.yMax+8,w-24,h-200-referenceRect.yMax-8);}
            else{float sceneHeight=h-(w<600?278:230);referenceRect=new Rect(16,78,(w-44)*.42f,sceneHeight);buildRect=new Rect(referenceRect.xMax+12,78,w-referenceRect.xMax-28,sceneHeight);}
            bool sceneVisible=!homeOpen&&!libraryOpen&&!settingsOpen&&!helpOpen;
            if(showcase&&autoOrbit&&!reducedMotion&&sceneVisible)showcaseYaw=(showcaseYaw+Time.unscaledDeltaTime*22)%360;
            referenceCamera.enabled=sceneVisible&&(!showcase||collectionPreview);buildCamera.enabled=sceneVisible&&!collectionPreview;
            if(showcase){buildRect=new Rect(16,78,w-32,h-146);if(collectionPreview)referenceRect=buildRect;}
            SetCamera(referenceCamera,referenceRect,ReferenceOrigin);SetCamera(buildCamera,buildRect,Vector3.zero);
            if(sceneVisible&&!showcase)UpdateMarkerCache();
            // Legacy touch input is optional; mouse/touch taps are also handled by IMGUI.
            try{
                if(Input.touchCount>=2&&sceneVisible){
                    var a=Input.GetTouch(0);var b=Input.GetTouch(1);float d=Vector2.Distance(a.position,b.position);
                    if(!pinching){
                        Vector2 p=TouchToUi(a.position),q=TouchToUi(b.position);
                        pinchRejected=!(buildRect.Contains(p)&&buildRect.Contains(q))&&!( !showcase&&referenceRect.Contains(p)&&referenceRect.Contains(q));
                        previousPinch=0;
                    }
                    if(!pinchRejected&&previousPinch>0&&d>1){zoom=Mathf.Clamp(zoom*previousPinch/d,2.5f,8f);autoOrbit=false;}
                    previousPinch=d;pinching=true;dragging=false;
                }else if(Input.touchCount==0||!sceneVisible){pinching=false;pinchRejected=false;previousPinch=0;}
            }catch(InvalidOperationException){}
        }
        void BackNavigation()
        {
            dragging=false;restartConfirm=false;
            if(helpOpen){helpOpen=false;return;}
            if(settingsOpen){settingsOpen=false;PlayerPrefs.Save();return;}
            if(libraryOpen){libraryOpen=false;return;}
            if(showcase){ExitShowcase();return;}
            if(homeOpen)return;
            if(preview.HasValue){ClearPreview();message="Choose another connection.";return;}
            if(removeMode){removeMode=false;removeIndex=-1;RestoreMaterials();message="Choose a brick, then tap a connection.";return;}
            homeOpen=true;
        }
        void OnApplicationPause(bool paused){if(paused)PlayerPrefs.Save();}
        Vector2 TouchToUi(Vector2 p)=>new Vector2((p.x-uiOrigin.x)/uiScale,(Screen.height-p.y-uiOrigin.y)/uiScale);
        void SetCamera(Camera c,Rect r,Vector3 origin)
        {
            c.rect=new Rect((uiOrigin.x+r.x*uiScale)/Screen.width,1-(uiOrigin.y+r.yMax*uiScale)/Screen.height,r.width*uiScale/Screen.width,r.height*uiScale/Screen.height);
            c.orthographicSize=zoom*Mathf.Max(1,1.05f/(r.width/Mathf.Max(r.height,1)));
            var center=origin+new Vector3(3,modelCenterHeight,3);
            if(showcase&&((collectionPreview&&c==referenceCamera)||(!collectionPreview&&c==buildCamera))){
                var model=collectionPreview?levels[collectionPreviewIndex].Target:game.Bricks;float x0=model.Min(b=>b.X),x1=model.Max(b=>b.X+b.W),z0=model.Min(b=>b.Z),z1=model.Max(b=>b.Z+b.D);
                center=origin+new Vector3((x0+x1)*.5f,model.Max(b=>b.Top)*LayerHeight*.5f,(z0+z1)*.5f);
            }
            c.transform.position=center+Quaternion.Euler(pitch,yaw+(showcase?showcaseYaw:0),0)*new Vector3(0,0,-13);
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
            if(!markerCacheDirty&&view==previousView&&projection==previousProjection&&previousOrigin==uiOrigin&&previousScale==uiScale&&previousBuildRect==buildRect)return;
            previousView=view;previousProjection=projection;previousOrigin=uiOrigin;previousScale=uiScale;previousBuildRect=buildRect;markerCacheDirty=false;
            visibleMarkers.Clear();
            foreach(var b in candidates){var p=Project(b);if(buildRect.Contains(p)&&VisibleCandidate(b))visibleMarkers.Add((b,p));}
        }
        void HandlePointer(Event e)
        {
            if(pinching||homeOpen||libraryOpen||settingsOpen||helpOpen)return;
            bool over=buildRect.Contains(e.mousePosition)||(!showcase&&referenceRect.Contains(e.mousePosition));
            // Leave camera/layer controls to GUI buttons rather than capturing their pointer events.
            if(!showcase&&(ReferenceControls().Contains(e.mousePosition)||BuildControls().Contains(e.mousePosition)||(completed&&buildRect.Contains(e.mousePosition)&&e.mousePosition.y>=buildRect.yMax-57)))over=false;
            if(e.type==EventType.ScrollWheel&&over){zoom=Mathf.Clamp(zoom+e.delta.y*.18f,2.5f,8f);e.Use();}
            if(e.type==EventType.MouseDown&&over&&e.button==0){restartConfirm=false;dragging=true;moved=false;startPointer=lastPointer=e.mousePosition;e.Use();}
            if(e.type==EventType.MouseDrag&&dragging){var d=e.mousePosition-lastPointer;lastPointer=e.mousePosition;
                if(Vector2.Distance(e.mousePosition,startPointer)>5)moved=true;
                if(moved){autoOrbit=false;if(showcase){yaw+=showcaseYaw;showcaseYaw=0;}yaw=Mathf.Repeat(yaw+d.x*.65f,360);pitch=Mathf.Clamp(pitch+d.y*.45f,15,78);}e.Use();}
            if(e.type==EventType.MouseUp&&dragging){dragging=false;
                if(Vector2.Distance(e.mousePosition,startPointer)>5)moved=true;
                if(!moved&&!showcase&&buildRect.Contains(e.mousePosition)&&removeMode){SelectRemoval(e.mousePosition);}
                else if(!moved&&!showcase&&buildRect.Contains(e.mousePosition)&&!completed){
                    UpdateMarkerCache();
                    var p=e.mousePosition;float best=Mathf.Clamp(28/uiScale,18,36);Brick? pick=null;
                    foreach(var candidate in visibleMarkers){float d=Vector2.Distance(p,candidate.point);if(d<best){best=d;pick=candidate.brick;}}
                    if(pick.HasValue)Preview(pick.Value);
                    else if(preview.HasValue){ClearPreview();message="Choose another connection.";}
                }e.Use();}
        }
        static Texture2D Texture(Color c,int radius=0){
            int size=radius>0?48:1;var t=new Texture2D(size,size,TextureFormat.RGBA32,false);t.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float dx=Mathf.Max(radius-x,x-(size-1-radius),0),dy=Mathf.Max(radius-y,y-(size-1-radius),0);
                var color=c;if(radius>0)color.a*=Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy));t.SetPixel(x,y,color);
            }t.Apply();return t;
        }
        void InitGui()
        {
            if(header!=null)return;
            buttonTex=Texture(new Color(.96f,.97f,.98f),10);selectedTex=Texture(new Color(.73f,.89f,.85f),10);panelTex=Texture(new Color(.075f,.115f,.16f));markerTex=Texture(new Color(.12f,.57f,.76f,.94f),16);
            cardTex=Texture(new Color(.13f,.19f,.25f),12);
            primaryTex=Texture(new Color(.09f,.42f,.38f),10);progressTex=Texture(new Color(.36f,.85f,.65f));trackTex=Texture(new Color(.23f,.30f,.38f));lightPanelTex=Texture(new Color(.16f,.24f,.31f),12);
            var dark=new Color(.12f,.20f,.30f);
            title=new GUIStyle(GUI.skin.label){fontSize=23,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};title.normal.textColor=Color.white;
            header=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};header.normal.textColor=dark;
            note=new GUIStyle(GUI.skin.label){fontSize=14,alignment=TextAnchor.MiddleCenter};note.normal.textColor=Color.white;
            button=new GUIStyle(GUI.skin.button){fontSize=14,fontStyle=FontStyle.Bold,wordWrap=true,alignment=TextAnchor.MiddleCenter};button.normal.background=buttonTex;button.normal.textColor=dark;button.hover.background=selectedTex;button.hover.textColor=dark;button.active.background=selectedTex;button.active.textColor=dark;
            button.border=new RectOffset(12,12,12,12);
            selectedButton=new GUIStyle(button);selectedButton.normal.background=selectedTex;
            primary=new GUIStyle(button);primary.normal.background=primaryTex;primary.normal.textColor=Color.white;primary.hover.background=primaryTex;primary.hover.textColor=Color.white;primary.active.background=selectedTex;primary.active.textColor=dark;
            secondary=new GUIStyle(button);secondary.normal.background=lightPanelTex;secondary.normal.textColor=Color.white;secondary.hover.background=lightPanelTex;secondary.hover.textColor=Color.white;secondary.active.background=selectedTex;secondary.active.textColor=dark;
            leftNote=new GUIStyle(note){alignment=TextAnchor.MiddleLeft,fontSize=15};
            smallNote=new GUIStyle(note){fontSize=12};
            brandTitle=new GUIStyle(title){fontSize=42,alignment=TextAnchor.MiddleCenter};
            mutedNote=new GUIStyle(note){fontSize=13,wordWrap=true};mutedNote.normal.textColor=new Color(.72f,.80f,.86f);
            marker=new GUIStyle(GUI.skin.label){fontSize=15,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};marker.normal.textColor=Color.white;marker.normal.background=markerTex;
            panel=new GUIStyle(GUI.skin.box);panel.normal.background=panelTex;
        }
        bool Btn(Rect r,string text,bool active=true,GUIStyle style=null){bool prior=GUI.enabled;GUI.enabled=active;bool hit=GUI.Button(r,text,style??button);GUI.enabled=prior;return hit;}
        Rect ReferenceControls()=>new Rect(referenceRect.x+5,referenceRect.yMax-34,Mathf.Min(referenceRect.width-10,220),30);
        Rect BuildControls()=>new Rect(buildRect.x+5,buildRect.y+24,Mathf.Min(buildRect.width-10,140),30);
        void OnGUI()
        {
            if(game==null||referenceCamera==null||safeArea.width<1)return;InitGui();GUI.matrix=Matrix4x4.TRS(new Vector3(uiOrigin.x,uiOrigin.y,0),Quaternion.identity,new Vector3(uiScale,uiScale,1));
            float w=safeArea.width/uiScale,h=safeArea.height/uiScale;
            int screen=helpOpen?1:settingsOpen?2:libraryOpen?3:homeOpen?4:showcase?5:0;
            if(screen!=lastScreen){lastScreen=screen;screenChangedAt=Time.unscaledTime;}
            if(helpOpen){DrawHelp(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(settingsOpen){DrawSettings(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(libraryOpen){DrawLibrary(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            if(homeOpen){DrawHome(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            HandlePointer(Event.current);
            if(showcase){DrawShowcase(w,h);DrawScreenFade(w,h);GUI.matrix=Matrix4x4.identity;return;}
            GUI.Box(new Rect(0,0,w,66),"",panel);if(Btn(new Rect(12,5,72,32),"Home",true,secondary)){homeOpen=true;dragging=false;}
            if(Btn(new Rect(w-266,5,56,31),"Help",true,secondary)){helpOpen=true;dragging=false;}
            if(Btn(new Rect(w-204,5,88,31),"Settings",true,secondary)){settingsOpen=true;dragging=false;}
            if(Btn(new Rect(w-110,5,98,31),"Levels"))OpenLibrary(false);
            GUI.Label(new Rect(16,34,w-32,23),$"LEVEL {level+1}   •   {game.Puzzle.Name}   •   {game.Bricks.Count}/{game.Puzzle.Target.Count} bricks",note);
            GUI.DrawTexture(new Rect(16,60,w-32,4),trackTex);
            GUI.DrawTexture(new Rect(16,60,(w-32)*game.Bricks.Count/(float)game.Puzzle.Target.Count,4),progressTex);
            GUI.Label(new Rect(referenceRect.x,referenceRect.y-3,referenceRect.width,24),"REFERENCE",header);
            GUI.Label(new Rect(buildRect.x,buildRect.y-3,buildRect.width,24),"YOUR BUILD",header);
            var layerControls=ReferenceControls();float unit=layerControls.width/3;
            if(Btn(new Rect(layerControls.x,layerControls.y,unit-2,30),"Layer -",referenceLayer>referenceLayers[0]))StepReferenceLayer(-1);
            if(Btn(new Rect(layerControls.x+unit,layerControls.y,unit-2,30),"All",referenceLayer<maxReferenceLayer))SetReferenceLayer(maxReferenceLayer);
            if(Btn(new Rect(layerControls.x+2*unit,layerControls.y,unit-2,30),"Layer +",referenceLayer<maxReferenceLayer))StepReferenceLayer(1);
            var controls=BuildControls();if(Btn(new Rect(controls.x,controls.y,controls.width*.5f-2,30),"Reset view"))ResetView();
            if(Btn(new Rect(controls.center.x,controls.y,controls.width*.5f,30),"Hint",!completed))ShowHint();
            if(!completed&&!removeMode&&Event.current.type==EventType.Repaint)foreach(var candidate in visibleMarkers){
                Vector2 p=candidate.point;bool chosen=preview.HasValue&&preview.Value.Equals(candidate.brick);
                float size=chosen?26:16;var old=GUI.color;
                if(preview.HasValue&&!chosen)GUI.color=new Color(1,1,1,.45f);
                GUI.Label(new Rect(p.x-size*.5f,p.y-size*.5f,size,size),chosen?"✓":"+",marker);GUI.color=old;
            }
            if(preview.HasValue){var p=Project(preview.Value);if(buildRect.Contains(p))GUI.Label(new Rect(Mathf.Clamp(p.x-34,buildRect.x,buildRect.xMax-68),Mathf.Max(buildRect.y,p.y-34),68,18),"PREVIEW",header);}
            bool narrow=w<600;float trayTop=h-(narrow?199:151);
            GUI.Box(new Rect(0,trayTop,w,h-trayTop),"",panel);
            string instruction=tutorialStep==0?"1 / 3   Choose a brick from the tray.":tutorialStep==1?"2 / 3   Tap a blue connection.":tutorialStep==2&&preview.HasValue?"3 / 3   Tap Place to connect.":message;
            GUI.Label(new Rect(10,trayTop+3,w-20,22),instruction,note);
            var parts=trayParts;float cell=Mathf.Clamp((w-20)/Mathf.Max(parts.Length,1),104,150);
            scroll=GUI.BeginScrollView(new Rect(10,trayTop+29,w-20,65),scroll,new Rect(0,0,Mathf.Max(w-22,parts.Length*cell),49),false,false);
            for(int i=0;i<parts.Length;i++){
                var p=parts[i];Rect r=new Rect(i*cell+2,1,cell-5,46);int remaining=game.Remaining(p);
                bool active=!completed&&remaining>0;
                if(Btn(r,"",active,p.Equals(selected)?selectedButton:button))Select(p);
                var old=GUI.color;if(!active)GUI.color=new Color(1,1,1,.4f);
                GUI.DrawTexture(new Rect(r.x+3,r.y+1,44,44),thumbnails[p],ScaleMode.ScaleToFit,true);
                GUI.Label(new Rect(r.x+45,r.y+3,r.width-46,20),$"{p.Width}×{p.Depth}",header);
                GUI.Label(new Rect(r.x+45,r.y+23,r.width-46,20),$"×{remaining}",header);GUI.color=old;
            }
            GUI.EndScrollView();
            int columns=narrow?4:8;float bw=(w-24)/columns;
            Rect ActionRect(int i)=>new Rect(8+(i%columns)*bw,h-(narrow?98:50)+(i/columns)*48,bw-3,43);
            if(Btn(ActionRect(0),"Rotate",!completed&&selected.Width!=selected.Depth&&game.Remaining(selected)>0))Rotate();
            if(Btn(ActionRect(1),"Place",preview.HasValue&&!completed,primary))Place();
            if(Btn(ActionRect(2),"Undo",game.CanUndo))Undo();
            if(Btn(ActionRect(3),"Redo",game.CanRedo))Redo();
            if(Btn(ActionRect(4),removeIndex>=0?"Confirm":removeMode?"Cancel":"Remove",game.Bricks.Count>0))Remove();
            if(Btn(ActionRect(5),"Zoom +"))zoom=Mathf.Max(2.5f,zoom-.5f);
            if(Btn(ActionRect(6),"Zoom -"))zoom=Mathf.Min(8f,zoom+.5f);
            if(Btn(ActionRect(7),preview.HasValue?"Cancel":restartConfirm?"Confirm reset":"Restart",preview.HasValue||game.Bricks.Count>0)){
                if(preview.HasValue){ClearPreview();restartConfirm=false;message="Choose another connection.";}
                else if(!restartConfirm){restartConfirm=true;message="Tap Confirm reset to restart, or choose another action.";}
                else{restartConfirm=false;StopAllCoroutines();game.Reset();completed=false;Persist();Rebuild();message="Fresh start. Undo is available.";}
            }
            if(completed){
                float actionWidth=Mathf.Min(150,(buildRect.width-24)*.5f);
                var r=new Rect(buildRect.center.x-actionWidth-3,buildRect.yMax-57,actionWidth,45);
                if(Btn(r,"View model",true,secondary))EnterShowcase();
                if(Btn(new Rect(r.xMax+6,r.y,actionWidth,r.height),level+1<levels.Length?"Next level":"Collection",true,primary)){if(level+1<levels.Length)LoadLevel(level+1);else OpenLibrary(true);}
                if(Time.unscaledTime-celebrationStart<2)GUI.Label(new Rect(buildRect.x,buildRect.y+25,buildRect.width,30),"MODEL COMPLETE!",header);
                if(!reducedMotion)DrawCelebration();
            }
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
            homeOpen=false;libraryOpen=false;dragging=false;
            helpOpen=PlayerPrefs.GetInt("Brickora.TutorialSeen",0)==0;
            tutorialStep=helpOpen?0:-1;
        }
        void OpenLibrary(bool collectedOnly)
        {
            collectionOnly=collectedOnly;libraryScroll=Vector2.zero;libraryOpen=true;dragging=false;
        }
        void DrawHome(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,h),"",panel);
            float width=Mathf.Min(460,w-40),x=(w-width)*.5f;
            float y=Mathf.Max(20,(h-460)*.5f);
            GUI.Label(new Rect(x,y-6,width,58),"BRICKORA",brandTitle);
            GUI.Label(new Rect(x,y+52,width,30),"BUILD  •  DISCOVER  •  COLLECT",mutedNote);
            GUI.DrawTexture(new Rect(x,y+94,width,100),cardTex,ScaleMode.StretchToFill,true);
            GUI.Label(new Rect(x+16,y+104,width-32,28),game.Puzzle.Name,leftNote);
            GUI.Label(new Rect(x+16,y+138,width-32,22),$"{game.Bricks.Count} / {game.Puzzle.Target.Count} bricks  •  Level {level+1}",smallNote);
            GUI.DrawTexture(new Rect(x+16,y+174,width-32,5),trackTex);
            GUI.DrawTexture(new Rect(x+16,y+174,(width-32)*game.Bricks.Count/game.Puzzle.Target.Count,5),progressTex);
            if(Btn(new Rect(x,y+210,width,58),completed?"View build":game.Bricks.Count==0?"Start building":"Continue building",true,primary))EnterBuild();
            if(Btn(new Rect(x,y+280,width,52),"Explore levels",true,secondary))OpenLibrary(false);
            if(Btn(new Rect(x,y+344,width,52),$"Collection  {CompletedCount}/{levels.Length}",true,secondary))OpenLibrary(true);
            if(Btn(new Rect(x,y+408,(width-10)*.5f,44),"Settings",true,secondary))settingsOpen=true;
            if(Btn(new Rect(x+(width+10)*.5f,y+408,(width-10)*.5f,44),"How to play",true,secondary))helpOpen=true;
        }
        void DrawHelp(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,h),"",panel);GUI.Label(new Rect(24,12,w-48,40),"How to build",title);
            float width=Mathf.Min(620,w-48),x=(w-width)*.5f;
            string[] steps={"1. Look at the reference model. Drag to rotate both views.","2. Pick a brick from the tray. Rotate if needed.","3. Tap a blue connection marker to preview the placement.","4. Tap Place to snap the brick in. Listen for the click.","5. Use Undo or Remove to fix mistakes. Hint is optional."};
            var stepStyle=new GUIStyle(leftNote){wordWrap=true};
            for(int i=0;i<steps.Length;i++)GUI.Label(new Rect(x,76+i*56,width,48),steps[i],stepStyle);
            GUI.Label(new Rect(x,365,width,30),"Build at your own pace. No timer and no lives.",note);
            if(Btn(new Rect(x,h-70,width,48),homeOpen?"Back to menu":"Let's build",true,primary)){helpOpen=false;if(!homeOpen&&!completed&&PlayerPrefs.GetInt("Brickora.TutorialSeen",0)==0)tutorialStep=0;}
        }
        void EnterCollectionPreview(int index)
        {
            if(index<0||index>=levels.Length||!IsCollected(index))return;
            collectionPreviewIndex=index;collectionPreview=true;collectionReturnHome=homeOpen;showcaseReturnZoom=zoom;
            foreach(var item in referenceViews)item.view.SetActive(false);
            foreach(var b in levels[index].Target)collectionPreviewObjects.Add(MakeBrick(b,referenceRoot));
            homeOpen=false;libraryOpen=false;showcase=true;autoOrbit=!reducedMotion;dragging=false;showcaseYaw=0;
            FitShowcase(levels[index].Target);
        }
        void EnterShowcase()
        {
            if(!game.Complete)return;
            showcaseReturnZoom=zoom;showcase=true;autoOrbit=!reducedMotion;dragging=false;showcaseYaw=0;
            FitShowcase(game.Bricks);
        }
        void FitShowcase(IEnumerable<Brick> model)
        {
            float width=model.Max(b=>b.X+b.W)-model.Min(b=>b.X),depth=model.Max(b=>b.Z+b.D)-model.Min(b=>b.Z),height=model.Max(b=>b.Top)*LayerHeight;
            zoom=Mathf.Clamp(Mathf.Sqrt(width*width+depth*depth+height*height)*.62f,2.5f,8f);
        }
        void ExitShowcase()
        {
            yaw=Mathf.Repeat(yaw+showcaseYaw,360);showcase=false;autoOrbit=false;showcaseYaw=0;zoom=showcaseReturnZoom;dragging=false;
            if(collectionPreview){
                foreach(var item in collectionPreviewObjects){item.SetActive(false);Destroy(item);}
                collectionPreviewObjects.Clear();collectionPreview=false;collectionPreviewIndex=-1;SetReferenceLayer(referenceLayer);homeOpen=collectionReturnHome;OpenLibrary(true);
            }
        }
        void DrawShowcase(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,66),"",panel);GUI.Label(new Rect(16,5,w-136,32),collectionPreview?levels[collectionPreviewIndex].Name:game.Puzzle.Name,title);
            GUI.Label(new Rect(16,36,w-136,24),"MODEL COMPLETE",leftNote);
            GUI.Box(new Rect(0,h-62,w,62),"",panel);float width=(w-30)/4;
            if(Btn(new Rect(9,h-51,width-4,41),"Back"))ExitShowcase();
            if(Btn(new Rect(9+width,h-51,width-4,41),autoOrbit?"Pause":"Orbit",!reducedMotion)){autoOrbit=!autoOrbit;}
            if(Btn(new Rect(w-110,12,44,40),"+")){zoom=Mathf.Max(2.5f,zoom-.5f);autoOrbit=false;}
            if(Btn(new Rect(w-60,12,44,40),"-")){zoom=Mathf.Min(8f,zoom+.5f);autoOrbit=false;}
            if(Btn(new Rect(9+2*width,h-51,width-4,41),"Reset view")){ResetView();FitShowcase(collectionPreview?levels[collectionPreviewIndex].Target:game.Bricks);}
            if(Btn(new Rect(9+3*width,h-51,width-4,41),collectionPreview?"Collection":level+1<levels.Length?"Next level":"Collection",true,primary)){
                bool wasCollection=collectionPreview;ExitShowcase();if(!wasCollection){if(level+1<levels.Length)LoadLevel(level+1);else OpenLibrary(true);}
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
        void DrawSettings(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,h),"",panel);GUI.Label(new Rect(24,12,w-160,40),"Sound & feedback",title);
            if(Btn(new Rect(w-122,15,100,36),"Back",true,primary)){settingsOpen=false;PlayerPrefs.Save();}
            float width=Mathf.Min(540,w-48),x=(w-width)*.5f,y=82;
            GUI.Label(new Rect(x,y,width,28),"Plastic sounds",leftNote);
            if(Btn(new Rect(x,y+32,width,44),sound?"Enabled":"Muted",true,sound?selectedButton:button)){sound=!sound;SaveSettings();}
            y+=91;GUI.Label(new Rect(x,y,width,26),"Effects volume  "+Mathf.RoundToInt(volume*100)+"%",leftNote);
            bool wasEnabled=GUI.enabled;GUI.enabled=wasEnabled&&sound;
            float value=GUI.HorizontalSlider(new Rect(x,y+34,width-110,30),volume,0,1);GUI.enabled=wasEnabled;
            if(!Mathf.Approximately(value,volume)){volume=value;PlayerPrefs.SetFloat("Brickora.Volume",volume);}
            if(Btn(new Rect(x+width-100,y+28,100,42),"Test sound",sound))Play(false);
            if(Event.current.type==EventType.MouseUp)PlayerPrefs.Save();
            y+=80;if(Btn(new Rect(x,y,width,44),haptics?"Haptic feedback: on":"Haptic feedback: off",true,haptics?selectedButton:button)){haptics=!haptics;SaveSettings();}
            y+=56;if(Btn(new Rect(x,y,width,44),reducedMotion?"Reduced motion: on":"Reduced motion: off",true,reducedMotion?selectedButton:button)){reducedMotion=!reducedMotion;SaveSettings();}
            y+=58;GUI.Label(new Rect(x,y,width,28),"No music or timers. Just you and the bricks.",smallNote);
        }
        void SaveSettings()
        {
            PlayerPrefs.SetInt("Brickora.Sound",sound?1:0);PlayerPrefs.SetFloat("Brickora.Volume",volume);PlayerPrefs.SetInt("Brickora.Haptics",haptics?1:0);PlayerPrefs.SetInt("Brickora.ReducedMotion",reducedMotion?1:0);PlayerPrefs.Save();
        }
        void DrawLibrary(float w,float h)
        {
            GUI.Box(new Rect(0,0,w,h),"",panel);
            GUI.Label(new Rect(20,8,w-180,40),collectionOnly?"Your collection":"Explore levels",title);
            if(Btn(new Rect(w-120,10,100,36),"Back"))libraryOpen=false;
            GUI.Label(new Rect(20,52,w-40,28),CompletedCount+" of "+levels.Length+" models collected",note);
            var indices=Enumerable.Range(0,levels.Length).Where(i=>!collectionOnly||IsCollected(i)).ToArray();
            if(indices.Length==0){GUI.Label(new Rect(20,110,w-40,42),"Complete a model to start your collection.",note);return;}
            int cols=w<650?2:3;float cell=(w-52)/cols;float row=172;
            var cardName=new GUIStyle(header){wordWrap=true,fontSize=14};
            libraryScroll=GUI.BeginScrollView(new Rect(16,90,w-32,h-104),libraryScroll,new Rect(0,0,w-50,Mathf.Max(h-110,Mathf.CeilToInt(indices.Length/(float)cols)*row)));
            for(int slot=0;slot<indices.Length;slot++){
                int i=indices[slot];
                bool open=i<=unlocked;bool collected=IsCollected(i);
                var box=new Rect((slot%cols)*cell+3,(slot/cols)*row+3,cell-9,row-8);
                if(Btn(box,"",open,collected?selectedButton:button)){if(collectionOnly)EnterCollectionPreview(i);else{LoadLevel(i);EnterBuild();}break;}
                var art=new Rect(box.x+6,box.y+5,box.width-12,92);
                bool visible=box.yMax>=libraryScroll.y&&box.y<=libraryScroll.y+h-104;
                if(open&&modelThumbnails.TryGetValue(i,out var image))GUI.DrawTexture(art,image,ScaleMode.ScaleToFit,true);
                else{
                    if(open&&visible&&!failedModelThumbnails.Contains(i)&&pendingModelThumbnail<0&&Event.current.type==EventType.Repaint)pendingModelThumbnail=i;
                    GUI.Label(art,!open?"Locked":failedModelThumbnails.Contains(i)?"Preview unavailable":"Loading model…",header);
                }
                GUI.Label(new Rect(box.x+4,box.y+96,box.width-8,36),levels[i].Name,cardName);
                GUI.Label(new Rect(box.x+4,box.y+139,box.width-8,20),collected?"Collected":open?$"Level {i+1}  •  {levels[i].Target.Count} bricks":$"Level {i+1}  •  Locked",header);
            }
            GUI.EndScrollView();
        }
        void OnDestroy()
        {
            if(studioReflection!=null){if(RenderSettings.customReflectionTexture==studioReflection)RenderSettings.customReflectionTexture=null;Destroy(studioReflection);}
            foreach(var m in materials.Values)if(m!=null)Destroy(m);
            foreach(var m in meshes.Values)if(m!=null)Destroy(m);
            foreach(var m in brickMeshes.Values)if(m!=null)Destroy(m);
            foreach(var t in thumbnails.Values){t.Release();Destroy(t);}
            foreach(var t in modelThumbnails.Values){t.Release();Destroy(t);}
            foreach(var m in new[]{boardMaterial,studMaterial,ghostMaterial,removalMaterial})if(m!=null)Destroy(m);
            foreach(var bank in new[]{clicks,heavyClicks,plateClicks})foreach(var c in bank??Array.Empty<AudioClip>())if(c!=null)Destroy(c);
            if(uiClick!=null)Destroy(uiClick);
            if(victory!=null)Destroy(victory);
            foreach(var t in new[]{buttonTex,selectedTex,panelTex,markerTex,primaryTex,progressTex,trackTex,lightPanelTex,cardTex})if(t!=null)Destroy(t);
        }
    }
}
