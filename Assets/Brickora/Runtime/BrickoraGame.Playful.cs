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
    // Playful build screen: sky, candy buttons, a step path, Bricko the robot
    // and a reward screen after each step. All art is generated at runtime so
    // the HUD needs no texture assets; the only imported asset is the font.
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

        // Step path, rail, mascot and tray chrome on the build screen.
        VisualElement hudSky, hudStepPath, hudRail, hudMascot, hudBubble, hudBoxStuds, hudStepRow, hudStarPill;
        Label hudBubbleText, hudStars, hudStepTag, hudBuildLabel;
        UiButton hudPeek, hudLook, hudTrash;
        readonly List<(VisualElement badge,UiImage icon,Label count,Label name)> stepBadges=new List<(VisualElement,UiImage,Label,Label)>();
        int stepPathLevel=-1;
        int starCacheKey=int.MinValue, starCache;

        // Step complete reward screen.
        VisualElement stageOverlay, stageNextRow, stageConfettiLayer;
        Label stageKicker, stageTitle, stageSpeech, stageNextTitle;
        UiImage stageBurst;
        readonly List<UiImage> stageStars=new List<UiImage>();
        readonly List<(VisualElement piece,float x,float speed,float spin,float delay)> confetti=new List<(VisualElement,float,float,float,float)>();
        int stageCelebration=-1;
        float stageCelebrationStart;

        // Stars: three for every finished figure and three for every finished
        // step of the figure in progress. Derived, so nothing new is saved.
        int Stars
        {
            get
            {
                int key=level*4096+(completed?4095:CurrentStage);
                if(key!=starCacheKey){starCacheKey=key;starCache=3*CompletedCount+(StagedLevel&&!completed&&!IsCollected(level)?3*CurrentStage:0);}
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
        static void Pressable(UiButton b,bool reduced)
        {
            b.RegisterCallback<PointerDownEvent>(_=>{if(!reduced)b.style.translate=new UnityEngine.UIElements.Translate(0,3,0);});
            void Release()=>b.style.translate=new UnityEngine.UIElements.Translate(0,0,0);
            b.RegisterCallback<PointerUpEvent>(_=>Release());b.RegisterCallback<PointerLeaveEvent>(_=>Release());
            b.RegisterCallback<PointerCaptureOutEvent>(_=>Release());b.RegisterCallback<UnityEngine.UIElements.PointerCancelEvent>(_=>Release());
        }
        // Chunky "candy" button: flat fill, darker rim below, glossy top edge.
        UiButton CandyButton(VisualElement parent,string label,Action action,Color fill,Color rim,float width,float height,string icon=null,float fontSize=18,Color? ink=null)
        {
            var b=new UiButton(action){text=icon==null?label:""};b.tooltip=label;
            b.style.width=width;b.style.height=height;b.style.minHeight=height;b.style.flexShrink=0;Margins(b,0);
            b.style.paddingLeft=0;b.style.paddingRight=0;b.style.paddingTop=0;b.style.paddingBottom=4;
            b.style.backgroundColor=fill;b.style.backgroundImage=StyleKeyword.None;
            Border(b,0,Color.clear);b.style.borderBottomWidth=4;b.style.borderBottomColor=rim;
            RoundElement(b,Mathf.Min(height,width)*.5f);
            b.style.color=ink??Color.white;b.style.fontSize=fontSize;b.style.unityFontStyleAndWeight=FontStyle.Bold;b.style.unityTextAlign=TextAnchor.MiddleCenter;
            b.style.alignItems=Align.Center;b.style.justifyContent=Justify.Center;b.style.flexDirection=FlexDirection.Row;
            if(icon!=null){
                var glyph=SymbolLabel(icon,Mathf.Min(width,height)*.56f,ink??Color.white);
                if(glyph!=null)b.Add(glyph);
                else{
                    var image=new UiImage{image=ControlIcon(icon),scaleMode=ScaleMode.ScaleToFit};image.pickingMode=PickingMode.Ignore;
                    image.tintColor=ink??Color.white;float s=Mathf.Min(width,height)*.52f;image.style.width=s;image.style.height=s;image.style.flexShrink=0;b.Add(image);
                }
            }
            Pressable(b,reducedMotion);parent?.Add(b);return b;
        }
        static void SetCandy(UiButton b,Color fill,Color rim){b.style.backgroundColor=fill;b.style.borderBottomColor=rim;}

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
        Texture2D SkyArt()=>ToyTexture("sky",4,128,(x,y)=>Color.Lerp(Toy.SkyTop,Toy.SkyBottom,y/128f));
        Texture2D CloudArt()=>ToyTexture("cloud",128,64,(x,y)=>{
            float d=Mathf.Min(Ellipse(x,y,40,40,30,18),Mathf.Min(Ellipse(x,y,70,30,30,24),Ellipse(x,y,96,42,26,16)));
            d=Mathf.Min(d,Mathf.Max(Mathf.Abs(x-66)-52,Mathf.Abs(y-48)-8));
            return new Color(1,1,1,Mathf.Clamp01(.5f-d)*.92f);
        });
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
        Texture2D EmptyStarArt()=>ToyTexture("star-empty",96,96,(x,y)=>{
            float d=StarDistance(x,y,48,51,44,20,out _);
            var c=d>-6?new Color(1,1,1,.9f):new Color(1,1,1,.25f);c.a*=Mathf.Clamp01(.5f-d);return c;
        });
        Texture2D BurstArt()=>ToyTexture("burst",256,256,(x,y)=>{
            float dx=x-128,dy=y-118;float angle=Mathf.Atan2(dy,dx);float r=Mathf.Sqrt(dx*dx+dy*dy)/181f;
            bool ray=Mathf.Repeat(angle*12/(2*Mathf.PI),1)<.5f;
            var c=Color.Lerp(Toy.Hex(0xffd23f),Toy.Hex(0xff8a1c),Mathf.Clamp01(r*1.1f));
            return ray?Color.Lerp(c,Color.white,.18f*(1-r)):c;
        });
        // Bricko, the brick robot mascot, drawn from rounded blocks.
        Texture2D RobotArt()=>ToyTexture("robot",96,128,(x,y)=>{
            Color c=Color.clear;float best=float.MaxValue;
            void Block(float l,float t,float r,float b,float radius,Color fill){
                float cx=(l+r)*.5f,cy=(t+b)*.5f,hx=(r-l)*.5f-radius,hy=(b-t)*.5f-radius;
                float qx=Mathf.Abs(x-cx)-hx,qy=Mathf.Abs(y-cy)-hy;
                float d=new Vector2(Mathf.Max(qx,0),Mathf.Max(qy,0)).magnitude+Mathf.Min(Mathf.Max(qx,qy),0)-radius;
                if(d<.5f){float a=Mathf.Clamp01(.5f-d);var shaded=Color.Lerp(fill,fill*.78f,Mathf.Clamp01((y-t)/Mathf.Max(1,b-t))*.6f);shaded.a=1;
                    // Outline: navy ring of 3px around every block.
                    if(d>-3f)shaded=Color.Lerp(Toy.Navy,shaded,Mathf.Clamp01(-d-2f));
                    c=Color.Lerp(c,shaded,a);if(c.a<a)c.a=a;best=Mathf.Min(best,d);}
            }
            var white=Toy.Hex(0xf4f6fb);var red=Toy.Hex(0xe23b3b);var blue=Toy.Hex(0x2f6fe0);var dark=Toy.Hex(0x2a2f45);var yellow=Toy.Hex(0xffc928);
            Block(40,2,56,12,3,red);                 // antenna stud
            Block(22,10,74,44,7,white);              // head
            Block(30,20,44,32,4,dark);Block(52,20,66,32,4,dark); // eyes
            Block(33,22,38,27,2,Color.white);Block(55,22,60,27,2,Color.white); // eye shine
            Block(36,35,60,41,3,dark);               // smile
            Block(25,33,32,38,2.5f,Toy.Hex(0xff9db0));Block(64,33,71,38,2.5f,Toy.Hex(0xff9db0)); // cheeks
            Block(6,50,22,82,6,white);Block(74,50,90,82,6,white); // arms
            Block(18,46,78,88,7,red);                // body
            Block(36,56,60,70,4,yellow);             // chest light
            Block(24,88,46,120,5,blue);Block(50,88,72,120,5,blue); // legs
            return c;
        });

        // ---------------------------------------------------------------
        // Build screen
        // ---------------------------------------------------------------
        void CreatePlayfulHud()
        {
            buildHud.Clear();
            var soft=Toy.Hex(0x5a6688);
            // Sky behind the header; the strip above the safe area gets the same colour.
            hudSkyBleed=new VisualElement();hudSkyBleed.pickingMode=PickingMode.Ignore;hudSkyBleed.style.backgroundColor=Toy.SkyTop;buildHud.Add(hudSkyBleed);
            hudSky=new UiImage{image=SkyArt(),scaleMode=ScaleMode.StretchToFill};hudSky.pickingMode=PickingMode.Ignore;buildHud.Add(hudSky);

            // The 3D scene sits under everything that follows.
            hudScene=new VisualElement();buildHud.Add(hudScene);
            RegisterBuildSceneInput();

            // Header: pause, level name, stars. White pills on the sky.
            hudHeader=HudRow();hudHeader.style.alignItems=Align.Center;hudHeader.style.paddingLeft=12;hudHeader.style.paddingRight=12;hudHeader.pickingMode=PickingMode.Ignore;buildHud.Add(hudHeader);
            var pause=CandyButton(hudHeader,"Home",OpenPause,Color.white,new Color(.11f,.17f,.36f,.16f),48,48,"Pause",18,Toy.Ink);pause.style.borderBottomWidth=3;
            var banner=HudRow();banner.style.flexGrow=1;banner.style.flexBasis=0;banner.style.minWidth=0;banner.style.height=48;banner.style.marginLeft=8;banner.style.marginRight=8;
            SoftSurface(banner,24);banner.style.alignItems=Align.Center;banner.style.justifyContent=Justify.Center;banner.style.paddingLeft=10;banner.style.paddingRight=12;banner.pickingMode=PickingMode.Ignore;hudHeader.Add(banner);
            hudLevel=ToyLabel("",12,Color.white);hudLevel.style.backgroundColor=Toy.Hex(0xef4a57);hudLevel.style.height=22;hudLevel.style.minWidth=22;hudLevel.style.paddingLeft=7;hudLevel.style.paddingRight=7;RoundElement(hudLevel,11);hudLevel.style.marginRight=8;hudLevel.style.flexShrink=0;banner.Add(hudLevel);
            hudName=ToyLabel("",18,Toy.Ink);hudName.style.flexShrink=1;banner.Add(hudName);
            var stars=HudRow();stars.style.height=48;stars.style.flexShrink=0;stars.style.alignItems=Align.Center;stars.style.paddingLeft=12;stars.style.paddingRight=14;
            SoftSurface(stars,24);stars.pickingMode=PickingMode.Ignore;hudHeader.Add(stars);
            var star=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit};star.style.width=22;star.style.height=22;star.pickingMode=PickingMode.Ignore;stars.Add(star);
            hudStars=ToyLabel("0",18,Toy.Ink);hudStars.style.marginLeft=6;stars.Add(hudStars);hudStarPill=stars;
            hudProgressFill=new VisualElement();

            // Old step path (kept for the legacy layout) and tools column: hidden.
            hudStepPath=HudRow();hudStepPath.style.display=DisplayStyle.None;buildHud.Add(hudStepPath);
            hudTools=new VisualElement();hudTools.pickingMode=PickingMode.Ignore;hudTools.style.display=DisplayStyle.None;buildHud.Add(hudTools);

            // Right: hint and "show everything".
            hudRail=new VisualElement();hudRail.pickingMode=PickingMode.Ignore;hudRail.style.alignItems=Align.Center;buildHud.Add(hudRail);
            hudHint=CandyButton(hudRail,"Hint",ShowHint,Toy.Yellow,Toy.YellowRim,52,52,"Hint",18,Toy.Ink);hudHint.style.marginBottom=12;
            var fit=CandyButton(hudRail,"Show everything",ResetView,Color.white,new Color(.11f,.17f,.36f,.16f),52,52,"Reset view",18,Toy.Ink);fit.style.borderBottomWidth=3;
            // Legacy-only buttons, hidden in spatial levels.
            hudRotate=CandyButton(hudRail,"Turn",Rotate,Toy.Blue,Toy.BlueRim,52,52,"Turn");hudRotate.style.marginTop=12;
            var tiltHolder=new VisualElement();tiltHolder.style.display=DisplayStyle.None;hudRail.Add(tiltHolder);
            hudTilt=CandyButton(tiltHolder,"Tilt",()=>RotateSpatial(true),Toy.Purple,Toy.PurpleRim,52,52,"Tilt");
            hudPeek=CandyButton(null,"Model",OpenModelCard,Color.white,Color.white,40,40,"Peek");

            // Bottom left: Bricko's instruction in a navy pill.
            hudMascot=HudRow();hudMascot.pickingMode=PickingMode.Ignore;hudMascot.style.alignItems=Align.Center;buildHud.Add(hudMascot);
            hudBubble=hudMascot;hudMascot.style.backgroundColor=Toy.Navy;RoundElement(hudMascot,20);hudMascot.style.paddingLeft=6;hudMascot.style.paddingRight=14;hudMascot.style.paddingTop=6;hudMascot.style.paddingBottom=6;
            var face=new VisualElement();face.style.width=30;face.style.height=30;face.style.flexShrink=0;face.style.backgroundColor=Toy.Hex(0xef4a57);RoundElement(face,15);face.style.alignItems=Align.Center;face.style.justifyContent=Justify.Center;face.pickingMode=PickingMode.Ignore;hudMascot.Add(face);
            var robot=new UiImage{image=RobotArt(),scaleMode=ScaleMode.ScaleToFit};robot.style.width=20;robot.style.height=26;robot.pickingMode=PickingMode.Ignore;face.Add(robot);
            hudBubbleText=HomeLabel("",13,Color.white,true);hudBubbleText.style.unityTextAlign=TextAnchor.MiddleLeft;Margins(hudBubbleText,0);hudBubbleText.style.marginLeft=8;hudBubbleText.style.paddingLeft=0;hudBubbleText.style.paddingRight=0;hudBubbleText.style.flexShrink=1;hudMascot.Add(hudBubbleText);
            hudInstruction=hudBubbleText;

            // Bottom right: undo and redo in one pill.
            hudActions=HudRow();hudActions.pickingMode=PickingMode.Ignore;SoftSurface(hudActions,22);hudActions.style.overflow=Overflow.Hidden;buildHud.Add(hudActions);
            UiButton Segment(string label,Action action,string icon){
                var b=new UiButton(action){text=""};b.tooltip=label;b.style.width=50;b.style.height=44;Margins(b,0);b.style.paddingLeft=0;b.style.paddingRight=0;b.style.paddingTop=0;b.style.paddingBottom=0;
                b.style.backgroundColor=Color.white;b.style.backgroundImage=StyleKeyword.None;Border(b,0,Color.clear);RoundElement(b,0);b.style.alignItems=Align.Center;b.style.justifyContent=Justify.Center;
                var glyph=SymbolLabel(icon,26,Toy.Ink);if(glyph!=null)b.Add(glyph);hudActions.Add(b);return b;
            }
            hudUndo=Segment("Undo",Undo,"Undo");
            hudRedo=Segment("Redo",Redo,"Redo");hudRedo.style.borderLeftWidth=1;hudRedo.style.borderLeftColor=Toy.Hex(0xe3e9f4);
            hudRestart=CandyButton(null,"Restart",CancelOrRestart,Color.white,Color.white,40,40,"Restart");hudRestartIcon=null;

            // Tray: a white sheet with the step, its progress and the parts.
            hudFooter=new VisualElement();SoftSurface(hudFooter,0);hudFooter.style.borderBottomWidth=0;hudFooter.style.borderTopWidth=1;hudFooter.style.borderTopColor=new Color(.11f,.17f,.36f,.08f);
            hudFooter.style.borderTopLeftRadius=28;hudFooter.style.borderTopRightRadius=28;hudFooter.style.paddingLeft=14;hudFooter.style.paddingRight=14;hudFooter.style.paddingTop=12;hudFooter.style.paddingBottom=6;buildHud.Add(hudFooter);
            var footerBleed=new VisualElement();footerBleed.pickingMode=PickingMode.Ignore;footerBleed.style.position=Position.Absolute;footerBleed.style.left=0;footerBleed.style.right=0;footerBleed.style.bottom=-300;footerBleed.style.height=300;footerBleed.style.backgroundColor=Color.white;hudFooter.Add(footerBleed);
            hudBoxStuds=new VisualElement();
            hudStepRow=HudRow();hudStepRow.style.height=24;hudStepRow.style.flexShrink=0;hudStepRow.style.alignItems=Align.Center;hudFooter.Add(hudStepRow);
            hudStepTag=ToyLabel("",14,Toy.Ink);hudStepTag.style.flexShrink=1;hudStepTag.style.unityTextAlign=TextAnchor.MiddleLeft;hudStepRow.Add(hudStepTag);
            hudStepDots=HudRow();hudStepDots.style.marginLeft=10;hudStepDots.style.alignItems=Align.Center;hudStepDots.pickingMode=PickingMode.Ignore;hudStepRow.Add(hudStepDots);
            var spacer=new VisualElement();spacer.style.flexGrow=1;spacer.pickingMode=PickingMode.Ignore;hudStepRow.Add(spacer);
            hudCount=ToyLabel("",14,soft);hudCount.style.flexShrink=0;hudStepRow.Add(hudCount);
            hudTray=new ScrollView(ScrollViewMode.Horizontal);hudTray.style.height=98;hudTray.style.flexShrink=0;hudTray.style.marginTop=4;hudTray.contentContainer.style.flexDirection=FlexDirection.Row;hudTray.contentContainer.style.paddingTop=10;
            ClipScroll(hudTray);hudTray.horizontalScrollerVisibility=ScrollerVisibility.Hidden;hudTray.verticalScrollerVisibility=ScrollerVisibility.Hidden;hudFooter.Add(hudTray);
            hudTrayEmpty=ToyLabel("All bricks are in! Compare with the model.",14,Toy.Ink);hudTrayEmpty.style.whiteSpace=WhiteSpace.Normal;
            hudTrayEmpty.style.height=98;hudTrayEmpty.style.marginTop=4;hudTrayEmpty.style.flexShrink=0;hudTrayEmpty.style.unityTextAlign=TextAnchor.MiddleCenter;hudTrayEmpty.style.display=DisplayStyle.None;hudFooter.Add(hudTrayEmpty);
            hudConfirmRow=HudRow();hudConfirmRow.style.height=56;hudConfirmRow.style.flexShrink=0;hudConfirmRow.style.alignItems=Align.Center;hudFooter.Add(hudConfirmRow);
            hudTrash=CandyButton(hudConfirmRow,"Remove",()=>{if(removeMode){removeMode=false;removeIndex=-1;RestoreMaterials();}else Remove();},Toy.Orange,Toy.OrangeRim,52,52,"Remove");hudRemove=hudTrash;
            hudCancel=CandyButton(hudConfirmRow,"Restart",CancelOrRestart,Toy.Hex(0x6d86d9),Toy.BoxRim,78,52,null,14);hudCancel.style.marginLeft=8;
            hudConnect=CandyButton(hudConfirmRow,"BUILD!",()=>{if(SpatialMode)ConfirmSpatialAction();else if(removeIndex>=0)Remove();else Place();},Toy.Green,Toy.GreenRim,10,52,null,22);
            hudConnect.style.width=StyleKeyword.Auto;hudConnect.style.flexGrow=1;hudConnect.style.flexBasis=0;hudConnect.style.marginLeft=8;hudConnect.style.borderBottomWidth=5;
            hudBuildLabel=null;

            // Level complete: stars and the next level, kept in the tray.
            hudCompletion=new VisualElement();hudCompletion.style.flexShrink=0;hudCompletion.style.alignSelf=Align.Center;hudCompletion.style.paddingLeft=4;hudCompletion.style.paddingRight=4;hudFooter.Add(hudCompletion);
            victoryHeading=HudRow();victoryHeading.style.height=50;victoryHeading.style.flexShrink=0;victoryHeading.style.alignItems=Align.Center;victoryHeading.style.justifyContent=Justify.Center;hudCompletion.Add(victoryHeading);
            for(int i=0;i<3;i++){var s=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit};s.style.width=i==1?40:32;s.style.height=i==1?40:32;s.style.marginRight=2;s.pickingMode=PickingMode.Ignore;victoryHeading.Add(s);}
            var victoryWords=new VisualElement();victoryWords.style.flexGrow=1;victoryWords.style.minWidth=0;victoryWords.style.marginLeft=8;victoryHeading.Add(victoryWords);
            hudCompleteTitle=ToyLabel("You did it!",24,Toy.Ink);hudCompleteTitle.style.height=30;hudCompleteTitle.style.unityTextAlign=TextAnchor.MiddleLeft;victoryWords.Add(hudCompleteTitle);
            victoryCaption=ToyLabel("",13,soft);victoryCaption.style.height=18;victoryCaption.style.unityTextAlign=TextAnchor.MiddleLeft;victoryWords.Add(victoryCaption);
            hudNext=CandyButton(hudCompletion,"Next level",()=>{if(level+1<levels.Length){LoadLevel(level+1);EnterBuild();}else OpenLibrary(false);},Toy.Green,Toy.GreenRim,10,50,null,21);
            hudNext.style.width=StyleKeyword.Auto;hudNext.style.marginTop=4;
            hudAdmire=CandyButton(hudCompletion,"Look at my model",EnterShowcase,Toy.Hex(0xeef3fb),Toy.Hex(0xd5deee),10,42,null,15,Toy.Ink);hudAdmire.style.width=StyleKeyword.Auto;hudAdmire.style.marginTop=8;

            CreateBrickBar();
            CreateModelWindow();
            CreateStageOverlay();
            CreateMenuCards();
        }

        void RegisterBuildSceneInput()
        {
            hudScene.RegisterCallback<PointerDownEvent>(e=>{
                if(!RetainedHudActive||pinching||e.button!=0||hudPointer>=0||spatialPointer>=0||stageCelebration>=0)return;
                hudPointer=e.pointerId;PointerCaptureHelper.CapturePointer(hudScene,e.pointerId);
                if(SpatialMode&&BeginSpatialScene(e.pointerId,buildRect.position+new Vector2(e.localPosition.x,e.localPosition.y))){e.StopPropagation();return;}
                dragging=true;moved=false;restartConfirm=false;startPointer=lastPointer=new Vector2(e.localPosition.x,e.localPosition.y);
                e.StopPropagation();
            });
            hudScene.RegisterCallback<UnityEngine.UIElements.PointerMoveEvent>(e=>{
                if(hudPointer!=e.pointerId||pinching)return;
                if(SpatialMode&&spatialPointer==e.pointerId){UpdateSpatialPointer(e.pointerId,buildRect.position+new Vector2(e.localPosition.x,e.localPosition.y));e.StopPropagation();return;}
                if(!dragging)return;
                var p=new Vector2(e.localPosition.x,e.localPosition.y);var d=p-lastPointer;lastPointer=p;
                if(Vector2.Distance(p,startPointer)>9)moved=true;
                if(moved){yaw=Mathf.Repeat(yaw+d.x*.65f,360);pitch=Mathf.Clamp(pitch+d.y*.45f,15,78);}
                e.StopPropagation();
            });
            hudScene.RegisterCallback<PointerUpEvent>(e=>{
                if(hudPointer!=e.pointerId)return;
                if(SpatialMode&&spatialPointer==e.pointerId){EndSpatialPointer(e.pointerId,buildRect.position+new Vector2(e.localPosition.x,e.localPosition.y));CancelHudPointer();e.StopPropagation();return;}
                var p=new Vector2(e.localPosition.x,e.localPosition.y);
                bool tap=dragging&&!pinching&&!moved&&Vector2.Distance(p,startPointer)<=9;
                CancelHudPointer();
                p+=buildRect.position;
                if(tap&&buildRect.Contains(p)&&!BuildControls().Contains(p))PickBuildPosition(p);
                e.StopPropagation();
            });
            hudScene.RegisterCallback<PointerCaptureOutEvent>(_=>{if(spatialPointer==hudPointer)CancelSpatialPointer();hudPointer=-1;dragging=false;});
            hudScene.RegisterCallback<UnityEngine.UIElements.PointerCancelEvent>(_=>CancelHudPointer());
            hudScene.RegisterCallback<UnityEngine.UIElements.WheelEvent>(e=>{if(spatialPointer>=0){e.StopPropagation();return;}zoom=Mathf.Clamp(zoom+e.delta.y*.36f*ZoomStep,2.5f,MaxZoom);e.StopPropagation();});
        }

        // Rectangles (UI units, build screen) for the overlays on the scene.
        const float HudHeaderHeight=64, StepPathHeight=60, RailWidth=58;
        // Footer heights include room for every row plus a few units of slack:
        // content that overflowed the old 178 was cut off at the screen's bottom edge.
        const float GoalFooterHeight=136, ShowcaseFooterHeight=122;
        float PlayfulFooterHeight=>completed?(retainedHudFailed?178:0):SpatialMode?156:210;
        VisualElement hudSkyBleed;Label hudTrayEmpty;UiButton hudRestart;UiImage hudRestartIcon;
        // Runtime panels have no theme stylesheet, so a ScrollView's viewport
        // does not clip by itself and its cards draw over neighbouring UI.
        static void ClipScroll(ScrollView scroll){scroll.style.overflow=Overflow.Hidden;scroll.contentViewport.style.overflow=Overflow.Hidden;}
        float StepPathSpace=>0;
        Rect PlayfulToolsRect=>new Rect(buildRect.x+12,buildRect.y+8,112,ModelWindowActive&&!modelOverlayOpen?124:0);

        void LayoutPlayfulHud(float w,float h,float footerHeight)
        {
            HudPosition(hudSkyBleed,0,-300,w,302);
            HudPosition(hudSky,0,0,w,HudHeaderHeight+2);
            HudPosition(hudHeader,0,8,w,48);
            HudPosition(hudScene,buildRect.x,buildRect.y,buildRect.width,buildRect.height);
            HudPosition(hudRail,w-RailWidth-6,buildRect.y+8,RailWidth,buildRect.height-16);
            float bottom=footerHeight+12;
            hudActions.style.position=Position.Absolute;hudActions.style.right=12;hudActions.style.bottom=bottom;hudActions.style.left=StyleKeyword.Auto;hudActions.style.top=StyleKeyword.Auto;
            hudMascot.style.position=Position.Absolute;hudMascot.style.left=12;hudMascot.style.top=StyleKeyword.Auto;hudMascot.style.bottom=bottom;
            hudMascot.style.width=StyleKeyword.Auto;hudMascot.style.height=StyleKeyword.Auto;hudMascot.style.maxWidth=w-24-(SpatialMode&&!completed?112:0);
            HudPosition(hudFooter,0,h-footerHeight,w,footerHeight);
            LayoutModelWindow(w,h,footerHeight);
            LayoutMenuCards(w,h);
        }

        void RebuildStepPath()
        {
            hudStepPath.Clear();stepBadges.Clear();stepPathLevel=level;
            if(!StagedLevel)return;
            int count=spatialPuzzle.Stages.Count;
            for(int i=0;i<count;i++){
                if(i>0){var link=new VisualElement();link.style.flexGrow=1;link.style.height=4;link.style.marginBottom=14;link.style.minWidth=4;link.style.backgroundColor=Toy.Hex(0xd5dcea);RoundElement(link,2);link.pickingMode=PickingMode.Ignore;hudStepPath.Add(link);}
                var cell=new VisualElement();cell.style.alignItems=Align.Center;cell.style.width=count>6?40:56;cell.style.flexShrink=0;cell.pickingMode=PickingMode.Ignore;hudStepPath.Add(cell);
                var badge=new VisualElement();badge.style.width=34;badge.style.height=34;badge.style.alignItems=Align.Center;badge.style.justifyContent=Justify.Center;RoundElement(badge,17);
                Border(badge,0,Color.clear);badge.style.borderBottomWidth=4;badge.pickingMode=PickingMode.Ignore;cell.Add(badge);
                var icon=new UiImage{scaleMode=ScaleMode.ScaleToFit};icon.style.width=18;icon.style.height=18;icon.pickingMode=PickingMode.Ignore;badge.Add(icon);
                var number=ToyLabel("",11,Color.white);number.style.position=Position.Absolute;number.style.left=0;number.style.right=0;number.style.top=0;number.style.bottom=2;badge.Add(number);
                var name=ToyLabel(spatialPuzzle.Stages[i].Name,10,Toy.Ink);name.style.height=14;name.style.marginTop=1;name.style.maxWidth=count>6?40:58;cell.Add(name);
                stepBadges.Add((badge,icon,number,name));
            }
        }

        void UpdateStepPath()
        {
            if(stepPathLevel!=level||stepBadges.Count!=(StagedLevel?spatialPuzzle.Stages.Count:0))RebuildStepPath();
            if(!StagedLevel)return;
            int current=CurrentStage;
            float glow=reducedMotion?0:.5f+.5f*Mathf.Sin(Time.unscaledTime*5f);
            for(int i=0;i<stepBadges.Count;i++){
                var (badge,icon,number,name)=stepBadges[i];
                bool done=completed||i<current,now=!done&&i==current;
                float size=now?44:34;badge.style.width=size;badge.style.height=size;RoundElement(badge,size*.5f);
                badge.style.backgroundColor=done?Toy.Done:now?Toy.Current:Toy.Locked;
                badge.style.borderBottomColor=done?Toy.Hex(0x1c8a36):now?Toy.Hex(0x9c4600):Toy.Hex(0x8e9ab4);
                badge.style.marginTop=now?-6:0;
                Border(badge,0,Color.clear);badge.style.borderBottomWidth=4;badge.style.borderBottomColor=now?Toy.Hex(0x9c4600):done?Toy.Hex(0x1c8a36):Toy.Hex(0x8e9ab4);
                if(now)badge.style.scale=new UnityEngine.UIElements.Scale(Vector3.one*(1f+.05f*glow));else badge.style.scale=new UnityEngine.UIElements.Scale(Vector3.one);
                icon.style.display=now?DisplayStyle.None:DisplayStyle.Flex;icon.image=ControlIcon(done?"Check":"Lock");
                number.style.display=now?DisplayStyle.Flex:DisplayStyle.None;
                number.text=now&&spatialGuideState!=null?$"{spatialGuideState.StageMatched}/{spatialGuideState.StageCount}":"";
                name.style.color=done?Toy.Hex(0x167a2e):now?Toy.Hex(0x9c4600):Toy.Hex(0x6b7690);
            }
        }

        void UpdatePlayfulHud()
        {
            hudLevel.text=(level+1).ToString();hudName.text=game.Puzzle.Name;hudStars.text=Stars.ToString();
            hudCount.text=$"{BuildCount} / {TargetCount}";
            hudStepTag.text=StagedLevel?$"Step {CurrentStage+1} · {spatialPuzzle.Stages[CurrentStage].Name}":"Build the model";
            UpdateStepDots();
            hudRail.style.display=completed?DisplayStyle.None:DisplayStyle.Flex;
            hudMascot.style.display=completed||string.IsNullOrEmpty(hudBubbleText.text)?DisplayStyle.None:DisplayStyle.Flex;
            hudActions.style.display=completed?DisplayStyle.None:DisplayStyle.Flex;
            hudMascot.style.backgroundColor=restartConfirm?Toy.Hex(0xec4653):Toy.Navy;
        }

        VisualElement hudStepDots;int stepDotsKey=-1;
        void UpdateStepDots()
        {
            int count=StagedLevel?spatialPuzzle.Stages.Count:0,key=level*4096+count*64+(StagedLevel?CurrentStage:0);
            if(key==stepDotsKey)return;stepDotsKey=key;hudStepDots.Clear();
            for(int i=0;i<count&&count>1;i++)
            {
                var dot=new VisualElement();dot.pickingMode=PickingMode.Ignore;dot.style.width=count>8?14:24;dot.style.height=8;dot.style.marginRight=4;RoundElement(dot,4);
                dot.style.backgroundColor=i<CurrentStage?Toy.Hex(0x34c26a):i==CurrentStage?Toy.Yellow:Toy.Hex(0xd9e2f2);hudStepDots.Add(dot);
            }
        }

        // ---------------------------------------------------------------
        // Step complete reward
        // ---------------------------------------------------------------
        void CreateStageOverlay()
        {
            stageOverlay=new VisualElement();Fill(stageOverlay,0,0,0,0);stageOverlay.style.display=DisplayStyle.None;stageOverlay.style.alignItems=Align.Center;stageOverlay.style.overflow=Overflow.Hidden;buildHud.Add(stageOverlay);
            stageBurst=new UiImage{image=BurstArt(),scaleMode=ScaleMode.ScaleAndCrop};stageBurst.pickingMode=PickingMode.Ignore;Fill(stageBurst,0,0,0,0);stageOverlay.Add(stageBurst);
            stageConfettiLayer=new VisualElement();stageConfettiLayer.pickingMode=PickingMode.Ignore;Fill(stageConfettiLayer,0,0,0,0);stageOverlay.Add(stageConfettiLayer);
            var colors=new[]{Toy.Red,Toy.Blue,Toy.Done,Toy.Purple,Color.white,Toy.Hex(0x5cc8f0)};var random=new System.Random(7);
            for(int i=0;i<28;i++){
                var piece=new VisualElement();piece.pickingMode=PickingMode.Ignore;piece.style.position=Position.Absolute;piece.style.width=8+random.Next(5);piece.style.height=12+random.Next(6);
                piece.style.backgroundColor=colors[i%colors.Length];RoundElement(piece,2);stageConfettiLayer.Add(piece);
                confetti.Add((piece,(float)random.NextDouble(),60+(float)random.NextDouble()*90,(float)random.NextDouble()*360-180,(float)random.NextDouble()*1.2f));
            }
            var column=new VisualElement();column.style.flexGrow=1;column.style.width=Length.Percent(100);column.style.maxWidth=440;column.style.alignItems=Align.Center;column.style.paddingLeft=16;column.style.paddingRight=16;column.style.paddingTop=24;column.style.paddingBottom=18;column.pickingMode=PickingMode.Ignore;stageOverlay.Add(column);
            var banner=new VisualElement();banner.style.backgroundColor=Toy.Red;Border(banner,0,Color.clear);banner.style.borderBottomWidth=8;banner.style.borderBottomColor=Toy.RedRim;RoundElement(banner,20);
            banner.style.paddingLeft=26;banner.style.paddingRight=26;banner.style.paddingTop=6;banner.style.paddingBottom=8;banner.pickingMode=PickingMode.Ignore;column.Add(banner);
            stageKicker=ToyLabel("",13,Toy.Hex(0xffe0e3));stageKicker.style.height=18;banner.Add(stageKicker);
            stageTitle=ToyLabel("",30,Color.white);stageTitle.style.height=38;banner.Add(stageTitle);
            var starRow=HudRow();starRow.style.marginTop=18;starRow.style.alignItems=Align.FlexEnd;starRow.pickingMode=PickingMode.Ignore;column.Add(starRow);
            for(int i=0;i<3;i++){var s=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit};float size=i==1?76:60;s.style.width=size;s.style.height=size;s.style.marginLeft=6;s.style.marginRight=6;s.pickingMode=PickingMode.Ignore;starRow.Add(s);stageStars.Add(s);}
            var talk=HudRow();talk.style.marginTop=18;talk.style.alignItems=Align.Center;talk.style.alignSelf=Align.Stretch;talk.pickingMode=PickingMode.Ignore;column.Add(talk);
            var robot=new UiImage{image=RobotArt(),scaleMode=ScaleMode.ScaleToFit};robot.style.width=66;robot.style.height=88;robot.style.flexShrink=0;robot.pickingMode=PickingMode.Ignore;talk.Add(robot);
            var bubble=new VisualElement();bubble.style.flexGrow=1;bubble.style.flexShrink=1;bubble.style.minWidth=0;bubble.style.marginLeft=8;bubble.style.backgroundColor=Color.white;Border(bubble,3,Toy.Navy);RoundElement(bubble,16);
            bubble.style.paddingLeft=12;bubble.style.paddingRight=12;bubble.style.paddingTop=8;bubble.style.paddingBottom=9;bubble.pickingMode=PickingMode.Ignore;talk.Add(bubble);
            stageSpeech=HomeLabel("",15,Toy.Ink,true);stageSpeech.style.unityTextAlign=TextAnchor.MiddleLeft;Margins(stageSpeech,0);bubble.Add(stageSpeech);
            var reward=HudRow();reward.style.alignSelf=Align.FlexEnd;reward.style.marginTop=10;reward.style.alignItems=Align.Center;reward.style.backgroundColor=Toy.Navy;Border(reward,0,Color.clear);reward.style.borderBottomWidth=5;reward.style.borderBottomColor=Toy.Hex(0x0d1533);RoundElement(reward,16);
            reward.style.paddingLeft=10;reward.style.paddingRight=12;reward.style.height=42;reward.pickingMode=PickingMode.Ignore;column.Add(reward);
            var rewardStar=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit};rewardStar.style.width=24;rewardStar.style.height=24;rewardStar.pickingMode=PickingMode.Ignore;reward.Add(rewardStar);
            var plus=ToyLabel("+3",20,Color.white);plus.style.marginLeft=4;reward.Add(plus);
            var grow=new VisualElement();grow.style.flexGrow=1;grow.pickingMode=PickingMode.Ignore;column.Add(grow);
            var next=new VisualElement();next.style.alignSelf=Align.Stretch;next.style.backgroundColor=Toy.Box;Border(next,0,Color.clear);next.style.borderBottomWidth=8;next.style.borderBottomColor=Toy.BoxRim;RoundElement(next,22);
            next.style.paddingLeft=14;next.style.paddingRight=14;next.style.paddingTop=10;next.style.paddingBottom=14;column.Add(next);
            stageNextTitle=ToyLabel("",17,Color.white);stageNextTitle.style.unityTextAlign=TextAnchor.MiddleLeft;stageNextTitle.style.height=24;next.Add(stageNextTitle);
            stageNextRow=HudRow();stageNextRow.style.marginTop=10;stageNextRow.style.height=92;stageNextRow.pickingMode=PickingMode.Ignore;next.Add(stageNextRow);
            var go=CandyButton(next,"LET'S GO!",CloseStageCelebration,Toy.Green,Toy.GreenRim,10,54,null,24);go.style.width=StyleKeyword.Auto;go.style.marginTop=12;Border(go,0,Color.clear);go.style.borderBottomWidth=6;go.style.borderBottomColor=Toy.GreenRim;
        }

        // Parts the given step uses, with counts, in the order it uses them.
        List<(Part part,int count,bool isNew)> StageParts(int stage)
        {
            var result=new List<(Part,int,bool)>();
            if(!StagedLevel||stage<0||stage>=spatialPuzzle.Stages.Count)return result;
            var earlier=new HashSet<Part>();
            for(int s=0;s<stage;s++){var r=spatialPuzzle.Stages[s];for(int i=r.Start;i<r.Start+r.Count;i++)earlier.Add(VisualPart(spatialPuzzle.Target[i]));}
            var range=spatialPuzzle.Stages[stage];var order=new List<Part>();var counts=new Dictionary<Part,int>();
            for(int i=range.Start;i<range.Start+range.Count;i++){var p=VisualPart(spatialPuzzle.Target[i]);if(!counts.ContainsKey(p)){counts[p]=0;order.Add(p);}counts[p]++;}
            foreach(var p in order)result.Add((p,counts[p],!earlier.Any(e=>e.Shape==p.Shape)));
            return result;
        }

        void ShowStageCelebration(int stage)
        {
            if(stageOverlay==null||!StagedLevel||stage<=0||stage>=spatialPuzzle.Stages.Count)return;
            CancelAllPointers();stageCelebration=stage;stageCelebrationStart=Time.unscaledTime;
            var finished=spatialPuzzle.Stages[stage-1].Name;var upcoming=spatialPuzzle.Stages[stage].Name;
            stageKicker.text=$"STEP {stage} OF {spatialPuzzle.Stages.Count}";
            stageTitle.text=$"{finished} done!";
            string[] cheers={"Super build!","Awesome!","Great job!","Wow, look at that!"};
            stageSpeech.text=$"{cheers[(level+stage)%cheers.Length]} Now let's build the {upcoming}!";
            stageNextTitle.text=$"Next up: the {upcoming}";
            stageNextRow.Clear();
            foreach(var (part,count,isNew) in StageParts(stage).Take(3)){
                var card=new VisualElement();card.style.flexGrow=1;card.style.flexBasis=0;card.style.minWidth=0;card.style.marginRight=8;card.style.backgroundColor=Color.white;RoundElement(card,16);
                Border(card,0,Color.clear);card.style.borderBottomWidth=5;card.style.borderBottomColor=Toy.CardRim;card.style.alignItems=Align.Center;card.style.paddingTop=6;card.pickingMode=PickingMode.Ignore;stageNextRow.Add(card);
                var art=new UiImage{image=Thumbnail(part),scaleMode=ScaleMode.ScaleToFit};art.style.width=58;art.style.height=52;art.pickingMode=PickingMode.Ignore;card.Add(art);
                var caption=ToyLabel(part.TrayLabel,12,Toy.Ink);caption.style.maxWidth=Length.Percent(95);card.Add(caption);
                var badge=ToyLabel(count.ToString(),13,Color.white);badge.style.position=Position.Absolute;badge.style.top=-8;badge.style.right=-6;badge.style.minWidth=26;badge.style.height=26;badge.style.backgroundColor=Toy.Red;Border(badge,2,Color.white);RoundElement(badge,13);badge.style.paddingLeft=4;badge.style.paddingRight=4;card.Add(badge);
                if(isNew){var tag=ToyLabel("NEW!",11,Toy.Navy);tag.style.position=Position.Absolute;tag.style.top=-9;tag.style.left=-4;tag.style.height=20;tag.style.paddingLeft=7;tag.style.paddingRight=7;tag.style.backgroundColor=Toy.Yellow;Border(tag,2,Color.white);RoundElement(tag,10);card.Add(tag);}
            }
        }

        void CloseStageCelebration()
        {
            stageCelebration=-1;if(stageOverlay!=null)stageOverlay.style.display=DisplayStyle.None;
        }

        void UpdateStageCelebration(float w,float h)
        {
            if(stageOverlay==null)return;
            bool open=stageCelebration>=0&&!completed;
            stageOverlay.style.display=open?DisplayStyle.Flex:DisplayStyle.None;
            if(!open){stageCelebration=-1;return;}
            float t=Time.unscaledTime-stageCelebrationStart;
            for(int i=0;i<stageStars.Count;i++){
                float local=reducedMotion?1f:Mathf.Clamp01((t-.15f-i*.18f)/.35f);
                float pop=local<1f?Mathf.Sin(local*Mathf.PI*.5f)*(1f+.25f*Mathf.Sin(local*Mathf.PI)):1f;
                stageStars[i].style.scale=new UnityEngine.UIElements.Scale(Vector3.one*Mathf.Max(.01f,pop));stageStars[i].style.opacity=local>0?1f:0f;
            }
            stageConfettiLayer.style.display=reducedMotion?DisplayStyle.None:DisplayStyle.Flex;
            if(reducedMotion)return;
            foreach(var (piece,x,speed,spin,delay) in confetti){
                float life=Mathf.Max(0,t-delay);float y=-20+Mathf.Repeat(life*speed,h+40);
                piece.style.left=x*w+Mathf.Sin(life*2f+x*9f)*14f;piece.style.top=y;
                piece.style.rotate=new UnityEngine.UIElements.Rotate(new UnityEngine.UIElements.Angle(spin*life));
            }
        }
    }
}
