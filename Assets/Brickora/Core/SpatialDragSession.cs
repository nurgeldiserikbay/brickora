using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    public enum SpatialDropResult { Rejected, Unchanged, Placed, Moved }

    // One active pointer transaction. The UI never edits the model during a
    // preview and cannot accidentally commit a stale preview after undo/load.
    public sealed class SpatialDragSession
    {
        readonly SpatialBuild build;
        IReadOnlyList<SpatialPart> baseline;
        string key;
        Ink ink;
        int movingId, pointer;
        public bool Active => baseline != null;
        public bool IsMoving => Active && movingId != 0;
        public int MovingId => IsMoving ? movingId : 0;
        public SpatialPart Preview { get; private set; }
        public SpatialDragSession(SpatialBuild build) { this.build=build??throw new ArgumentNullException(nameof(build)); }

        public bool BeginPlace(int pointerId,string partKey,Ink color)
        {
            if(Active || build.NextId==0 || build.Remaining(partKey,color)<=0)return false;
            baseline=build.Parts;pointer=pointerId;key=partKey;ink=color;movingId=0;Preview=null;
            return true;
        }
        public bool BeginMove(int pointerId,int id)
        {
            if(Active||id<=0)return false;
            foreach(var part in build.Parts)if(part.Id==id)
            {
                baseline=build.Parts;pointer=pointerId;movingId=id;key=part.Definition.Key;ink=part.Ink;Preview=null;
                return true;
            }
            return false;
        }
        public bool Update(int pointerId,SpatialPose desired,double radius)
        {
            if(!Active||pointerId!=pointer)return false;
            if(!ReferenceEquals(baseline,build.Parts)){Cancel();return false;}
            SpatialPart candidate;
            bool valid=IsMoving
                ?build.TryPreviewMove(movingId,desired,radius,out candidate)
                :build.TryPreviewPlace(key,ink,desired,radius,out candidate);
            Preview=valid?candidate:null;
            return valid;
        }
        // Clear an invalid projection (e.g. finger outside the scene), not the
        // gesture itself. Releasing now must not reuse a previous valid snap.
        public void ClearPreview(int pointerId)
        {
            if(Active&&pointerId==pointer)Preview=null;
        }
        public SpatialDropResult Release(int pointerId)
        {
            if(!Active||pointerId!=pointer)return SpatialDropResult.Rejected;
            var candidate=Preview;
            bool valid=ReferenceEquals(baseline,build.Parts)&&candidate!=null;
            int id=movingId;
            Cancel();
            if(!valid)return SpatialDropResult.Rejected;
            if(id==0)return build.Place(candidate)?SpatialDropResult.Placed:SpatialDropResult.Rejected;
            foreach(var part in build.Parts)
                if(part.Id==id&&part.Pose.Equals(candidate.Pose))return SpatialDropResult.Unchanged;
            return build.Move(id,candidate)?SpatialDropResult.Moved:SpatialDropResult.Rejected;
        }
        public bool Cancel(int pointerId)
        {
            if(!Active||pointerId!=pointer)return false;
            Cancel();return true;
        }
        public void Cancel()
        { baseline=null;key=null;movingId=0;Preview=null; }
    }
}
