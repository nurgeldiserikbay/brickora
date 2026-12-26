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
        // Once a day: a bonus star and one more day in the streak.
        void DailyFinished()
        {
            int last=PlayerPrefs.GetInt(DailyKey+"Done",int.MinValue);if(last==dailyDay)return;
            PlayerPrefs.SetInt(DailyKey+"Streak",DailyFigure.Streak(last,PlayerPrefs.GetInt(DailyKey+"Streak",0),dailyDay));
            PlayerPrefs.SetInt(DailyKey+"Done",dailyDay);PlayerPrefs.SetInt(DailyKey+"Stars",DailyStars+1);starsDirty=true;
        }

        void OpenDaily()
        {
            if(adOpen)return;
            if(!DailyLevel)RefreshDaily();if(!DailyReady)return;
            Play(false);if(!DailyLevel)LoadLevel(DailyIndex);EnterBuild();
        }
        void OpenFreeBuild()
        {
            if(adOpen)return;
            Play(false);if(!Sandbox)LoadLevel(FreeIndex);EnterBuild();
        }
        // Home always belongs to the path: leaving a special goes back to the
        // level the player was on. The special keeps its own save.
        void ReturnToCampaign(){if(Special)LoadLevel(Mathf.Clamp(campaignLevel,0,catalogCount-1));}

        // ---------------------------------------------------------------
        // Free build: one colour at a time in the tray
        // ---------------------------------------------------------------
        Ink freeInk=Ink.Red;bool freeInkLoaded,paletteOpen;
        UiButton hudColour;VisualElement freePalette;readonly System.Collections.Generic.List<UiButton> freeSwatches=new System.Collections.Generic.List<UiButton>();
        Part[] FreeTray()
        {
            if(!freeInkLoaded){freeInkLoaded=true;int saved=PlayerPrefs.GetInt("Brickora.Free.v1.Ink",(int)Ink.Red);freeInk=PartRange.ValidInk((Ink)saved)?(Ink)saved:Ink.Red;}
            return FreeBuild.Shapes.Select(s=>new Part(s,freeInk)).ToArray();
        }
        void SetFreeInk(Ink ink)
        {
            paletteOpen=false;if(!Sandbox||ink==freeInk)return;
            freeInk=ink;PlayerPrefs.SetInt("Brickora.Free.v1.Ink",(int)ink);
            // Pictures of the colour left behind go: every part in all fourteen
            // colours would take far too much memory on a phone.
            foreach(var part in thumbnails.Keys.Where(p=>p.Ink!=ink&&FreeBuild.Shapes.Contains(p.Shape)).ToList())
            {
                var picture=thumbnails[part];thumbnails.Remove(part);if(picture!=null){picture.Release();Destroy(picture);}
            }
            trayParts=FreeTray();foreach(var p in trayParts)Thumbnail(p);
            selected=new Part(selected.Shape,ink);if(RemainingPart(selected)<=0)selected=trayParts[0];
            spatialThumbnailOrientation=-1;hudLevelIndex=-1;trayReveal=true;Play(false);if(haptics)HapticFeedback.Select();
        }

        void CreateFreeHud(VisualElement header)
        {
            hudColour=Press(header,null,null,()=>{paletteOpen=!paletteOpen;Play(false);},Colour(freeInk),50,50);hudColour.tooltip="Colour";hudColour.style.display=DisplayStyle.None;
            var ring=new VisualElement{pickingMode=PickingMode.Ignore};ring.style.position=Position.Absolute;ring.style.left=13;ring.style.top=11;ring.style.width=24;ring.style.height=24;RoundElement(ring,12);Border(ring,3,new Color(1,1,1,.85f));hudColour.Add(ring);
            // Fourteen colours in two rows of seven.
            freePalette=new VisualElement();freePalette.style.position=Position.Absolute;freePalette.style.justifyContent=Justify.Center;freePalette.style.alignItems=Align.Center;freePalette.style.display=DisplayStyle.None;buildHud.Add(freePalette);
            Sheet(freePalette,24);freePalette.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            var inks=(Ink[])Enum.GetValues(typeof(Ink));int perRow=(inks.Length+1)/2;VisualElement row=null;
            for(int i=0;i<inks.Length;i++)
            {
                if(i%perRow==0){row=HudRow();row.style.justifyContent=Justify.Center;row.pickingMode=PickingMode.Ignore;freePalette.Add(row);}
                var colour=inks[i];var swatch=Press(row,null,null,()=>SetFreeInk(colour),Colour(colour),38,38);swatch.tooltip=colour.ToString();Margins(swatch,3);swatch.name="Swatch "+colour;freeSwatches.Add(swatch);
            }
        }
        void UpdateFreeHud(float w)
        {
            if(hudColour==null)return;
            hudHint.style.display=Sandbox?DisplayStyle.None:DisplayStyle.Flex;hudSteps.style.display=Sandbox?DisplayStyle.None:DisplayStyle.Flex;
            hudColour.style.display=Sandbox?DisplayStyle.Flex:DisplayStyle.None;
            bool open=Sandbox&&paletteOpen&&!completed&&!modelOverlayOpen&&!pauseOpen;freePalette.style.display=open?DisplayStyle.Flex:DisplayStyle.None;
            if(!Sandbox){paletteOpen=false;return;}
            Paint(hudColour,Colour(freeInk));
            if(!open)return;
            // Swatches shrink on a narrow phone so a row always fits.
            float size=Mathf.Clamp(Mathf.Floor((w-2*Kit.Edge-24)/7f)-6,26,38),width=7*(size+6)+24;
            HudPosition(freePalette,w-width-Kit.Edge,66,width,2*(size+6)+24);
            foreach(var swatch in freeSwatches)
            {
                if(swatch.style.width.value.value!=size){swatch.style.width=size;swatch.style.height=size;swatch.style.minHeight=size;}
                SetScale(swatch,swatch.name=="Swatch "+freeInk?1.15f:1f);
            }
        }
    }
}
