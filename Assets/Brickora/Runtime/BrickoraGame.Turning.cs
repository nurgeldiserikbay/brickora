using System;
using UnityEngine;
using Brickora.Core;
using Brickora.ParallelFeedback;

namespace Brickora
{
    // Turn and Tilt act on whatever brick the player is working with:
    // 1. the brick being dragged (turns live under the finger),
    // 2. a brick waiting on a tap preview (turns where it is),
    // 3. the brick just placed or moved (turns in place, snapped),
    // 4. otherwise the brick picked in the tray, for the next drag.
    public sealed partial class BrickoraGame
    {
        int spatialActiveId, spatialMoveOrientation;
        Vector2 spatialLastPoint;
        Vector2? spatialTapPoint;
        const int TurnPointer=int.MinValue+7;

        bool CanTurnSomething=>SpatialMode
            ?!completed&&(spatialPointer>=0&&spatialDrag.Active||spatialPending!=null&&spatialTapPoint.HasValue||ActivePlacedPart()!=null||RemainingPart(selected)>0)
            :CanRotatePart;

        SpatialPart ActivePlacedPart()
        {
            if(!SpatialMode||spatialActiveId<=0)return null;
            foreach(var part in spatialBuild.Parts)if(part.Id==spatialActiveId)return part;
            spatialActiveId=0;return null;
        }

        void RotateSpatial(bool tilt=false)
        {
            if(completed)return;
            string done=tilt?"Tilted!":"Turned!";
            // 1. Live, while a finger holds the brick.
            if(spatialPointer>=0&&spatialDrag.Active)
            {
                if(spatialDrag.IsMoving)spatialMoveOrientation=SpatialDragProjection.QuarterTurn(spatialMoveOrientation,tilt);
                else spatialOrientation=SpatialDragProjection.QuarterTurn(spatialOrientation,tilt);
                Cue(FeedbackEnvelope.Cue.Rotate);
                if(spatialMoved)UpdateSpatialPointer(spatialPointer,spatialLastPoint);
                message=done+" Release to connect.";return;
            }
            // 2. A tap preview waiting for BUILD!: turn it on the same spot.
            if(spatialPending!=null&&spatialTapPoint.HasValue)
            {
                var point=spatialTapPoint.Value;
                spatialOrientation=SpatialDragProjection.QuarterTurn(spatialOrientation,tilt);
                Cue(FeedbackEnvelope.Cue.Rotate);TapSpatial(point);
                if(spatialPending!=null)message=done+" Tap BUILD! to connect.";
                return;
            }
            // 3. The brick that was just placed or moved.
            if(TurnPlacedPart(tilt))return;
            // 4. The brick picked in the tray.
            if(!CanRotatePart){message="Pick a brick in the tray first.";return;}
            ClearPreview();spatialOrbitMode=false;spatialTapPoint=null;
            spatialOrientation=SpatialDragProjection.QuarterTurn(spatialOrientation,tilt);
            message=done+" Now drag it in.";Cue(FeedbackEnvelope.Cue.Rotate);
        }

        // Turns a placed brick about its own centre, then snaps it to the
        // nearest legal connection. One undo step, like a move.
        bool TurnPlacedPart(bool tilt)=>TurnPlacedPart(tilt?Vector3.right:Vector3.up,tilt?"Tilted!":"Turned!");
        bool TurnPlacedPart(Vector3 axis,string done)
        {
            var part=ActivePlacedPart();
            if(part==null||spatialDrag.Active)return false;
            ClearPreview();spatialOrbitMode=false;removeMode=false;removeIndex=-1;
            int orientation=SpatialDragProjection.QuarterTurn(part.Pose.OrientationIndex,axis);
            var desired=new SpatialPose(part.Pose.Position,orientation);
            if(spatialPuzzle.Catalog.TryCreate(part.Definition.Key,part.Id,part.Ink,desired,out var turned))
            {
                Centre(part,out long ax,out long ay,out long az);Centre(turned,out long bx,out long by,out long bz);
                long lowA=Bottom(part),lowB=Bottom(turned);
                var p=part.Pose.Position;
                desired=new SpatialPose(new SpatialPoint(p.X+ax-bx,p.Y+lowA-lowB,p.Z+az-bz),orientation);
            }
            var visual=VisualPart(part);
            var before=spatialViews.View(part.Id);
            var fromPosition=before!=null?before.transform.localPosition:Vector3.zero;var fromRotation=before!=null?before.transform.localRotation:Quaternion.identity;
            if(spatialDrag.BeginMove(TurnPointer,part.Id)&&spatialDrag.Update(TurnPointer,desired,155))
            {
                var result=spatialDrag.Release(TurnPointer);
                if(result==SpatialDropResult.Moved)
                {
                    AfterSpatialEdit(visual);spatialActiveId=part.Id;
                    if(before!=null)BeginTurnTween(part.Id,fromPosition,fromRotation);
                    if(visual.Equals(selected))spatialOrientation=orientation;
                    Cue(FeedbackEnvelope.Cue.Rotate);
                    if(!completed)message=done+" Tap again to keep turning.";
                    return true;
                }
            }
            spatialDrag.Cancel();
            Cue(FeedbackEnvelope.Cue.Invalid);
            message="No room to spin it here. Drag it somewhere else.";
            return true;
        }

        static void Centre(SpatialPart part,out long x,out long y,out long z)
        {
            long minX=long.MaxValue,minY=long.MaxValue,minZ=long.MaxValue,maxX=long.MinValue,maxY=long.MinValue,maxZ=long.MinValue;
            foreach(var b in part.Bounds)
            {
                minX=Math.Min(minX,b.Min.X);minY=Math.Min(minY,b.Min.Y);minZ=Math.Min(minZ,b.Min.Z);
                maxX=Math.Max(maxX,b.Max.X);maxY=Math.Max(maxY,b.Max.Y);maxZ=Math.Max(maxZ,b.Max.Z);
            }
            x=(minX+maxX)/2;y=(minY+maxY)/2;z=(minZ+maxZ)/2;
        }
        static long Bottom(SpatialPart part)
        {
            long low=long.MaxValue;foreach(var b in part.Bounds)low=Math.Min(low,b.Min.Y);return low;
        }

        // A second finger on a button must not turn into a pinch that drops
        // the brick under the first finger. Only touches on the 3D scene count.
        bool TouchOnScene(Vector2 screen)
        {
            if(homeDocument==null||homeDocument.rootVisualElement?.panel==null)return true;
            var panelPoint=new Vector2(screen.x,Screen.height-screen.y)/Mathf.Max(.0001f,uiScale);
            var picked=homeDocument.rootVisualElement.panel.Pick(panelPoint);
            if(picked==null)return true;
            return picked==hudScene||picked==showcaseScene;
        }

        void KeyboardShortcuts()
        {
            if(!RetainedHudActive||completed)return;
            bool command=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)||Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.RightCommand);
            if(Input.GetKeyDown(KeyCode.R)){if(!SpatialMode)Rotate();else if(ActivePlacedPart()!=null)TurnPicked(false);else{RotateSpatial();orientationChosen=true;}}
            else if(Input.GetKeyDown(KeyCode.T)&&SpatialMode){if(ActivePlacedPart()!=null)TurnPicked(true);else{RotateSpatial(true);orientationChosen=true;}}
            else if(Input.GetKeyDown(KeyCode.Z)&&command){if(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))Redo();else Undo();}
            else if(Input.GetKeyDown(KeyCode.H))ShowHint();
        }
    }
}
