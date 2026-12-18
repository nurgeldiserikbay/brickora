#if UNITY_EDITOR
using System;
using Brickora.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Brickora.Editor
{
    // Runs against actual Unity camera/transform APIs; the .NET core suite
    // alone cannot verify this coordinate bridge.
    public static class SpatialUnityAudit
    {
        static void Require(bool ok,string label)
        { if(!ok)throw new BuildFailedException("Spatial Unity audit: "+label); }

        [MenuItem("Brickora/Validate spatial drag integration")]
        public static void Validate()
        {
            var rootObject=new GameObject("Spatial audit build root"){hideFlags=HideFlags.HideAndDontSave};
            var cameraObject=new GameObject("Spatial audit camera"){hideFlags=HideFlags.HideAndDontSave};
            var targetTexture=new RenderTexture(800,600,0){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var root=rootObject.transform;
                root.position=new Vector3(-2,4,3);
                root.rotation=Quaternion.Euler(18,37,-12);
                root.localScale=Vector3.one*1.25f;
                var camera=cameraObject.AddComponent<Camera>();
                camera.enabled=false;
                camera.targetTexture=targetTexture;
                camera.aspect=800f/600f;
                camera.fieldOfView=55;
                camera.nearClipPlane=.1f;
                camera.farClipPlane=100f;

                foreach(bool orthographic in new[]{false,true})
                {
                    camera.orthographic=orthographic;
                    camera.orthographicSize=5;
                    CheckProjection(camera,root);
                }
                CheckQuarterTurns();
                CheckSceneViewCache();
                // Exercise the same bridge against the stock, snap, completion
                // and persistence API used by the game integration.
                camera.orthographic=false;
                Require(SpatialPuzzle.TryFromLegacy(Levels.All[0],out var puzzle),"convert first level");
                var build=puzzle.CreateBuild();
                var drag=new SpatialDragSession(build);
                foreach(var piece in puzzle.Target)
                {
                    Vector3 local=SpatialDragProjection.LocalPosition(piece.Pose);
                    Vector3 world=root.TransformPoint(local);
                    Aim(camera,root,world);
                    Vector2 screen=camera.WorldToScreenPoint(world);
                    Require(SpatialDragProjection.TryBegin(camera,root,screen,local,false,out var projection),"tray projection");
                    Require(drag.BeginPlace(11,piece.Definition.Key,piece.Ink),"tray begin");
                    Require(projection.TryPose(screen,piece.Pose.OrientationIndex,out var pose),"tray pose");
                    Require(pose.Equals(piece.Pose),"exact target lattice coordinate");
                    Require(drag.Update(11,pose,2)&&drag.Release(11)==SpatialDropResult.Placed,"snap and place");
                }
                Require(puzzle.IsComplete(build),"complete model via camera projection");
                Require(SpatialBuildSave.TryEncode(build,out var save),"save");
                var restored=puzzle.CreateBuild();
                Require(SpatialBuildSave.TryLoad(save,restored)&&puzzle.IsComplete(restored),"restore completed model");
                Require(build.Undo()&&!puzzle.IsComplete(build)&&build.Redo()&&puzzle.IsComplete(build),"undo and redo");
                Debug.Log("BRICKORA_SPATIAL_UNITY_AUDIT_PASSED (camera projection, 24 orientations, drag commits, completion, save and undo)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(rootObject);
                UnityEngine.Object.DestroyImmediate(targetTexture);
            }
        }

        static void Aim(Camera camera,Transform root,Vector3 world)
        {
            camera.transform.position=world-root.forward*12f;
            camera.transform.rotation=Quaternion.LookRotation(root.forward,root.up);
        }

        static void CheckProjection(Camera camera,Transform root)
        {
            var basis=new SpatialPose(new SpatialPoint(300,-200,150));
            Vector3 pivot=SpatialDragProjection.LocalPosition(basis);
            Vector3 world=root.TransformPoint(pivot);
            Aim(camera,root,world);
            Vector2 center=camera.WorldToScreenPoint(world);
            Vector2 pickup=center+new Vector2(34,-22);
            Require(SpatialDragProjection.TryBegin(camera,root,pickup,pivot,true,out var projection),"pickup offset");
            Require(projection.TryPose(pickup,0,out var original)&&original.Equals(basis),"pickup must not jump");
            Vector3 delta=new Vector3(.7f,-.4f,0);
            Vector2 screen2=camera.WorldToScreenPoint(root.TransformPoint(pivot+delta));
            // Both projected points are on the same root-local Z plane.
            Require(SpatialDragProjection.TryBegin(camera,root,center,pivot,false,out var free),"free projection");
            Require(free.TryPose(screen2,0,out var moved)&&moved.Position.Equals(new SpatialPoint(370,-240,150)),"free plane motion");
            Require(!free.TryPose(screen2,-1,out _),"invalid orientation");
            Vector3 deeper=pivot+new Vector3(.5f,.25f,2);
            Vector2 deepScreen=camera.WorldToScreenPoint(root.TransformPoint(deeper));
            Require(free.TryPoseAtDepth(deepScreen,0,deeper,out var deepPose)&&deepPose.Position.Equals(new SpatialPoint(350,-175,350)),"depth assist reaches alternate plane");
            Require(projection.TryPoseAtDepth(pickup,0,pivot,out var depthPickup)&&depthPickup.Equals(basis),"depth assist preserves pickup offset");
            for(int i=0;i<24;i++)
            {
                var pose=new SpatialPose(default,i);
                Quaternion rotation=SpatialDragProjection.LocalRotation(pose);
                var orientation=pose.Orientation;
                Require((rotation*Vector3.right-Direction(orientation.X)).sqrMagnitude<1e-6f,"rotation right "+i);
                Require((rotation*Vector3.up-Direction(orientation.Y)).sqrMagnitude<1e-6f,"rotation up "+i);
                Require((rotation*Vector3.forward-Direction(orientation.Z)).sqrMagnitude<1e-6f,"rotation forward "+i);
            }
        }

        static void CheckSceneViewCache()
        {
            var cache=new SpatialSceneViewCache();
            var ordered=new System.Collections.Generic.List<GameObject>();
            var created=new System.Collections.Generic.List<GameObject>();
            int allocations=0,releases=0;
            var catalog=SpatialCatalog.Standard;
            Require(catalog.TryCreate("One",1,Ink.Red,new SpatialPose(default),out var first),"cache first part");
            Require(catalog.TryCreate("One",2,Ink.Blue,new SpatialPose(new SpatialPoint(100,0,0)),out var second),"cache second part");
            Require(catalog.TryCreate("One",1,Ink.Red,new SpatialPose(new SpatialPoint(200,0,0),5),out var moved),"cache moved part");
            Require(catalog.TryCreate("One",1,Ink.Blue,new SpatialPose(default),out var replacement),"cache reused ID");
            GameObject Create(SpatialPart part)
            {
                var view=new GameObject("Spatial cache audit "+part.Id){hideFlags=HideFlags.HideAndDontSave};
                created.Add(view);allocations++;return view;
            }
            void Release(GameObject view){releases++;UnityEngine.Object.DestroyImmediate(view);}
            try
            {
                cache.Sync(new[]{first,second},Create,_=>null,Release,ordered);
                var original=ordered[0];var other=ordered[1];
                Require(allocations==2&&releases==0,"initial allocation");
                cache.Sync(new[]{second,moved},Create,_=>null,Release,ordered);
                Require(allocations==2&&releases==0&&ordered[0]==other&&ordered[1]==original,"move and reorder reuse views");
                Require((original.transform.localPosition-SpatialDragProjection.LocalPosition(moved.Pose)).sqrMagnitude<1e-6f,"move updates pose");
                Require(Quaternion.Angle(original.transform.localRotation,SpatialDragProjection.LocalRotation(moved.Pose))<.05f,"move updates orientation");
                cache.Sync(new[]{replacement},Create,_=>null,Release,ordered);
                Require(allocations==3&&releases==2&&ordered.Count==1&&ordered[0]!=original,"reused ID with different color replaces view");
                cache.Sync(Array.Empty<SpatialPart>(),Create,_=>null,Release,ordered);
                Require(allocations==3&&releases==3&&ordered.Count==0,"empty snapshot retires remaining views");
            }
            finally
            {
                foreach(var view in created)if(view!=null)UnityEngine.Object.DestroyImmediate(view);
                cache.Forget();
            }
        }

        static void CheckQuarterTurns()
        {
            var reached=new System.Collections.Generic.HashSet<int>{0};
            var queue=new System.Collections.Generic.Queue<int>();queue.Enqueue(0);
            while(queue.Count>0)
            {
                int current=queue.Dequeue();
                foreach(bool tilt in new[]{false,true})
                {
                    int next=SpatialDragProjection.QuarterTurn(current,tilt);
                    var from=SpatialDragProjection.LocalRotation(new SpatialPose(default,current));
                    var to=SpatialDragProjection.LocalRotation(new SpatialPose(default,next));
                    var expected=Quaternion.AngleAxis(90,tilt?Vector3.right:Vector3.up)*from;
                    Require(Quaternion.Angle(expected,to)<.05f,"quarter turn is exactly 90 degrees");
                    int repeated=current;
                    for(int i=0;i<4;i++)repeated=SpatialDragProjection.QuarterTurn(repeated,tilt);
                    Require(repeated==current,"four turns return original orientation");
                    if(reached.Add(next))queue.Enqueue(next);
                }
            }
            Require(reached.Count==24,"turn and tilt reach all orientations");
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
#endif
