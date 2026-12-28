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
    // - the model is always one tap away in a small window; the tap brings the
    //   real thing on stage, where a finger spins and zooms it;
    // - tapping a placed brick picks it and shows Rotate, Flip and Return at a
    //   fixed place by the thumb, never over the model; turns animate.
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
            {"Flip","\ue577"},{"Return","\ue92e"},{"Back","\ue5c4"},{"Next","\ue5cc"},{"Steps","\ue53b"},{"Bricks","\uf720"},
        };
        Font symbolFont;bool symbolFontLoaded;
        // Swaps a button's icon, the star art included.
        void ShowGlyph(Label glyph,string icon)
        {
            if(glyph==null||glyph.userData as string==icon)return;glyph.userData=icon;bool star=icon=="Star";
            glyph.text=star?"":Glyphs.TryGetValue(icon,out var symbol)?symbol:"";
            glyph.style.backgroundImage=star?new StyleBackground(SolidStarArt()):new StyleBackground(StyleKeyword.None);
        }

        Label SymbolLabel(string icon,float size,Color color)
        {
            if(!symbolFontLoaded){symbolFontLoaded=true;symbolFont=Resources.Load<Font>("Fonts/BrickoraSymbols");}
            // The symbol font has no star: "Star" is the result screen's star art, tinted.
            bool star=icon=="Star";string glyph=null;
            if(symbolFont==null||!star&&!Glyphs.TryGetValue(icon,out glyph))return null;
            var label=new Label(glyph??""){userData=icon};label.pickingMode=PickingMode.Ignore;
            if(star){label.style.width=size;label.style.height=size;label.style.flexShrink=0;label.style.backgroundImage=SolidStarArt();label.style.unityBackgroundImageTintColor=color;}
            label.style.unityFontDefinition=new StyleFontDefinition(FontDefinition.FromFont(symbolFont));
            label.style.fontSize=size;label.style.color=color;label.style.unityTextAlign=TextAnchor.MiddleCenter;
            label.style.unityFontStyleAndWeight=FontStyle.Normal;
            Margins(label,0);label.style.paddingLeft=0;label.style.paddingRight=0;label.style.paddingTop=0;label.style.paddingBottom=0;
            label.style.flexShrink=0;return label;
        }

        // ---------------------------------------------------------------
        // The model: a small window while building, the whole stage on a tap
        // ---------------------------------------------------------------
        const float PipSize=112;
        VisualElement modelPip,modelOverlay,modelSheet,modelMeta,modelPeekRow;UiImage modelPipImage;
        Label modelLevel,modelTitle,modelBricks,modelStepsText,modelSpinHint;VisualElement modelStars;UiButton modelGo,modelClose,modelStepOnly,modelWhole;
        RenderTexture modelTexture;
        bool modelOverlayOpen,modelIntro,peekWhole;int modelMetaLevel=-1;
        float modelYaw=35,modelPitch=24,modelZoom=1,modelSpin;bool modelTouched;
        readonly Dictionary<int,Vector2> modelFingers=new Dictionary<int,Vector2>();

        void CreateModelWindow()
        {
            modelPip=new VisualElement();modelPip.style.backgroundColor=new Color(1,1,1,.34f);Border(modelPip,1.5f,new Color(1,1,1,.75f));RoundElement(modelPip,26);Ease(modelPip,.18f,EasingMode.EaseOutBack,"scale");buildHud.Add(modelPip);
            modelPipImage=new UiImage{scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};Fill(modelPipImage,3,3,3,3);modelPip.Add(modelPipImage);
            var badge=new VisualElement{pickingMode=PickingMode.Ignore};HudPosition(badge,PipSize-31,PipSize-31,30,30);badge.style.alignItems=Align.Center;badge.style.justifyContent=Justify.Center;modelPip.Add(badge);Mould(badge,Kit.Cream,15,true,true);
            var expand=SymbolLabel("Expand",17,Kit.Ink);if(expand!=null)badge.Add(expand);
            modelPip.RegisterCallback<PointerDownEvent>(e=>{if(!reducedMotion)SetScale(modelPip,.94f);e.StopPropagation();});
            modelPip.RegisterCallback<PointerLeaveEvent>(_=>SetScale(modelPip,1));
            modelPip.RegisterCallback<PointerUpEvent>(e=>{SetScale(modelPip,1);if(e.button==0&&RetainedHudActive){Play(false);OpenModelCard();e.StopPropagation();}});

            modelOverlay=new VisualElement();Fill(modelOverlay,0,0,0,0);modelOverlay.style.display=DisplayStyle.None;buildHud.Add(modelOverlay);RegisterModelSpin(modelOverlay);
            modelClose=Press(modelOverlay,null,"Close",CloseModelCard,Kit.Cream,50,50);modelClose.tooltip="Close";HudPosition(modelClose,Kit.Edge,9,50,50);
            var head=new VisualElement{pickingMode=PickingMode.Ignore};head.style.position=Position.Absolute;head.style.left=70;head.style.right=70;head.style.top=10;head.style.alignItems=Align.Center;modelOverlay.Add(head);
            modelLevel=OnSky(Text("",15,Color.white));modelLevel.style.height=20;head.Add(modelLevel);
            modelTitle=OnSky(ToyLabel("",31,Color.white));modelTitle.style.height=42;head.Add(modelTitle);
            modelSpinHint=OnSky(Text("Drag to turn it",14,Color.white));modelSpinHint.style.position=Position.Absolute;modelSpinHint.style.left=0;modelSpinHint.style.right=0;modelSpinHint.style.height=20;modelOverlay.Add(modelSpinHint);

            modelSheet=new VisualElement();modelSheet.style.position=Position.Absolute;modelSheet.style.paddingLeft=24;modelSheet.style.paddingRight=24;modelSheet.style.paddingTop=18;modelSheet.style.alignItems=Align.Center;modelOverlay.Add(modelSheet);var skin=Sheet(modelSheet,30);skin.style.bottom=-320;
            modelSheet.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            modelMeta=HudRow();modelMeta.pickingMode=PickingMode.Ignore;modelMeta.style.height=30;modelMeta.style.alignItems=Align.Center;modelMeta.style.justifyContent=Justify.Center;modelSheet.Add(modelMeta);
            modelBricks=Text("",16,Kit.Ink);modelMeta.Add(modelBricks);
            modelStepsText=Text("",16,Kit.Ink);modelStepsText.style.marginLeft=18;modelMeta.Add(modelStepsText);
            modelStars=new VisualElement{pickingMode=PickingMode.Ignore};modelStars.style.marginLeft=18;modelMeta.Add(modelStars);
            // While building: this step only, or the finished thing.
            modelPeekRow=HudRow();modelPeekRow.style.height=46;modelPeekRow.style.width=Length.Percent(100);modelPeekRow.style.maxWidth=330;modelPeekRow.style.backgroundColor=Kit.Sand;RoundElement(modelPeekRow,23);modelPeekRow.style.paddingLeft=4;modelPeekRow.style.paddingRight=4;modelPeekRow.style.paddingTop=4;modelPeekRow.style.paddingBottom=4;modelPeekRow.style.marginBottom=4;modelSheet.Add(modelPeekRow);
            UiButton Half(string caption,bool whole){var b=Press(modelPeekRow,caption,null,()=>{peekWhole=whole;ApplyReferenceVisibility();},Kit.Cream,0,38,19,15);b.style.flexGrow=1;b.style.flexBasis=0;b.style.minWidth=0;return b;}
            modelStepOnly=Half("Up to this step",false);modelWhole=Half("Whole model",true);
            modelGo=Press(modelSheet,"Build it!","Play",CloseModelCard,Kit.Sun,0,66,28,25);modelGo.style.width=Length.Percent(100);modelGo.style.maxWidth=330;modelGo.style.marginTop=12;
        }

        // One finger turns the model, two fingers zoom it.
        void RegisterModelSpin(VisualElement area)
        {
            Vector2 At(IPointerEvent e)=>new Vector2(e.position.x,e.position.y);
            area.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0||e.target!=area&&!(e.target is VisualElement v&&v.pickingMode==PickingMode.Ignore)||modelFingers.Count>=2)return;
                modelFingers[e.pointerId]=At(e);PointerCaptureHelper.CapturePointer(area,e.pointerId);modelTouched=true;modelSpin=0;e.StopPropagation();
            });
            area.RegisterCallback<UnityEngine.UIElements.PointerMoveEvent>(e=>{
                if(!modelFingers.TryGetValue(e.pointerId,out var before))return;var now=At(e);var d=now-before;
                if(modelFingers.Count==1)
                {
                    modelYaw=Mathf.Repeat(modelYaw+d.x*.6f,360);modelPitch=Mathf.Clamp(modelPitch+d.y*.4f,4,80);
                    modelSpin=Mathf.Lerp(modelSpin,d.x*.6f/Mathf.Max(.005f,Time.unscaledDeltaTime),.35f);
                }
                else foreach(var other in modelFingers)if(other.Key!=e.pointerId)
                {
                    float a=Vector2.Distance(before,other.Value),b=Vector2.Distance(now,other.Value);if(b>1)modelZoom=Mathf.Clamp(modelZoom*a/b,.45f,1.6f);break;
                }
                modelFingers[e.pointerId]=now;e.StopPropagation();
            });
            void Release(int id){if(modelFingers.Remove(id)&&PointerCaptureHelper.HasPointerCapture(area,id))PointerCaptureHelper.ReleasePointer(area,id);}
            area.RegisterCallback<PointerUpEvent>(e=>{Release(e.pointerId);e.StopPropagation();});
            area.RegisterCallback<PointerCaptureOutEvent>(e=>modelFingers.Remove(e.pointerId));
            area.RegisterCallback<UnityEngine.UIElements.WheelEvent>(e=>{modelZoom=Mathf.Clamp(modelZoom*(1f+e.delta.y*.06f),.45f,1.6f);e.StopPropagation();});
        }

        void OpenModelCard(){CancelAllPointers();SelectSpatialPart(0);modelIntro=false;peekWhole=!StagedLevel;ShowModel();}
        void ShowModel(){modelOverlayOpen=true;modelYaw=35;modelPitch=24;modelZoom=1;modelTouched=false;modelSpin=0;modelFingers.Clear();ApplyReferenceVisibility();Curtain(.35f);}
        void CloseModelCard()
        {
            bool open=modelOverlayOpen;modelOverlayOpen=modelIntro=peekWhole=false;goalPending=false;modelFingers.Clear();modelZoom=1;
            if(open){ApplyReferenceVisibility();lastEditAt=Time.unscaledTime;Curtain(.35f);}
        }

        // A level starts with the finished model on stage and one big button.
        // The old goal view is only the fallback without the retained HUD.
        void BeginLevelIntro()
        {
            if(!SpatialMode||retainedHomeFailed||retainedHudFailed){OpenGoal(true);return;}
            CancelAllPointers();if(viewingGoal)CloseGoal();spatialActiveId=0;ClearPreview();
            modelIntro=true;goalPending=false;ShowModel();
        }

        bool ModelWindowActive=>RetainedHudActive&&SpatialMode&&!completed&&!Sandbox&&referenceCamera!=null&&modelPip!=null;
        bool ModelOnStage=>ModelWindowActive&&modelOverlayOpen;
        float modelSheetHeight=170;

        void LayoutModelWindow(float w,float h)
        {
            if(modelPip==null)return;
            bool on=ModelWindowActive;float k=Entrance(ref modelOpened,on&&modelOverlayOpen,.4f);
            modelPip.style.display=on&&!modelOverlayOpen?DisplayStyle.Flex:DisplayStyle.None;
            modelOverlay.style.display=on&&modelOverlayOpen?DisplayStyle.Flex:DisplayStyle.None;
            if(!on)return;
            HudPosition(modelPip,Kit.Edge,buildRect.y+2,PipSize,PipSize);
            if(!modelOverlayOpen)return;
            bool choose=!modelIntro&&StagedLevel;modelSheetHeight=modelIntro||choose?150:112;
            float sheetW=Mathf.Min(w,560);HudPosition(modelSheet,(w-sheetW)*.5f,h-modelSheetHeight+(1-Mathf.Min(1,k))*modelSheetHeight,sheetW,modelSheetHeight);
            modelClose.style.display=modelIntro?DisplayStyle.None:DisplayStyle.Flex;modelMeta.style.display=modelIntro?DisplayStyle.Flex:DisplayStyle.None;modelPeekRow.style.display=choose?DisplayStyle.Flex:DisplayStyle.None;
            modelSpinHint.style.bottom=modelSheetHeight+12;modelSpinHint.style.opacity=modelTouched?0:.95f;
            Caption(modelGo,modelIntro?"Build it!":"Keep building");Paint(modelStepOnly,peekWhole?Kit.Sand:Color.white);Paint(modelWhole,peekWhole?Color.white:Kit.Sand);
            if(modelTitle.text!=game.Puzzle.Name)modelTitle.text=game.Puzzle.Name;modelLevel.text=modelIntro?LevelTag:StagedLevel?$"Step {CurrentStage+1} of {spatialPuzzle.Stages.Count}: {spatialPuzzle.Stages[CurrentStage].Name}":"The model";
            int key=level*8+StarsOf(level);if(key==modelMetaLevel)return;modelMetaLevel=key;
            modelBricks.text=TargetCount==1?"1 brick":$"{TargetCount} bricks";int steps=spatialPuzzle.Stages.Count;modelStepsText.text=$"{steps} steps";modelStepsText.style.display=steps>1?DisplayStyle.Flex:DisplayStyle.None;
            modelStars.Clear();modelStars.Add(StarRow(StarsOf(level),22));
        }

        // Where the finished model stands: on the home screen, on stage, or in
        // the small window. One camera serves all three.
        Rect modelArea;bool referenceAtHome;
        void UpdateModelCamera(float w,float h)
        {
            if(referenceCamera==null)return;
            if(sceneOpen){referenceCamera.enabled=false;return;}
            bool home=homeOpen&&!libraryOpen&&SpatialMode&&!collectionPreview,stage=ModelOnStage;
            if(homeOpen!=referenceAtHome){referenceAtHome=homeOpen;ApplyReferenceVisibility();if(home){modelYaw=35;modelPitch=20;modelZoom=1;}}
            if(!home&&!stage&&!ModelWindowActive)
            {
                if(referenceCamera.targetTexture!=null)referenceCamera.targetTexture=null;
                if(buildHud!=null&&!RetainedHudActive&&!modelIntro)modelOverlayOpen=false;
                return;
            }
            float idle=reducedMotion?0:home||stage?9f:16f;modelSpin=modelFingers.Count>0?modelSpin:Mathf.Lerp(modelSpin,idle,1f-Mathf.Exp(-2.2f*Time.unscaledDeltaTime));
            if(modelFingers.Count==0)modelYaw=Mathf.Repeat(modelYaw+Time.unscaledDeltaTime*modelSpin,360);
            var c=referenceCamera;c.enabled=true;var bounds=home||modelIntro||peekWhole||!StagedLevel?spatialTargetBounds:StageBounds();var center=ReferenceOrigin+bounds.center;
            float r=new Vector2(bounds.extents.x,bounds.extents.z).magnitude,rad=modelPitch*Mathf.Deg2Rad,high=bounds.extents.y*Mathf.Cos(rad)+r*Mathf.Sin(rad),distance=bounds.size.magnitude*2f+12f;
            var turn=Quaternion.Euler(modelPitch,modelYaw,0);
            if(home||stage)
            {
                c.targetTexture=null;buildCamera.enabled=false;
                modelArea=home?HomeModelArea(w,h):new Rect(0,78,w,h-78-modelSheetHeight-34);
                float aspect=modelArea.width/Mathf.Max(1,modelArea.height);View(c,modelArea,center,turn,Mathf.Max(high/.84f,r/(.86f*aspect),.8f)*modelZoom,distance);return;
            }
            if(modelTexture==null||!modelTexture.IsCreated())
            {
                if(modelTexture!=null){modelTexture.Release();Destroy(modelTexture);}
                modelTexture=new RenderTexture(384,384,16,RenderTextureFormat.ARGB32){antiAliasing=4,name="Brickora model window"};modelTexture.Create();modelPipImage.image=modelTexture;
            }
            var clear=PaletteOf(CurrentWorld).Horizon;clear.a=0;c.backgroundColor=clear;c.targetTexture=modelTexture;c.rect=new Rect(0,0,1,1);
            c.orthographicSize=Mathf.Max(high,r,.8f)*1.1f;c.farClipPlane=distance*2f+20f;c.transform.rotation=turn;c.transform.position=center-turn*Vector3.forward*distance;
        }
        // The bricks of the sample that are on show, for its shadow.
        List<SpatialPart> stageParts;int stagePartsKey=-1;
        IReadOnlyList<SpatialPart> ReferenceParts()
        {
            if(!StagedLevel||homeOpen||modelIntro||peekWhole)return spatialPuzzle.Target;int key=level*64+CurrentStage;if(key==stagePartsKey)return stageParts;stagePartsKey=key;
            var range=spatialPuzzle.Stages[CurrentStage];stageParts=new List<SpatialPart>();for(int i=0;i<range.Start+range.Count;i++)stageParts.Add(spatialPuzzle.Target[i]);return stageParts;
        }
        int stageBoundsKey=-1;Bounds stageBounds;
        Bounds StageBounds()
        {
            int key=level*64+CurrentStage;if(key==stageBoundsKey)return stageBounds;stageBoundsKey=key;var range=spatialPuzzle.Stages[CurrentStage];
            var parts=new List<SpatialPart>();for(int i=0;i<range.Start+range.Count;i++)parts.Add(spatialPuzzle.Target[i]);return stageBounds=SpatialBoundsOf(parts);
        }

        // ---------------------------------------------------------------
        // Picked brick: highlight, tools, smooth turns
        // ---------------------------------------------------------------
        VisualElement brickBar;UiButton brickTurn,brickFlip,brickReturn;
        int highlightedId;float brickBarShown;bool trayPicked;

        void CreateBrickBar()
        {
            brickBar=HudRow();brickBar.style.position=Position.Absolute;brickBar.style.paddingLeft=6;brickBar.style.paddingRight=6;brickBar.style.paddingTop=9;brickBar.style.display=DisplayStyle.None;
            brickBar.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());buildHud.Add(brickBar);Sheet(brickBar,28);
            brickTurn=Tool(brickBar,"Rotate","Turn",()=>TurnPicked(false),Kit.Cream,48);
            brickFlip=Tool(brickBar,"Flip","Flip",()=>TurnPicked(true),Kit.Cream,48);var glyph=brickFlip.Q<Label>("Glyph");if(glyph!=null)glyph.style.rotate=new Rotate(-90);
            brickReturn=Tool(brickBar,"Return","Return",RemovePickedPart,Kit.Cream,48);
        }

        void UpdateBrickBar()
        {
            bool free=RetainedHudActive&&SpatialMode&&!completed&&spatialPointer<0&&!modelOverlayOpen&&!pauseOpen&&buildCamera!=null;
            var part=free?ActivePlacedPart():null;int id=part!=null?part.Id:0;
            if(id!=highlightedId){if(highlightedId>0&&spatialViews!=null)RestoreSpatialMaterials();highlightedId=id;}
            if(id>0)spatialViews.SetMaterial(id,GhostMaterial(part.Ink));
            if(brickBar==null)return;
            bool on=part!=null||free&&trayPicked&&RemainingPart(selected)>0;
            brickBarShown=reducedMotion?on?1:0:Mathf.MoveTowards(brickBarShown,on?1:0,Time.unscaledDeltaTime*6f);
            brickBar.style.display=brickBarShown>0?DisplayStyle.Flex:DisplayStyle.None;if(brickBarShown<=0)return;
            if(on)brickReturn.parent.style.display=part!=null?DisplayStyle.Flex:DisplayStyle.None;
            brickBar.style.left=Kit.Edge;brickBar.style.bottom=TrayHeight+12;brickBar.style.height=84;
            brickBar.style.opacity=brickBarShown;brickBar.style.translate=new Translate(0,(1-brickBarShown)*18,0);
            if(part!=null)Usable(brickReturn,spatialBuild.CanRemove(id));
        }

        // Screen pixels (origin bottom-left) to build-HUD units (origin top-left).
        Vector2 HudPoint(Vector3 screen)=>new Vector2((screen.x-uiOrigin.x)/uiScale,(Screen.height-uiOrigin.y-screen.y)/uiScale);

        // Flip turns about the floor axis that runs most across the screen, so
        // the brick always tips toward or away from the player.
        Vector3 TipAxis()
        {
            if(buildCamera==null)return Vector3.right;
            var right=buildRoot.InverseTransformDirection(buildCamera.transform.right);
            return Mathf.Abs(right.x)>=Mathf.Abs(right.z)?(right.x>=0?Vector3.right:Vector3.left):(right.z>=0?Vector3.forward:Vector3.back);
        }

        void TurnPicked(bool tip)
        {
            if(completed)return;
            if(ActivePlacedPart()!=null)TurnPlacedPart(tip?TipAxis():Vector3.up,tip?"Tipped!":"Turned!");
            else if(trayPicked){RotateSpatial(tip);orientationChosen=true;}
        }

        void RemovePickedPart()
        {
            var part=ActivePlacedPart();if(part==null||completed)return;
            if(!spatialBuild.CanRemove(part.Id)){Cue(FeedbackEnvelope.Cue.Invalid);message="Take off the bricks on top of it first.";return;}
            var visual=VisualPart(part);var view=spatialViews.View(part.Id);var at=view!=null?HudPoint(buildCamera.WorldToScreenPoint(buildRoot.TransformPoint(SpatialBoundsOf(new[]{part}).center))):Vector2.zero;
            if(spatialBuild.Remove(part.Id))
            {
                spatialActiveId=0;highlightedId=0;combo=0;CancelEffects();completed=false;Rebuild();Persist();Cue(FeedbackEnvelope.Cue.Remove);lastEditAt=Time.unscaledTime;
                selected=visual;trayPicked=false;trayReveal=true;message="Back in the tray.";if(view!=null)SendBack(visual,at);
            }
        }

        void SelectSpatialPart(int id)
        {
            spatialActiveId=id;ClearPreview();spatialTapPoint=null;restartConfirm=false;trayPicked=false;if(id>0){Cue(FeedbackEnvelope.Cue.Select);if(haptics)HapticFeedback.Select();}
            message=id>0?"Turn it, flip it, or drag it somewhere else.":"";
        }

        // The core snaps at once; the view eases from the old pose to the new
        // one: with a small hop for a turn, straight down for a drop.
        struct Glide{public Transform view;public Vector3 from,to;public Quaternion fromTurn,toTurn;public float start,seconds,hop;}
        readonly List<Glide> glides=new List<Glide>();
        const float TurnSeconds=.22f;
        void BeginTurnTween(int id,Vector3 fromPosition,Quaternion fromRotation,float seconds=TurnSeconds,float hop=.18f)
        {
            var view=spatialViews.View(id);if(view==null||reducedMotion)return;var t=view.transform;
            glides.RemoveAll(g=>g.view==t);glides.Add(new Glide{view=t,from=fromPosition,to=t.localPosition,fromTurn=fromRotation,toTurn=t.localRotation,start=Time.unscaledTime,seconds=seconds,hop=hop});
            t.localPosition=fromPosition;t.localRotation=fromRotation;
        }
        void UpdateTurnTweens()
        {
            for(int i=glides.Count-1;i>=0;i--)
            {
                var g=glides[i];
                if(g.view==null||!g.view.gameObject.activeInHierarchy){glides.RemoveAt(i);continue;}
                float k=Mathf.Clamp01((Time.unscaledTime-g.start)/g.seconds),e=g.hop>0?1f-Mathf.Pow(1f-k,3f):k*k;
                g.view.localRotation=Quaternion.Slerp(g.fromTurn,g.toTurn,e);
                g.view.localPosition=Vector3.Lerp(g.from,g.to,e)+Vector3.up*Mathf.Sin(k*Mathf.PI)*g.hop;
                if(k>=1f){g.view.localPosition=g.to;g.view.localRotation=g.toTurn;glides.RemoveAt(i);}
            }
        }

        // ---------------------------------------------------------------
        // Pause and "are you sure"
        // ---------------------------------------------------------------
        VisualElement pauseOverlay,pauseCard,pauseBarFill;Label pauseInfo;bool pauseOpen;
        void OpenPause(){CancelAllPointers();pauseOpen=true;}
        void ClosePause()=>pauseOpen=false;
        static void Pad(VisualElement e,float p){e.style.paddingLeft=p;e.style.paddingRight=p;e.style.paddingTop=p;e.style.paddingBottom=p;}

        void CreateMenuCards()
        {
            CreateFinishSheet();
            pauseOverlay=new VisualElement();Fill(pauseOverlay,-40,-300,-40,-300);pauseOverlay.style.backgroundColor=Kit.Shade;pauseOverlay.style.display=DisplayStyle.None;buildHud.Add(pauseOverlay);
            pauseOverlay.RegisterCallback<PointerUpEvent>(e=>{if(e.target==pauseOverlay){ClosePause();e.StopPropagation();}});pauseOverlay.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            pauseCard=new VisualElement();pauseCard.style.position=Position.Absolute;Pad(pauseCard,22);pauseOverlay.Add(pauseCard);Sheet(pauseCard,Kit.Panel);
            var title=ToyLabel("Pause",28,Kit.Ink);title.style.height=36;pauseCard.Add(title);
            pauseInfo=Text("",15,Kit.Soft);pauseInfo.style.height=22;pauseCard.Add(pauseInfo);
            var track=Track(pauseCard,10,out pauseBarFill);track.style.marginTop=10;
            var keep=Press(pauseCard,"Keep building","Play",ClosePause,Kit.Sun,0,64,27,23);keep.style.marginTop=20;
            var tools=HudRow();tools.style.marginTop=18;tools.style.justifyContent=Justify.SpaceBetween;pauseCard.Add(tools);
            pauseLevels=Tool(tools,"Levels","Levels",()=>{ClosePause();if(Sandbox)OpenBuilds();else OpenLibrary(false);});Tool(tools,"Settings","Settings",()=>{settingsScroll=Vector2.zero;settingsOpen=true;});
            Tool(tools,"Help","How to play",()=>helpOpen=true);Tool(tools,"Start over","Restart",AskRestart);
            var menu=Press(pauseCard,"Main menu","Home",()=>{ClosePause();CloseModelCard();CancelAllPointers();homeOpen=true;},Kit.Sand,0,50,22,17);menu.style.marginTop=16;
        }

        void AskRestart()
        {
            if(BuildCount==0){ClosePause();return;}
            Confirm("Start over?",Sandbox?$"All {BuildCount} bricks of {ShownName} go back in the tray.":$"All {BuildCount} bricks of {game.Puzzle.Name} go back in the tray. Your stars stay.","Start over",RestartLevel);
        }
        void RestartLevel()
        {
            ClosePause();CancelAllPointers();CloseModelCard();ClearPreview();homeOpen=false;removeMode=false;removeIndex=-1;restartConfirm=true;CancelOrRestart();
        }

        UiButton pauseLevels;
        VisualElement confirmOverlay;Label confirmTitle,confirmText;UiButton confirmYes,confirmNo;Action confirmAction;
        bool ConfirmOpen=>confirmOverlay!=null&&confirmOverlay.style.display.value==DisplayStyle.Flex;
        void CloseConfirm(){if(confirmOverlay!=null)confirmOverlay.style.display=DisplayStyle.None;}
        // A careful question (delete, start over) answers in coral; a friendly
        // offer answers in the main yellow.
        void Confirm(string title,string text,string yes,Action action,string no="Cancel",bool careful=true)
        {
            if(confirmOverlay==null)
            {
                confirmOverlay=new VisualElement();Fill(confirmOverlay,0,0,0,0);confirmOverlay.style.backgroundColor=Kit.Shade;confirmOverlay.style.alignItems=Align.Center;confirmOverlay.style.justifyContent=Justify.Center;homeDocument.rootVisualElement.Add(confirmOverlay);
                confirmOverlay.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());confirmOverlay.RegisterCallback<PointerUpEvent>(e=>{if(e.target==confirmOverlay)CloseConfirm();});
                var card=new VisualElement();card.style.width=316;Pad(card,24);confirmOverlay.Add(card);Sheet(card,Kit.Panel);
                confirmTitle=ToyLabel("",25,Kit.Ink);confirmTitle.style.height=34;card.Add(confirmTitle);
                confirmText=Text("",16,Kit.Soft);confirmText.style.whiteSpace=WhiteSpace.Normal;confirmText.style.overflow=Overflow.Visible;confirmText.style.marginTop=6;card.Add(confirmText);
                var row=HudRow();row.style.marginTop=20;card.Add(row);
                confirmNo=Press(row,"Cancel",null,CloseConfirm,Kit.Sand,0,54,23,18);confirmNo.style.flexGrow=1;confirmNo.style.flexBasis=0;confirmNo.style.marginRight=10;
                confirmYes=Press(row,"Yes",null,()=>{CloseConfirm();confirmAction?.Invoke();},Kit.Coral,0,54,23,18,Color.white);confirmYes.style.flexGrow=1;confirmYes.style.flexBasis=0;
            }
            confirmTitle.text=title;confirmText.text=text;Caption(confirmYes,yes);Caption(confirmNo,no);confirmAction=action;confirmOverlay.BringToFront();confirmOverlay.style.display=DisplayStyle.Flex;
            Paint(confirmYes,careful?Kit.Coral:Kit.Sun);var yesLabel=confirmYes.Q<Label>("Caption");if(yesLabel!=null)yesLabel.style.color=careful?Color.white:Kit.Ink;
            if(!reducedMotion){var card=confirmOverlay[0];card.style.transitionDuration=new List<TimeValue>{new TimeValue(0)};SetScale(card,.9f);card.schedule.Execute(()=>{Ease(card,.25f,EasingMode.EaseOutBack,"scale");SetScale(card,1);}).StartingIn(20);}
        }

        void LayoutMenuCards(float w,float h)
        {
            if(pauseOverlay==null)return;
            LayoutFinishSheet(w,h);
            pauseOverlay.style.display=pauseOpen?DisplayStyle.Flex:DisplayStyle.None;float k=Entrance(ref pauseOpened,pauseOpen);if(!pauseOpen)return;Appear(pauseCard,k);
            float cardW=Mathf.Min(w-36,390),cardH=374;HudPosition(pauseCard,40+(w-cardW)*.5f,300+Mathf.Max(12,(h-cardH)*.44f),cardW,cardH);
            int total=Mathf.Max(1,TargetCount),built=Mathf.Min(BuildCount,total);
            // In free build the levels button leads to the player's builds.
            ShowGlyph(pauseLevels.Q<Label>("Glyph"),Sandbox?"Bricks":"Levels");if(pauseLevels.parent[1] is Label pauseLevelsCaption&&pauseLevelsCaption.text!=(Sandbox?"My builds":"Levels"))pauseLevelsCaption.text=Sandbox?"My builds":"Levels";pauseLevels.tooltip=Sandbox?"My builds":"Levels";
            pauseInfo.text=Sandbox?$"{ShownName}: {BuildCount} bricks":$"{LevelTag}, {game.Puzzle.Name}: {built} of {total} bricks";pauseBarFill.style.width=Length.Percent(Sandbox?0:100f*built/total);pauseBarFill.parent.style.display=Sandbox?DisplayStyle.None:DisplayStyle.Flex;
        }

        void DestroyComfy()
        {
            if(referenceCamera!=null&&referenceCamera.targetTexture==modelTexture)referenceCamera.targetTexture=null;
            if(modelTexture!=null){modelTexture.Release();Destroy(modelTexture);}
        }
    }
}
