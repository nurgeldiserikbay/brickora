using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using Brickora.ParallelFeedback;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;
using UiImage = UnityEngine.UIElements.Image;

namespace Brickora
{
    // Small reactions that make building feel good: bricks bounce in, chips
    // fly, right moves in a row play a rising tune, buttons spring. Everything
    // here is decoration: Reduced motion switches the movement off.
    public sealed partial class BrickoraGame
    {
        // ---------------------------------------------------------------
        // Buttons and cards
        // ---------------------------------------------------------------
        static float EaseOutBack(float t){t=Mathf.Clamp01(t)-1f;return 1f+t*t*(2.6f*t+1.6f);}
        static void Ease(VisualElement e,float seconds,EasingMode mode,params string[] properties)
        {
            var names=new List<StylePropertyName>();foreach(var p in properties)names.Add(p);
            e.style.transitionProperty=names;e.style.transitionDuration=new List<TimeValue>{new TimeValue(seconds)};
            e.style.transitionTimingFunction=new List<EasingFunction>{new EasingFunction(mode)};
        }
        static void SetScale(VisualElement e,float s)=>e.style.scale=new UnityEngine.UIElements.Scale(new Vector3(s,s,1));

        // Press feel shared by every button: sink under the finger, spring back, click.
        void Springy(UiButton b,bool click=true)
        {
            Ease(b,.18f,EasingMode.EaseOutBack,"scale");
            b.RegisterCallback<PointerDownEvent>(_=>{if(!reducedMotion)SetScale(b,.93f);},TrickleDown.TrickleDown);
            void Release()=>SetScale(b,1f);
            b.RegisterCallback<PointerUpEvent>(_=>Release(),TrickleDown.TrickleDown);b.RegisterCallback<PointerLeaveEvent>(_=>Release());
            b.RegisterCallback<PointerCaptureOutEvent>(_=>Release());b.RegisterCallback<UnityEngine.UIElements.PointerCancelEvent>(_=>Release());
            if(click)b.clicked+=()=>{Play(false);if(haptics)HapticFeedback.Select();};
        }

        // One quick bump for a number that changed.
        void Kick(VisualElement e)
        {
            if(reducedMotion||e==null)return;
            e.style.transitionDuration=new List<TimeValue>{new TimeValue(0)};SetScale(e,1.35f);
            e.schedule.Execute(()=>{Ease(e,.35f,EasingMode.EaseOutBack,"scale");SetScale(e,1f);}).StartingIn(40);
        }
        // Gentle endless movement; t is in seconds.
        void Idle(VisualElement e,Action<float> move)
        {
            e.schedule.Execute(()=>{if(!reducedMotion)move(Time.unscaledTime);}).Every(33);
        }
        // Card entrance: 0 while closed, then an eased 0..1 (a little over 1 on the way).
        float modelOpened=-1,pauseOpened=-1,finishOpened=-1;
        float Entrance(ref float opened,bool open,float seconds=.32f)
        {
            if(!open){opened=-1;return 0;}
            if(opened<0)opened=Time.unscaledTime;
            return reducedMotion?1f:EaseOutBack((Time.unscaledTime-opened)/seconds);
        }
        static void Appear(VisualElement card,float k){SetScale(card,Mathf.LerpUnclamped(.86f,1f,k));card.style.opacity=Mathf.Clamp01(.25f+k);}

        // ---------------------------------------------------------------
        // Tune: one soft note, played at rising pitches
        // ---------------------------------------------------------------
        AudioSource chimeSource;AudioClip chimeClip;
        static readonly int[] tune={0,2,4,7,9,12,14,16,19,21,24};
        void Chime(int step,float gain=.5f)=>ChimeNote(tune[Mathf.Clamp(step,0,tune.Length-1)],gain);
        void ChimeNote(int semitones,float gain)
        {
            if(!sound||volume<=0)return;
            if(chimeSource==null){chimeSource=gameObject.AddComponent<AudioSource>();chimeSource.playOnAwake=false;}
            if(chimeClip==null)
            {
                const int rate=44100;var data=new float[(int)(rate*.6f)];
                for(int i=0;i<data.Length;i++)
                {
                    float t=i/(float)rate,w=2f*Mathf.PI*523.25f*t,end=Mathf.Clamp01((.6f-t)/.05f);
                    data[i]=Mathf.Min(1f,t/.003f)*end*(.42f*Mathf.Sin(w)*Mathf.Exp(-t*7f)+.16f*Mathf.Sin(w*4f)*Mathf.Exp(-t*26f)+.05f*Mathf.Sin(w*10f)*Mathf.Exp(-t*60f));
                }
                chimeClip=AudioClip.Create("Brickora chime",data.Length,1,rate,false);chimeClip.SetData(data,0);
            }
            chimeSource.pitch=Mathf.Pow(2f,semitones/12f);chimeSource.PlayOneShot(chimeClip,volume*gain);
        }

        // Three stars climb over the victory tune, which is in C sharp major.
        void StarSound(int star)=>ChimeNote(star==0?8:star==1?13:17,.45f);

        // ---------------------------------------------------------------
        // Bricks
        // ---------------------------------------------------------------
        struct Pop{public Transform view;public Vector3 rest;public float start,seconds,height,squash;}
        readonly List<Pop> pops=new List<Pop>();
        BrickBurst burst,puffs;Material smokeMaterial;
        int combo;

        void CreateJuice()
        {
            burst=gameObject.AddComponent<BrickBurst>();burst.Initialize(ChipMesh(.10f,-2),9,150);
            puffs=gameObject.AddComponent<BrickBurst>();puffs.Initialize(ChipMesh(.42f,-3),9,48);
            smokeMaterial=MakeMaterial(new Color(.96f,.97f,1f),.15f);
        }
        // Own meshes: Unity's ready-made ones carry lightmap UVs, which the
        // toy shader reads as spinning wheels.
        Mesh ChipMesh(float radius,int key){var mesh=RoundedBox(Vector3.one,radius);meshes[new Vector3(0,0,key)]=mesh;return mesh;}
        void ClearPops()
        {
            foreach(var p in pops)if(p.view!=null){p.view.localPosition=p.rest;p.view.localScale=Vector3.one;}
            pops.Clear();
        }
        void UpdatePops()
        {
            for(int i=pops.Count-1;i>=0;i--)
            {
                var p=pops[i];
                if(p.view==null||!p.view.gameObject.activeInHierarchy){if(p.view!=null){p.view.localPosition=p.rest;p.view.localScale=Vector3.one;}pops.RemoveAt(i);continue;}
                float k=(Time.unscaledTime-p.start)/p.seconds;if(k<0)continue;
                if(k>=1){p.view.localPosition=p.rest;p.view.localScale=Vector3.one;pops.RemoveAt(i);continue;}
                float wide=p.squash*Mathf.Sin(k*Mathf.PI*2.5f)*(1f-k);
                p.view.localPosition=p.rest+Vector3.up*(p.height*Mathf.Sin(k*Mathf.PI)*(1f-k));p.view.localScale=new Vector3(1f+wide,1f-wide,1f+wide);
            }
        }

        // Called after a brick was placed or moved. Tells right from wrong by
        // the guide's alignment, which accepts any order and any rotation of
        // the whole model.
        void ReactToBrick(int id)
        {
            var view=spatialViews.View(id);if(view==null)return;
            SpatialPart part=null;foreach(var p in spatialBuild.Parts)if(p.Id==id)part=p;
            if(part==null)return;
            var box=SpatialBoundsOf(new[]{part});var state=spatialGuideState;bool right=completed||state==null||state.Aligned||!Contains(state.Misplaced,id);
            if(!reducedMotion)
            {
                if(!completed)pops.Add(new Pop{view=view.transform,rest=SpatialDragProjection.LocalPosition(part.Pose),start=Time.unscaledTime+.085f,seconds=.34f,height=0,squash=.13f});
                var foot=buildRoot.TransformPoint(new Vector3(box.center.x,box.min.y,box.center.z));float radius=new Vector2(box.extents.x,box.extents.z).magnitude;
                if(contactPulse!=null)contactPulse.Trigger(foot,radius*1.15f,false);
                if(right)burst.Puff(foot,radius,materials[part.Ink],9);
            }
            // Every brick is in and the model still differs: nothing is left
            // in the tray to try, so show at once which bricks to move.
            if(!completed&&BuildCount==TargetCount&&state!=null&&!state.Aligned&&state.Misplaced.Count>0)
            {
                combo=0;ShowWrong(state.Misplaced);message=AllInMessage(state.Misplaced);return;
            }
            if(!right)
            {
                combo=0;if(!completed)message="Hmm, the model looks different there. Turn it or move it.";return;
            }
            combo++;Chime(combo-1,.38f);
            string cheer=Cheer(combo);if(cheer!=null&&!completed)ShowPraise(cheer,buildRoot.TransformPoint(new Vector3(box.center.x,box.max.y,box.center.z)));
            if(!completed)message=BuildCount==TargetCount?"All bricks are in. Compare with the model.":cheer!=null?"Great! Drag the next brick.":"It fits! Drag the next brick.";
        }
        static bool Contains(IReadOnlyList<int> list,int value){for(int i=0;i<list.Count;i++)if(list[i]==value)return true;return false;}
        static string Cheer(int count)
        {
            switch(count){case 2:return "Nice!";case 4:return "Great!";case 6:return "Super!";case 9:return "Awesome!";}
            return count>9&&count%5==0?count+" in a row!":null;
        }

        int celebrationNotes;
        bool Celebrating=>completed&&!reducedMotion&&Time.unscaledTime-celebrationStart<actSeconds;

        // ---------------------------------------------------------------
        // Praise over a brick
        // ---------------------------------------------------------------
        Label praise;float praiseStart=-10;Vector2 praiseAt;
        void CreatePraise()
        {
            praise=OnSky(ToyLabel("",36,Color.white));praise.pickingMode=PickingMode.Ignore;praise.style.display=DisplayStyle.None;
            buildHud.Add(praise);
        }
        void ShowPraise(string text,Vector3 world)
        {
            if(praise==null||buildCamera==null)return;praise.text=text;praiseStart=Time.unscaledTime;praiseAt=HudPoint(buildCamera.WorldToScreenPoint(world));
        }
        void UpdatePraise(float w)
        {
            float t=Time.unscaledTime-praiseStart;bool on=t<1.1f&&!completed&&!modelOverlayOpen&&!pauseOpen;
            praise.style.display=on?DisplayStyle.Flex:DisplayStyle.None;if(!on)return;
            float width=60+praise.text.Length*20f;
            HudPosition(praise,Mathf.Clamp(praiseAt.x-width*.5f,8,w-width-8),Mathf.Max(buildRect.y+4,praiseAt.y-70-(reducedMotion?0:26f*t)),width,48);
            float s=reducedMotion?1f:Mathf.LerpUnclamped(.3f,1f,EaseOutBack(t/.25f));SetScale(praise,s);praise.style.opacity=Mathf.Clamp01((1.1f-t)*4f);
        }

        // ---------------------------------------------------------------
        // First level: a hand shows where every brick goes
        // ---------------------------------------------------------------
        VisualElement handCarry;UiImage handBrick;
        IReadOnlyList<SpatialPart> handSnapshot;SpatialPart handPart;float handIdle;
        Texture2D HandArt()=>ToyTexture("hand",96,112,(x,y)=>
        {
            float Capsule(float ax,float ay,float bx,float by,float r){var p=new Vector2(x-ax,y-ay);var d=new Vector2(bx-ax,by-ay);return (p-d*Mathf.Clamp01(Vector2.Dot(p,d)/Mathf.Max(.01f,d.sqrMagnitude))).magnitude-r;}
            // One raised finger, three folded ones, a thumb and the palm.
            float d_=Mathf.Min(Capsule(34,16,36,60,10),Mathf.Min(Capsule(53,50,53,64,9),Mathf.Min(Capsule(69,54,68,66,9),Capsule(83,60,81,70,8))));
            d_=Mathf.Min(d_,Mathf.Min(Capsule(14,62,34,84,9),Capsule(46,78,66,80,22)));
            var c=d_>-4f?Toy.Navy:Color.Lerp(Color.white,Toy.Hex(0xdfe8f8),y/112f);c.a=Mathf.Clamp01(.5f-d_);return c;
        });
        void CreateHand()
        {
            handCarry=new VisualElement();handCarry.pickingMode=PickingMode.Ignore;handCarry.style.position=Position.Absolute;handCarry.style.width=96;handCarry.style.height=96;handCarry.style.display=DisplayStyle.None;buildHud.Add(handCarry);
            handBrick=new UiImage{scaleMode=ScaleMode.ScaleToFit};handBrick.pickingMode=PickingMode.Ignore;HudPosition(handBrick,8,0,64,64);handCarry.Add(handBrick);
            var hand=new UiImage{image=HandArt(),scaleMode=ScaleMode.ScaleToFit};hand.pickingMode=PickingMode.Ignore;HudPosition(hand,30,34,48,56);handCarry.Add(hand);
        }
        // Lesson 1: carry a brick. Lesson 2, after the first brick: swipe the
        // empty space to look around. Then the hand carries on with bricks.
        void UpdateHand()
        {
            bool busy=level!=0||completed||IsCollected(0)||spatialPointer>=0||dragging||pinching||modelOverlayOpen||pauseOpen||HasPreview||spatialActiveId>0&&BuildCount==0||buildCamera==null;
            if(busy){handCarry.style.display=DisplayStyle.None;handIdle=Time.unscaledTime;return;}
            if(!ReferenceEquals(handSnapshot,spatialBuild.Parts))
            {
                handSnapshot=spatialBuild.Parts;handPart=null;
                var state=spatialGuideState;
                if(state!=null&&state.Aligned&&spatialGuide.TryHint(spatialBuild,state,out var next)){handPart=next;selected=VisualPart(next);spatialOrientation=0;}
            }
            float t=Time.unscaledTime-handIdle-.8f;bool look=BuildCount==1&&!lookedAround;
            handBrick.style.display=look?DisplayStyle.None:DisplayStyle.Flex;
            if(look)
            {
                const string swipe="Swipe the empty space to look around.";if(message!=swipe)message=swipe;if(t<0){handCarry.style.display=DisplayStyle.None;return;}
                float swing=reducedMotion?.5f:.5f-.5f*Mathf.Cos(t*2.6f);handCarry.style.display=DisplayStyle.Flex;handCarry.style.opacity=.95f;
                handCarry.style.left=Mathf.Lerp(buildRect.center.x-120,buildRect.center.x+50,swing);handCarry.style.top=buildRect.yMax-170;return;
            }
            if(BuildCount==0&&message!="Drag a brick from the tray.")message="Drag a brick from the tray.";
            if(handPart==null||t<0||!hudParts.TryGetValue(VisualPart(handPart),out var card)||!(card.button.worldBound.width>0)){handCarry.style.display=DisplayStyle.None;return;}
            var from=buildHud.WorldToLocal(card.button.worldBound.center);var to=HudPoint(buildCamera.WorldToScreenPoint(buildRoot.TransformPoint(SpatialBoundsOf(new[]{handPart}).center)));
            // Reach, carry, let go, pause.
            float phase=reducedMotion?.75f:Mathf.Repeat(t,2.4f)/2.4f,move=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.62f,phase));
            var at=Vector2.Lerp(from,to,move);
            handCarry.style.display=DisplayStyle.Flex;handCarry.style.left=at.x-40;handCarry.style.top=at.y-32;
            handCarry.style.opacity=reducedMotion?.9f:Mathf.Min(Mathf.InverseLerp(0,.1f,phase),1f-Mathf.InverseLerp(.8f,.92f,phase));
            handBrick.image=SpatialThumbnail(VisualPart(handPart));SetScale(handBrick,Mathf.Lerp(1f,1.25f,move));
        }

        // ---------------------------------------------------------------
        // Hint: the brick to build breathes on its place until it is tapped
        // ---------------------------------------------------------------
        bool HintShown=>SpatialMode&&spatialPending!=null&&!spatialTapPoint.HasValue&&ghost!=null;
        void UpdateHintGlow()
        {
            if(HintShown&&!reducedMotion)ghost.transform.localScale=Vector3.one*(1f+.035f*(.5f+.5f*Mathf.Sin(Time.unscaledTime*6f)));
        }
        bool HintHit(Vector2 point)
        {
            if(!HintShown)return false;
            var ray=buildCamera.ScreenPointToRay(SpatialScreen(point));var box=SpatialBoundsOf(new[]{spatialPending});
            var bounds=new Bounds(buildRoot.TransformPoint(box.center),box.size);bounds.Expand(.25f);return bounds.IntersectRay(ray);
        }

        void DestroyJuice(){if(chimeClip!=null)Destroy(chimeClip);if(smokeMaterial!=null)Destroy(smokeMaterial);foreach(var clip in voices.Values)if(clip!=null)Destroy(clip);}
    }
}
