using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;
using UiImage = UnityEngine.UIElements.Image;

namespace Brickora
{
    // The one set of parts every screen is made of: colours, type, moulded
    // buttons, panels, switches. Rules: warm cream for surfaces, navy ink for
    // words, sun yellow only for the main action, coral only for "careful",
    // green only for progress. Fredoka for headings, Nunito for everything else.
    public sealed partial class BrickoraGame
    {
        static class Kit
        {
            public static readonly Color Ink=Toy.Hex(0x27315c), Soft=Toy.Hex(0x69718f);
            public static readonly Color Cream=Toy.Hex(0xfffaf0), Sand=Toy.Hex(0xefe6d6), Line=Toy.Hex(0xe2d8c6);
            public static readonly Color Sun=Toy.Hex(0xffc83a), Coral=Toy.Hex(0xf0604f), Leaf=Toy.Hex(0x45b96c);
            public static readonly Color Shade=new Color(.12f,.15f,.30f,.45f);
            // Spacing steps and corner radii.
            public const float Gap=8, Edge=14, Small=14, Panel=30;
        }

        Font bodyFont;bool bodyFontLoaded;
        // Body text: Nunito. Headings inherit Fredoka from the panel root.
        T Body<T>(T e) where T:VisualElement
        {
            if(!bodyFontLoaded){bodyFontLoaded=true;bodyFont=Resources.Load<Font>("Fonts/Nunito-ExtraBold");}
            if(bodyFont!=null)e.style.unityFontDefinition=new StyleFontDefinition(FontDefinition.FromFont(bodyFont));
            e.style.unityFontStyleAndWeight=FontStyle.Normal;return e;
        }
        Label Text(string text,float size,Color color)=>Body(ToyLabel(text,size,color));
        // Words straight on the sky: navy by day, white in the night world.
        readonly List<Label> skyWords=new List<Label>();bool skyDark;
        Label OnSky(Label l){skyWords.Add(l);l.style.overflow=Overflow.Visible;InkOnSky(l);return l;}
        void InkOnSky(Label l)
        {
            l.style.color=skyDark?Color.white:Kit.Ink;
            l.style.textShadow=skyDark?new TextShadow{offset=new Vector2(0,1.5f),blurRadius=3.5f,color=new Color(.09f,.10f,.32f,.6f)}:new TextShadow{offset=Vector2.zero,blurRadius=6f,color=new Color(1,1,1,.75f)};
        }
        void InkSky(bool dark){skyDark=dark;foreach(var l in skyWords)InkOnSky(l);}

        // ---------------------------------------------------------------
        // Moulded surface: nine-slice art with a rounded face, a darker lower
        // edge and a soft shadow, tinted to any colour; a second layer adds
        // the light. Drawn once, shared by every button and panel.
        // ---------------------------------------------------------------
        const float SkinRadius=24,SkinMargin=14,SkinSize=2*(SkinRadius+SkinMargin)+2;
        static float RoundRect(float x,float y,float l,float t,float r,float b,float radius)
        {
            float qx=Mathf.Abs(x-(l+r)*.5f)-(r-l)*.5f+radius,qy=Mathf.Abs(y-(t+b)*.5f)-(b-t)*.5f+radius;
            return new Vector2(Mathf.Max(qx,0),Mathf.Max(qy,0)).magnitude+Mathf.Min(Mathf.Max(qx,qy),0)-radius;
        }
        Texture2D SkinBody(bool raised)=>ToyTexture(raised?"skin-raised":"skin-flat",(int)SkinSize,(int)SkinSize,(x,y)=>
        {
            const float m=SkinMargin,s=SkinSize;float rim=raised?4.5f:0;
            float blur=RoundRect(x,y-(raised?3f:4f),m+1,m+1,s-m-1,s-m-1,SkinRadius),shadow=Mathf.Clamp01(1f-blur/(m-4f));shadow=shadow*shadow*(raised?.26f:.15f);
            float body=Mathf.Clamp01(.5f-RoundRect(x,y,m,m,s-m,s-m,SkinRadius)*ArtScale),face=Mathf.Clamp01(.5f-RoundRect(x,y,m,m,s-m,s-m-rim,SkinRadius)*ArtScale);
            float value=Mathf.Lerp(.74f,1f,face),a=body+shadow*(1-body);
            float v=a>0?value*body/a:0;return new Color(v,v,v+(a>0?(1-body)*shadow*.12f/a:0),a);
        });
        Texture2D SkinLight()=>ToyTexture("skin-light",(int)SkinSize,(int)SkinSize,(x,y)=>
        {
            const float m=SkinMargin,s=SkinSize;float d=RoundRect(x,y,m,m,s-m,s-m-4.5f,SkinRadius),face=Mathf.Clamp01(.5f-d*ArtScale);
            float down=Mathf.Clamp01((y-m)/SkinRadius),ramp=.24f*(1-down)*(1-down);
            float line=Mathf.Clamp01(1f-Mathf.Abs(d+2.2f)/1.1f)*Mathf.Clamp01(1.1f-down*1.5f)*.55f;
            return new Color(1,1,1,face*Mathf.Max(ramp,line));
        });
        sealed class Skin : VisualElement
        {
            public readonly VisualElement Tint,Light;public Color Fill;
            public Skin(Texture2D body,Texture2D light,float radius,bool round)
            {
                // Nine slices that just meet leave hairlines: keep a little middle.
                if(!round)radius*=.965f;pickingMode=PickingMode.Ignore;name="Skin";BrickoraGame.Fill(this,0,0,0,0);
                VisualElement Layer(Texture2D art)
                {
                    var e=new VisualElement{pickingMode=PickingMode.Ignore};float out_=-SkinMargin*radius/SkinRadius;BrickoraGame.Fill(e,out_,out_,out_,out_);
                    e.style.backgroundImage=new StyleBackground(art);if(round){e.style.backgroundSize=new BackgroundSize(Length.Percent(100),Length.Percent(100));Add(e);return e;}int cut=Mathf.RoundToInt((SkinRadius+SkinMargin)*ArtScale);
                    e.style.unitySliceLeft=cut;e.style.unitySliceRight=cut;e.style.unitySliceTop=cut;e.style.unitySliceBottom=cut;e.style.unitySliceScale=radius/SkinRadius/ArtScale;Add(e);return e;
                }
                Tint=Layer(body);if(light!=null)Light=Layer(light);
            }
            public void Paint(Color c){if(Fill==c)return;Fill=c;Tint.style.unityBackgroundImageTintColor=c;}
        }
        // Puts a moulded skin behind everything the element holds.
        Skin Mould(VisualElement e,Color fill,float radius,bool raised=true,bool round=false)
        {
            var skin=new Skin(SkinBody(raised),raised?SkinLight():null,radius,round);e.Insert(0,skin);skin.Paint(fill);
            e.style.backgroundColor=Color.clear;e.style.backgroundImage=StyleKeyword.None;Border(e,0,Color.clear);e.style.overflow=Overflow.Visible;return skin;
        }
        static void Paint(VisualElement e,Color fill){if(e.childCount>0&&e[0] is Skin skin)skin.Paint(fill);}
        // A calm surface: cream paper with a soft shadow and no rim.
        Skin Sheet(VisualElement e,float radius,Color? fill=null)=>Mould(e,fill??Kit.Cream,radius,false);

        // Every button in the game. Icon, caption or both.
        UiButton Press(VisualElement parent,string caption,string icon,Action action,Color fill,float width,float height,float radius=-1,float fontSize=17,Color? ink=null)
        {
            var color=ink??Kit.Ink;var b=new UiButton(action){text=""};b.tooltip=caption??icon;
            if(width>0)b.style.width=width;b.style.height=height;b.style.minHeight=height;b.style.flexShrink=0;Margins(b,0);Pad(b,0);
            float r=radius<0?height*.5f:radius;Mould(b,fill,r,true,width==height&&radius<0);b.style.paddingBottom=4.5f*r/SkinRadius;
            b.style.flexDirection=FlexDirection.Row;b.style.alignItems=Align.Center;b.style.justifyContent=Justify.Center;
            if(icon!=null){var glyph=SymbolLabel(icon,caption==null?Mathf.Round(height*.52f):Mathf.Round(fontSize*1.3f),color);if(glyph!=null){glyph.name="Glyph";b.Add(glyph);if(caption!=null)glyph.style.marginRight=7;}}
            if(caption!=null){var label=ToyLabel(caption,fontSize,color);label.name="Caption";label.pickingMode=PickingMode.Ignore;label.style.flexShrink=1;label.style.minWidth=0;b.Add(label);b.style.paddingLeft=14;b.style.paddingRight=14;}
            Springy(b);parent?.Add(b);return b;
        }
        static void Caption(UiButton b,string text){var l=b.Q<Label>("Caption");if(l!=null&&l.text!=text)l.text=text;}
        static void Usable(UiButton b,bool on){if(b.enabledSelf!=on)b.SetEnabled(on);b.style.opacity=on?1f:.38f;}
        // Round tool with a small caption under it.
        UiButton Tool(VisualElement parent,string caption,string icon,Action action,Color? fill=null,float size=54)
        {
            var cell=new VisualElement{pickingMode=PickingMode.Ignore};cell.style.alignItems=Align.Center;cell.style.width=size+22;cell.style.flexShrink=0;parent.Add(cell);
            var b=Press(cell,null,icon,action,fill??Kit.Cream,size,size);b.tooltip=caption;
            var label=Text(caption,12,Kit.Soft);label.style.height=18;label.style.marginTop=3;label.style.overflow=Overflow.Visible;cell.Add(label);return b;
        }

        // Track with a knob; the whole row is the target.
        VisualElement Switch(VisualElement parent,string caption,string detail,Func<bool> value,Action toggle)
        {
            var row=HudRow();row.style.alignItems=Align.Center;row.style.minHeight=62;row.style.flexShrink=0;row.style.paddingTop=8;row.style.paddingBottom=8;parent.Add(row);
            var words=new VisualElement{pickingMode=PickingMode.Ignore};words.style.flexGrow=1;words.style.flexBasis=0;words.style.minWidth=0;words.style.marginRight=12;row.Add(words);
            var name=ToyLabel(caption,17,Kit.Ink);name.style.unityTextAlign=TextAnchor.MiddleLeft;name.style.height=22;words.Add(name);
            if(detail!=null){var more=Text(detail,13,Kit.Soft);more.style.unityTextAlign=TextAnchor.MiddleLeft;more.style.whiteSpace=WhiteSpace.Normal;words.Add(more);}
            var track=new VisualElement{pickingMode=PickingMode.Ignore};track.style.width=58;track.style.height=34;track.style.flexShrink=0;RoundElement(track,17);Ease(track,.18f,EasingMode.EaseOut,"background-color");row.Add(track);
            var knob=new VisualElement{pickingMode=PickingMode.Ignore};knob.style.position=Position.Absolute;knob.style.top=4;knob.style.width=26;knob.style.height=26;Ease(knob,.2f,EasingMode.EaseOutBack,"left");track.Add(knob);Mould(knob,Kit.Cream,13,true,true);
            void Show(){bool on=value();track.style.backgroundColor=on?Kit.Leaf:Toy.Hex(0xcfc6b6);knob.style.left=on?28:4;}
            Show();row.schedule.Execute(Show).Every(120);
            row.RegisterCallback<ClickEvent>(_=>{toggle();Play(false);if(haptics)HapticFeedback.Select();Show();});return row;
        }
        VisualElement Slider(VisualElement parent,string caption,Func<float> value,Action<float,bool> change)
        {
            var box=new VisualElement();box.style.flexShrink=0;box.style.paddingTop=8;box.style.paddingBottom=12;parent.Add(box);
            var name=ToyLabel(caption,17,Kit.Ink);name.style.unityTextAlign=TextAnchor.MiddleLeft;name.style.height=22;box.Add(name);
            var area=new VisualElement();area.style.height=36;area.style.marginTop=2;box.Add(area);
            var track=new VisualElement{pickingMode=PickingMode.Ignore};HudPosition(track,0,13,0,10);track.style.width=Length.Percent(100);track.style.backgroundColor=Kit.Sand;RoundElement(track,5);area.Add(track);
            var fill=new VisualElement{pickingMode=PickingMode.Ignore};fill.style.height=10;fill.style.backgroundColor=Kit.Leaf;RoundElement(fill,5);track.Add(fill);
            var knob=new VisualElement{pickingMode=PickingMode.Ignore};HudPosition(knob,0,3,30,30);area.Add(knob);Mould(knob,Kit.Cream,15,true,true);
            int held=-1;
            void Show(){float v=value(),w=area.layout.width;fill.style.width=Length.Percent(v*100);if(w>0)knob.style.left=v*(w-30);}
            void Set(float x,bool done){float w=area.layout.width;if(w>30)change(Mathf.Clamp01((x-15)/(w-30)),done);Show();}
            area.schedule.Execute(Show).Every(100);
            area.RegisterCallback<PointerDownEvent>(e=>{if(held>=0)return;held=e.pointerId;PointerCaptureHelper.CapturePointer(area,held);Set(e.localPosition.x,false);e.StopPropagation();});
            area.RegisterCallback<UnityEngine.UIElements.PointerMoveEvent>(e=>{if(e.pointerId==held){Set(e.localPosition.x,false);e.StopPropagation();}});
            area.RegisterCallback<PointerUpEvent>(e=>{if(e.pointerId!=held)return;Set(e.localPosition.x,true);int id=held;held=-1;PointerCaptureHelper.ReleasePointer(area,id);e.StopPropagation();});
            area.RegisterCallback<PointerCaptureOutEvent>(_=>held=-1);return box;
        }
        static VisualElement Rule(VisualElement parent){var line=new VisualElement{pickingMode=PickingMode.Ignore};line.style.height=1;line.style.flexShrink=0;line.style.backgroundColor=Kit.Line;parent.Add(line);return line;}
        static VisualElement Track(VisualElement parent,float height,out VisualElement fill)
        {
            var track=new VisualElement{pickingMode=PickingMode.Ignore};track.style.height=height;track.style.flexShrink=0;track.style.backgroundColor=Kit.Sand;RoundElement(track,height*.5f);track.style.overflow=Overflow.Hidden;parent.Add(track);
            fill=new VisualElement{pickingMode=PickingMode.Ignore};fill.style.height=height;fill.style.backgroundColor=Kit.Leaf;RoundElement(fill,height*.5f);track.Add(fill);return track;
        }
    }
}
