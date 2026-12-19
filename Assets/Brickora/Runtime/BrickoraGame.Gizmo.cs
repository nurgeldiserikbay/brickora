using System;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using Brickora.ParallelFeedback;
using VisualElement = UnityEngine.UIElements.VisualElement;
using UiButton = UnityEngine.UIElements.Button;

namespace Brickora
{
    // Tap a placed brick to pick it. Three coloured rings then show the axes
    // through its centre, and the round button sitting on each ring turns the
    // brick a quarter turn about that axis. Drag the brick to move it; the
    // small button under it puts it back in the box.
    public sealed partial class BrickoraGame
    {
        static readonly Vector3[] GizmoAxes={Vector3.right,Vector3.up,Vector3.forward};
        static readonly Color[] GizmoColours={new Color(.93f,.26f,.29f),new Color(.16f,.70f,.33f),new Color(.18f,.46f,.95f)};
        static readonly Color[] GizmoRims={new Color(.66f,.12f,.16f),new Color(.07f,.45f,.18f),new Color(.08f,.27f,.66f)};
        static readonly string[] GizmoNames={"Turn around the red ring","Turn around the green ring","Turn around the blue ring"};
        // Where each ring's button prefers to sit, in panel directions (y down):
        // red on top, green to the right, blue to the left.
        static readonly Vector2[] GizmoSides={new Vector2(0,-1),new Vector2(1,0),new Vector2(-1,0)};
        const int GizmoSamples=36;
        const float GizmoButton=46;

        GameObject gizmoRoot;
        readonly Transform[] gizmoRings=new Transform[3];
        readonly Material[] gizmoMaterials=new Material[3];
        Mesh gizmoTorus;
        VisualElement gizmoLayer;
        readonly UiButton[] gizmoButtons=new UiButton[3];
        UiButton gizmoRemove;

        void EnsureGizmo()
        {
            if(gizmoRoot==null&&buildRoot!=null)
            {
                gizmoRoot=new GameObject("Brick turn rings");gizmoRoot.layer=buildRoot.gameObject.layer;
                gizmoRoot.transform.SetParent(buildRoot,false);
                gizmoTorus=TorusMesh(1f,.05f,56,8);
                for(int i=0;i<3;i++)
                {
                    var ring=new GameObject("Ring "+i);ring.layer=gizmoRoot.layer;ring.transform.SetParent(gizmoRoot.transform,false);
                    ring.AddComponent<MeshFilter>().sharedMesh=gizmoTorus;
                    gizmoMaterials[i]=MakeMaterial(GizmoColours[i],.2f);
                    var renderer=ring.AddComponent<MeshRenderer>();renderer.sharedMaterial=gizmoMaterials[i];
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                    // The torus lies flat (axis up); point its axis along the turn axis.
                    ring.transform.localRotation=Quaternion.FromToRotation(Vector3.up,GizmoAxes[i]);
                    gizmoRings[i]=ring.transform;
                }
                gizmoRoot.SetActive(false);
            }
            if(gizmoLayer==null&&buildHud!=null&&hudScene!=null)
            {
                gizmoLayer=new VisualElement();gizmoLayer.pickingMode=PickingMode.Ignore;gizmoLayer.style.position=Position.Absolute;
                gizmoLayer.style.left=0;gizmoLayer.style.top=0;gizmoLayer.style.right=0;gizmoLayer.style.bottom=0;
                buildHud.Insert(buildHud.IndexOf(hudScene)+1,gizmoLayer);
                for(int i=0;i<3;i++)
                {
                    int axis=i;
                    var b=CandyButton(gizmoLayer,GizmoNames[i],()=>TurnActiveAbout(axis),GizmoColours[i],GizmoRims[i],GizmoButton,GizmoButton,"Spin");
                    b.style.position=Position.Absolute;gizmoButtons[i]=b;
                }
                gizmoRemove=CandyButton(gizmoLayer,"Put back in the box",RemoveActivePart,Color.white,Toy.Hex(0x9fb4d8),38,38,"Remove",18,Toy.Hex(0xd8343f));
                gizmoRemove.style.position=Position.Absolute;
            }
        }

        void UpdateSpatialGizmo(bool hudVisible)
        {
            var part=hudVisible&&SpatialMode&&!completed&&spatialPointer<0&&stageCelebration<0&&buildCamera!=null?ActivePlacedPart():null;
            if(part==null)
            {
                if(gizmoRoot!=null&&gizmoRoot.activeSelf)gizmoRoot.SetActive(false);
                if(gizmoLayer!=null)gizmoLayer.style.display=DisplayStyle.None;
                return;
            }
            EnsureGizmo();if(gizmoRoot==null||gizmoLayer==null)return;
            gizmoRoot.SetActive(true);gizmoLayer.style.display=DisplayStyle.Flex;

            Vector3 min=Vector3.positiveInfinity,max=Vector3.negativeInfinity;
            foreach(var b in part.Bounds){min=Vector3.Min(min,PointVector(b.Min));max=Vector3.Max(max,PointVector(b.Max));}
            var centre=(min+max)*.5f;var half=(max-min)*.5f;
            gizmoRoot.transform.localPosition=centre;

            var centrePanel=HudPoint(buildCamera.WorldToScreenPoint(buildRoot.TransformPoint(centre)));
            float lowest=centrePanel.y;
            for(int i=0;i<3;i++)
            {
                var a=GizmoAxes[i];
                // Ring just outside the brick's outline in the plane it turns in.
                var inPlane=new Vector3(a.x!=0?0:half.x,a.y!=0?0:half.y,a.z!=0?0:half.z);
                float radius=inPlane.magnitude+.22f;
                gizmoRings[i].localScale=Vector3.one*radius;
                var rotation=gizmoRings[i].localRotation;
                Vector2 best=centrePanel;float bestScore=float.NegativeInfinity;
                for(int s=0;s<GizmoSamples;s++)
                {
                    float t=s*Mathf.PI*2f/GizmoSamples;
                    var local=centre+rotation*new Vector3(Mathf.Cos(t)*radius,0,Mathf.Sin(t)*radius);
                    var screen=buildCamera.WorldToScreenPoint(buildRoot.TransformPoint(local));
                    if(screen.z<=0)continue;
                    var point=HudPoint(screen);lowest=Mathf.Max(lowest,point.y);
                    float score=Vector2.Dot(point-centrePanel,GizmoSides[i]);
                    if(score>bestScore){bestScore=score;best=point;}
                }
                PlaceGizmoButton(gizmoButtons[i],best+GizmoSides[i]*6,GizmoButton);
            }
            gizmoRemove.SetEnabled(spatialBuild.CanRemove(part.Id));gizmoRemove.style.opacity=spatialBuild.CanRemove(part.Id)?1f:.5f;
            PlaceGizmoButton(gizmoRemove,new Vector2(centrePanel.x,lowest+30),38);
        }

        void PlaceGizmoButton(VisualElement b,Vector2 centre,float size)
        {
            // Keep every button on the scene, clear of the left tools and the right rail.
            float x=Mathf.Clamp(centre.x-size*.5f,buildRect.xMin+56,buildRect.xMax-RailWidth-size-4);
            float y=Mathf.Clamp(centre.y-size*.5f,buildRect.yMin+4+StepPathSpace,buildRect.yMax-size-4);
            HudPosition(b,x,y,size,size);
        }

        // Screen pixels (origin bottom-left) to build-HUD units (origin top-left).
        Vector2 HudPoint(Vector3 screen)=>new Vector2((screen.x-uiOrigin.x)/uiScale,(Screen.height-uiOrigin.y-screen.y)/uiScale);

        void TurnActiveAbout(int axis)
        {
            if(completed||ActivePlacedPart()==null)return;
            TurnPlacedPart(GizmoAxes[axis],"Turned!");
        }

        void RemoveActivePart()
        {
            var part=ActivePlacedPart();if(part==null||completed)return;
            if(!spatialBuild.CanRemove(part.Id)){Cue(FeedbackEnvelope.Cue.Invalid);message="Take off the bricks on top of it first.";return;}
            var visual=VisualPart(part);
            if(spatialBuild.Remove(part.Id))
            {
                spatialActiveId=0;CancelEffects();completed=false;Rebuild();Persist();Cue(FeedbackEnvelope.Cue.Remove);
                selected=visual;trayReveal=true;message="Back in the box. Drag it in again any time.";
            }
        }

        void SelectSpatialPart(int id)
        {
            spatialActiveId=id;ClearPreview();spatialTapPoint=null;restartConfirm=false;
            if(id>0)message="Tap a coloured button to turn it, or drag it somewhere else.";
        }

        static Mesh TorusMesh(float major,float minor,int segments,int sides)
        {
            var vertices=new Vector3[(segments+1)*(sides+1)];var normals=new Vector3[vertices.Length];
            var triangles=new int[segments*sides*6];int v=0,t=0;
            for(int i=0;i<=segments;i++)
            {
                float u=i*Mathf.PI*2f/segments;var ring=new Vector3(Mathf.Cos(u),0,Mathf.Sin(u));
                for(int j=0;j<=sides;j++)
                {
                    float w=j*Mathf.PI*2f/sides;var n=ring*Mathf.Cos(w)+Vector3.up*Mathf.Sin(w);
                    vertices[v]=ring*major+n*minor;normals[v]=n;v++;
                }
            }
            for(int i=0;i<segments;i++)for(int j=0;j<sides;j++)
            {
                int a=i*(sides+1)+j,b=a+sides+1;
                triangles[t++]=a;triangles[t++]=a+1;triangles[t++]=b;
                triangles[t++]=b;triangles[t++]=a+1;triangles[t++]=b+1;
            }
            var mesh=new Mesh{name="Brickora turn ring",vertices=vertices,normals=normals,triangles=triangles};
            mesh.RecalculateBounds();return mesh;
        }

        void DestroyGizmo()
        {
            foreach(var m in gizmoMaterials)if(m!=null)Destroy(m);
            if(gizmoTorus!=null)Destroy(gizmoTorus);
        }
    }
}
