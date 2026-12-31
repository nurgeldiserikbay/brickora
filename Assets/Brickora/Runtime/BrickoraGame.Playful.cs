using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;
using UiImage = UnityEngine.UIElements.Image;

namespace Brickora
{
    // The build screen: the toy world fills the whole display, and the controls
    // float on it. All art is generated at runtime, so the HUD needs no texture
    // assets; the only imported assets are the fonts.
    public sealed partial class BrickoraGame
    {
        static class Toy
        {
            public static readonly Color SkyTop=Hex(0x3f9ff0), SkyBottom=Hex(0x9fdcff);
            public static readonly Color Navy=Hex(0x1d2b5a), Ink=Hex(0x22305e);
            public static readonly Color Red=Hex(0xd93644), RedRim=Hex(0x9e1f2c);
            public static readonly Color Yellow=Hex(0xffc928), YellowRim=Hex(0xc98f00);
            public static readonly Color Blue=Hex(0x3b82f6), BlueRim=Hex(0x1f55b8);
            public static readonly Color Purple=Hex(0x9b5de5), PurpleRim=Hex(0x6a32b0);
            public static readonly Color Orange=Hex(0xf47c20), OrangeRim=Hex(0xa94d0a);
            public static readonly Color Green=Hex(0x1f9e3a), GreenRim=Hex(0x12672a);
            public static readonly Color Done=Hex(0x2fbf4f), Current=Hex(0xe86a00), Locked=Hex(0xb9c3d6);
            public static readonly Color Box=Hex(0x3d63e0), BoxRim=Hex(0x2440a8), BoxStud=Hex(0x5079f0);
            public static readonly Color Card=Color.white, CardRim=Hex(0xc9d3ea);
            public static Color Hex(int rgb)=>new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f);
        }

        Font toyFont;
        bool toyFontLoaded;
        readonly Dictionary<string,Texture2D> toyArt=new Dictionary<string,Texture2D>();

        bool starsDirty=true;int starCache;
        // The best stars of every level together; only ever grows.
        int Stars
        {
            get
            {
                // Daily figures add a bonus star each.
                if(starsDirty){starsDirty=false;starCache=DailyStars;for(int i=0;i<catalogCount;i++)starCache+=StarsOf(i);}
                return starCache;
            }
        }

        void ApplyToyFont(VisualElement root)
        {
            if(!toyFontLoaded){toyFontLoaded=true;toyFont=Resources.Load<Font>("Fonts/Fredoka-SemiBold");}
            if(toyFont!=null)root.style.unityFontDefinition=new StyleFontDefinition(FontDefinition.FromFont(toyFont));
        }

        static void Fill(VisualElement e,float left,float top,float right,float bottom)
        {
            e.style.position=Position.Absolute;e.style.left=left;e.style.top=top;e.style.right=right;e.style.bottom=bottom;
        }
        static void Margins(VisualElement e,float value)
        {
            e.style.marginLeft=value;e.style.marginRight=value;e.style.marginTop=value;e.style.marginBottom=value;
        }
        static void Border(VisualElement e,float width,Color color)
        {
            e.style.borderLeftWidth=width;e.style.borderRightWidth=width;e.style.borderTopWidth=width;e.style.borderBottomWidth=width;
            e.style.borderLeftColor=color;e.style.borderRightColor=color;e.style.borderTopColor=color;e.style.borderBottomColor=color;
        }
        static Label ToyLabel(string text,float size,Color color)
        {
            var label=HomeLabel(text,size,color,true);label.style.whiteSpace=WhiteSpace.NoWrap;label.style.overflow=Overflow.Hidden;
            label.style.textOverflow=TextOverflow.Ellipsis;Margins(label,0);label.style.paddingLeft=0;label.style.paddingRight=0;label.style.paddingTop=0;label.style.paddingBottom=0;
            return label;
        }

        Texture2D ToyTexture(string name,int width,int height,Func<float,float,Color> shade)
        {
            if(toyArt.TryGetValue(name,out var cached))return cached;
            // Drawn at 3x the design size, with mipmaps: phone screens show this art
            // at roughly 3 pixels per design unit, so 1x art looked soft and pixelated.
            int k=width<=8?1:ArtScale,tw=width*k,th=height*k;
            var texture=new Texture2D(tw,th,TextureFormat.RGBA32,true){name="Brickora toy "+name,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=1};
            var pixels=new Color32[tw*th];
            // Texture rows run bottom-up; shade() receives top-down design coordinates.
            for(int y=0;y<th;y++)for(int x=0;x<tw;x++)pixels[(th-1-y)*tw+x]=shade((x+.5f)/k,(y+.5f)/k);
            texture.SetPixels32(pixels);texture.Apply(true,true);toyArt[name]=texture;return texture;
        }
        static float Ellipse(float x,float y,float cx,float cy,float rx,float ry)
        {
            float u=(x-cx)/rx,v=(y-cy)/ry;return (Mathf.Sqrt(u*u+v*v)-1)*Mathf.Min(rx,ry);
        }
        static float StarDistance(float x,float y,float cx,float cy,float outer,float inner,out bool inside)
        {
            var p=new Vector2(x-cx,y-cy);inside=false;float edge=float.MaxValue;
            var star=new Vector2[10];for(int i=0;i<10;i++){float a=(-90+i*36)*Mathf.Deg2Rad,r=i%2==0?outer:inner;star[i]=new Vector2(Mathf.Cos(a)*r,Mathf.Sin(a)*r);}
            for(int i=0,j=9;i<10;j=i++){
                var a=star[j];var b=star[i];var ab=b-a;edge=Mathf.Min(edge,Vector2.Distance(p,a+ab*Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude)));
                if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside?-edge:edge;
        }
        Texture2D StarArt()=>ToyTexture("star",96,96,(x,y)=>{
            float d=StarDistance(x,y,48,51,44,20,out _);
            var fill=Color.Lerp(Toy.Hex(0xfff09a),Toy.Hex(0xffb800),y/96f);
            var c=d>-6?Toy.Hex(0xe07b00):fill;c.a=Mathf.Clamp01(.5f-d);return c;
        });

        // ---------------------------------------------------------------
        // Build screen
        // ---------------------------------------------------------------
        const float HudHeaderHeight=68, TrayHeight=158, ShowcaseFooterHeight=112;
        UiButton hudPause,hudFit;VisualElement hudSteps,hudTip,hudToast,hudCarry;UiImage hudCarryArt;Label hudTipText,hudToastTitle,hudToastNext,hudTrayEmpty;
        readonly List<VisualElement> stepFills=new List<VisualElement>();int stepsKey=-1;
        bool viewTouched,lookedAround;float lastEditAt;

        void CreatePlayfulHud()
        {
            buildHud.Clear();wrongMarks.Clear();
            hudScene=new VisualElement();buildHud.Add(hudScene);RegisterBuildSceneInput();

            // Header, straight on the sky: pause, name with the steps, hint.
            hudHeader=HudRow();hudHeader.style.alignItems=Align.Center;hudHeader.style.paddingLeft=Kit.Edge;hudHeader.style.paddingRight=Kit.Edge;hudHeader.pickingMode=PickingMode.Ignore;buildHud.Add(hudHeader);
            hudPause=Press(hudHeader,null,"Pause",OpenPause,Kit.Cream,50,50);hudPause.tooltip="Pause";
            var words=new VisualElement{pickingMode=PickingMode.Ignore};words.style.flexGrow=1;words.style.flexBasis=0;words.style.minWidth=0;words.style.marginLeft=12;words.style.marginRight=12;words.style.alignItems=Align.Center;hudHeader.Add(words);
            hudName=OnSky(ToyLabel("",21,Color.white));hudName.style.height=28;hudName.style.maxWidth=Length.Percent(100);words.Add(hudName);
            hudSteps=HudRow();hudSteps.pickingMode=PickingMode.Ignore;hudSteps.style.height=8;hudSteps.style.marginTop=3;hudSteps.style.width=Length.Percent(100);hudSteps.style.maxWidth=210;words.Add(hudSteps);
            hudHint=Press(hudHeader,null,"Hint",ShowHint,Kit.Sun,50,50);hudHint.tooltip="Hint";
            CreateFreeHud(hudHeader);

            // A step was finished: a short note slides over the name.
            hudToast=HudRow();hudToast.pickingMode=PickingMode.Ignore;hudToast.style.position=Position.Absolute;hudToast.style.alignItems=Align.Center;hudToast.style.paddingLeft=12;hudToast.style.paddingRight=18;hudToast.style.display=DisplayStyle.None;buildHud.Add(hudToast);Sheet(hudToast,24);
            var tick=new VisualElement{pickingMode=PickingMode.Ignore};tick.style.width=32;tick.style.height=32;tick.style.flexShrink=0;tick.style.alignItems=Align.Center;tick.style.justifyContent=Justify.Center;tick.style.backgroundColor=Kit.Leaf;RoundElement(tick,16);hudToast.Add(tick);
            var check=SymbolLabel("Check",20,Color.white);if(check!=null)tick.Add(check);
            var note=new VisualElement{pickingMode=PickingMode.Ignore};note.style.marginLeft=10;note.style.flexShrink=1;note.style.minWidth=0;hudToast.Add(note);
            hudToastTitle=ToyLabel("",17,Kit.Ink);hudToastTitle.style.height=22;hudToastTitle.style.unityTextAlign=TextAnchor.MiddleLeft;note.Add(hudToastTitle);
            hudToastNext=Text("",13,Kit.Soft);hudToastNext.style.height=17;hudToastNext.style.unityTextAlign=TextAnchor.MiddleLeft;note.Add(hudToastNext);

            // Undo, redo and "whole model" on the right, above the tray.
            hudActions=HudRow();hudActions.pickingMode=PickingMode.Ignore;hudActions.style.position=Position.Absolute;buildHud.Add(hudActions);
            hudFit=Press(hudActions,null,"Reset view",ResetView,Kit.Cream,46,46);hudFit.tooltip="Whole model";hudFit.style.marginRight=8;
            hudUndo=Press(hudActions,null,"Undo",Undo,Kit.Cream,46,46);hudUndo.tooltip="Undo";hudUndo.style.marginRight=8;
            hudRedo=Press(hudActions,null,"Redo",Redo,Kit.Cream,46,46);hudRedo.tooltip="Redo";

            // Bricko speaks up only when there is something new to say.
            hudTip=HudRow();hudTip.pickingMode=PickingMode.Ignore;hudTip.style.position=Position.Absolute;hudTip.style.alignItems=Align.Center;hudTip.style.paddingLeft=4;hudTip.style.paddingRight=16;hudTip.style.paddingTop=5;hudTip.style.paddingBottom=5;buildHud.Add(hudTip);Sheet(hudTip,22);
            var face=BrickoView(44,44,true);face.style.marginRight=6;hudTip.Add(face);
            hudTipText=Text("",14,Kit.Ink);hudTipText.style.whiteSpace=WhiteSpace.Normal;hudTipText.style.overflow=Overflow.Visible;hudTipText.style.unityTextAlign=TextAnchor.MiddleLeft;hudTipText.style.flexShrink=1;hudTip.Add(hudTipText);hudInstruction=hudTipText;

            // Tray: a sheet of cream paper with the parts lying on it.
            hudFooter=new VisualElement();buildHud.Add(hudFooter);var sheet=Sheet(hudFooter,30,Toy.Hex(0xf8f0e1));sheet.style.bottom=-320;
            hudTray=new TrayStrip();Fill(hudTray,0,10,0,0);hudFooter.Add(hudTray);
            hudTrayEmpty=Text("All bricks are in, but some don't match the model. Tap the bulb to see which.",15,Kit.Soft);hudTrayEmpty.style.whiteSpace=WhiteSpace.Normal;Fill(hudTrayEmpty,40,0,40,0);hudTrayEmpty.style.display=DisplayStyle.None;hudFooter.Add(hudTrayEmpty);

            CreateBrickBar();CreatePraise();
            hudCarry=new VisualElement{pickingMode=PickingMode.Ignore};hudCarry.style.position=Position.Absolute;hudCarry.style.width=112;hudCarry.style.height=112;hudCarry.style.display=DisplayStyle.None;buildHud.Add(hudCarry);
            hudCarryArt=new UiImage{scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};Fill(hudCarryArt,0,0,0,0);hudCarry.Add(hudCarryArt);
            CreateHand();CreateBrickMenu();CreateModelWindow();CreateMenuCards();
        }

        void RegisterBuildSceneInput()
        {
            hudScene.RegisterCallback<PointerDownEvent>(e=>{
                if(!RetainedHudActive||pinching||e.button!=0||hudPointer>=0||spatialPointer>=0)return;
                hudPointer=e.pointerId;PointerCaptureHelper.CapturePointer(hudScene,e.pointerId);
                if(SpatialMode&&BeginSpatialScene(e.pointerId,new Vector2(e.localPosition.x,e.localPosition.y))){e.StopPropagation();return;}
                dragging=true;moved=false;restartConfirm=false;startPointer=lastPointer=new Vector2(e.localPosition.x,e.localPosition.y);
                e.StopPropagation();
            });
            hudScene.RegisterCallback<UnityEngine.UIElements.PointerMoveEvent>(e=>{
                if(hudPointer!=e.pointerId||pinching)return;
                if(SpatialMode&&spatialPointer==e.pointerId){UpdateSpatialPointer(e.pointerId,new Vector2(e.localPosition.x,e.localPosition.y));e.StopPropagation();return;}
                if(!dragging)return;
                var p=new Vector2(e.localPosition.x,e.localPosition.y);var d=p-lastPointer;lastPointer=p;
                if(Vector2.Distance(p,startPointer)>9)moved=true;
                if(moved){viewTouched=lookedAround=true;yaw=Mathf.Repeat(yaw+d.x*.65f,360);pitch=Mathf.Clamp(pitch+d.y*.45f,15,78);}
                e.StopPropagation();
            });
            hudScene.RegisterCallback<PointerUpEvent>(e=>{
                if(hudPointer!=e.pointerId)return;
                if(SpatialMode&&spatialPointer==e.pointerId){EndSpatialPointer(e.pointerId,new Vector2(e.localPosition.x,e.localPosition.y));CancelHudPointer();e.StopPropagation();return;}
                var p=new Vector2(e.localPosition.x,e.localPosition.y);
                bool tap=dragging&&!pinching&&!moved&&Vector2.Distance(p,startPointer)<=9;
                CancelHudPointer();
                if(tap&&buildRect.Contains(p)&&!BuildControls().Contains(p))PickBuildPosition(p);
                e.StopPropagation();
            });
            hudScene.RegisterCallback<PointerCaptureOutEvent>(_=>{if(spatialPointer==hudPointer)CancelSpatialPointer();hudPointer=-1;dragging=false;});
            hudScene.RegisterCallback<UnityEngine.UIElements.PointerCancelEvent>(_=>CancelHudPointer());
            hudScene.RegisterCallback<UnityEngine.UIElements.WheelEvent>(e=>{if(spatialPointer>=0){e.StopPropagation();return;}zoomTouched=viewTouched=true;zoom=Mathf.Clamp(zoom+e.delta.y*.36f*ZoomStep,MinZoom,MaxZoom);e.StopPropagation();});
        }

        // Runtime panels have no theme stylesheet, so a ScrollView's viewport
        // does not clip by itself and its cards draw over neighbouring UI.
        static void ClipScroll(ScrollView scroll){scroll.style.overflow=Overflow.Hidden;scroll.contentViewport.style.overflow=Overflow.Hidden;}
        // A finished model gets the whole screen, then shares it with the result sheet.
        float PlayfulFooterHeight
        {
            get
            {
                if(!completed)return TrayHeight;
                if(Celebrating)return Mathf.Lerp(TrayHeight,24,Mathf.SmoothStep(0,1,(Time.unscaledTime-celebrationStart)/.45f));
                float t=reducedMotion||finishOpened<0?reducedMotion?1:0:Mathf.SmoothStep(0,1,(Time.unscaledTime-finishOpened)/.5f);return Mathf.Lerp(24,safeArea.width>safeArea.height?24:FinishSheetHeight+30,t);
            }
        }
        Rect PlayfulToolsRect=>new Rect(Kit.Edge,buildRect.y+2,PipSize,ModelWindowActive&&!modelOverlayOpen?PipSize:0);

        void LayoutPlayfulHud(float w,float h,float footerHeight)
        {
            float away=completed?reducedMotion?1:Mathf.SmoothStep(0,1,(Time.unscaledTime-celebrationStart)/.35f):0;
            bool busy=modelOverlayOpen;
            hudHeader.style.display=busy||away>=1?DisplayStyle.None:DisplayStyle.Flex;hudHeader.style.opacity=1-away;HudPosition(hudHeader,0,6,w,56);
            HudPosition(hudScene,0,0,w,h-footerHeight);
            hudActions.style.display=busy||away>=1?DisplayStyle.None:DisplayStyle.Flex;hudActions.style.opacity=1-away;hudActions.style.right=Kit.Edge;hudActions.style.top=h-TrayHeight-12-46;
            hudFooter.style.display=busy||away>=1?DisplayStyle.None:DisplayStyle.Flex;HudPosition(hudFooter,0,h-TrayHeight+(TrayHeight+40)*away,w,TrayHeight);
            LayoutModelWindow(w,h);
            LayoutMenuCards(w,h);
        }

        // One bar: a segment per step, filled as its bricks go in.
        void UpdateSteps()
        {
            int count=StagedLevel?spatialPuzzle.Stages.Count:1,key=level*64+count;
            if(key!=stepsKey)
            {
                stepsKey=key;hudSteps.Clear();stepFills.Clear();
                for(int i=0;i<count;i++)
                {
                    var track=new VisualElement{pickingMode=PickingMode.Ignore};track.style.flexGrow=1;track.style.flexBasis=0;track.style.height=7;track.style.backgroundColor=new Color(.12f,.18f,.36f,.22f);RoundElement(track,3.5f);track.style.overflow=Overflow.Hidden;if(i>0)track.style.marginLeft=4;hudSteps.Add(track);
                    var fill=new VisualElement{pickingMode=PickingMode.Ignore};fill.style.height=7;RoundElement(fill,3.5f);Ease(fill,.35f,EasingMode.EaseOutCubic,"width");track.Add(fill);stepFills.Add(fill);
                }
            }
            int now=CurrentStage;
            for(int i=0;i<stepFills.Count;i++)
            {
                float part=completed||StagedLevel&&i<now?1f:StagedLevel?i>now||spatialGuideState==null?0:spatialGuideState.StageMatched/(float)Mathf.Max(1,spatialGuideState.StageCount):BuildCount/(float)Mathf.Max(1,TargetCount);
                stepFills[i].style.width=Length.Percent(100f*Mathf.Clamp01(part));stepFills[i].style.backgroundColor=part>=1f?Color.white:Kit.Sun;
            }
        }

        // ---------------------------------------------------------------
        // Tips and the "step done" note
        // ---------------------------------------------------------------
        // Said while a player learns; later only news is worth a bubble.
        static readonly HashSet<string> routine=new HashSet<string>
        {
            "Drag a brick from the tray.","Drag a brick from the box.","Drag the next brick into place.","It fits! Drag the next brick.","Great! Drag the next brick.",
            "Release to connect.","Move closer to an open connection.","Drag the selected brick into the scene.","Drag a brick to continue.","Action undone.","Action restored.","Turned! Tap again to keep turning.","Tipped! Tap again to keep turning.",
            "Turned! Now drag it in.","Tilted! Now drag it in.","Back in the tray.","Turn it, flip it, or drag it somewhere else.","Drag a brick into the scene.",
        };
        string tipShown="";float tipAt=-10;
        void UpdateTip(float w,float h)
        {
            string text=restartConfirm?"":message??"";
            if(text!=tipShown){tipShown=text;tipAt=Time.unscaledTime;}
            bool learning=level==0&&!IsCollected(0),muted=!learning&&routine.Contains(text);
            float age=Time.unscaledTime-tipAt,stay=learning?8f:4.2f,show=Mathf.Clamp01(age/.18f)*Mathf.Clamp01((stay-age)/.35f);
            bool on=!muted&&text.Length>0&&show>0&&!completed&&!modelOverlayOpen&&!pauseOpen&&brickBarShown<=0&&spatialPointer<0;
            hudTip.style.display=on?DisplayStyle.Flex:DisplayStyle.None;if(!on)return;
            if(hudTipText.text!=text)hudTipText.text=text;
            // While the hand teaches, its path runs from the tray up into the
            // scene, so the words wait at the top, beside the model.
            if(learning)
            {
                float left=Kit.Edge+(ModelWindowActive?PipSize+10:0);
                hudTip.style.left=left;hudTip.style.top=buildRect.y+2;hudTip.style.bottom=StyleKeyword.Auto;hudTip.style.maxWidth=w-left-Kit.Edge;
            }
            else{hudTip.style.left=Kit.Edge;hudTip.style.top=StyleKeyword.Auto;hudTip.style.bottom=TrayHeight+12;hudTip.style.maxWidth=w-Kit.Edge*2-112-(hudFit.resolvedStyle.display==DisplayStyle.Flex?54:0);}
            hudTip.style.opacity=show;
            hudTip.style.translate=new Translate(0,reducedMotion?0:(1-Mathf.Clamp01(age/.18f))*(learning?-10:10),0);
        }

        float toastAt=-10;
        void ShowStageDone(int stage)
        {
            if(!StagedLevel||stage<=0||stage>=spatialPuzzle.Stages.Count||hudToast==null)return;
            toastAt=Time.unscaledTime;hudToastTitle.text=spatialPuzzle.Stages[stage-1].Name+" done!";hudToastNext.text="Next: "+spatialPuzzle.Stages[stage].Name;
            StartCoroutine(StageTune());if(haptics)HapticFeedback.Snap();
            if(reducedMotion)return;
            // The finished step hops once.
            var range=spatialPuzzle.Stages[stage-1];var box=spatialBuildBounds;
            var kinds=new HashSet<Part>();for(int i=range.Start;i<range.Start+range.Count;i++)kinds.Add(VisualPart(spatialPuzzle.Target[i]));
            foreach(var part in spatialBuild.Parts)
            {
                var view=spatialViews.View(part.Id);if(view==null||!kinds.Contains(VisualPart(part))||pops.Exists(p=>p.view==view.transform))continue;
                pops.Add(new Pop{view=view.transform,rest=SpatialDragProjection.LocalPosition(part.Pose),start=Time.unscaledTime+.2f+(PointVector(part.Bounds[0].Min).y-box.min.y)*.06f,seconds=.42f,height=.32f,squash=.05f});
            }
        }
        System.Collections.IEnumerator StageTune()
        {
            foreach(int note in new[]{2,4,7}){yield return new WaitForSecondsRealtime(.11f);Chime(note,.4f);}
        }
        void UpdateToast(float w)
        {
            float t=Time.unscaledTime-toastAt;const float stay=2.6f;bool on=t<stay&&!completed&&!modelOverlayOpen&&!pauseOpen;
            hudToast.style.display=on?DisplayStyle.Flex:DisplayStyle.None;if(!on)return;
            float width=Mathf.Min(250,w-150),k=reducedMotion?1:EaseOutBack(t/.35f)*Mathf.Clamp01((stay-t)/.25f);
            HudPosition(hudToast,(w-width)*.5f,4,width,58);hudToast.style.translate=new Translate(0,-76*(1-k),0);
            hudName.parent.style.opacity=1-Mathf.Clamp01(k);
        }

        // ---------------------------------------------------------------
        // Tray
        // ---------------------------------------------------------------
        sealed class TrayItem{public UiButton button;public VisualElement glow;public UiImage image;public Label count;public int shown=-1;public float leaving=-1;}
        const float TrayCell=98;
        // The tray's own strip instead of a ScrollView: on touch screens the
        // ScrollView takes the finger for itself, so a swipe that starts on a
        // brick never scrolled. Few parts sit centred; many scroll and glide.
        sealed class TrayStrip:VisualElement
        {
            readonly VisualElement row=new VisualElement{pickingMode=PickingMode.Ignore};
            float offset;public float Velocity;
            public TrayStrip()
            {
                style.overflow=Overflow.Hidden;pickingMode=PickingMode.Ignore;
                row.style.position=Position.Absolute;row.style.top=0;row.style.bottom=0;row.style.left=0;row.style.flexDirection=FlexDirection.Row;row.style.paddingLeft=10;row.style.paddingRight=10;
                hierarchy.Add(row);
            }
            public override VisualElement contentContainer=>row;
            public float Max=>Mathf.Max(0,row.layout.width-layout.width);
            public float Offset{get=>offset;set{offset=Mathf.Clamp(value,0,Max);Place();}}
            public void Place()
            {
                float w=layout.width,content=row.layout.width;if(!(w>0)||!(content>0))return;
                offset=Mathf.Clamp(offset,0,Max);row.style.left=content<=w?Mathf.Round((w-content)*.5f):-offset;
            }
            public void Glide(float dt)
            {
                if(Mathf.Abs(Velocity)<20f){Velocity=0;Place();return;}
                float before=offset;Offset=offset+Velocity*dt;Velocity*=Mathf.Exp(-4.5f*dt);if(offset==before)Velocity=0;
            }
            public void Reveal(VisualElement child)
            {
                float left=child.layout.x,right=left+child.layout.width,w=layout.width;if(!(w>0))return;
                if(left-offset<0)Offset=left-10;else if(right-offset>w)Offset=right-w+10;
            }
            // The chosen part in the middle, with its neighbours either side.
            public void Centre(VisualElement child)
            {
                float w=layout.width;if(!(w>0))return;Offset=child.layout.x+child.layout.width*.5f-w*.5f;
            }
        }
        Texture2D SoftDot()=>ToyTexture("soft-dot",64,64,(x,y)=>{float d=1f-new Vector2(x-32,y-32).magnitude/32f;return new Color(.24f,.18f,.10f,Mathf.SmoothStep(0,1,Mathf.Clamp01(d))*.42f);});
        void RebuildHudTray()
        {
            hudTray.Clear();hudParts.Clear();hudLevelIndex=level;
            foreach(var part in trayParts)
            {
                var p=part;var b=new UiButton(()=>Select(p)){text=""};b.tooltip=p.TrayLabel;b.style.width=TrayCell;b.style.height=TrayHeight-16;b.style.flexShrink=0;Margins(b,0);Pad(b,0);Border(b,0,Color.clear);b.style.backgroundColor=Color.clear;b.style.backgroundImage=StyleKeyword.None;b.style.overflow=Overflow.Visible;
                Ease(b,.24f,EasingMode.EaseInOut,"width","opacity");
                var item=new TrayItem{button=b};
                item.glow=new VisualElement{pickingMode=PickingMode.Ignore};HudPosition(item.glow,4,4,TrayCell-8,TrayHeight-28);item.glow.style.backgroundColor=Toy.Hex(0xffe7a6);RoundElement(item.glow,24);Ease(item.glow,.2f,EasingMode.EaseOutBack,"scale","opacity");b.Add(item.glow);
                var shade=new UiImage{image=SoftDot(),scaleMode=ScaleMode.StretchToFill,pickingMode=PickingMode.Ignore};HudPosition(shade,15,74,TrayCell-30,24);b.Add(shade);
                item.image=new UiImage{image=Thumbnail(p),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};HudPosition(item.image,5,6,TrayCell-10,TrayCell-10);Ease(item.image,.22f,EasingMode.EaseOutBack,"scale","translate");b.Add(item.image);
                var size=Text(p.TrayLabel,p.TrayLabel.Length>13?10:p.TrayLabel.Length>9?11:13,Kit.Soft);HudPosition(size,0,100,TrayCell,18);b.Add(size);
                item.count=ToyLabel("",15,Kit.Ink);item.count.style.position=Position.Absolute;item.count.style.top=6;item.count.style.right=6;item.count.style.height=24;item.count.style.minWidth=30;item.count.style.paddingLeft=7;item.count.style.paddingRight=7;item.count.style.backgroundColor=Color.white;RoundElement(item.count,12);b.Add(item.count);
                hudTray.Add(b);hudParts[p]=item;RegisterSpatialTray(b,p);
            }
            hudTray.Velocity=0;hudTray.Offset=0;
        }
        void UpdateTray()
        {
            if(hudLevelIndex!=level)RebuildHudTray();
            bool any=false;
            foreach(var pair in hudParts)
            {
                var p=pair.Key;var item=pair.Value;int count=RemainingPart(p);
                // A later step's parts leave the tray like used ones and come back with their step.
                if(stageFilter&&StagedLevel&&!stageKinds.Contains(p)&&!(spatialPointer>=0&&spatialHeld.Equals(p)))count=0;
                any|=count>0;
                bool held=spatialPointer>=0&&spatialMoved&&spatialFromTray&&spatialHeld.Equals(p);
                if(count!=item.shown)
                {
                    bool first=item.shown<0;item.shown=count;item.count.text="×"+count;item.count.style.display=count>1&&!Sandbox?DisplayStyle.Flex:DisplayStyle.None;item.button.SetEnabled(count>0);
                    if(count>0){item.leaving=-1;item.button.style.display=DisplayStyle.Flex;item.button.style.width=TrayCell;item.button.style.opacity=1;if(!first)Kick(item.count);}
                    else if(first||reducedMotion){item.button.style.display=DisplayStyle.None;}
                    else{item.leaving=Time.unscaledTime;item.button.style.width=0;item.button.style.opacity=0;}
                }
                if(item.leaving>=0&&Time.unscaledTime-item.leaving>.27f){item.leaving=-1;item.button.style.display=DisplayStyle.None;}
                bool chosen=p.Equals(selected)&&trayPicked&&count>0;
                item.image.image=SpatialThumbnail(p);
                item.glow.style.opacity=chosen?1:0;SetScale(item.glow,chosen?1f:.8f);
                SetScale(item.image,held?.82f:chosen&&!reducedMotion?1.1f:1f);item.image.style.opacity=held&&count==1?.25f:1f;
                item.image.style.translate=new Translate(0,chosen&&!held&&!reducedMotion?-5:0,0);
            }
            hudTray.style.display=any?DisplayStyle.Flex:DisplayStyle.None;hudTrayEmpty.style.display=!any&&!completed&&hudParts.Count>0?DisplayStyle.Flex:DisplayStyle.None;
            if(spatialPointer<0&&trayReveal&&hudParts.TryGetValue(selected,out var item2)&&item2.button.layout.width>0&&hudTray.layout.width>0){hudTray.Velocity=0;if(Sandbox)hudTray.Centre(item2.button);else hudTray.Reveal(item2.button);trayReveal=false;}
            if(trayPending<0||!trayScrolling)hudTray.Glide(Time.unscaledDeltaTime);
        }

        // The part between tray and scene: drawn flat under the finger, and
        // flying home when it was let go where it cannot stay.
        Vector2 carryFrom,carryAt;float carryBack=-10;Part carryPart;
        void UpdateCarry()
        {
            float t=(Time.unscaledTime-carryBack)/.26f;bool holding=spatialPointer>=0&&spatialMoved&&spatialFromTray&&ghost==null,back=!reducedMotion&&t<1f;
            if(!holding&&!back){hudCarry.style.display=DisplayStyle.None;return;}
            float scale=1.15f;
            if(holding){carryAt=Lifted(spatialLastPoint);carryPart=spatialHeld;}
            else
            {
                if(!hudParts.TryGetValue(carryPart,out var item)||!(item.button.worldBound.width>0)){hudCarry.style.display=DisplayStyle.None;return;}
                float k=1f-Mathf.Pow(1f-t,3f);var home=buildHud.WorldToLocal(item.button.worldBound.center)-new Vector2(0,18);carryAt=Vector2.Lerp(carryFrom,home,k)-new Vector2(0,Mathf.Sin(k*Mathf.PI)*34f);scale=Mathf.Lerp(1.15f,.8f,k);
            }
            hudCarryArt.image=SpatialThumbnail(carryPart);hudCarry.style.display=DisplayStyle.Flex;hudCarry.style.left=carryAt.x-56;hudCarry.style.top=carryAt.y-56;SetScale(hudCarry,scale);
        }
        void SendBack(Part part,Vector2 from){carryPart=part;carryFrom=from;carryBack=Time.unscaledTime;}

        void UpdatePlayfulHud(float w,float h)
        {
            LayoutPlayfulHud(w,h,PlayfulFooterHeight);
            if(hudName.text!=ShownName){hudName.text=ShownName;HeadingFont(hudName);}hudName.parent.style.opacity=1;
            UpdateSteps();UpdateToast(w);UpdateTip(w,h);UpdateBrickBar();UpdateWrong();UpdateFreeHud(w);UpdateBrickMenu(w,h);
            if(completed){hudCarry.style.display=DisplayStyle.None;praise.style.display=DisplayStyle.None;handCarry.style.display=DisplayStyle.None;return;}
            UpdateTray();UpdateCarry();UpdatePraise(w);UpdateHand();
            Usable(hudUndo,BuildCanUndo);Usable(hudRedo,BuildCanRedo);
            hudFit.style.display=zoomTouched||viewTouched?DisplayStyle.Flex:DisplayStyle.None;
            // Stuck for a while: the bulb waves, nothing pops up.
            float idle=Time.unscaledTime-lastEditAt-25f;bool nudge=idle>0&&!reducedMotion&&!modelOverlayOpen&&!HintShown;
            float wave=nudge?Mathf.Repeat(idle,6f):6f;hudHint.style.rotate=new Rotate(wave<.9f?Mathf.Sin(wave*21f)*11f*(1f-wave/.9f):0);
        }
    }
}
