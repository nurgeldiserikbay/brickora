using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using Brickora.ParallelFeedback;

namespace Brickora
{
    public sealed partial class BrickoraGame
    {
        readonly List<GameObject> spatialBoards = new List<GameObject>();
        readonly SpatialSceneViewCache spatialViews=new SpatialSceneViewCache();
        readonly Dictionary<Part,int> spatialRemaining=new Dictionary<Part,int>();
        IReadOnlyList<SpatialPart> spatialCachedSnapshot;
        Bounds spatialTargetBounds, spatialBuildBounds;
        bool spatialCachedComplete, spatialCameraInitialized;
        Vector3 spatialCameraCenter;
        SpatialPuzzle spatialPuzzle, spatialCollectionModel;
        SpatialBuild spatialBuild;
        SpatialDragSession spatialDrag;
        SpatialDragProjection spatialProjection;
        SpatialPart spatialPending;
        SpatialPart spatialGhostPart;
        bool spatialGhostValid;
        Ink spatialGhostInk;
        VisualElement spatialCapture;
        int spatialPointer=-1, spatialOrientation, spatialPage;
        Vector2 spatialStart;
        bool spatialMoved, spatialFromTray, spatialOrbitMode;
        GameObject spatialMovingView;
        RenderTexture spatialOrientationThumbnail;
        Part spatialThumbnailPart;
        int spatialThumbnailOrientation=-1;
        Part spatialHeld;
        // Instruction-booklet guidance: alignment of the build with the
        // model, current stage, hints and misplaced parts.
        SpatialGuide spatialGuide;
        SpatialGuideState spatialGuideState;
        int[] referenceStages;
        int spatialStageSeen;
        bool spatialStageAdvanced;
        float spatialModelExtent=8f;
        const int LargeModelParts=120;
        bool largeModel;
        int trayStage=-1;
        static readonly Dictionary<string,Shape> shapeByKey=Enum.GetValues(typeof(Shape)).Cast<Shape>().ToDictionary(x=>x.ToString(),StringComparer.Ordinal);
        bool SpatialMode=>spatialPuzzle!=null;
        bool StagedLevel=>SpatialMode&&spatialPuzzle.Stages.Count>1;
        int CurrentStage=>!StagedLevel?0:completed||spatialGuideState==null?spatialPuzzle.Stages.Count-1:spatialGuideState.Stage;
        // Large figures need a wider zoom range and a farther camera.
        float MaxZoom=>Mathf.Max(8f,(collectionPreview&&spatialCollectionModel!=null?SpatialExtent(spatialCollectionModel):SpatialMode?spatialModelExtent:0f)*.75f);
        float ZoomStep=>.5f*MaxZoom/8f;
        float CameraDistance=>Mathf.Max(13f,MaxZoom*2.2f);
        readonly Dictionary<SpatialPuzzle,Bounds> spatialExtentCache=new Dictionary<SpatialPuzzle,Bounds>();
        Bounds SpatialModelBounds(SpatialPuzzle model)
        {
            if(!spatialExtentCache.TryGetValue(model,out var bounds)){bounds=SpatialBoundsOf(model.Target);spatialExtentCache[model]=bounds;}
            return bounds;
        }
        float SpatialExtent(SpatialPuzzle model)=>SpatialModelBounds(model).size.magnitude;
        bool ReferenceStageVisible(int index)=>referenceStages==null||homeOpen||levelIntro||modelIntro||peekWhole||collectionPreview||index>=referenceStages.Length||referenceStages[index]<=CurrentStage;
        int BuildCount=>SpatialMode?spatialBuild.Parts.Count:game.Bricks.Count;
        int TargetCount=>SpatialMode?spatialPuzzle.Target.Count:game.Puzzle.Target.Count;
        bool BuildComplete
        {
            get{if(!SpatialMode)return game.Complete;RefreshSpatialSnapshot();return spatialCachedComplete;}
        }
        bool BuildCanUndo=>SpatialMode?spatialBuild.CanUndo:game.CanUndo;
        bool BuildCanRedo=>SpatialMode?spatialBuild.CanRedo:game.CanRedo;
        bool HasPreview=>SpatialMode?spatialPending!=null:preview.HasValue;
        int RemainingPart(Part p)
        {
            if(!SpatialMode)return game.Remaining(p);
            RefreshSpatialSnapshot();return spatialRemaining.TryGetValue(p,out int count)?count:0;
        }
        // Parts is an immutable snapshot: recompute bounds/stock/completion
        // once per accepted edit, never once per frame or tray item.
        void RefreshSpatialSnapshot()
        {
            var snapshot=spatialBuild.Parts;
            if(ReferenceEquals(spatialCachedSnapshot,snapshot))return;
            spatialRemaining.Clear();
            foreach(var stock in spatialPuzzle.Supply)spatialRemaining.Add(new Part((Shape)Enum.Parse(typeof(Shape),stock.Key),stock.Ink),stock.Count);
            foreach(var part in snapshot){var p=VisualPart(part);spatialRemaining[p]--;}
            spatialBuildBounds=SpatialBoundsOf(snapshot);
            spatialCachedComplete=!Sandbox&&spatialPuzzle.IsComplete(spatialBuild);
            spatialCachedSnapshot=snapshot;
            if(spatialGuide!=null)
            {
                spatialGuideState=spatialGuide.Evaluate(snapshot);
                int stage=spatialCachedComplete?spatialPuzzle.Stages.Count-1:spatialGuideState.Stage;
                spatialStageAdvanced=StagedLevel&&stage>spatialStageSeen&&spatialGuideState.Aligned;
                spatialStageSeen=stage;
                ApplyReferenceVisibility();
                if(StagedLevel&&stage!=trayStage)OrderTrayForStage(stage);
                NoteStageParts(StagedLevel?stage:-1);
            }
        }
        bool CanRotatePart=>(SpatialMode||selected.Width!=selected.Depth)&&RemainingPart(selected)>0;
        string spatialLastGoodSave;
        string SpatialSaveKey=>"Brickora.Save.v2."+levels[level].Name;
        static Part VisualPart(SpatialPart p)=>new Part(shapeByKey[p.Definition.Key],p.Ink);
        static Vector3 PointVector(SpatialPoint p)=>new Vector3(p.X*.01f,p.Y*.01f,p.Z*.01f);
        static Bounds SpatialBoundsOf(IEnumerable<SpatialPart> parts)
        {
            bool first=true; Bounds result=default;
            foreach(var part in parts)foreach(var b in part.Bounds)
            {
                var lo=PointVector(b.Min);var hi=PointVector(b.Max);
                if(first){result=new Bounds((lo+hi)*.5f,hi-lo);first=false;}
                else {result.Encapsulate(lo);result.Encapsulate(hi);}
            }
            return result;
        }
        GameObject MakeSpatialBrick(SpatialPart part,Transform parent,bool translucent=false)
        {
            var view=MakeBrick(new Brick(VisualPart(part),0,0,0),parent,translucent);
            view.transform.GetChild(0).localPosition=Vector3.zero;
            view.transform.localPosition=SpatialDragProjection.LocalPosition(part.Pose);
            view.transform.localRotation=SpatialDragProjection.LocalRotation(part.Pose);
            return view;
        }
        void PrepareSpatialMode()
        {
            CancelSpatialPointer();
            foreach(var obj in placed){obj.SetActive(false);Destroy(obj);}
            placed.Clear();displayedBricks.Clear();spatialViews.Forget();spatialRemaining.Clear();spatialCachedSnapshot=null;spatialCameraInitialized=false;spatialLastGoodSave=null;
            ClearPreview();
            spatialPuzzle=null;spatialBuild=null;spatialDrag=null;spatialGuide=null;spatialGuideState=null;referenceStages=null;spatialStageAdvanced=false;largeModel=false;
            SpatialPuzzle.TryFromLegacy(game.Puzzle,out spatialPuzzle);
            foreach(var board in spatialBoards)board.SetActive(!SpatialMode);
        }
        bool TryLoadSpatialLevel()
        {
            if(!SpatialMode)return false;
            spatialBuild=spatialPuzzle.CreateBuild();spatialDrag=new SpatialDragSession(spatialBuild);
            foreach(Transform t in referenceRoot){t.gameObject.SetActive(false);Destroy(t.gameObject);}
            referenceViews.Clear();
            largeModel=spatialPuzzle.Target.Count>LargeModelParts;
            // Free build has no model to follow, so no guide either.
            spatialGuide=Sandbox?null:new SpatialGuide(spatialPuzzle);spatialGuideState=null;spatialStageSeen=0;spatialStageAdvanced=false;trayStage=-1;
            referenceStages=StagedLevel?Enumerable.Range(0,spatialPuzzle.Target.Count).Select(spatialPuzzle.StageOf).ToArray():null;
            foreach(var p in spatialPuzzle.Target)
            {
                var layer=(int)(p.Pose.Position.Y/SpatialCatalog.UnitsPerLayer);
                referenceViews.Add((new Brick(VisualPart(p),0,layer,0),MakeSpatialBrick(p,referenceRoot)));
            }
            referenceLayers=referenceViews.Select(x=>x.brick.Y).Distinct().OrderBy(y=>y).ToArray();
            maxReferenceLayer=referenceLayers.Last();referenceLayer=maxReferenceLayer;
            spatialTargetBounds=SpatialModelBounds(spatialPuzzle);modelCenterHeight=spatialTargetBounds.center.y;spatialModelExtent=spatialTargetBounds.size.magnitude;
            showcase=false;autoOrbit=false;showcaseYaw=0;helpOpen=false;celebrationStart=-10;
            trayParts=spatialPuzzle.Supply.Select(p=>new Part((Shape)Enum.Parse(typeof(Shape),p.Key),p.Ink)).ToArray();
            // The first levels hand out bricks in the order the model needs them.
            if(level<3&&!StagedLevel){var order=spatialPuzzle.Target.Select(VisualPart).Distinct().ToList();trayParts=trayParts.OrderBy(p=>order.IndexOf(p)).ToArray();}
            // Free build: every kind of brick, one colour at a time, on a wide floor.
            if(Sandbox){trayParts=FreeTray();spatialTargetBounds=new Bounds(new Vector3(.5f,1.5f,.5f),new Vector3(10,3,10));modelCenterHeight=1.5f;spatialModelExtent=24f;}
            selected=Sandbox?FreeStart(trayParts):trayParts[0];turn=0;spatialOrientation=0;spatialActiveId=0;spatialTapPoint=null;spatialOrbitMode=false;spatialPage=0;scroll=Vector2.zero;trayReveal=true;hudLevelIndex=-1;libraryOpen=false;settingsOpen=false;removeMode=false;removeIndex=-1;
            foreach(var p in trayParts)Thumbnail(p);
            bool restored=true,recoveredBackup=false;
            if(PlayerPrefs.HasKey(SpatialSaveKey)||PlayerPrefs.HasKey(SpatialSaveKey+".last-good"))
            {
                string primary=PlayerPrefs.HasKey(SpatialSaveKey)?PlayerPrefs.GetString(SpatialSaveKey):null;
                string backup=PlayerPrefs.HasKey(SpatialSaveKey+".last-good")?PlayerPrefs.GetString(SpatialSaveKey+".last-good"):null;
                var source=SpatialBuildSave.RestoreLatest(primary,backup,spatialBuild);
                restored=source!=SpatialSaveSource.None;recoveredBackup=source==SpatialSaveSource.Backup;
                spatialLastGoodSave=source==SpatialSaveSource.Primary?primary:source==SpatialSaveSource.Backup?backup:null;
                if(source!=SpatialSaveSource.Primary&&!string.IsNullOrEmpty(primary)&&primary.Length<=SpatialBuildSave.MaxLength)
                    PlayerPrefs.SetString(SpatialSaveKey+".rejected",primary);
            }
            else if(PlayerPrefs.HasKey(SaveKey(level)))
            {
                // Import connected legacy progress only; never overwrite the V1 record.
                if(AssemblySave.TryDecode(PlayerPrefs.GetString(SaveKey(level)),game.Puzzle,out var saved))
                {
                    var parts=new List<SpatialPart>();
                    int rotated=Enumerable.Range(0,SpatialOrientation.All.Count).First(i=>SpatialOrientation.All[i].Y==ConnectorFace.PositiveY&&SpatialOrientation.All[i].Z==ConnectorFace.PositiveX);
                    foreach(var b in saved)
                    {
                        var pos=new SpatialPoint(b.X*100+b.W*50,b.Y*32,b.Z*100+b.D*50);
                        if(!spatialPuzzle.Catalog.TryCreate(b.Part.Shape.ToString(),parts.Count+1,b.Part.Ink,new SpatialPose(pos,b.Turn==0?0:rotated),out var part)){restored=false;break;}
                        parts.Add(part);
                    }
                    if(restored)restored=spatialBuild.TryRestore(parts);
                }
                else restored=false;
            }
            completed=BuildComplete;spatialStageAdvanced=false;goalPending=!completed&&BuildCount==0;viewingGoal=false;levelIntro=false;
            message=!restored?"Previous save could not be opened. Start a new build.":recoveredBackup?"Recovered your previous build.":completed?"Model complete.":BuildCount>0?"Drag a brick to continue.":"Drag a brick from the tray.";
            if(Sandbox){goalPending=false;if(restored&&!recoveredBackup)message=BuildCount>0?"Build on! Every brick is under All bricks.":"Build anything! Colours are at the top, every brick under All bricks.";}
            FitSpatialView(Sandbox?(BuildCount>0?spatialBuild.Parts:spatialPuzzle.Target):spatialPuzzle.Target);
            Persist();Rebuild();return true;
        }
        void SaveSpatialProgress()
        {
            if(!SpatialBuildSave.TryEncode(spatialBuild,out var raw))
            {
                Debug.LogWarning("Brickora: could not encode spatial progress; earlier save retained.");
                return;
            }
            // Keep the last validated/committed state, not a corrupt primary.
            // Reopening an unchanged level must not overwrite its backup.
            if(spatialLastGoodSave!=null&&spatialLastGoodSave!=raw)
                PlayerPrefs.SetString(SpatialSaveKey+".last-good",spatialLastGoodSave);
            if(!PlayerPrefs.HasKey(SpatialSaveKey)||PlayerPrefs.GetString(SpatialSaveKey)!=raw)
                PlayerPrefs.SetString(SpatialSaveKey,raw);
            spatialLastGoodSave=raw;
        }
        void FitSpatialView(IEnumerable<SpatialPart> parts)
        {
            zoom=Mathf.Clamp(SpatialBoundsOf(parts).size.magnitude*.62f,MinZoom,MaxZoom);
        }
        // Peek shows the model up to the current step, like a booklet page;
        // the level intro and the collection show the finished figure.
        void ApplyReferenceVisibility()
        {
            for(int i=0;i<referenceViews.Count;i++)
            {
                var item=referenceViews[i];
                if(item.view!=null)item.view.SetActive(item.brick.Y<=referenceLayer&&ReferenceStageVisible(i));
            }
        }
        // Big figures use many part types. The tray holds only what the
        // current step still needs (the rest waits for its step), so the
        // player never hunts through dozens of kinds.
        readonly HashSet<Part> stageKinds=new HashSet<Part>();bool stageFilter;
        List<Part> StageNeeds(int stage)
        {
            var range=spatialPuzzle.Stages[stage];var needed=new List<Part>();
            for(int i=range.Start;i<range.Start+range.Count;i++)
            {
                if(spatialGuideState!=null&&spatialGuideState.IsMatched(i))continue;
                var p=VisualPart(spatialPuzzle.Target[i]);if(!needed.Contains(p))needed.Add(p);
            }
            return needed;
        }
        void NoteStageParts(int stage)
        {
            stageKinds.Clear();
            if(stage>=0&&stage<spatialPuzzle.Stages.Count)foreach(var p in StageNeeds(stage))if(RemainingPart(p)>0)stageKinds.Add(p);
            stageFilter=stageKinds.Count>0;
        }
        void OrderTrayForStage(int stage)
        {
            trayStage=stage;
            if(trayParts==null||trayParts.Length==0)return;
            var needed=StageNeeds(stage);
            var ordered=needed.Concat(trayParts.Where(p=>!needed.Contains(p))).ToArray();
            if(ordered.SequenceEqual(trayParts))return;
            trayParts=ordered;hudLevelIndex=-1;scroll=Vector2.zero;spatialPage=0;
            if(needed.Count>0&&spatialPointer<0&&!needed.Contains(selected)&&RemainingPart(needed[0])>0){selected=needed[0];spatialOrientation=0;}
            trayReveal=true;
        }
        // Hint: place a ghost of the next part of the current step. When the
        // build has drifted from the model, highlight the bricks that differ.
        void ShowSpatialHint()
        {
            if(completed||spatialPointer>=0||spatialGuide==null)return;
            if(HintShown){PlaceSpatial();return;}
            RefreshSpatialSnapshot();spatialActiveId=0;trayPicked=false;lastEditAt=Time.unscaledTime;
            ClearPreview();removeMode=false;removeIndex=-1;spatialOrbitMode=false;RestoreSpatialMaterials();
            var state=spatialGuideState??spatialGuide.Evaluate(spatialBuild.Parts);
            if(!state.Aligned&&state.Misplaced.Count>0)
            {
                foreach(int id in state.Misplaced)spatialViews.SetMaterial(id,removalMaterial);
                message=state.Misplaced.Count==1?"The red brick looks different in the model. Turn it or move it.":$"{state.Misplaced.Count} red bricks look different in the model. Move them.";
                Cue(FeedbackEnvelope.Cue.Invalid);return;
            }
            if(!spatialGuide.TryHint(spatialBuild,state,out var hint))
            {
                message="Compare your build with the picture. One brick is not in its place.";return;
            }
            var part=VisualPart(hint);
            if(!part.Equals(selected)){selected=part;spatialOrientation=0;trayReveal=true;}
            spatialPending=hint;DisplaySpatialGhost(hint);
            CountHint();message="The glowing brick fits here. Tap it to build!";Play(false);
        }
        Vector3 SpatialCenter(bool reference)
        {
            if(reference||BuildCount==0)return reference?spatialTargetBounds.center:FocusBounds().center;
            // Height comes from the figure, so the view does not climb brick by brick.
            RefreshSpatialSnapshot();var build=spatialBuildBounds;var focus=FocusBounds();
            return new Vector3(build.center.x,build.min.y+Mathf.Max(build.size.y,focus.size.y)*.5f,build.center.z);
        }
        Vector3 SpatialBuildCameraCenter()
        {
            var target=SpatialCenter(false);
            if(!spatialCameraInitialized){spatialCameraCenter=target;spatialCameraInitialized=true;}
            // Freeze the view through pickup/release. Recenter gradually only
            // between gestures; reduced-motion mode remains immediate.
            if(spatialPointer<0&&!dragging&&!pinching)
            {
                spatialCameraCenter=reducedMotion?target:Vector3.Lerp(spatialCameraCenter,target,1f-Mathf.Exp(-12f*Time.unscaledDeltaTime));
                if((spatialCameraCenter-target).sqrMagnitude<.0001f)spatialCameraCenter=target;
            }
            return spatialCameraCenter;
        }
        void RebuildSpatial()
        {
            CancelSpatialPointer();RefreshSpatialSnapshot();ClearPops();
            displayedBricks.Clear();
            spatialViews.Sync(spatialBuild.Parts,part=>MakeSpatialBrick(part,buildRoot),ink=>materials[ink],
                view=>Destroy(view),placed);
            removeIndex=-1;removeMode=false;ClearPreview();candidates=Array.Empty<Brick>();visibleMarkers.Clear();
            if(RemainingPart(selected)==0)
            {
                var next=trayParts.Where(p=>RemainingPart(p)>0).ToArray();
                if(next.Length>0){selected=next[0];spatialOrientation=0;trayReveal=true;}
            }
        }
        void SelectSpatial(Part p)
        {
            if(RemainingPart(p)<=0)return;
            ClearPreview();removeMode=false;removeIndex=-1;RestoreSpatialMaterials();
            if(!p.Equals(selected))orientationChosen=false;
            // While a player learns, a brick comes to hand turned the right way.
            if(!orientationChosen){int needed=level<EasyLevels&&spatialGuide!=null?spatialGuide.NeededOrientation(spatialGuideState,p.Shape.ToString(),p.Ink):-1;spatialOrientation=needed>=0?needed:0;}
            selected=p;spatialOrbitMode=false;spatialActiveId=0;trayPicked=false;message="Drag the selected brick into the scene.";Play(false);
        }
        const int EasyLevels=16;bool orientationChosen;
        UnityEngine.Texture SpatialThumbnail(Part p)
        {
            if(!p.Equals(selected)||spatialOrientation==0)return Thumbnail(p);
            if(spatialOrientationThumbnail!=null&&spatialThumbnailPart.Equals(p)&&spatialThumbnailOrientation==spatialOrientation)return spatialOrientationThumbnail;
            if(!spatialPuzzle.Catalog.TryCreate(p.Shape.ToString(),1,p.Ink,new SpatialPose(default,spatialOrientation),out var piece))return Thumbnail(p);
            var stage=new GameObject("Oriented tray preview");stage.layer=10;stage.transform.position=new Vector3(0,0,40);
            try
            {
                MakeSpatialBrick(piece,stage.transform);
                if(spatialOrientationThumbnail==null){spatialOrientationThumbnail=new RenderTexture(256,256,16,RenderTextureFormat.ARGB32){antiAliasing=4,name="Selected brick orientation"};spatialOrientationThumbnail.Create();}
                var bounds=SpatialBoundsOf(new[]{piece});bounds.center+=stage.transform.position;FrameThumbnail(bounds,1.13f,.98f);
                thumbnailCamera.targetTexture=spatialOrientationThumbnail;thumbnailCamera.Render();
                spatialThumbnailPart=p;spatialThumbnailOrientation=spatialOrientation;
                return spatialOrientationThumbnail;
            }
            finally{thumbnailCamera.targetTexture=null;stage.SetActive(false);Destroy(stage);}
        }
        void ToggleSpatialOrbit()
        {
            CancelAllPointers();ClearPreview();removeMode=false;removeIndex=-1;RestoreSpatialMaterials();
            spatialOrbitMode=!spatialOrbitMode;
            message=spatialOrbitMode?"Drag anywhere to rotate the model.":"Drag a brick to build or move it.";
        }
        void ConfirmSpatialAction()
        {
            if(removeIndex>=0)RemoveSpatial();
            else if(HasPreview)PlaceSpatial();
            else if(!removeMode)ToggleSpatialOrbit();
        }
        Vector2 SpatialScreen(Vector2 p)=>new Vector2(uiOrigin.x+p.x*uiScale,Screen.height-uiOrigin.y-p.y*uiScale);
        Vector2 SpatialPanelPoint(Vector3 p)=>hudScene.WorldToLocal(new Vector2(p.x,p.y));
        int PickSpatial(Vector2 p,out Vector3 pivot,int excludeId=0)=>PickSpatial(p,out pivot,out _,excludeId);
        // pivot: the picked brick's origin; surface: where the finger's ray first touches it.
        int PickSpatial(Vector2 p,out Vector3 pivot,out Vector3 surface,int excludeId)
        {
            var ray=buildCamera.ScreenPointToRay(SpatialScreen(p));float nearest=float.PositiveInfinity;int result=-1;pivot=SpatialCenter(false);surface=pivot;
            for(int i=0;i<spatialBuild.Parts.Count;i++)
            {
                var part=spatialBuild.Parts[i];if(part.Id==excludeId)continue;
                foreach(var b in part.Bounds)
                {
                    var a=buildRoot.TransformPoint(PointVector(b.Min));var c=buildRoot.TransformPoint(PointVector(b.Max));
                    var bounds=new Bounds((a+c)*.5f,c-a);bounds.Expand(.05f);
                    if(bounds.IntersectRay(ray,out float distance)&&distance<nearest){nearest=distance;result=i;pivot=SpatialDragProjection.LocalPosition(part.Pose);}
                }
            }
            if(result>=0)surface=buildRoot.InverseTransformPoint(ray.GetPoint(nearest));
            return result;
        }
        // Depth is the hard part of dragging on a flat screen. Try the drag
        // plane, the surface under the finger and the brick under it, and keep
        // the snap that lands closest to where the finger aims on screen. The
        // current snap stays unless another is clearly closer, so the ghost
        // does not flicker between two places.
        const float SnapStick=14f,MagnetReach=30f,MagnetPull=18f;
        bool SnapNearFinger(int pointer,Vector2 point,int orientation,SpatialPose desired,SpatialPart previous)
        {
            var screen=SpatialScreen(point);var aim=ScreenOf(desired);
            bool found=false;SpatialPose bestAsk=default,bestPose=default;double bestRadius=0;float bestGap=float.PositiveInfinity;
            void Consider(SpatialPose ask,double radius,float bonus,bool mustStay)
            {
                if(!spatialDrag.Update(pointer,ask,radius))return;
                var pose=spatialDrag.Preview.Pose;if(mustStay&&!pose.Equals(ask))return;
                float gap=Vector2.Distance(ScreenOf(pose),aim)/Mathf.Max(.01f,uiScale)-bonus;
                if(gap<bestGap){bestGap=gap;bestAsk=ask;bestRadius=radius;bestPose=pose;found=true;}
            }
            Consider(desired,155,0,false);
            if(PickSpatial(point,out var anchor,out var surface,spatialDrag.MovingId)>=0)
            {
                if(spatialProjection.TryPoseAtDepth(screen,orientation,surface,out var onSurface))Consider(onSurface,155,0,false);
                if(spatialProjection.TryPoseAtDepth(screen,orientation,anchor,out var alternate))Consider(alternate,155,0,false);
            }
            // The model pulls a little: a spot it still needs, close to the
            // finger, beats another fit at the same place on screen (often one
            // brick nearer the camera, which a finger cannot tell apart).
            if(spatialGuide!=null&&!spatialDrag.IsMoving)
            {
                RefreshSpatialSnapshot();
                foreach(var pose in spatialGuide.MissingPoses(spatialGuideState,spatialHeld.Shape.ToString(),spatialHeld.Ink))
                    if(pose.OrientationIndex==orientation&&Vector2.Distance(ScreenOf(pose),aim)/Mathf.Max(.01f,uiScale)<MagnetReach)Consider(pose,40,MagnetPull,true);
            }
            if(previous!=null&&found&&previous.Pose.OrientationIndex==orientation&&!previous.Pose.Equals(bestPose))Consider(previous.Pose,40,SnapStick,true);
            if(!found){spatialDrag.ClearPreview(pointer);return false;}
            // The search is deterministic: asking again sets the chosen preview.
            return spatialDrag.Update(pointer,bestAsk,bestRadius)&&spatialDrag.Preview.Pose.Equals(bestPose);
        }
        Vector2 ScreenOf(SpatialPose pose)
        {
            var at=buildCamera.WorldToScreenPoint(buildRoot.TransformPoint(SpatialDragProjection.LocalPosition(pose)));
            return at.z>0?new Vector2(at.x,at.y):new Vector2(float.MaxValue/4,float.MaxValue/4);
        }
        bool NearFigure(SpatialPose pose)
        {
            RefreshSpatialSnapshot();var b=spatialBuildBounds;b.Expand(new Vector3(5f,1000f,5f));
            return b.Contains(SpatialDragProjection.LocalPosition(pose));
        }
        bool SpatialDropArea(Vector2 p)=>buildRect.Contains(p)&&!BuildControls().Contains(p);
        bool BeginSpatialTray(int pointer,Part p,Vector2 point,VisualElement capture)
        {
            if(completed||pinching||spatialPointer>=0||RemainingPart(p)<=0)return false;
            SelectSpatial(p);
            if(!spatialDrag.BeginPlace(pointer,p.Shape.ToString(),p.Ink))return false;
            spatialPointer=pointer;BeginLift(pointer);spatialStart=spatialLastPoint=point;spatialHeld=p;spatialFromTray=true;spatialMoved=false;spatialCapture=capture;
            return true;
        }
        bool BeginSpatialScene(int pointer,Vector2 point)
        {
            if(completed||pinching||spatialPointer>=0||removeMode||spatialOrbitMode)return false;
            if(HintHit(point))return false; // A tap builds the glowing brick, see PickBuildPosition.
            int index=PickSpatial(point,out var pivot);
            if(index<0)return false;
            ClearPreview();
            var p=spatialBuild.Parts[index];
            if(!spatialDrag.BeginMove(pointer,p.Id))return false;
            if(!SpatialDragProjection.TryBegin(buildCamera,buildRoot,SpatialScreen(point),pivot,true,out spatialProjection)){spatialDrag.Cancel();return false;}
            spatialPointer=pointer;BeginLift(pointer);spatialStart=spatialLastPoint=point;spatialHeld=VisualPart(p);spatialFromTray=false;spatialMoved=false;spatialMovingView=placed[index];spatialMoveOrientation=p.Pose.OrientationIndex;
            return true;
        }
        void DisplaySpatialGhost(SpatialPart p,bool valid=true)
        {
            if(p==null){DestroySpatialGhost();return;}
            if(ghost==null||spatialGhostPart==null||spatialGhostPart.Definition!=p.Definition||spatialGhostPart.Ink!=p.Ink)
            {
                DestroySpatialGhost();ghost=MakeSpatialBrick(p,buildRoot,true);
                spatialGhostValid=true;spatialGhostInk=p.Ink;ghostSnapped=false;ghostLift=0;
            }
            // In the hand a brick is plain plastic; where it fits it glows and
            // jumps onto the studs. UpdateDrag moves the view there smoothly.
            bool fresh=ghostLift==0;ghostLift=1;ghostGoal=SpatialDragProjection.LocalPosition(p.Pose);ghostTurn=SpatialDragProjection.LocalRotation(p.Pose);
            if(spatialPointer<0||reducedMotion||fresh){ghost.transform.localPosition=ghostGoal;ghost.transform.localRotation=ghostTurn;}
            if(spatialGhostValid!=valid)foreach(var renderer in ghost.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial=valid?GhostMaterial(spatialGhostInk):materials[spatialGhostInk];
            if(spatialPointer>=0&&valid&&!ghostSnapped&&Time.unscaledTime-ghostTickAt>.12f){ghostTickAt=Time.unscaledTime;if(haptics)HapticFeedback.Select();feedback?.Play(audioSource,FeedbackEnvelope.Cue.Select,sound,volume*.4f);}
            ghostSnapped=valid;spatialGhostValid=valid;spatialGhostPart=p;
        }
        Vector3 ghostGoal;Quaternion ghostTurn=Quaternion.identity;bool ghostSnapped;float ghostTickAt,ghostLift; // ghostLift: 0 until the view has been put in place once
        // The brick rides a little above the finger, so the finger never hides
        // it. A mouse pointer hides nothing and needs no lift.
        const float FingerLift=58f;float dragLift,dragLiftGoal;
        Vector2 Lifted(Vector2 p)=>p-new Vector2(0,dragLift);
        void BeginLift(int pointer){dragLift=0;dragLiftGoal=pointer==PointerId.mousePointerId?0:FingerLift;}
        void UpdateDrag()
        {
            if(spatialPointer<0||!spatialMoved)return;lastEditAt=Time.unscaledTime;
            if(dragLift<dragLiftGoal)
            {
                dragLift=reducedMotion?dragLiftGoal:Mathf.MoveTowards(dragLift,dragLiftGoal,FingerLift*7f*Time.unscaledDeltaTime);UpdateSpatialPointer(spatialPointer,spatialLastPoint);
            }
            if(ghost==null||reducedMotion)return;
            float k=1f-Mathf.Exp(-(ghostSnapped?26f:38f)*Time.unscaledDeltaTime);var t=ghost.transform;
            t.localPosition=Vector3.Lerp(t.localPosition,ghostGoal,k);t.localRotation=Quaternion.Slerp(t.localRotation,ghostTurn,1f-Mathf.Exp(-22f*Time.unscaledDeltaTime));
        }
        void DestroySpatialGhost()
        {
            if(ghost!=null){ghost.SetActive(false);Destroy(ghost);ghost=null;}
            spatialGhostPart=null;
        }
        // Floor height (local units): the bottom of the lowest other part.
        bool TrySpatialFloor(int movingId,out float floorY)
        {
            long bottom=long.MaxValue;
            foreach(var part in spatialBuild.Parts)
                if(part.Id!=movingId)foreach(var volume in part.Bounds)bottom=Math.Min(bottom,volume.Min.Y);
            floorY=bottom==long.MaxValue?0:bottom/(float)SpatialCatalog.UnitsPerStud;
            return bottom!=long.MaxValue;
        }
        void UpdateSpatialPointer(int pointer,Vector2 point)
        {
            if(pointer!=spatialPointer||pinching||!spatialDrag.Active)return;
            spatialLastPoint=point;
            if(Vector2.Distance(point,spatialStart)>6)spatialMoved=true;
            if(!spatialMoved)return;
            point=Lifted(point);
            if(!SpatialDropArea(point)){spatialDrag.ClearPreview(pointer);DestroySpatialGhost();if(spatialMovingView!=null)spatialMovingView.SetActive(true);return;}
            if(spatialMovingView!=null)spatialMovingView.SetActive(false);
            int orientation=spatialOrientation;
            if(spatialDrag.IsMoving)orientation=spatialMoveOrientation;
            if(spatialFromTray&&spatialProjection==null)
            {
                PickSpatial(point,out var pivot);
                SpatialDragProjection.TryBegin(buildCamera,buildRoot,SpatialScreen(point),pivot,false,out spatialProjection);
            }
            if(spatialProjection==null||!spatialProjection.TryPose(SpatialScreen(point),orientation,out var desired))
            {spatialDrag.ClearPreview(pointer);DestroySpatialGhost();return;}
            var previous=spatialDrag.Preview;bool valid;
            if(BuildCount==(spatialDrag.IsMoving?1:0)&&TryIslandPose(point,orientation,out var onIsland)){desired=onIsland;valid=spatialDrag.Update(pointer,desired,155);}
            else valid=SnapNearFinger(pointer,point,orientation,desired,previous);
            // The floor is the last resort, and only close to the figure: near
            // the horizon a floor point lies far away, and the brick flew off.
            if(!valid&&TrySpatialFloor(spatialDrag.MovingId,out float floorY)&&
                spatialProjection.TryPoseOnFloor(SpatialScreen(point),orientation,floorY,out var floorPose)&&NearFigure(floorPose))
                valid=spatialDrag.Update(pointer,floorPose,155);
            if(valid)
            {
                DisplaySpatialGhost(spatialDrag.Preview);message="Release to connect.";
            }
            else
            {
                // The free-space preview never enters the core transaction.
                int id=spatialDrag.IsMoving?spatialDrag.MovingId:spatialBuild.NextId;
                if(id>0&&spatialPuzzle.Catalog.TryCreate(spatialHeld.Shape.ToString(),id,spatialHeld.Ink,desired,out var floating))
                    DisplaySpatialGhost(floating,false);
                else DestroySpatialGhost();
                message="Move closer to an open connection.";
            }
        }
        void EndSpatialPointer(int pointer,Vector2 point)
        {
            if(pointer!=spatialPointer)return;
            UpdateSpatialPointer(pointer,point);
            bool moved=spatialMoved,fromTray=spatialFromTray;var at=Lifted(point);
            int droppedId=spatialDrag.Preview!=null?spatialDrag.Preview.Id:0,heldId=spatialDrag.IsMoving?spatialDrag.MovingId:0;
            int tappedId=!moved&&!fromTray?heldId:0;bool overTray=point.y>buildRect.yMax,inside=SpatialDropArea(at);
            bool shown=ghost!=null;var ghostAt=shown?ghost.transform.localPosition:Vector3.zero;var ghostRot=shown?ghost.transform.localRotation:Quaternion.identity;
            var result=moved&&inside?spatialDrag.Release(pointer):SpatialDropResult.Rejected;
            var part=spatialHeld;CancelSpatialPointer();
            if(result==SpatialDropResult.Placed||result==SpatialDropResult.Moved)
            {
                AfterSpatialEdit(part);spatialActiveId=fromTray?0:droppedId;orientationChosen=false;
                // Pressed home: the last bit straight down onto the studs.
                var view=spatialViews.View(droppedId);if(view!=null&&!completed)BeginTurnTween(droppedId,view.transform.localPosition+Vector3.up*.2f,ghostRot,.08f,0);
                ReactToBrick(droppedId);
            }
            // Tap picks a brick; tapping the picked brick again turns it.
            else if(tappedId>0){if(tappedId==spatialActiveId)TurnPicked(false);else SelectSpatialPart(tappedId);}
            else if(!moved&&fromTray){trayPicked=true;message="Drag the selected brick into the scene.";}
            else if(moved&&fromTray)
            {
                SendBack(part,at);if(inside){message="It did not reach a connection. Try closer.";Cue(FeedbackEnvelope.Cue.Invalid);}else{message="";Cue(FeedbackEnvelope.Cue.Remove);}
            }
            else if(moved)
            {
                // Dragged down to the tray: put it away. Otherwise it flies home.
                if(overTray&&spatialBuild.CanRemove(heldId)){spatialActiveId=heldId;RemovePickedPart();return;}
                if(shown)BeginTurnTween(heldId,ghostAt,ghostRot,.24f,.12f);message="It did not reach a connection. Try closer.";Cue(FeedbackEnvelope.Cue.Invalid);
            }
        }
        void CancelSpatialPointer()
        {
            int pointer=spatialPointer;var capture=spatialCapture;spatialPointer=-1;spatialCapture=null;spatialProjection=null;spatialMoved=false;
            bool active=spatialDrag!=null&&spatialDrag.Active;
            spatialDrag?.Cancel();
            if(spatialMovingView!=null)spatialMovingView.SetActive(true);spatialMovingView=null;
            if(active||pointer>=0)DestroySpatialGhost();
            if(capture!=null&&pointer>=0&&PointerCaptureHelper.HasPointerCapture(capture,pointer))PointerCaptureHelper.ReleasePointer(capture,pointer);
        }
        void AfterSpatialEdit(Part part)
        {
            CancelEffects();completed=BuildComplete;Rebuild();Persist();lastEditAt=Time.unscaledTime;trayPicked=false;
            tutorialStep=-1;PlayerPrefs.SetInt("Brickora.TutorialSeen",1);PlayerPrefs.Save();
            Play(true,part);
            message=completed?"Beautiful work! Model complete.":spatialStageAdvanced?$"Step complete! Next: {spatialPuzzle.Stages[CurrentStage].Name}.":BuildCount==TargetCount?"Compare your model. Move or remove a brick.":"Drag the next brick into place.";
            if(spatialStageAdvanced&&!completed){spatialStageAdvanced=false;ShowStageDone(CurrentStage);}
            if(completed){BeginCelebration();StartCoroutine(CompletionSound());}
        }
        void TapSpatial(Vector2 p)
        {
            if(completed||spatialOrbitMode||!SpatialDropArea(p))return;
            if(removeMode){SelectSpatialRemoval(p);return;}
            if(RemainingPart(selected)<=0)return;
            ClearPreview();PickSpatial(p,out var pivot);
            if(SpatialDragProjection.TryBegin(buildCamera,buildRoot,SpatialScreen(p),pivot,false,out var projection)&&
                projection.TryPose(SpatialScreen(p),spatialOrientation,out var desired)&&
                spatialBuild.TryPreviewPlace(selected.Shape.ToString(),selected.Ink,desired,155,out spatialPending))
            {DisplaySpatialGhost(spatialPending);spatialTapPoint=p;message="Ready to connect.";}
            else{spatialTapPoint=null;message="Drag closer to a connection.";}
        }
        void PlaceSpatial()
        {
            var p=spatialPending;if(p==null)return;
            if(spatialBuild.Place(p)){AfterSpatialEdit(VisualPart(p));spatialActiveId=p.Id;spatialTapPoint=null;ReactToBrick(p.Id);}else{ClearPreview();message="Connection no longer available.";}
        }
        void RestoreSpatialMaterials()
        {
            spatialViews.RestoreMaterials(ink=>materials[ink]);
        }
        void SelectSpatialRemoval(Vector2 p)
        {
            RestoreSpatialMaterials();removeIndex=-1;
            int i=PickSpatial(p,out _);
            if(i<0||!spatialBuild.CanRemove(spatialBuild.Parts[i].Id)){message="Choose an exposed brick to remove.";return;}
            removeIndex=i;
            spatialViews.SetMaterial(spatialBuild.Parts[i].Id,removalMaterial);
            message="Confirm removal to return this brick.";
        }
        void RemoveSpatial()
        {
            if(removeIndex>=0&&spatialBuild.Remove(spatialBuild.Parts[removeIndex].Id))
            {CancelEffects();completed=false;Rebuild();Persist();Cue(FeedbackEnvelope.Cue.Remove);message="Brick returned to tray.";return;}
            ClearPreview();spatialOrbitMode=false;removeMode=!removeMode;removeIndex=-1;RestoreSpatialMaterials();message=removeMode?"Tap an exposed brick.":"Drag a brick into the scene.";
        }
        // Tray cards: a sideways swipe scrolls the tray, a swipe up (or any
        // other direction) lifts the brick into the scene, a tap picks it.
        // Lifting at once on touch made the tray impossible to scroll.
        int trayPending=-1;bool trayScrolling;Vector2 trayDown,trayLast;VisualElement trayButton;float trayMovedAt;
        const float TraySlop=10f;
        void RegisterSpatialTray(UnityEngine.UIElements.Button button,Part part)
        {
            button.RegisterCallback<PointerDownEvent>(e=>{
                if(!SpatialMode||!RetainedHudActive||e.button!=0||trayPending>=0||spatialPointer>=0||completed||pinching)return;
                trayPending=e.pointerId;trayScrolling=false;trayDown=trayLast=new Vector2(e.position.x,e.position.y);trayButton=button;hudTray.Velocity=0;trayMovedAt=Time.unscaledTime;
                PointerCaptureHelper.CapturePointer(button,e.pointerId);e.StopImmediatePropagation();
            },TrickleDown.TrickleDown);
            button.RegisterCallback<PointerMoveEvent>(e=>{
                if(spatialCapture==button&&spatialPointer==e.pointerId){UpdateSpatialPointer(e.pointerId,SpatialPanelPoint(e.position));e.StopImmediatePropagation();return;}
                if(trayPending!=e.pointerId||trayButton!=button)return;
                var p=new Vector2(e.position.x,e.position.y);var d=p-trayDown;
                if(!trayScrolling&&d.magnitude>TraySlop)
                {
                    if(Mathf.Abs(d.x)>Mathf.Abs(d.y)*1.2f)trayScrolling=true;
                    else
                    {
                        trayPending=-1;
                        if(BeginSpatialTray(e.pointerId,part,SpatialPanelPoint(new Vector3(trayDown.x,trayDown.y)),button))UpdateSpatialPointer(e.pointerId,SpatialPanelPoint(e.position));
                        else ReleaseTrayCapture(button,e.pointerId);
                        e.StopImmediatePropagation();return;
                    }
                }
                if(trayScrolling)
                {
                    float dx=p.x-trayLast.x,dt=Mathf.Max(.008f,Time.unscaledTime-trayMovedAt);trayMovedAt=Time.unscaledTime;
                    hudTray.Offset-=dx;hudTray.Velocity=Mathf.Lerp(hudTray.Velocity,-dx/dt,.5f);
                }
                trayLast=p;e.StopImmediatePropagation();
            },TrickleDown.TrickleDown);
            button.RegisterCallback<PointerUpEvent>(e=>{
                if(spatialCapture==button&&spatialPointer==e.pointerId){EndSpatialPointer(e.pointerId,SpatialPanelPoint(e.position));e.StopImmediatePropagation();return;}
                if(trayPending!=e.pointerId||trayButton!=button)return;
                bool tap=!trayScrolling;trayPending=-1;ReleaseTrayCapture(button,e.pointerId);
                // A tap picks the brick, exactly as a drag that never moved.
                if(tap&&BeginSpatialTray(e.pointerId,part,SpatialPanelPoint(e.position),button))EndSpatialPointer(e.pointerId,SpatialPanelPoint(e.position));
                e.StopImmediatePropagation();
            },TrickleDown.TrickleDown);
            button.RegisterCallback<PointerCaptureOutEvent>(_=>{if(spatialCapture==button)CancelSpatialPointer();if(trayButton==button)trayPending=-1;});
            button.RegisterCallback<PointerCancelEvent>(_=>{if(spatialCapture==button)CancelSpatialPointer();if(trayButton==button)trayPending=-1;});
        }
        static void ReleaseTrayCapture(VisualElement button,int pointer){if(PointerCaptureHelper.HasPointerCapture(button,pointer))PointerCaptureHelper.ReleasePointer(button,pointer);}
#if UNITY_EDITOR
        // Runs only in an isolated batch Play Mode identity. This exercises
        // the actual game controller, scene objects and PlayerPrefs path,
        // complementing the pure core and camera audits.
        public void ValidateSpatialPlayModeSmoke()
        {
            if(!Application.isPlaying||!Application.isBatchMode||
                Environment.GetEnvironmentVariable("BRICKORA_SMOKE_ISOLATED")!="1"||
                Application.companyName!="BrickoraSmoke")
                throw new InvalidOperationException("Spatial Play Mode smoke requires an isolated editor session.");
            void Require(bool ok,string label)
            {if(!ok)throw new InvalidOperationException("Spatial Play Mode smoke: "+label);}

            LoadLevel(0);
            Require(SpatialMode&&spatialPuzzle.Target.Count>0,"first level uses spatial gameplay");
            Require(spatialBoards.Count==2&&spatialBoards.All(board=>board!=null&&!board.activeSelf),"no build surface");
            Require(BuildCount==0&&placed.Count==0,"fresh build is empty");
            var target=spatialPuzzle.Target[0];
            Require(spatialBuild.TryPreviewPlace(target.Definition.Key,target.Ink,target.Pose,0,out var first),"first free placement");
            var key=VisualPart(first);
            int initialStock=RemainingPart(key);
            spatialPending=first;DisplaySpatialGhost(first);
            PlaceSpatial();
            Require(BuildCount==1&&placed.Count==1&&RemainingPart(key)==initialStock-1,"placement updates scene and inventory");
            Require(placed[0].transform.localPosition==SpatialDragProjection.LocalPosition(first.Pose),"placement pose");
            Undo();Require(BuildCount==0&&placed.Count==0&&RemainingPart(key)==initialStock,"undo restores stock");
            Redo();Require(BuildCount==1&&placed.Count==1,"redo restores scene");

            var id=spatialBuild.Parts[0].Id;
            var pose=new SpatialPose(first.Pose.Position+new SpatialPoint(100,0,0),first.Pose.OrientationIndex);
            var originalView=placed[0];
            Require(spatialDrag.BeginMove(17,id)&&spatialDrag.Update(17,pose,0)&&
                spatialDrag.Release(17)==SpatialDropResult.Moved,"free piece movement transaction");
            AfterSpatialEdit(key);
            Require(placed.Count==1&&placed[0]==originalView&&spatialBuild.Parts[0].Pose.Equals(pose),"movement reuses scene object");
            Require(placed[0].transform.localPosition==SpatialDragProjection.LocalPosition(pose),"moved scene pose");
            Undo();Require(spatialBuild.Parts[0].Pose.Equals(first.Pose)&&placed[0]==originalView,"undo move preserves view");
            Redo();Require(spatialBuild.Parts[0].Pose.Equals(pose)&&placed[0]==originalView,"redo move preserves view");

            LoadLevel(0);
            Require(BuildCount==1&&placed.Count==1&&spatialBuild.Parts[0].Pose.Equals(pose),"reload exact saved pose");
            if(catalogCount>1)
            {
                LoadLevel(1);Require(BuildCount==0,"second level has separate progress");
                LoadLevel(0);Require(BuildCount==1&&spatialBuild.Parts[0].Pose.Equals(pose),"switching levels preserves progress");
            }
            Require(spatialBuild.Reset(),"reset fixture");
            Rebuild();completed=BuildComplete;Persist();
            LoadLevel(0);
            Require(BuildCount==0&&placed.Count==0&&RemainingPart(key)==initialStock,"restart reload stays empty");
            EnterBuild();if(viewingGoal)CloseGoal();CloseModelCard();
            Debug.Log("BRICKORA_SPATIAL_PLAYMODE_SMOKE_PASSED (board-free placement, movement, undo, redo, scene reuse, save and restart)");
        }
        public void ValidateSpatialHudSmoke()
        {
            if(!Application.isPlaying||!Application.isBatchMode||
                Environment.GetEnvironmentVariable("BRICKORA_SMOKE_ISOLATED")!="1"||
                Application.companyName!="BrickoraSmoke")
                throw new InvalidOperationException("Spatial HUD smoke requires an isolated editor session.");
            if(!SpatialMode||!RetainedHudActive||!buildCamera.enabled||hudParts.Count!=trayParts.Length||
                buildRect.width<=0||buildRect.height<=0)
                throw new InvalidOperationException("Spatial HUD did not initialize the build camera, viewport and tray.");
            Debug.Log("BRICKORA_SPATIAL_HUD_SMOKE_PASSED (retained build screen, camera and tray initialized)");
        }
#endif
        void DrawSpatialFallback(float w,float h)
        {
            // Independent touch/mouse path when UI Toolkit initialization fails.
            var e=Event.current;float y=h-210;const int slots=4;
            var available=trayParts.Where(p=>RemainingPart(p)>0).ToArray();
            int pages=Mathf.Max(1,(available.Length+slots-1)/slots);spatialPage=Mathf.Clamp(spatialPage,0,pages-1);
            float cell=(w-80)/slots;
            if(!pinching&&e.type==EventType.MouseDown&&e.button==0&&!completed)
            {
                for(int i=0;i<slots;i++)
                {
                    int index=spatialPage*slots+i;var r=new Rect(40+i*cell,y+30,cell-4,68);
                    if(index<available.Length&&r.Contains(e.mousePosition)&&BeginSpatialTray(0,available[index],e.mousePosition,null)){e.Use();break;}
                }
                if(e.type==EventType.MouseDown&&SpatialDropArea(e.mousePosition)&&BeginSpatialScene(0,e.mousePosition))e.Use();
            }
            if(spatialPointer==0&&e.type==EventType.MouseDrag){UpdateSpatialPointer(0,e.mousePosition);e.Use();}
            if(spatialPointer==0&&e.type==EventType.MouseUp){EndSpatialPointer(0,e.mousePosition);e.Use();}
            HandlePointer(e);
            GUI.Box(new Rect(0,0,w,90),"",panel);
            if(Btn(new Rect(12,10,62,46),"Home")){CancelAllPointers();homeOpen=true;}
            if(Btn(new Rect(w-100,10,88,46),"Peek",true,primary))OpenGoal(false);
            GUI.Label(new Rect(80,8,w-184,25),LevelTag.ToUpperInvariant(),smallNote);
            GUI.Label(new Rect(80,32,w-184,28),game.Puzzle.Name,cardName);
            GUI.DrawTexture(new Rect(16,66,w-32,5),trackTex);
            GUI.DrawTexture(new Rect(16,66,(w-32)*BuildCount/(float)TargetCount,5),progressTex);
            GUI.Label(new Rect(16,72,w-32,18),$"{BuildCount} / {TargetCount}",smallNote);
            var c=BuildControls();
            if(Btn(new Rect(c.x,c.y,64,44),"View")){ResetView();FitSpatialView(BuildCount==0?spatialPuzzle.Target:spatialBuild.Parts);}
            if(Btn(new Rect(c.x+68,c.y,44,44),"−"))zoom=Mathf.Min(MaxZoom,zoom+ZoomStep);
            if(Btn(new Rect(c.x+116,c.y,44,44),"+"))zoom=Mathf.Max(MinZoom,zoom-ZoomStep);
            if(Btn(new Rect(c.x+164,c.y,68,44),"Menu")){CancelAllPointers();settingsOpen=true;}
            GUI.Box(new Rect(0,y,w,210),"",panel);
            GUI.Label(new Rect(12,y+3,w-24,28),restartConfirm?"Confirm restart?":message,instructionStyle);
            if(completed)
            {
                if(Btn(new Rect(12,y+45,w-24,55),"Admire your creation",true,primary))EnterShowcase();
                if(Btn(new Rect(12,y+110,w-24,55),level+1<catalogCount?"Next level":"Levels")){if(level+1<catalogCount){LoadLevel(level+1);EnterBuild();}else OpenLibrary(true);}
                return;
            }
            if(Btn(new Rect(4,y+38,32,48),"<",spatialPage>0))spatialPage--;
            if(Btn(new Rect(w-36,y+38,32,48),">",spatialPage+1<pages))spatialPage++;
            for(int i=0;i<slots;i++)
            {
                int index=spatialPage*slots+i;if(index>=available.Length)break;var p=available[index];var r=new Rect(40+i*cell,y+30,cell-4,68);
                GUI.Box(r,"",p.Equals(selected)?selectedButton:button);
                GUI.DrawTexture(new Rect(r.x+4,r.y+3,Mathf.Min(r.width-8,56),42),SpatialThumbnail(p),ScaleMode.ScaleToFit,true);
                GUI.Label(new Rect(r.x,r.y+44,r.width,20),$"{p.TrayLabel} ×{RemainingPart(p)}",smallNote);
            }
            float bw=(w-24)/5;
            if(Btn(new Rect(12,y+108,bw-4,42),"Undo",BuildCanUndo))Undo();
            if(Btn(new Rect(12+bw,y+108,bw-4,42),"Redo",BuildCanRedo))Redo();
            if(Btn(new Rect(12+bw*2,y+108,bw-4,42),"Turn",CanRotatePart))RotateSpatial();
            if(Btn(new Rect(12+bw*3,y+108,bw-4,42),"Tilt",CanRotatePart))RotateSpatial(true);
            if(Btn(new Rect(12+bw*4,y+108,bw-4,42),removeMode?"Cancel":"Remove",BuildCount>0))RemoveSpatial();
            if(Btn(new Rect(12,y+158,100,44),restartConfirm?"Confirm":"Restart",BuildCount>0||HasPreview))CancelOrRestart();
            if(Btn(new Rect(116,y+158,w-128,44),removeIndex>=0?"Confirm removal":HasPreview?"BUILD!":spatialOrbitMode?"Move bricks":"Orbit view",removeIndex>=0||HasPreview||!removeMode,primary))ConfirmSpatialAction();
        }
    }
}
