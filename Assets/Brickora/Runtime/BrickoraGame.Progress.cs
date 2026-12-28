using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;
using UiImage = UnityEngine.UIElements.Image;

namespace Brickora
{
    // Stars, worlds and the result sheet: what a player has, what the last
    // level added, and what comes next.
    public sealed partial class BrickoraGame
    {
        int hintsUsed;bool finishGained,finishLanded;
        string StarsKey(int index)=>"Brickora.Stars.v1."+levels[index].Name;
        string HintsKey(int index)=>"Brickora.Hints.v1."+levels[index].Name;
        // Levels finished before stars were rated keep the three they showed.
        int StarsOf(int index)=>Mathf.Clamp(PlayerPrefs.GetInt(StarsKey(index),IsCollected(index)?StarRating.Max:0),0,StarRating.Max);
        int EarnedStars=>StarRating.Compute(hintsUsed,TargetCount);
        bool HasNextLevel=>!Special&&level+1<catalogCount;

        void LoadHints()=>hintsUsed=Mathf.Max(0,PlayerPrefs.GetInt(HintsKey(level),0));
        void SetHints(int count){hintsUsed=count;PlayerPrefs.SetInt(HintsKey(level),count);}
        // The first level teaches, so help is free there.
        void CountHint(){if(level>0)SetHints(hintsUsed+1);}

        int BuiltInWorld(int world)
        {
            int n=0;for(int i=0;i<Worlds.Length(world,catalogCount);i++)if(IsCollected(Worlds.Start(world)+i))n++;return n;
        }
        int StarsInWorld(int world)
        {
            int n=0;for(int i=0;i<Worlds.Length(world,catalogCount);i++)n+=StarsOf(Worlds.Start(world)+i);return n;
        }
        void PlayNextLevel()
        {
            // After the daily figure: back home, on the path.
            if(Special){CancelAllPointers();homeOpen=true;return;}
            if(SceneOnTheWay())return;
            if(HasNextLevel)LevelBreak(()=>{LoadLevel(level+1);EnterBuild();});else OpenLibrary(false);
        }

        VisualElement StarRow(int stars,float size)
        {
            var row=HudRow();row.pickingMode=PickingMode.Ignore;row.style.justifyContent=Justify.Center;row.style.flexShrink=0;row.style.height=size;
            for(int i=0;i<StarRating.Max;i++)
            {
                var star=new UiImage{scaleMode=ScaleMode.ScaleToFit};star.style.width=size;star.style.height=size;star.style.marginLeft=1;star.style.marginRight=1;star.pickingMode=PickingMode.Ignore;SetStar(star,i<stars);row.Add(star);
            }
            return row;
        }
        void SetStar(UiImage star,bool earned){star.image=earned?StarArt():SolidStarArt();star.tintColor=earned?Color.white:Toy.Hex(0xddd3c2);}
        Texture2D SolidStarArt()=>ToyTexture("star-solid",96,96,(x,y)=>{float d=StarDistance(x,y,48,51,42,20,out _);return new Color(1,1,1,Mathf.Clamp01(.5f-d));});

        // ---------------------------------------------------------------
        // Result: a sheet under the living model
        // ---------------------------------------------------------------
        const float FinishSheetHeight=340,FinishSide=372;
        VisualElement finishSheet,finishWorldFill;Label finishTitle,finishCaption,finishWorldName,finishWorldCount;UiButton finishGo,finishScene;bool starsAtOnce;
        readonly List<UiImage> finishStarViews=new List<UiImage>();
        bool FinishCardActive=>RetainedHudActive&&completed&&!Celebrating&&finishSheet!=null;

        void CreateFinishSheet()
        {
            finishSheet=new VisualElement();finishStarViews.Clear();finishSheet.style.position=Position.Absolute;finishSheet.style.paddingLeft=22;finishSheet.style.paddingRight=22;finishSheet.style.paddingTop=48;finishSheet.style.display=DisplayStyle.None;buildHud.Add(finishSheet);
            Sheet(finishSheet,32);finishSheet.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());
            var stars=HudRow();stars.pickingMode=PickingMode.Ignore;stars.style.position=Position.Absolute;stars.style.left=0;stars.style.right=0;stars.style.top=-40;stars.style.height=84;stars.style.justifyContent=Justify.Center;stars.style.alignItems=Align.FlexEnd;finishSheet.Add(stars);
            for(int i=0;i<StarRating.Max;i++)
            {
                float size=i==1?86:68;var slot=new VisualElement{pickingMode=PickingMode.Ignore};slot.style.width=size;slot.style.height=size;slot.style.marginLeft=2;slot.style.marginRight=2;slot.style.rotate=new Rotate((i-1)*9);stars.Add(slot);
                foreach(bool earned in new[]{false,true}){var star=new UiImage{pickingMode=PickingMode.Ignore};SetStar(star,earned);Fill(star,0,0,0,0);slot.Add(star);if(earned)finishStarViews.Add(star);}
            }
            finishTitle=ToyLabel("",28,Kit.Ink);finishTitle.style.height=36;finishSheet.Add(finishTitle);
            finishCaption=Text("",15,Kit.Soft);finishCaption.style.height=21;finishSheet.Add(finishCaption);
            // The world's scene: where the new figure now stands.
            finishScene=new UiButton(()=>{Play(false);OpenScene(CurrentWorld,level);}){text=""};finishScene.tooltip="See the scene";Pad(finishScene,0);finishScene.style.marginTop=10;finishScene.style.paddingLeft=12;finishScene.style.paddingRight=8;finishScene.style.paddingTop=6;finishScene.style.paddingBottom=8;
            finishScene.style.height=50;Border(finishScene,0,Color.clear);finishScene.style.backgroundColor=Kit.Sand;RoundElement(finishScene,16);finishScene.style.flexDirection=FlexDirection.Row;finishScene.style.alignItems=Align.Center;Springy(finishScene);finishSheet.Add(finishScene);
            var sceneWords=new VisualElement{pickingMode=PickingMode.Ignore};sceneWords.style.flexGrow=1;finishScene.Add(sceneWords);
            var words=HudRow();words.pickingMode=PickingMode.Ignore;words.style.height=21;sceneWords.Add(words);
            finishWorldName=Text("",14,Kit.Ink);finishWorldName.style.flexGrow=1;finishWorldName.style.unityTextAlign=TextAnchor.MiddleLeft;words.Add(finishWorldName);
            finishWorldCount=Text("",14,Kit.Soft);words.Add(finishWorldCount);
            Track(sceneWords,10,out finishWorldFill).style.marginTop=3;
            var more=SymbolLabel("Next",24,Kit.Ink);if(more!=null){more.style.marginLeft=6;finishScene.Add(more);}
            // Shown only when a rewarded video is ready and a star is missing.
            finishStar=Press(finishSheet,"Watch a video for 1 more star","Play",WatchForStar,Kit.Cream,0,38,19,14);finishStar.style.marginTop=8;finishStar.style.display=DisplayStyle.None;
            finishGo=Press(finishSheet,"Next level","Play",PlayNextLevel,Kit.Sun,0,62,27,24);finishGo.style.marginTop=14;
            var tools=HudRow();tools.style.justifyContent=Justify.SpaceAround;tools.style.marginTop=10;finishSheet.Add(tools);
            Tool(tools,"Watch again","Reset view",ReplayAct,null,46);Tool(tools,"Build again","Restart",BuildAgain,null,46);Tool(tools,"Levels","Levels",()=>OpenLibrary(false),null,46);Tool(tools,"Home","Home",()=>{CancelAllPointers();homeOpen=true;},null,46);
        }
        // The best stars and the place on the path stay; only the bricks go back.
        void BuildAgain(){ClearPreview();restartConfirm=true;CancelOrRestart();}

        void LayoutFinishSheet(float w,float h)
        {
            bool open=FinishCardActive,first=open&&finishOpened<0;finishSheet.style.display=open?DisplayStyle.Flex:DisplayStyle.None;
            float k=Entrance(ref finishOpened,open,.5f);if(!open)return;
            bool wide=w>h;float width=wide?FinishSide:Mathf.Min(w,560);finishSheet[0].style.bottom=wide?0:-320;
            if(wide)HudPosition(finishSheet,w-width-14+(1-Mathf.Min(1,k))*width,(h-FinishSheetHeight)*.5f+20,width,FinishSheetHeight);
            else HudPosition(finishSheet,(w-width)*.5f,h-FinishSheetHeight+(1-k)*(k<1?FinishSheetHeight:40),width,FinishSheetHeight);
            int stars=EarnedStars,world=CurrentWorld,built=BuiltInWorld(world),count=Worlds.Length(world,catalogCount);
            bool newWorld=HasNextLevel&&Worlds.Of(level+1)!=world;
            finishTitle.text=stars==3?"Perfect build!":stars==2?"Great build!":"You built it!";
            finishCaption.text=newWorld&&finishGained?"New world: "+Worlds.Name(world+1)+"!":stars==3?$"{game.Puzzle.Name}, {TargetCount} bricks":"Build it without hints for 3 stars";
            finishWorldName.text=built==count?Worlds.Name(world)+" complete!":"See it in "+Worlds.Name(world);finishWorldCount.text=$"{built} of {count}";
            finishStar.style.display=StarOffer?DisplayStyle.Flex:DisplayStyle.None;finishCaption.style.display=StarOffer?DisplayStyle.None:DisplayStyle.Flex;finishGo.style.marginTop=StarOffer?8:14;
            if(first&&newWorld&&finishGained)Voice("fanfare",.4f);
            Caption(finishGo,Special?"Done":HasNextLevel?"Next level":"All levels");
            // The daily figure: a bonus star and the streak instead of the world.
            finishScene.style.display=Special?DisplayStyle.None:DisplayStyle.Flex;
            if(DailyLevel)
            {
                int streak=DailyStreak;finishTitle.text="Daily figure built!";
                int bonus=DailyFigure.StreakBonus(streak);
                finishCaption.text=bonus>0?$"+{1+bonus} stars. {streak} days in a row!":streak>1?$"+1 star. {streak} days in a row!":DailyBest>1?$"+1 star. Your best: {DailyBest} days in a row":"+1 star. A new figure comes tomorrow!";
                if(first&&finishGained)Voice("fanfare",.4f);
            }
            // Stars that open a special colour say so, once.
            if(first)inkNews=InkNews();
            if(inkNews!=null&&!StarOffer)finishCaption.text=inkNews;
            // Only a fresh result plays the stars one by one.
            if(first){if(reducedMotion||Time.unscaledTime-celebrationStart>60f)celebrationNotes=StarRating.Max;starsAtOnce=celebrationNotes>=StarRating.Max;}
            float t=starsAtOnce?10f:Time.unscaledTime-finishOpened;
            finishWorldFill.style.width=Length.Percent(100f/count*Mathf.Lerp(built-(finishGained?1:0),built,Mathf.SmoothStep(0,1,(t-1.2f)/.6f)));
            for(int i=0;i<finishStarViews.Count;i++)
            {
                float local=(t-.38f-i*.28f)/.36f;var star=finishStarViews[i];star.style.display=i<stars&&local>0?DisplayStyle.Flex:DisplayStyle.None;
                SetScale(star,local>=1?1f:Mathf.LerpUnclamped(2.3f,1f,EaseOutBack(local)));
                if(i<stars&&local>0&&celebrationNotes==i){celebrationNotes++;StarSound(i);if(haptics)HapticFeedback.Snap();}
            }
            SetScale(finishGo,reducedMotion||t<2.4f?1f:1f+.018f*Mathf.Sin(t*4f));
        }
        // Landscape: the sheet stands beside the model, not under it.
        float FinishSideShown(float w,float h)=>w<=h||!FinishCardActive||finishOpened<0?0:(FinishSide+14)*(reducedMotion?1:Mathf.SmoothStep(0,1,(Time.unscaledTime-finishOpened)/.5f));
    }
}
