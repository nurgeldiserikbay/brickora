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
    // Comfortable controls for the build screen:
    // - icons come from a filled symbol font, so they stay sharp at any size;
    // - the model is always visible in a small window and opens as a card over
    //   the build (no screen switch), where a finger spins it;
    // - tapping a placed brick picks it and shows one small bar with Turn, Tip
    //   and Box; tapping the picked brick again turns it; turns animate.
    public sealed partial class BrickoraGame
    {
        // ---------------------------------------------------------------
        // Symbol icons
        // ---------------------------------------------------------------
        static readonly Dictionary<string,string> Glyphs=new Dictionary<string,string>
        {
            {"Pause","\ue034"},{"Hint","\ue90f"},{"Peek","\uf1ce"},{"Expand","\uf1ce"},{"Close","\ue5cd"},
            {"Undo","\ue166"},{"Redo","\ue15a"},{"Reset view","\uea10"},{"Restart","\uf053"},
            {"Remove","\ue92e"},{"Spin","\ue577"},{"Turn","\ue577"},{"Rotate","\ue577"},{"Tilt","\ue577"},
            {"+","\ue145"},{"−","\ue15b"},{"Home","\ue9b2"},{"Settings","\ue8b8"},{"How to play","\ue8fd"},
            {"Levels","\ue9b0"},{"Play","\ue037"},{"Check","\ue668"},{"Lock","\ue899"},{"Collection","\uf720"},
            {"Tip","\ue577"},{"Back","\ue5c4"},{"Next","\ue5cc"},{"Steps","\ue53b"},{"Bricks","\uf720"},
        };
        Font symbolFont;bool symbolFontLoaded;
        UiButton homeRestart;

        Label SymbolLabel(string icon,float size,Color color)
        {
            if(!symbolFontLoaded){symbolFontLoaded=true;symbolFont=Resources.Load<Font>("Fonts/BrickoraSymbols");}
            if(symbolFont==null||!Glyphs.TryGetValue(icon,out var glyph))return null;
            var label=new Label(glyph);label.pickingMode=PickingMode.Ignore;
            label.style.unityFontDefinition=new StyleFontDefinition(FontDefinition.FromFont(symbolFont));
            label.style.fontSize=size;label.style.color=color;label.style.unityTextAlign=TextAnchor.MiddleCenter;
            label.style.unityFontStyleAndWeight=FontStyle.Normal;
            Margins(label,0);label.style.paddingLeft=0;label.style.paddingRight=0;label.style.paddingTop=0;label.style.paddingBottom=0;
            label.style.flexShrink=0;return label;
        }

        // A soft white surface with a faint navy shadow line under it.
        static void SoftSurface(VisualElement e,float radius)
        {
            e.style.backgroundColor=Color.white;e.style.backgroundImage=StyleKeyword.None;Border(e,0,Color.clear);
            e.style.borderBottomWidth=3;e.style.borderBottomColor=new Color(.11f,.17f,.36f,.16f);RoundElement(e,radius);
        }

        // ---------------------------------------------------------------
        // Model window (picture in picture) and model card
        // ---------------------------------------------------------------
        VisualElement modelPip, modelOverlay, modelCard;
        UiImage modelPipImage, modelCardImage;
        Label modelPipLabel, modelCardTitle, modelCardStep;
        RenderTexture modelTexture;
        bool modelOverlayOpen, modelIntro;
        VisualElement modelCardTop, modelIntroHead, modelIntroMeta, modelIntroStepsChip;
        Label modelIntroLevel, modelIntroTitle, modelIntroBricks, modelIntroSteps, modelCardFoot;
        UiButton modelIntroGo;
        float modelYaw=35, modelPitch=26;
        int modelPointer=-1;Vector2 modelLast;
        static readonly Color ModelBackdrop=new Color(.89f,.95f,1f);

        void CreateModelWindow()
        {
            modelPip=new VisualElement();SoftSurface(modelPip,22);modelPip.style.paddingLeft=8;modelPip.style.paddingRight=8;modelPip.style.paddingTop=8;modelPip.style.paddingBottom=6;buildHud.Add(modelPip);
            modelPipImage=new UiImage{scaleMode=ScaleMode.ScaleAndCrop};modelPipImage.style.height=84;modelPipImage.style.backgroundColor=ModelBackdrop;RoundElement(modelPipImage,14);modelPipImage.style.overflow=Overflow.Hidden;modelPipImage.pickingMode=PickingMode.Ignore;modelPip.Add(modelPipImage);
            modelPipLabel=ToyLabel("",12,Toy.Ink);modelPipLabel.style.height=18;modelPipLabel.style.marginTop=4;modelPipLabel.pickingMode=PickingMode.Ignore;modelPip.Add(modelPipLabel);
            var badge=new VisualElement();badge.pickingMode=PickingMode.Ignore;badge.style.position=Position.Absolute;badge.style.right=-6;badge.style.top=-6;badge.style.width=28;badge.style.height=28;
            badge.style.backgroundColor=Toy.Navy;RoundElement(badge,14);badge.style.alignItems=Align.Center;badge.style.justifyContent=Justify.Center;modelPip.Add(badge);
            var expand=SymbolLabel("Expand",17,Color.white);if(expand!=null)badge.Add(expand);
            modelPip.RegisterCallback<PointerUpEvent>(e=>{if(e.button==0&&RetainedHudActive&&stageCelebration<0){OpenModelCard();e.StopPropagation();}});
            modelPip.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());

            modelOverlay=new VisualElement();Fill(modelOverlay,0,0,0,0);modelOverlay.style.display=DisplayStyle.None;modelOverlay.style.backgroundColor=new Color(.07f,.12f,.27f,.32f);buildHud.Add(modelOverlay);
            modelOverlay.RegisterCallback<PointerUpEvent>(e=>{if(e.target==modelOverlay){CloseModelCard();e.StopPropagation();}});
            modelOverlay.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            modelCard=new VisualElement();SoftSurface(modelCard,28);modelCard.style.position=Position.Absolute;modelCard.style.paddingLeft=14;modelCard.style.paddingRight=14;modelCard.style.paddingTop=12;modelCard.style.paddingBottom=12;modelOverlay.Add(modelCard);
            var top=HudRow();top.style.height=40;top.style.alignItems=Align.Center;top.style.flexShrink=0;modelCard.Add(top);modelCardTop=top;
            // Level start: level chip and a big name instead of the small title row.
            modelIntroHead=new VisualElement();modelIntroHead.style.flexShrink=0;modelIntroHead.style.alignItems=Align.Center;modelIntroHead.pickingMode=PickingMode.Ignore;modelCard.Add(modelIntroHead);
            modelIntroLevel=ToyLabel("",13,Color.white);modelIntroLevel.style.backgroundColor=Toy.Hex(0xef4a57);modelIntroLevel.style.height=24;modelIntroLevel.style.paddingLeft=12;modelIntroLevel.style.paddingRight=12;
            RoundElement(modelIntroLevel,12);modelIntroLevel.style.borderBottomWidth=3;modelIntroLevel.style.borderBottomColor=Toy.Hex(0xb8303b);modelIntroLevel.style.flexShrink=0;modelIntroLevel.style.textOverflow=TextOverflow.Clip;modelIntroLevel.style.minWidth=90;modelIntroHead.Add(modelIntroLevel);
            modelIntroTitle=ToyLabel("",28,Toy.Ink);modelIntroTitle.style.height=38;modelIntroTitle.style.marginTop=4;modelIntroTitle.style.alignSelf=Align.Stretch;modelIntroTitle.style.flexShrink=0;modelIntroHead.Add(modelIntroTitle);
            modelCardTitle=ToyLabel("",18,Toy.Ink);modelCardTitle.style.flexGrow=1;modelCardTitle.style.flexShrink=1;modelCardTitle.style.unityTextAlign=TextAnchor.MiddleLeft;top.Add(modelCardTitle);
            modelCardStep=ToyLabel("",12,Toy.Hex(0x5a6688));modelCardStep.style.backgroundColor=Toy.Hex(0xeef3fb);modelCardStep.style.height=24;modelCardStep.style.paddingLeft=10;modelCardStep.style.paddingRight=10;RoundElement(modelCardStep,12);modelCardStep.style.marginRight=8;top.Add(modelCardStep);
            var close=CandyButton(top,"Close",CloseModelCard,Toy.Hex(0xeef3fb),Toy.Hex(0xd5deee),40,40,"Close",18,Toy.Ink);close.style.borderBottomWidth=0;
            modelCardImage=new UiImage{scaleMode=ScaleMode.ScaleToFit};modelCardImage.style.flexShrink=1;modelCardImage.style.minHeight=60;modelCardImage.style.flexGrow=1;modelCardImage.style.marginTop=8;modelCardImage.style.backgroundColor=ModelBackdrop;RoundElement(modelCardImage,20);modelCardImage.style.overflow=Overflow.Hidden;modelCard.Add(modelCardImage);
            var help=HudRow();help.pickingMode=PickingMode.Ignore;help.style.position=Position.Absolute;help.style.left=0;help.style.right=0;help.style.bottom=10;help.style.height=20;help.style.justifyContent=Justify.Center;help.style.alignItems=Align.Center;modelCardImage.Add(help);
            var spin=SymbolLabel("Spin",16,Toy.Hex(0x5a6688));if(spin!=null){spin.style.marginRight=4;help.Add(spin);}
            var helpText=ToyLabel("Drag to spin the model",12,Toy.Hex(0x5a6688));help.Add(helpText);
            modelIntroMeta=HudRow();modelIntroMeta.style.flexShrink=0;modelIntroMeta.style.height=30;modelIntroMeta.style.marginTop=12;modelIntroMeta.style.justifyContent=Justify.Center;modelIntroMeta.pickingMode=PickingMode.Ignore;modelCard.Add(modelIntroMeta);
            Label Chip(string icon,Color tint,bool last=false)
            {
                var chip=HudRow();chip.style.height=30;chip.style.alignItems=Align.Center;chip.style.paddingLeft=10;chip.style.paddingRight=12;chip.style.backgroundColor=Toy.Hex(0xeef3fb);RoundElement(chip,15);
                if(!last)chip.style.marginRight=8;chip.pickingMode=PickingMode.Ignore;modelIntroMeta.Add(chip);
                var glyph=SymbolLabel(icon,18,tint);if(glyph!=null){glyph.style.marginRight=5;chip.Add(glyph);}
                var text=ToyLabel("",14,Toy.Hex(0x41507a));chip.Add(text);return text;
            }
            modelIntroBricks=Chip("Bricks",Toy.Hex(0xff9a3c));modelIntroSteps=Chip("Steps",Toy.Hex(0x4b8cf7));modelIntroStepsChip=modelIntroSteps.parent;
            var starChip=HudRow();starChip.style.height=30;starChip.style.alignItems=Align.Center;starChip.style.paddingLeft=10;starChip.style.paddingRight=12;starChip.style.backgroundColor=Toy.Hex(0xeef3fb);RoundElement(starChip,15);starChip.pickingMode=PickingMode.Ignore;modelIntroMeta.Add(starChip);
            var starIcon=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit};starIcon.style.width=18;starIcon.style.height=18;starIcon.style.marginRight=5;starIcon.pickingMode=PickingMode.Ignore;starChip.Add(starIcon);
            starChip.Add(ToyLabel("3 stars",14,Toy.Hex(0x41507a)));
            modelIntroGo=WideCandy(modelCard,"Let's build!","Play",CloseModelCard,Toy.Hex(0x34c26a),Toy.Hex(0x23964f),64,26);modelIntroGo.style.marginTop=14;
            modelCardFoot=ToyLabel("Tap outside to keep building",12,Toy.Hex(0x5a6688));modelCardFoot.style.height=22;modelCardFoot.style.flexShrink=0;modelCardFoot.style.marginTop=8;modelCardFoot.pickingMode=PickingMode.Ignore;modelCard.Add(modelCardFoot);
            modelCardImage.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0||modelPointer>=0)return;modelPointer=e.pointerId;modelLast=new Vector2(e.position.x,e.position.y);
                PointerCaptureHelper.CapturePointer(modelCardImage,e.pointerId);e.StopPropagation();
            });
            modelCardImage.RegisterCallback<UnityEngine.UIElements.PointerMoveEvent>(e=>{
                if(e.pointerId!=modelPointer)return;var p=new Vector2(e.position.x,e.position.y);var d=p-modelLast;modelLast=p;
                modelYaw=Mathf.Repeat(modelYaw+d.x*.6f,360);modelPitch=Mathf.Clamp(modelPitch+d.y*.4f,5,80);e.StopPropagation();
            });
            void Release(int id){if(id!=modelPointer)return;modelPointer=-1;if(PointerCaptureHelper.HasPointerCapture(modelCardImage,id))PointerCaptureHelper.ReleasePointer(modelCardImage,id);}
            modelCardImage.RegisterCallback<PointerUpEvent>(e=>{Release(e.pointerId);e.StopPropagation();});
            modelCardImage.RegisterCallback<PointerCaptureOutEvent>(_=>modelPointer=-1);
        }

        void OpenModelCard(){CancelAllPointers();SelectSpatialPart(0);modelIntro=false;modelOverlayOpen=true;}
        void CloseModelCard(){modelOverlayOpen=false;modelIntro=false;goalPending=false;modelPointer=-1;}

        // A level starts on the model card: the whole model, what it takes, and
        // one big button. The old full-screen goal view is only the fallback
        // when the retained build screen is unavailable.
        void BeginLevelIntro()
        {
            if(!SpatialMode||retainedHomeFailed||retainedHudFailed){OpenGoal(true);return;}
            CancelAllPointers();if(viewingGoal)CloseGoal();spatialActiveId=0;ClearPreview();
            modelIntro=true;modelOverlayOpen=true;goalPending=false;modelYaw=35;modelPitch=26;
        }

        bool ModelWindowActive=>RetainedHudActive&&SpatialMode&&!completed&&referenceCamera!=null&&modelPip!=null;

        void LayoutModelWindow(float w,float h,float footerHeight)
        {
            if(modelPip==null)return;
            bool on=ModelWindowActive;
            modelPip.style.display=on&&!modelOverlayOpen?DisplayStyle.Flex:DisplayStyle.None;
            modelOverlay.style.display=on&&modelOverlayOpen?DisplayStyle.Flex:DisplayStyle.None;
            if(!on)return;
            HudPosition(modelPip,12,buildRect.y+8,112,124);
            modelOverlay.style.bottom=modelIntro?0:footerHeight;
            float cardW=Mathf.Min(w-32,420),cardH=Mathf.Min(h-footerHeight-HudHeaderHeight-36,modelIntro?cardW*.72f+240:cardW+110);
            HudPosition(modelCard,(w-cardW)*.5f,HudHeaderHeight+(modelIntro?10:14),cardW,cardH);
            string step=StagedLevel?$"Step {CurrentStage+1} of {spatialPuzzle.Stages.Count}":"Whole model";
            modelPipLabel.text=step;modelCardStep.text=step;modelCardTitle.text=game.Puzzle.Name;
            var intro=modelIntro?DisplayStyle.Flex:DisplayStyle.None;
            modelCardTop.style.display=modelIntro?DisplayStyle.None:DisplayStyle.Flex;
            modelIntroHead.style.display=intro;modelIntroMeta.style.display=intro;modelIntroGo.style.display=intro;
            modelCardFoot.text=modelIntro?"Tap the little picture any time to see it again":"Tap outside to keep building";
            if(modelIntro)
            {
                modelIntroLevel.text=$"LEVEL {level+1}";modelIntroTitle.text=game.Puzzle.Name;
                modelIntroBricks.text=TargetCount==1?"1 brick":$"{TargetCount} bricks";
                int steps=spatialPuzzle.Stages.Count;modelIntroSteps.text=steps==1?"1 step":$"{steps} steps";
                modelIntroStepsChip.style.display=steps>1?DisplayStyle.Flex:DisplayStyle.None;
            }
        }

        // Runs after the main cameras are placed: while the build screen shows,
        // the reference camera renders the model into the window's texture.
        void UpdateModelCamera()
        {
            if(referenceCamera==null)return;
            bool finish=FinishCardActive;
            if(!ModelWindowActive&&!finish)
            {
                if(referenceCamera.targetTexture!=null){referenceCamera.targetTexture=null;referenceCamera.backgroundColor=backdrop;}
                if(buildHud!=null&&!RetainedHudActive&&!modelIntro)modelOverlayOpen=false;
                return;
            }
            int size=modelOverlayOpen||finish?768:320;
            if(modelTexture==null||modelTexture.width!=size||!modelTexture.IsCreated())
            {
                if(referenceCamera.targetTexture==modelTexture)referenceCamera.targetTexture=null;
                if(modelTexture!=null){modelTexture.Release();Destroy(modelTexture);}
                modelTexture=new RenderTexture(size,size,16,RenderTextureFormat.ARGB32){antiAliasing=4,name="Brickora model window"};modelTexture.Create();
                modelPipImage.image=modelTexture;modelCardImage.image=modelTexture;if(finishImage!=null)finishImage.image=modelTexture;
            }
            if(modelPointer<0&&!reducedMotion)modelYaw=Mathf.Repeat(modelYaw+Time.unscaledDeltaTime*(modelOverlayOpen?6f:finish?12f:18f),360);
            var c=referenceCamera;c.enabled=true;c.targetTexture=modelTexture;c.rect=new Rect(0,0,1,1);c.backgroundColor=ModelBackdrop;
            var center=ReferenceOrigin+SpatialCenter(true);
            float extent=Mathf.Max(1.2f,spatialModelExtent);
            c.orthographicSize=extent*.52f;
            float distance=extent*2f+10f;c.farClipPlane=distance*2f+20f;
            c.transform.position=center+Quaternion.Euler(modelPitch,modelYaw,0)*new Vector3(0,0,-distance);c.transform.LookAt(center);
        }

        // ---------------------------------------------------------------
        // Picked brick: highlight, action bar, smooth turns
        // ---------------------------------------------------------------
        VisualElement brickBar;
        UiButton brickTurn, brickTip, brickBox;
        int highlightedId;

        void CreateBrickBar()
        {
            brickBar=HudRow();brickBar.style.position=Position.Absolute;brickBar.style.backgroundColor=Toy.Navy;RoundElement(brickBar,32);
            brickBar.style.paddingLeft=6;brickBar.style.paddingRight=6;brickBar.style.paddingTop=6;brickBar.style.paddingBottom=6;brickBar.style.display=DisplayStyle.None;
            brickBar.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            buildHud.Add(brickBar);
            UiButton Action(string label,Action action,Color fill,Color rim,string icon,float rotate,bool last=false)
            {
                var b=new UiButton(action){text=""};b.tooltip=label;b.style.width=58;b.style.height=58;b.style.flexShrink=0;Margins(b,0);if(!last)b.style.marginRight=6;
                b.style.paddingLeft=0;b.style.paddingRight=0;b.style.paddingTop=0;b.style.paddingBottom=2;b.style.backgroundColor=fill;b.style.backgroundImage=StyleKeyword.None;
                Border(b,0,Color.clear);b.style.borderBottomWidth=3;b.style.borderBottomColor=rim;RoundElement(b,29);b.style.alignItems=Align.Center;b.style.justifyContent=Justify.Center;
                var glyph=SymbolLabel(icon,28,Color.white);if(glyph!=null){glyph.style.height=30;if(rotate!=0)glyph.style.rotate=new UnityEngine.UIElements.Rotate(rotate);b.Add(glyph);}
                var caption=ToyLabel(label,10,Color.white);caption.style.height=13;caption.pickingMode=PickingMode.Ignore;b.Add(caption);
                Pressable(b,reducedMotion);brickBar.Add(b);return b;
            }
            brickTurn=Action("Turn",()=>TurnPicked(false),Toy.Hex(0x2fb862),Toy.Hex(0x1c8a45),"Turn",0);
            brickTip=Action("Tip",()=>TurnPicked(true),Toy.Hex(0x3f86f5),Toy.Hex(0x245fc2),"Tip",-90);
            brickBox=Action("Box",RemovePickedPart,Toy.Hex(0xec4653),Toy.Hex(0xb02532),"Remove",0,true);
            var arrow=new VisualElement();arrow.pickingMode=PickingMode.Ignore;arrow.style.position=Position.Absolute;arrow.style.width=16;arrow.style.height=16;arrow.style.bottom=-6;arrow.style.left=Length.Percent(50);arrow.style.marginLeft=-8;
            arrow.style.backgroundColor=Toy.Navy;arrow.style.rotate=new UnityEngine.UIElements.Rotate(45);RoundElement(arrow,3);brickBar.Insert(0,arrow);
        }

        void UpdateBrickBar()
        {
            var part=RetainedHudActive&&SpatialMode&&!completed&&spatialPointer<0&&stageCelebration<0&&!modelOverlayOpen&&buildCamera!=null?ActivePlacedPart():null;
            int id=part!=null?part.Id:0;
            if(id!=highlightedId){if(highlightedId>0&&spatialViews!=null)RestoreSpatialMaterials();highlightedId=id;}
            if(brickBar==null)return;
            if(part==null){brickBar.style.display=DisplayStyle.None;return;}
            spatialViews.SetMaterial(id,GhostMaterial(part.Ink));
            Vector3 min=Vector3.positiveInfinity,max=Vector3.negativeInfinity;
            foreach(var b in part.Bounds){min=Vector3.Min(min,PointVector(b.Min));max=Vector3.Max(max,PointVector(b.Max));}
            // Sit the bar above the highest projected corner of the brick.
            float top=float.PositiveInfinity,cx=0;int n=0;
            for(int i=0;i<8;i++)
            {
                var corner=new Vector3((i&1)==0?min.x:max.x,(i&2)==0?min.y:max.y,(i&4)==0?min.z:max.z);
                var screen=buildCamera.WorldToScreenPoint(buildRoot.TransformPoint(corner));if(screen.z<=0)continue;
                var p=HudPoint(screen);top=Mathf.Min(top,p.y);cx+=p.x;n++;
            }
            if(n==0){brickBar.style.display=DisplayStyle.None;return;}
            cx/=n;const float barW=6+58*3+6*2+6,barH=70;
            float x=Mathf.Clamp(cx-barW*.5f,8,buildRect.xMax-barW-8);
            float y=Mathf.Clamp(top-barH-14,buildRect.yMin+4,buildRect.yMax-barH-4);
            // Keep clear of the model window in the top-left corner.
            if(ModelWindowActive&&!modelOverlayOpen){var pip=PlayfulToolsRect;if(y<pip.yMax+6&&x<pip.xMax+8)x=Mathf.Min(pip.xMax+8,buildRect.xMax-barW-8);}
            brickBar.style.display=DisplayStyle.Flex;HudPosition(brickBar,x,y,barW,barH);
            bool canRemove=spatialBuild.CanRemove(id);brickBox.SetEnabled(canRemove);brickBox.style.opacity=canRemove?1f:.45f;
        }

        // Screen pixels (origin bottom-left) to build-HUD units (origin top-left).
        Vector2 HudPoint(Vector3 screen)=>new Vector2((screen.x-uiOrigin.x)/uiScale,(Screen.height-uiOrigin.y-screen.y)/uiScale);

        // Tip turns about the floor axis that runs most across the screen, so
        // the brick always tips toward or away from the player.
        Vector3 TipAxis()
        {
            if(buildCamera==null)return Vector3.right;
            var right=buildRoot.InverseTransformDirection(buildCamera.transform.right);
            return Mathf.Abs(right.x)>=Mathf.Abs(right.z)?(right.x>=0?Vector3.right:Vector3.left):(right.z>=0?Vector3.forward:Vector3.back);
        }

        void TurnPicked(bool tip)
        {
            if(completed||ActivePlacedPart()==null)return;
            TurnPlacedPart(tip?TipAxis():Vector3.up,tip?"Tipped!":"Turned!");
        }

        void RemovePickedPart()
        {
            var part=ActivePlacedPart();if(part==null||completed)return;
            if(!spatialBuild.CanRemove(part.Id)){Cue(FeedbackEnvelope.Cue.Invalid);message="Take off the bricks on top of it first.";return;}
            var visual=VisualPart(part);
            if(spatialBuild.Remove(part.Id))
            {
                spatialActiveId=0;highlightedId=0;CancelEffects();completed=false;Rebuild();Persist();Cue(FeedbackEnvelope.Cue.Remove);
                selected=visual;trayReveal=true;message="Back in the box.";
            }
        }

        void SelectSpatialPart(int id)
        {
            spatialActiveId=id;ClearPreview();spatialTapPoint=null;restartConfirm=false;
            message=id>0?"Turn it, tip it, or drag it somewhere else.":"Drag a brick from the box.";
        }

        // Turn animation: the core snaps at once; the view eases from the old
        // pose to the new one with a small hop.
        readonly List<(Transform view,Vector3 fromPosition,Quaternion fromRotation,Vector3 toPosition,Quaternion toRotation,float start)> turnTweens=
            new List<(Transform,Vector3,Quaternion,Vector3,Quaternion,float)>();
        const float TurnSeconds=.22f;

        void BeginTurnTween(int id,Vector3 fromPosition,Quaternion fromRotation)
        {
            var view=spatialViews.View(id);if(view==null||reducedMotion)return;
            var t=view.transform;
            for(int i=turnTweens.Count-1;i>=0;i--)if(turnTweens[i].view==t)turnTweens.RemoveAt(i);
            turnTweens.Add((t,fromPosition,fromRotation,t.localPosition,t.localRotation,Time.unscaledTime));
            t.localPosition=fromPosition;t.localRotation=fromRotation;
        }

        void UpdateTurnTweens()
        {
            for(int i=turnTweens.Count-1;i>=0;i--)
            {
                var tw=turnTweens[i];
                if(tw.view==null||!tw.view.gameObject.activeInHierarchy){turnTweens.RemoveAt(i);continue;}
                float k=Mathf.Clamp01((Time.unscaledTime-tw.start)/TurnSeconds);float e=1f-Mathf.Pow(1f-k,3f);
                tw.view.localRotation=Quaternion.Slerp(tw.fromRotation,tw.toRotation,e);
                tw.view.localPosition=Vector3.Lerp(tw.fromPosition,tw.toPosition,e)+Vector3.up*Mathf.Sin(k*Mathf.PI)*.18f;
                if(k>=1f){tw.view.localPosition=tw.toPosition;tw.view.localRotation=tw.toRotation;turnTweens.RemoveAt(i);}
            }
        }

        // Wide candy button with an icon and a caption side by side.
        UiButton WideCandy(VisualElement parent,string label,string icon,Action action,Color fill,Color rim,float height,float fontSize,Color? ink=null)
        {
            var color=ink??Color.white;
            var b=new UiButton(action){text=""};b.tooltip=label;b.style.height=height;b.style.minHeight=height;b.style.flexShrink=0;Margins(b,0);
            b.style.paddingLeft=10;b.style.paddingRight=10;b.style.paddingTop=0;b.style.paddingBottom=4;
            b.style.backgroundColor=fill;b.style.backgroundImage=StyleKeyword.None;Border(b,0,Color.clear);b.style.borderBottomWidth=5;b.style.borderBottomColor=rim;
            RoundElement(b,Mathf.Min(22,height*.36f));b.style.flexDirection=FlexDirection.Row;b.style.alignItems=Align.Center;b.style.justifyContent=Justify.Center;
            var glyph=SymbolLabel(icon,Mathf.Round(fontSize*1.25f),color);if(glyph!=null){glyph.style.marginRight=8;b.Add(glyph);}
            var caption=ToyLabel(label,fontSize,color);caption.pickingMode=PickingMode.Ignore;caption.style.flexShrink=1;caption.style.minWidth=0;b.Add(caption);
            Pressable(b,reducedMotion);parent?.Add(b);return b;
        }
        static Label CaptionOf(UiButton b)=>b[b.childCount-1] as Label;

        // ---------------------------------------------------------------
        // Pause card (replaces the old home screen) and level-complete card
        // ---------------------------------------------------------------
        VisualElement pauseOverlay, pauseCard, pauseBarFill, finishOverlay, finishCard, finishStars;
        Label pauseInfo, pauseRestartLabel, finishName, finishCaption, finishNextLabel;
        UiImage finishImage;
        bool pauseOpen, pauseRestartConfirm;

        void OpenPause(){CancelAllPointers();pauseOpen=true;pauseRestartConfirm=false;}
        void ClosePause(){pauseOpen=false;pauseRestartConfirm=false;}

        void CreateMenuCards()
        {
            var soft=Toy.Hex(0x5a6688);
            // Level complete: stars, the finished model, the next level.
            finishOverlay=new VisualElement();finishOverlay.style.position=Position.Absolute;finishOverlay.style.left=0;finishOverlay.style.right=0;finishOverlay.style.bottom=0;
            finishOverlay.style.backgroundColor=new Color(.07f,.12f,.27f,.30f);finishOverlay.style.display=DisplayStyle.None;buildHud.Add(finishOverlay);
            finishOverlay.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            finishCard=new VisualElement();SoftSurface(finishCard,30);finishCard.style.position=Position.Absolute;Pad(finishCard,16);finishOverlay.Add(finishCard);
            finishStars=HudRow();finishStars.style.height=56;finishStars.style.flexShrink=0;finishStars.style.justifyContent=Justify.Center;finishStars.style.alignItems=Align.Center;finishStars.pickingMode=PickingMode.Ignore;finishCard.Add(finishStars);
            for(int i=0;i<3;i++){var star=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit};float size=i==1?54:44;star.style.width=size;star.style.height=size;star.style.marginLeft=4;star.style.marginRight=4;star.pickingMode=PickingMode.Ignore;finishStars.Add(star);}
            var built=ToyLabel("You built it!",28,Toy.Ink);built.style.height=36;built.style.flexShrink=0;built.pickingMode=PickingMode.Ignore;finishCard.Add(built);
            finishName=ToyLabel("",15,soft);finishName.style.height=20;finishName.style.flexShrink=0;finishName.pickingMode=PickingMode.Ignore;finishCard.Add(finishName);
            finishImage=new UiImage{scaleMode=ScaleMode.ScaleToFit};finishImage.style.flexGrow=1;finishImage.style.flexShrink=1;finishImage.style.minHeight=80;finishImage.style.marginTop=10;
            finishImage.style.backgroundColor=ModelBackdrop;RoundElement(finishImage,22);finishImage.style.overflow=Overflow.Hidden;finishImage.pickingMode=PickingMode.Ignore;finishCard.Add(finishImage);
            finishCaption=ToyLabel("",12,soft);finishCaption.style.height=18;finishCaption.style.flexShrink=0;finishCaption.style.marginTop=6;finishCaption.pickingMode=PickingMode.Ignore;finishCard.Add(finishCaption);
            var next=WideCandy(finishCard,"Next level","Next",()=>{if(level+1<levels.Length){LoadLevel(level+1);EnterBuild();}else OpenLibrary(false);},Toy.Hex(0x34c26a),Toy.Hex(0x23964f),62,24);
            next.style.marginTop=8;finishNextLabel=CaptionOf(next);
            var row=HudRow();row.style.flexShrink=0;row.style.marginTop=10;finishCard.Add(row);
            var look=WideCandy(row,"Look at it","Spin",EnterShowcase,Toy.Hex(0xeef3fb),Toy.Hex(0xd5deee),48,15,Toy.Ink);look.style.flexGrow=1;look.style.flexBasis=0;look.style.marginRight=5;
            var levelsButton=WideCandy(row,"Levels","Levels",()=>OpenLibrary(false),Toy.Hex(0xeef3fb),Toy.Hex(0xd5deee),48,15,Toy.Ink);levelsButton.style.flexGrow=1;levelsButton.style.flexBasis=0;levelsButton.style.marginLeft=5;

            // Pause: a small card over the build instead of a separate screen.
            pauseOverlay=new VisualElement();pauseOverlay.style.position=Position.Absolute;pauseOverlay.style.left=0;pauseOverlay.style.right=0;pauseOverlay.style.top=-300;pauseOverlay.style.bottom=0;
            pauseOverlay.style.backgroundColor=new Color(.07f,.12f,.27f,.38f);pauseOverlay.style.display=DisplayStyle.None;buildHud.Add(pauseOverlay);
            pauseOverlay.RegisterCallback<PointerUpEvent>(e=>{if(e.target==pauseOverlay){ClosePause();e.StopPropagation();}});
            pauseOverlay.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            pauseCard=new VisualElement();SoftSurface(pauseCard,30);pauseCard.style.position=Position.Absolute;Pad(pauseCard,16);pauseOverlay.Add(pauseCard);
            var title=ToyLabel("Paused",28,Toy.Ink);title.style.height=36;title.style.flexShrink=0;title.pickingMode=PickingMode.Ignore;pauseCard.Add(title);
            pauseInfo=ToyLabel("",14,soft);pauseInfo.style.height=20;pauseInfo.style.flexShrink=0;pauseInfo.pickingMode=PickingMode.Ignore;pauseCard.Add(pauseInfo);
            var bar=new VisualElement();bar.style.height=10;bar.style.flexShrink=0;bar.style.marginTop=8;bar.style.marginLeft=24;bar.style.marginRight=24;bar.style.backgroundColor=Toy.Hex(0xe3e9f4);RoundElement(bar,5);bar.style.overflow=Overflow.Hidden;bar.pickingMode=PickingMode.Ignore;pauseCard.Add(bar);
            pauseBarFill=new VisualElement();pauseBarFill.style.height=10;pauseBarFill.style.backgroundColor=Toy.Hex(0x34c26a);RoundElement(pauseBarFill,5);pauseBarFill.pickingMode=PickingMode.Ignore;bar.Add(pauseBarFill);
            var keep=WideCandy(pauseCard,"Keep building","Play",ClosePause,Toy.Hex(0x34c26a),Toy.Hex(0x23964f),62,24);keep.style.marginTop=16;
            VisualElement GridRow(){var r=HudRow();r.style.flexShrink=0;r.style.marginTop=10;pauseCard.Add(r);return r;}
            UiButton Tile(VisualElement r,string label,string icon,Action action,Color fill,Color rim,bool right)
            {
                var t=WideCandy(r,label,icon,action,fill,rim,58,16);t.style.flexGrow=1;t.style.flexBasis=0;t.style.minWidth=0;
                t.style.justifyContent=Justify.FlexStart;if(right)t.style.marginLeft=5;else t.style.marginRight=5;return t;
            }
            var first=GridRow();var second=GridRow();
            Tile(first,"Levels","Levels",()=>{pauseRestartConfirm=false;OpenLibrary(false);},Toy.Hex(0x4b8cf7),Toy.Hex(0x2f6bd6),false);
            pauseRestartLabel=CaptionOf(Tile(first,"Start over","Restart",PauseRestart,Toy.Hex(0xff9a3c),Toy.Hex(0xe57a1d),true));
            Tile(second,"Settings","Settings",()=>{pauseRestartConfirm=false;settingsScroll=Vector2.zero;settingsOpen=true;},Toy.Hex(0x9b6cf2),Toy.Hex(0x7a4fd0),false);
            Tile(second,"How to play","How to play",()=>{pauseRestartConfirm=false;helpOpen=true;},Toy.Hex(0x20b8a6),Toy.Hex(0x14907f),true);
            var menu=WideCandy(pauseCard,"Main menu","Home",()=>{ClosePause();CloseModelCard();CancelAllPointers();homeOpen=true;},Toy.Hex(0xeef3fb),Toy.Hex(0xd5deee),46,15,Toy.Ink);menu.style.marginTop=10;
        }
        static void Pad(VisualElement e,float p){e.style.paddingLeft=p;e.style.paddingRight=p;e.style.paddingTop=p;e.style.paddingBottom=p;}

        // Start over asks twice; the second tap clears the level and shows its start card.
        void PauseRestart()
        {
            if(BuildCount==0&&!completed){ClosePause();return;}
            if(!pauseRestartConfirm){pauseRestartConfirm=true;return;}
            ClosePause();CancelAllPointers();CloseModelCard();ClearPreview();removeMode=false;removeIndex=-1;restartConfirm=true;CancelOrRestart();
        }

        bool FinishCardActive=>RetainedHudActive&&completed&&finishOverlay!=null;

        void LayoutMenuCards(float w,float h)
        {
            if(pauseOverlay==null)return;
            hudFooter.style.display=completed?DisplayStyle.None:DisplayStyle.Flex;
            bool finish=FinishCardActive;
            finishOverlay.style.display=finish?DisplayStyle.Flex:DisplayStyle.None;
            if(finish)
            {
                finishOverlay.style.top=HudHeaderHeight;
                float cardW=Mathf.Min(w-32,420),room=h-HudHeaderHeight-24,cardH=Mathf.Min(room,cardW*.6f+250);
                HudPosition(finishCard,(w-cardW)*.5f,Mathf.Max(8,(room-cardH)*.5f),cardW,cardH);
                finishName.text=game.Puzzle.Name;
                finishCaption.text=$"{BuildCount} bricks · {CompletedCount} of {levels.Length} models built";
                finishNextLabel.text=level+1<levels.Length?"Next level":"All levels";
                float t=reducedMotion?1f:Mathf.Clamp01((Time.unscaledTime-celebrationStart)/.45f);float eased=1f-Mathf.Pow(1f-t,3f);
                finishCard.style.opacity=Mathf.Lerp(.4f,1f,eased);float s=Mathf.Lerp(.9f,1f,eased);finishCard.style.scale=new UnityEngine.UIElements.Scale(new Vector3(s,s,1));
            }
            pauseOverlay.style.display=pauseOpen?DisplayStyle.Flex:DisplayStyle.None;
            if(pauseOpen)
            {
                float cardW=Mathf.Min(w-32,420),cardH=392;
                HudPosition(pauseCard,(w-cardW)*.5f,300+Mathf.Max(HudHeaderHeight,(h-cardH)*.42f),cardW,cardH);
                int total=Mathf.Max(1,TargetCount),built=Mathf.Min(BuildCount,total);
                pauseInfo.text=$"Level {level+1} · {game.Puzzle.Name} · {built} / {total} bricks";
                pauseBarFill.style.width=Length.Percent(100f*built/total);
                pauseRestartLabel.text=pauseRestartConfirm?"Tap again":"Start over";
            }
        }

        void DestroyComfy()
        {
            if(referenceCamera!=null&&referenceCamera.targetTexture==modelTexture)referenceCamera.targetTexture=null;
            if(modelTexture!=null){modelTexture.Release();Destroy(modelTexture);}
        }
    }
}
