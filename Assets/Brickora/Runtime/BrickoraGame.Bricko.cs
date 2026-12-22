using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using UiImage = UnityEngine.UIElements.Image;

namespace Brickora
{
    // Bricko, the builder: a small figure made of the game's own plastic. He
    // has a camera of his own and is drawn only while he is on screen.
    public sealed partial class BrickoraGame
    {
        const int BrickoLayer=12;
        static readonly Vector3 brickoHome=new Vector3(0,-900,0);
        Transform brickoRoot,brickoHead,brickoLeft,brickoRight;readonly List<Transform> brickoEyes=new List<Transform>();
        Camera brickoCamera;RenderTexture brickoPicture;readonly List<UiImage> brickoViews=new List<UiImage>();float brickoBlink=2,brickoSince;bool brickoShown;

        // A picture of him: the whole figure, or just the face for a bubble.
        UiImage BrickoView(float width,float height,bool face)
        {
            CreateBricko();var view=new UiImage{image=brickoPicture,scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};if(face)view.uv=new Rect(.23f,.44f,.54f,.54f);
            view.style.width=width;view.style.height=height;view.style.flexShrink=0;brickoViews.Add(view);return view;
        }

        void CreateBricko()
        {
            if(brickoRoot!=null)return;
            brickoPicture=new RenderTexture(512,512,16,RenderTextureFormat.ARGB32){antiAliasing=4,name="Bricko"};brickoPicture.Create();
            brickoRoot=Joint("Bricko",null,brickoHome);
            Material red=materials[Ink.Red],yellow=materials[Ink.Yellow],blue=materials[Ink.Blue],azure=materials[Ink.Azure],black=materials[Ink.Black],white=materials[Ink.White],pink=materials[Ink.Pink];
            foreach(int side in new[]{-1,1})
            {
                Box(brickoRoot,new Vector3(side*.44f,.42f,0),new Vector3(.78f,.84f,.95f),.13f,blue);Box(brickoRoot,new Vector3(side*.46f,.15f,-.14f),new Vector3(.86f,.3f,1.25f),.12f,black);
                var arm=Joint("Arm",brickoRoot,new Vector3(side*1.02f,1.82f,0));Box(arm,new Vector3(side*.12f,-.42f,0),new Vector3(.42f,1.02f,.56f),.17f,red);Box(arm,new Vector3(side*.12f,-1.02f,0),new Vector3(.4f,.4f,.46f),.16f,yellow);
                if(side<0)brickoLeft=arm;else brickoRight=arm;
            }
            Box(brickoRoot,new Vector3(0,1.42f,0),new Vector3(1.75f,1.24f,1.02f),.15f,red);
            Disc(brickoRoot,new Vector3(0,1.45f,-.52f),.34f,.34f,white);Disc(brickoRoot,new Vector3(0,1.45f,-.55f),.2f,.2f,azure);
            brickoHead=Joint("Head",brickoRoot,new Vector3(0,2.02f,0));
            Box(brickoHead,new Vector3(0,.80f,0),new Vector3(2.15f,1.56f,1.7f),.24f,yellow);
            // Cap with a peak and one stud: his silhouette.
            Box(brickoHead,new Vector3(0,1.66f,0),new Vector3(2.26f,.42f,1.82f),.16f,azure);Box(brickoHead,new Vector3(0,1.52f,-1.08f),new Vector3(1.7f,.17f,.85f),.08f,azure);Stud(brickoHead,new Vector3(0,1.86f,0),azure,.42f,.22f);
            foreach(int side in new[]{-1,1})
            {
                var eye=Joint("Eye",brickoHead,new Vector3(side*.45f,.92f,-.86f));Disc(eye,Vector3.zero,.17f,.23f,black);Disc(eye,new Vector3(-.05f,.08f,-.03f),.055f,.065f,white);brickoEyes.Add(eye);
                Disc(brickoHead,new Vector3(side*.76f,.52f,-.845f),.14f,.10f,pink);
            }
            for(int i=-4;i<=4;i++){float a=i*13f*Mathf.Deg2Rad;Disc(brickoHead,new Vector3(Mathf.Sin(a)*.42f,.80f-Mathf.Cos(a)*.40f,-.86f),.055f,.055f,black);}
            brickoCamera=MakeCamera("Bricko camera",-3);brickoCamera.enabled=false;brickoCamera.cullingMask=1<<BrickoLayer;brickoCamera.targetTexture=brickoPicture;brickoCamera.backgroundColor=new Color(1,.97f,.9f,0);brickoCamera.allowHDR=false;
            var turn=Quaternion.Euler(7,13,0);brickoCamera.orthographicSize=2.42f;brickoCamera.transform.rotation=turn;brickoCamera.transform.position=brickoHome+new Vector3(0,2.12f,0)-turn*Vector3.forward*12;
        }
        Transform Joint(string name,Transform parent,Vector3 at)
        {
            var t=new GameObject(name).transform;t.gameObject.layer=BrickoLayer;t.SetParent(parent,false);t.localPosition=at;return t;
        }
        // A flat round piece facing the camera.
        void Disc(Transform parent,Vector3 at,float rx,float ry,Material material)
        {
            var t=Joint("Disc",parent,at);t.localRotation=Quaternion.Euler(-90,0,0);t.localScale=new Vector3(rx*2,.03f,ry*2);t.gameObject.AddComponent<MeshFilter>().sharedMesh=CylinderMesh();t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        }

        void UpdateBricko()
        {
            if(brickoRoot==null)return;
            bool shown=helpOpen||RetainedHudActive&&hudTip!=null&&hudTip.style.display.value==DisplayStyle.Flex;
            if(shown&&!brickoShown)brickoSince=Time.unscaledTime;brickoShown=shown;if(!shown)return;
            float t=reducedMotion?.4f:Time.unscaledTime,since=reducedMotion?10:Time.unscaledTime-brickoSince;
            // Says hello, then breathes, looks around and blinks.
            float hello=Mathf.Clamp01(since*5f)*Mathf.Clamp01((2.2f-since)*3f),breath=Mathf.Sin(t*2.2f);
            if(!reducedMotion&&Time.unscaledTime>brickoBlink+.16f)brickoBlink=Time.unscaledTime+Random.Range(1.6f,4.2f);
            float shut=reducedMotion||Time.unscaledTime<brickoBlink?1:Mathf.Abs((Time.unscaledTime-brickoBlink)/.08f-1f);
            foreach(var eye in brickoEyes)eye.localScale=new Vector3(1,Mathf.Max(.12f,shut),1);
            brickoHead.localRotation=Quaternion.Euler(breath*1.5f,Mathf.Sin(t*.7f)*7f,Mathf.Sin(t*1.3f)*3f+hello*6f);brickoHead.localPosition=new Vector3(0,2.02f+breath*.02f,0);
            brickoRight.localRotation=Quaternion.Euler(0,0,8f+breath*2f+hello*(132f+Mathf.Sin(since*15f)*20f));brickoLeft.localRotation=Quaternion.Euler(0,0,-8f-breath*2f);
            brickoRoot.localPosition=brickoHome+Vector3.up*Mathf.Abs(Mathf.Sin(since*6f))*.12f*hello;
            float distance=QualitySettings.shadowDistance;QualitySettings.shadowDistance=20;brickoCamera.Render();QualitySettings.shadowDistance=distance;
            foreach(var view in brickoViews)view.MarkDirtyRepaint();
        }
        void DestroyBricko()
        {
            if(brickoCamera!=null)brickoCamera.targetTexture=null;if(brickoPicture!=null){brickoPicture.Release();Destroy(brickoPicture);}
            if(logoTexture!=null){logoTexture.Release();Destroy(logoTexture);}
        }
    }
}
