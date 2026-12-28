using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;

namespace Brickora
{
    // Two ways to play beside the path: the daily figure and free build. Both
    // sit after the catalog in `levels`, so building, saving and the HUD work
    // as for any level; neither ever moves the player's place on the path.
    public sealed partial class BrickoraGame
    {
        const string DailyKey="Brickora.Daily.v1.";
        int dailyDay=int.MinValue,dailySource=-1,campaignLevel;
        // The capture tour sets the date; the game asks the device.
        internal static DateTime? clockOverride;
        static DateTime Today=>clockOverride??DateTime.Now;
        int DailyIndex=>catalogCount;
        int FreeIndex=>catalogCount+1;
        bool Special=>level>=catalogCount;
        bool DailyLevel=>level==DailyIndex;
        bool Sandbox=>level==FreeIndex;
        bool DailyReady=>dailySource>=0;
        string LevelTag=>DailyLevel?"Daily figure":Sandbox?"Free build":$"Level {level+1}";

        void AddSpecials()
        {
            var list=levels.ToList();list.Add(levels[0]);list.Add(FreeBuild.Create(SpatialCatalog.Standard)??levels[0]);levels=list.ToArray();
            RefreshDaily();
        }

        // A new day brings a new figure, and an earlier day's unfinished copy
        // goes. The figure never changes under the player's hands.
        void RefreshDaily()
        {
            int day=DailyFigure.Day(Today);if(day==dailyDay||DailyLevel&&dailySource>=0)return;
            int source=DailyFigure.Pick(levels,catalogCount,day);var copy=source>=0?DailyFigure.Copy(levels[source]):null;
            if(copy==null){dailySource=-1;return;}
            dailyDay=day;dailySource=source;levels[DailyIndex]=copy;
            if(modelThumbnails.TryGetValue(DailyIndex,out var picture)){modelThumbnails.Remove(DailyIndex);if(picture!=null){picture.Release();Destroy(picture);}}
            failedModelThumbnails.Remove(DailyIndex);
            if(PlayerPrefs.GetInt(DailyKey+"Day",int.MinValue)!=day)
            {
                ForgetDaily(PlayerPrefs.GetString(DailyKey+"Name",""));
                PlayerPrefs.SetInt(DailyKey+"Day",day);PlayerPrefs.SetString(DailyKey+"Name",copy.Name);PlayerPrefs.Save();
            }
        }
        static void ForgetDaily(string name)
        {
            if(string.IsNullOrEmpty(name))return;
            foreach(var key in new[]{"Brickora.Save.v1.","Brickora.Save.v2.","Brickora.Collected.v1.","Brickora.Stars.v1.","Brickora.Hints.v1."})PlayerPrefs.DeleteKey(key+name);
            foreach(var tail in new[]{".last-good",".rejected"})PlayerPrefs.DeleteKey("Brickora.Save.v2."+name+tail);
        }

        bool DailyDone=>DailyReady&&PlayerPrefs.GetInt(DailyKey+"Done",int.MinValue)==dailyDay;
        // Days in a row; a missed day starts again at one.
        int DailyStreak
        {
            get{int last=PlayerPrefs.GetInt(DailyKey+"Done",int.MinValue);return last==dailyDay||last==dailyDay-1?PlayerPrefs.GetInt(DailyKey+"Streak",0):0;}
        }
        int DailyStars=>Mathf.Max(0,PlayerPrefs.GetInt(DailyKey+"Stars",0));
        int DailyBest=>Mathf.Max(DailyStreak,PlayerPrefs.GetInt(DailyKey+"Best",0));
        // Once a day: a bonus star and one more day in the streak; every
        // seventh day in a row three stars more.
        void DailyFinished()
        {
            int last=PlayerPrefs.GetInt(DailyKey+"Done",int.MinValue);if(last==dailyDay)return;
            int streak=DailyFigure.Streak(last,PlayerPrefs.GetInt(DailyKey+"Streak",0),dailyDay);
            PlayerPrefs.SetInt(DailyKey+"Streak",streak);PlayerPrefs.SetInt(DailyKey+"Best",Mathf.Max(streak,PlayerPrefs.GetInt(DailyKey+"Best",0)));
            PlayerPrefs.SetInt(DailyKey+"Done",dailyDay);PlayerPrefs.SetInt(DailyKey+"Stars",DailyStars+1+DailyFigure.StreakBonus(streak));starsDirty=true;
            PlayerPrefs.Save();if(!reminder&&!ReminderAsked)reminderPromptDue=true;PlanReminders();
        }

        void OpenDaily()
        {
            if(adOpen)return;
            if(!DailyLevel)RefreshDaily();if(!DailyReady)return;
            Play(false);if(!DailyLevel)LoadLevel(DailyIndex);EnterBuild();
        }

        // Home always belongs to the path: leaving a special goes back to the
        // level the player was on. The special keeps its own save.
        void ReturnToCampaign(){if(Special)LoadLevel(Mathf.Clamp(campaignLevel,0,catalogCount-1));}

        // ---------------------------------------------------------------
        // Free build: one colour at a time in the tray
        // ---------------------------------------------------------------
        Ink freeInk=Ink.Red;bool freeInkLoaded,paletteOpen;
        UiButton hudColour;VisualElement freePalette;Label freePaletteNote;readonly System.Collections.Generic.List<UiButton> freeSwatches=new System.Collections.Generic.List<UiButton>();
        Ink paletteAsked=Ink.Red;float paletteAskedAt=-10;
        bool InkOpen(Ink ink)=>SpecialInks.Unlocked(ink,Stars);
        Part[] FreeTray()
        {
            if(!freeInkLoaded){freeInkLoaded=true;int saved=PlayerPrefs.GetInt("Brickora.Free.v1.Ink",(int)Ink.Red);freeInk=PartRange.ValidInk((Ink)saved)&&InkOpen((Ink)saved)?(Ink)saved:Ink.Red;}
            return FreeBuild.Shapes.Select(s=>new Part(s,FreeBuild.InkFor(s,freeInk))).ToArray();
        }
        // The finish card tells about a special colour the stars just opened.
        string inkNews;
        string InkNews()
        {
            const string Told="Brickora.Inks.v1.Told";
            int open=SpecialInks.All.Count(InkOpen),told=PlayerPrefs.GetInt(Told,0);
            if(open<=told)return null;
            PlayerPrefs.SetInt(Told,open);PlayerPrefs.Save();
            return open-told==1?$"New colour in free build: {SpecialInks.All[open-1]}!":"New colours in free build!";
        }
        // A locked special colour says how many stars it needs.
        void TapSwatch(Ink ink)
        {
            if(InkOpen(ink)){SetFreeInk(ink);return;}
            paletteAsked=ink;paletteAskedAt=Time.unscaledTime;Play(false);if(haptics)HapticFeedback.Select();
        }
        void SetFreeInk(Ink ink)
        {
            paletteOpen=false;if(!Sandbox||ink==freeInk||!InkOpen(ink))return;
            freeInk=ink;PlayerPrefs.SetInt("Brickora.Free.v1.Ink",(int)ink);
            // Pictures of the colour left behind go: every part in all seventeen
            // colours would take far too much memory on a phone.
            foreach(var part in thumbnails.Keys.Where(p=>p.Ink!=ink&&FreeBuild.Shapes.Contains(p.Shape)&&!FreeBuild.IsStand(p.Shape)).ToList())
            {
                var picture=thumbnails[part];thumbnails.Remove(part);if(picture!=null){picture.Release();Destroy(picture);}
            }
            trayParts=FreeTray();foreach(var p in trayParts)Thumbnail(p);
            selected=new Part(selected.Shape,FreeBuild.InkFor(selected.Shape,ink));if(RemainingPart(selected)<=0)selected=trayParts[0];
            spatialThumbnailOrientation=-1;hudLevelIndex=-1;trayReveal=true;Play(false);if(haptics)HapticFeedback.Select();
        }

        void CreateFreeHud(VisualElement header)
        {
            hudColour=Press(header,null,null,()=>{paletteOpen=!paletteOpen;Play(false);},Colour(freeInk),50,50);hudColour.tooltip="Colour";hudColour.style.display=DisplayStyle.None;
            var ring=new VisualElement{pickingMode=PickingMode.Ignore};ring.style.position=Position.Absolute;ring.style.left=13;ring.style.top=11;ring.style.width=24;ring.style.height=24;RoundElement(ring,12);Border(ring,3,new Color(1,1,1,.85f));hudColour.Add(ring);
            // Fourteen colours in two rows of seven, the special ones below
            // with a lock until the stars open them.
            freePalette=new VisualElement();freePalette.style.position=Position.Absolute;freePalette.style.justifyContent=Justify.Center;freePalette.style.alignItems=Align.Center;freePalette.style.display=DisplayStyle.None;buildHud.Add(freePalette);
            Sheet(freePalette,24);freePalette.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            var inks=(Ink[])Enum.GetValues(typeof(Ink));VisualElement row=null;int plain=0;
            foreach(var colour in inks)
            {
                bool special=SpecialInks.IsSpecial(colour);
                if(special?colour==SpecialInks.All[0]:plain++%7==0){row=HudRow();row.style.justifyContent=Justify.Center;row.pickingMode=PickingMode.Ignore;freePalette.Add(row);}
                var swatch=Press(row,null,special?"Lock":null,()=>TapSwatch(colour),Colour(colour),38,38,-1,17,Color.white);swatch.tooltip=colour.ToString();Margins(swatch,3);swatch.name="Swatch "+colour;freeSwatches.Add(swatch);
                if(colour==Ink.Clear)Paint(swatch,new Color(.71f,.84f,.92f,.55f));
                if(colour==Ink.Glitter)
                    for(int k=0;k<4;k++){var dot=new VisualElement{pickingMode=PickingMode.Ignore};dot.style.position=Position.Absolute;dot.style.width=dot.style.height=k%2==0?4:3;dot.style.left=Length.Percent(new[]{24,62,40,70}[k]);dot.style.top=Length.Percent(new[]{26,34,64,66}[k]);dot.style.backgroundColor=new Color(1,1,.92f,.9f);RoundElement(dot,2);dot.name="Sparkle";swatch.Add(dot);}
            }
            freePaletteNote=Text("",13,Kit.Soft);freePaletteNote.style.height=22;freePaletteNote.style.marginTop=4;freePaletteNote.style.unityTextAlign=TextAnchor.MiddleCenter;freePaletteNote.pickingMode=PickingMode.Ignore;freePalette.Add(freePaletteNote);
        }
        string PaletteNote()
        {
            int stars=Stars;
            if(Time.unscaledTime-paletteAskedAt<3f&&!InkOpen(paletteAsked))return $"{paletteAsked} opens at {SpecialInks.StarsFor(paletteAsked)} stars. You have {stars}.";
            var next=SpecialInks.Next(stars);
            return next==null?"Gold, Clear and Glitter are yours!":$"Next special colour: {next.Value} at {SpecialInks.StarsFor(next.Value)} stars ({stars} now)";
        }
        void UpdateFreeHud(float w)
        {
            if(hudColour==null)return;
            hudHint.style.display=Sandbox?DisplayStyle.None:DisplayStyle.Flex;hudSteps.style.display=Sandbox?DisplayStyle.None:DisplayStyle.Flex;
            hudColour.style.display=Sandbox?DisplayStyle.Flex:DisplayStyle.None;
            if(brickMenuOpen)paletteOpen=false;
            bool open=Sandbox&&paletteOpen&&!completed&&!modelOverlayOpen&&!pauseOpen;freePalette.style.display=open?DisplayStyle.Flex:DisplayStyle.None;
            if(!Sandbox){paletteOpen=false;return;}
            Paint(hudColour,Colour(freeInk));
            if(!open)return;
            // Swatches shrink on a narrow phone so a row always fits.
            float size=Mathf.Clamp(Mathf.Floor((w-2*Kit.Edge-24)/7f)-6,26,38),width=Mathf.Max(7*(size+6)+24,300);
            HudPosition(freePalette,w-width-Kit.Edge,66,width,3*(size+6)+24+26);
            int stars=Stars;
            foreach(var swatch in freeSwatches)
            {
                if(swatch.style.width.value.value!=size){swatch.style.width=size;swatch.style.height=size;swatch.style.minHeight=size;}
                SetScale(swatch,swatch.name=="Swatch "+freeInk?1.15f:1f);
                var glyph=swatch.Q<Label>("Glyph");if(glyph==null)continue;
                bool unlocked=Enum.TryParse(swatch.name.Substring(7),out Ink ink)&&SpecialInks.Unlocked(ink,stars);
                glyph.style.display=unlocked?DisplayStyle.None:DisplayStyle.Flex;glyph.style.fontSize=Mathf.Round(size*.46f);swatch.style.opacity=unlocked?1f:.62f;
            }
            string note=PaletteNote();if(freePaletteNote.text!=note)freePaletteNote.text=note;
        }

        // ---------------------------------------------------------------
        // Free build: every kind of brick on one big sheet
        // ---------------------------------------------------------------
        // Thirty kinds do not fit in a strip; the sheet shows them all at once.
        // A tap takes that brick and closes the sheet. The sheet opens where it
        // was left, and the last brick taken waits in the tray next time.
        const string FreeShapeKey="Brickora.Free.v1.Shape";
        sealed class BrickCell{public Shape shape;public UiButton button;public VisualElement slot;public UnityEngine.UIElements.Image image;public Label label;}
        readonly System.Collections.Generic.List<BrickCell> brickCells=new System.Collections.Generic.List<BrickCell>();
        bool brickMenuOpen,brickMenuShown,freeShapeLoaded,freeShapeSet;Shape freeShapeKept;int brickMenuRestore,brickMenuMark=-1;float brickMenuScrollY=-1,brickMenuCell=-1;Ink brickMenuInk=(Ink)(-1);
        UiButton hudAllBricks;VisualElement hudAllBricksCell,brickMenu,brickMenuCard;ScrollView brickMenuScroll;

        // The brick taken last time, in the tray's colour.
        Part FreeStart(Part[] tray)
        {
            string saved=PlayerPrefs.GetString(FreeShapeKey,"");
            foreach(var p in tray)if(p.Shape.ToString()==saved)return p;
            return tray[0];
        }
        void KeepFreeShape()
        {
            if(!freeShapeLoaded){freeShapeLoaded=true;freeShapeSet=Enum.TryParse(PlayerPrefs.GetString(FreeShapeKey,""),out freeShapeKept);}
            if(freeShapeSet&&selected.Shape==freeShapeKept)return;
            freeShapeSet=true;freeShapeKept=selected.Shape;PlayerPrefs.SetString(FreeShapeKey,freeShapeKept.ToString());PlayerPrefs.Save();
        }

        void CreateBrickMenu()
        {
            // In the tray's right end: a button for the whole set.
            hudAllBricksCell=new VisualElement{pickingMode=PickingMode.Ignore};hudAllBricksCell.style.position=Position.Absolute;hudAllBricksCell.style.right=8;hudAllBricksCell.style.top=24;hudAllBricksCell.style.width=80;hudAllBricksCell.style.alignItems=Align.Center;hudAllBricksCell.style.display=DisplayStyle.None;hudFooter.Add(hudAllBricksCell);
            var rule=new VisualElement{pickingMode=PickingMode.Ignore};rule.style.position=Position.Absolute;rule.style.left=-4;rule.style.top=-6;rule.style.bottom=6;rule.style.width=2;rule.style.backgroundColor=Kit.Line;RoundElement(rule,1);hudAllBricksCell.Add(rule);
            hudAllBricks=Press(hudAllBricksCell,null,"Levels",OpenBrickMenu,Kit.Sun,60,60);hudAllBricks.tooltip="All bricks";
            var caption=Text("All bricks",13,Kit.Ink);caption.style.height=18;caption.style.marginTop=5;caption.style.overflow=Overflow.Visible;caption.style.whiteSpace=WhiteSpace.NoWrap;hudAllBricksCell.Add(caption);

            // The sheet over a dimmed scene; a tap beside it closes it.
            brickMenu=new VisualElement();brickMenu.style.position=Position.Absolute;brickMenu.style.backgroundColor=new Color(.12f,.15f,.30f,.32f);brickMenu.style.display=DisplayStyle.None;buildHud.Add(brickMenu);
            brickMenu.RegisterCallback<PointerDownEvent>(e=>{if(e.target==brickMenu)CloseBrickMenu();e.StopPropagation();});
            brickMenu.RegisterCallback<UnityEngine.UIElements.WheelEvent>(e=>e.StopPropagation());
            brickMenuCard=new VisualElement();brickMenuCard.style.position=Position.Absolute;brickMenuCard.style.paddingTop=10;brickMenuCard.style.paddingBottom=12;brickMenu.Add(brickMenuCard);Sheet(brickMenuCard,30,Toy.Hex(0xf8f0e1));
            var header=HudRow();header.pickingMode=PickingMode.Ignore;header.style.alignItems=Align.Center;header.style.height=52;header.style.flexShrink=0;header.style.paddingLeft=20;header.style.paddingRight=12;brickMenuCard.Add(header);
            var title=ToyLabel("All bricks",23,Kit.Ink);title.style.flexGrow=1;title.style.unityTextAlign=TextAnchor.MiddleLeft;header.Add(title);
            Press(header,null,"Close",CloseBrickMenu,Kit.Cream,46,46).tooltip="Close";
            brickMenuScroll=new ScrollView(ScrollViewMode.Vertical);brickMenuScroll.style.flexGrow=1;brickMenuScroll.style.flexBasis=0;brickMenuScroll.style.marginTop=4;ClipScroll(brickMenuScroll);
            brickMenuScroll.verticalScrollerVisibility=ScrollerVisibility.Hidden;brickMenuScroll.horizontalScrollerVisibility=ScrollerVisibility.Hidden;brickMenuCard.Add(brickMenuScroll);
            var grid=brickMenuScroll.contentContainer;grid.style.flexShrink=0;grid.style.flexDirection=FlexDirection.Row;grid.style.flexWrap=Wrap.Wrap;grid.style.paddingLeft=8;grid.style.paddingRight=8;grid.style.paddingBottom=8;
            brickCells.Clear();string group=null;
            foreach(var kind in FreeBuild.Shapes)
            {
                // A heading over each kind of part, so a brick is found by what it is.
                string next=BrickGroup(kind);
                if(next!=group)
                {
                    var head=ToyLabel(next,18,Kit.Ink);head.name="Group "+next;head.pickingMode=PickingMode.Ignore;head.style.width=Length.Percent(100);head.style.height=32;head.style.paddingLeft=12;head.style.marginTop=group==null?0:10;head.style.unityTextAlign=TextAnchor.MiddleLeft;grid.Add(head);group=next;
                }
                var shape=kind;var cell=new BrickCell{shape=shape};
                var b=new UiButton(()=>PickBrick(shape)){text=""};b.tooltip=new Part(shape,Ink.Red).TrayLabel;b.name="Brick "+shape;Margins(b,0);Pad(b,0);Border(b,0,Color.clear);b.style.backgroundColor=Color.clear;b.style.backgroundImage=StyleKeyword.None;b.style.flexShrink=0;b.style.overflow=Overflow.Visible;
                cell.slot=new VisualElement{pickingMode=PickingMode.Ignore};Fill(cell.slot,4,4,4,4);RoundElement(cell.slot,20);b.Add(cell.slot);
                cell.image=new UnityEngine.UIElements.Image{scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};cell.image.style.position=Position.Absolute;b.Add(cell.image);
                cell.label=Text(b.tooltip,b.tooltip.Length>13?10.5f:12,Kit.Soft);cell.label.style.position=Position.Absolute;cell.label.style.left=0;cell.label.style.right=0;cell.label.style.height=18;b.Add(cell.label);
                Springy(b,false);cell.button=b;grid.Add(b);brickCells.Add(cell);
            }
        }

        static string BrickGroup(Shape shape)
        {
            var part=new Part(shape,Ink.Red);
            switch(part.Style)
            {
                case PartStyle.Brick:return part.Height==1?"Plates":"Bricks";
                case PartStyle.Tile:return "Tiles";
                case PartStyle.Slope:case PartStyle.Curve:return "Slopes";
                case PartStyle.Round:case PartStyle.Cone:case PartStyle.Dome:case PartStyle.Barrel:return "Round";
                default:return "Special";
            }
        }
        void OpenBrickMenu()
        {
            if(!Sandbox||completed||brickMenuOpen)return;
            CancelAllPointers();paletteOpen=false;brickMenuOpen=true;Play(false);if(haptics)HapticFeedback.Select();
        }
        void CloseBrickMenu()
        {
            if(!brickMenuOpen)return;
            if(brickMenuShown&&brickMenuRestore<=0&&brickMenuScroll!=null)brickMenuScrollY=brickMenuScroll.scrollOffset.y;
            brickMenuOpen=false;
        }
        void PickBrick(Shape shape)
        {
            var part=new Part(shape,FreeBuild.InkFor(shape,freeInk));CloseBrickMenu();
            if(!Sandbox||RemainingPart(part)<=0)return;
            SelectSpatial(part);trayPicked=true;trayReveal=true;hudTray.Velocity=0;KeepFreeShape();
            if(haptics)HapticFeedback.Select();
        }

        void UpdateBrickMenu(float w,float h)
        {
            if(brickMenu==null)return;
            if(!Sandbox||completed)brickMenuOpen=false;
            hudAllBricksCell.style.display=Sandbox?DisplayStyle.Flex:DisplayStyle.None;
            float inset=Sandbox?96:0;if(hudTray.style.right.value.value!=inset){hudTray.style.right=inset;hudTray.Velocity=0;trayReveal=true;}
            if(Sandbox)KeepFreeShape();
            bool show=brickMenuOpen&&!modelOverlayOpen&&!pauseOpen&&RetainedHudActive;
            // Hidden, a scroll view forgets its place: put it back each time it shows.
            // Pictures are made again after a colour change: take them afresh.
            if(show&&!brickMenuShown){brickMenuRestore=4;brickMenuInk=(Ink)(-1);}brickMenuShown=show;
            brickMenu.style.display=show?DisplayStyle.Flex:DisplayStyle.None;if(!show)return;
            HudPosition(brickMenu,0,0,w,h);
            float top=HudHeaderHeight+6,width=Mathf.Min(w-2*Kit.Edge,720);HudPosition(brickMenuCard,(w-width)*.5f,top,width,h-top-Kit.Edge);
            // Cells of about 84 points: four across on a small phone.
            int columns=Mathf.Clamp(Mathf.FloorToInt((width-16)/84f),3,8);float size=Mathf.Floor((width-16)/columns);
            if(size!=brickMenuCell)
            {
                brickMenuCell=size;
                foreach(var cell in brickCells)
                {
                    cell.button.style.width=size;cell.button.style.height=size+14;
                    HudPosition(cell.image,10,8,size-20,size-24);cell.label.style.top=size-14;
                }
            }
            if(brickMenuInk!=freeInk){brickMenuInk=freeInk;brickMenuMark=-1;foreach(var cell in brickCells)cell.image.image=Thumbnail(new Part(cell.shape,FreeBuild.InkFor(cell.shape,freeInk)));}
            if(brickMenuMark!=(int)selected.Shape)
            {
                brickMenuMark=(int)selected.Shape;
                foreach(var cell in brickCells)
                {
                    bool chosen=cell.shape==selected.Shape;
                    cell.slot.style.backgroundColor=chosen?Toy.Hex(0xffe7a6):new Color(1,1,1,.62f);Border(cell.slot,chosen?3:0,Kit.Sun);
                    cell.label.style.color=chosen?Kit.Ink:Kit.Soft;
                }
            }
            // Back where it was left; the first time, at the brick in hand.
            if(brickMenuRestore>0)
            {
                float view=brickMenuScroll.contentViewport.layout.height,content=brickMenuScroll.contentContainer.layout.height;
                var here=brickCells.Find(c=>c.shape==selected.Shape);
                if(view>0&&content>0&&here!=null&&here.button.layout.height>0)
                {
                    brickMenuRestore--;
                    float y=brickMenuScrollY>=0?brickMenuScrollY:here.button.layout.center.y-view*.4f;
                    brickMenuScroll.scrollOffset=new Vector2(0,Mathf.Clamp(y,0,Mathf.Max(0,content-view)));
                }
            }
            else brickMenuScrollY=brickMenuScroll.scrollOffset.y;
        }
    }
}
