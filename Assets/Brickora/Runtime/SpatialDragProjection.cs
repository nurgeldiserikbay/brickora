using System;
using Brickora.Core;
using UnityEngine;

namespace Brickora
{
    // Adapter for S1 pointer handlers. Screen input uses Unity screen pixels
    // (bottom-left origin); convert UI Toolkit panel coordinates first.
    // A camera-facing plane through the grabbed pivot lets a brick move in
    // free space. It is not a build platform or a collision surface.
    public sealed class SpatialDragProjection
    {
        readonly Camera camera;
        readonly Transform root;
        readonly Plane plane;
        readonly Vector3 localOffset;

        SpatialDragProjection(Camera camera,Transform root,Plane plane,Vector3 localOffset)
        { this.camera=camera;this.root=root;this.plane=plane;this.localOffset=localOffset; }

        public static bool TryBegin(Camera camera,Transform buildRoot,Vector2 screenPixelsBottomLeft,
            Vector3 pivotLocal,bool preserveGrabOffset,out SpatialDragProjection projection)
        {
            projection=null;
            if(camera==null||buildRoot==null)return false;
            var plane=new Plane(camera.transform.forward,buildRoot.TransformPoint(pivotLocal));
            Ray ray=camera.ScreenPointToRay(screenPixelsBottomLeft);
            if(!plane.Raycast(ray,out float distance))return false;
            Vector3 hit=buildRoot.InverseTransformPoint(ray.GetPoint(distance));
            // Moving a placed brick retains the exact pickup offset; placing
            // from the tray instead follows the pointer at the chosen depth.
            Vector3 offset=preserveGrabOffset?pivotLocal-hit:Vector3.zero;
            projection=new SpatialDragProjection(camera,buildRoot,plane,offset);
            return true;
        }

        public bool TryPose(Vector2 screenPixelsBottomLeft,int orientationIndex,out SpatialPose pose)
        {
            return TryPoseOnPlane(screenPixelsBottomLeft,orientationIndex,plane,out pose);
        }

        // Depth assist preserves the pickup offset while letting the caller
        // retry near the visible brick under the pointer.
        public bool TryPoseAtDepth(Vector2 screenPixelsBottomLeft,int orientationIndex,Vector3 pivotLocal,out SpatialPose pose)
        {
            pose=default;
            if(camera==null||root==null)return false;
            return TryPoseOnPlane(screenPixelsBottomLeft,orientationIndex,
                new Plane(camera.transform.forward,root.TransformPoint(pivotLocal)),out pose);
        }

        // Where the pointer meets the floor (a horizontal plane at the given
        // local height): used to put a brick beside others on the floor.
        public bool TryPoseOnFloor(Vector2 screenPixelsBottomLeft,int orientationIndex,float floorLocalY,out SpatialPose pose)
        {
            pose=default;
            if(camera==null||root==null)return false;
            return TryPoseOnPlane(screenPixelsBottomLeft,orientationIndex,
                new Plane(root.up,root.TransformPoint(new Vector3(0,floorLocalY,0))),out pose);
        }

        bool TryPoseOnPlane(Vector2 screenPixelsBottomLeft,int orientationIndex,Plane surface,out SpatialPose pose)
        {
            pose=default;
            if(camera==null||root==null||(uint)orientationIndex>=SpatialOrientation.All.Count)return false;
            Ray ray=camera.ScreenPointToRay(screenPixelsBottomLeft);
            if(!surface.Raycast(ray,out float distance))return false;
            Vector3 local=root.InverseTransformPoint(ray.GetPoint(distance))+localOffset;
            if(!TryLattice(local.x,out long x)||!TryLattice(local.y,out long y)||!TryLattice(local.z,out long z))return false;
            pose=new SpatialPose(new SpatialPoint(x,y,z),orientationIndex);
            return true;
        }
        static bool TryLattice(float value,out long lattice)
        {
            lattice=0;
            if(float.IsNaN(value)||float.IsInfinity(value))return false;
            try
            {
                lattice=checked((long)Math.Round((double)value*SpatialCatalog.UnitsPerStud,MidpointRounding.AwayFromZero));
                return true;
            }
            catch(OverflowException){return false;}
        }

        public static Vector3 LocalPosition(SpatialPose pose)
        {
            const float scale=1f/SpatialCatalog.UnitsPerStud;
            return new Vector3(pose.Position.X*scale,pose.Position.Y*scale,pose.Position.Z*scale);
        }
        public static Quaternion LocalRotation(SpatialPose pose)
        {
            var orientation=pose.Orientation;
            return Quaternion.LookRotation(Direction(orientation.Z),Direction(orientation.Y));
        }
        // World-axis quarter turns, resolved to one of the exact 24 lattice
        // orientations, so repeated taps do not accumulate floating-point drift.
        public static int QuarterTurn(int current,bool tilt)=>QuarterTurn(current,tilt?Vector3.right:Vector3.up);
        // A quarter turn about a model axis (right, up or forward), snapped to the 24 orientations.
        public static int QuarterTurn(int current,Vector3 axis)
        {
            if((uint)current>=SpatialOrientation.All.Count)throw new ArgumentOutOfRangeException(nameof(current));
            var rotation=Quaternion.AngleAxis(90f,axis)*LocalRotation(new SpatialPose(default,current));
            int best=0;float similarity=-1f;
            for(int i=0;i<SpatialOrientation.All.Count;i++)
            {
                float score=Mathf.Abs(Quaternion.Dot(rotation,LocalRotation(new SpatialPose(default,i))));
                if(score>similarity){similarity=score;best=i;}
            }
            return best;
        }

        static Vector3 Direction(ConnectorFace face)
        {
            switch(face)
            {
                case ConnectorFace.PositiveX:return Vector3.right;
                case ConnectorFace.NegativeX:return Vector3.left;
                case ConnectorFace.PositiveY:return Vector3.up;
                case ConnectorFace.NegativeY:return Vector3.down;
                case ConnectorFace.PositiveZ:return Vector3.forward;
                default:return Vector3.back;
            }
        }
    }
}
