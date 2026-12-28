using System;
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
    // The level list: one panel per world in that world's colours. What is
    // built shows in colour, what is ahead only as a shadow, the level to play
    // stands out, and big builds take a whole row.
    public sealed partial class BrickoraGame
    {
        sealed class LevelTile{public int index;public VisualElement view;public UiImage art;}
        readonly List<LevelTile> levelTiles=new List<LevelTile>();
        sealed class SceneCard{public int world;public VisualElement view;public UiImage art;}
        readonly List<SceneCard> sceneCards=new List<SceneCard>();
        ScrollView libraryScrollView;VisualElement libraryHeader,libraryList,libraryCurrent;Label libraryStars;
        string libraryKey="";int libraryScrollTries;
        static readonly Color shadowTint=new Color(.20f,.25f,.42f,.42f);

        void CreateLibraryScreen()
        {
            libraryHud=new VisualElement();libraryHud.style.position=Position.Absolute;homeDocument.rootVisualElement.Add(libraryHud);
            var calm=new VisualElement{pickingMode=PickingMode.Ignore};Fill(calm,-60,-200,-60,-200);calm.style.backgroundColor=new Color(.13f,.20f,.42f,.20f);libraryHud.Add(calm);
            libraryScrollView=new ScrollView(ScrollViewMode.Vertical);Fill(libraryScrollView,0,68,0,-40);ClipScroll(libraryScrollView);libraryScrollView.verticalScrollerVisibility=ScrollerVisibility.Hidden;libraryScrollView.horizontalScrollerVisibility=ScrollerVisibility.Hidden;libraryHud.Add(libraryScrollView);
            libraryList=libraryScrollView.contentContainer;libraryList.style.alignItems=Align.Center;libraryList.style.paddingBottom=70;libraryList.style.paddingTop=6;
            libraryHeader=HudRow();libraryHeader.pickingMode=PickingMode.Ignore;libraryHeader.style.position=Position.Absolute;libraryHeader.style.left=Kit.Edge;libraryHeader.style.right=Kit.Edge;libraryHeader.style.top=8;libraryHeader.style.height=52;libraryHeader.style.alignItems=Align.Center;libraryHud.Add(libraryHeader);
            Press(libraryHeader,null,"Back",()=>libraryOpen=false,Kit.Cream,50,50).tooltip="Back";
            var title=OnSky(ToyLabel("Levels",30,Color.white));title.style.flexGrow=1;title.style.height=44;libraryHeader.Add(title);
            var pill=HudRow();pill.pickingMode=PickingMode.Ignore;pill.style.height=42;pill.style.alignItems=Align.Center;pill.style.paddingLeft=9;pill.style.paddingRight=13;libraryHeader.Add(pill);Sheet(pill,21);
            var star=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};star.style.width=24;star.style.height=24;star.style.marginRight=5;pill.Add(star);
            libraryStars=ToyLabel("",17,Kit.Ink);pill.Add(libraryStars);
        }

        void UpdateRetainedLibrary(float w,float h)
        {
            if(retainedHomeFailed||retainedLibraryFailed)return;
            try
            {
                if(!libraryOpen||sceneOpen){if(libraryHud!=null)libraryHud.style.display=DisplayStyle.None;if(buildsHud!=null)buildsHud.style.display=DisplayStyle.None;return;}
                if(homeDocument==null)CreateRetainedHome();if(libraryHud==null)CreateLibraryScreen();
                // My builds is a page of this screen.
                if(buildsMode){libraryHud.style.display=DisplayStyle.None;UpdateBuildsScreen(w,h);return;}
                if(buildsHud!=null)buildsHud.style.display=DisplayStyle.None;
                libraryHud.style.display=DisplayStyle.Flex;HudPosition(libraryHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
                string key=$"{Mathf.RoundToInt(w)} {unlocked} {CompletedCount} {Stars} {level}";
                if(libraryDirty||key!=libraryKey){libraryDirty=false;libraryKey=key;libraryStars.text=Stars.ToString();BuildLevelList(Mathf.Min(w-20,900));libraryScrollTries=4;}
                ScrollToCurrent();
                var view=libraryScrollView.contentViewport.worldBound;
                foreach(var card in sceneCards)
                {
                    if(card.art.image!=null)continue;var picture=ScenePicture(card.world);
                    if(picture!=null){card.art.image=picture;if(!reducedMotion){card.art.style.opacity=0;card.art.schedule.Execute(()=>{Ease(card.art,.3f,EasingMode.EaseOut,"opacity");card.art.style.opacity=1;}).StartingIn(20);}}
                    else if(pendingScenePicture<0&&card.view.worldBound.Overlaps(view))pendingScenePicture=card.world;
                }
                foreach(var tile in levelTiles)
                {
                    if(tile.art.image!=null)continue;
                    if(modelThumbnails.TryGetValue(tile.index,out var picture)){tile.art.image=picture;if(!reducedMotion){tile.art.style.opacity=0;tile.art.schedule.Execute(()=>{Ease(tile.art,.25f,EasingMode.EaseOut,"opacity");tile.art.style.opacity=1;}).StartingIn(20);}}
                    else if(pendingModelThumbnail<0&&!failedModelThumbnails.Contains(tile.index)&&tile.view.worldBound.Overlaps(view))pendingModelThumbnail=tile.index;
                }
            }
            catch(Exception error){retainedLibraryFailed=true;if(libraryHud!=null)libraryHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained level list unavailable; using legacy list. "+error);}
        }

        void BuildLevelList(float width)
        {
            libraryList.Clear();levelTiles.Clear();sceneCards.Clear();libraryCurrent=null;int worlds=Worlds.Count(catalogCount);
            for(int world=0;world<worlds;world++)
            {
                // Closed worlds show every level as a shadow: the player sees
                // how much is still ahead, not what it is.
                AddWorldPanel(world,width,Worlds.Start(world)<=unlocked);
            }
        }

        void AddWorldPanel(int world,float width,bool open)
        {
            var p=PaletteOf(world);int start=Worlds.Start(world),count=Worlds.Length(world,catalogCount),built=BuiltInWorld(world);
            var panel=new VisualElement{pickingMode=PickingMode.Ignore};panel.style.width=width;panel.style.marginBottom=14;panel.style.paddingTop=14;panel.style.paddingBottom=8;panel.style.paddingLeft=10;panel.style.paddingRight=10;panel.style.flexShrink=0;libraryList.Add(panel);
            var paper=Color.Lerp(Color.Lerp(p.Horizon,p.Ground,.55f),Kit.Cream,.35f);Sheet(panel,30,paper);
            var head=HudRow();head.pickingMode=PickingMode.Ignore;head.style.alignItems=Align.Center;head.style.paddingLeft=8;head.style.paddingRight=6;head.style.marginBottom=10;panel.Add(head);
            var words=new VisualElement{pickingMode=PickingMode.Ignore};words.style.flexGrow=1;words.style.flexBasis=0;words.style.minWidth=0;head.Add(words);
            var name=ToyLabel(Worlds.Name(world),24,Kit.Ink);name.style.height=30;name.style.unityTextAlign=TextAnchor.MiddleLeft;words.Add(name);
            var detail=Text(open?built==count?"All built!":$"{built} of {count} built":"Finish "+levels[start-1].Name+" to open",14,Color.Lerp(Kit.Ink,paper,.25f));detail.style.height=20;detail.style.unityTextAlign=TextAnchor.MiddleLeft;words.Add(detail);
            if(!open)
            {
                var badge=HudRow();badge.pickingMode=PickingMode.Ignore;badge.style.alignItems=Align.Center;badge.style.height=34;badge.style.paddingLeft=8;badge.style.paddingRight=12;badge.style.backgroundColor=new Color(1,1,1,.45f);RoundElement(badge,17);head.Add(badge);
                var glyph=SymbolLabel("Lock",18,Color.Lerp(Kit.Ink,paper,.3f));if(glyph!=null){glyph.style.marginRight=5;badge.Add(glyph);}
                badge.Add(Text($"{count} levels",15,Color.Lerp(Kit.Ink,paper,.2f)));
            }
            else
            {
                // Every star of a world turns the plain count into a medal.
                int stars=StarsInWorld(world);bool all=stars==count*StarRating.Max;var badge=HudRow();badge.pickingMode=PickingMode.Ignore;badge.style.alignItems=Align.Center;badge.style.height=34;badge.style.paddingLeft=8;badge.style.paddingRight=12;badge.style.backgroundColor=all?Kit.Sun:new Color(1,1,1,.55f);RoundElement(badge,17);head.Add(badge);
                var star=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};star.style.width=20;star.style.height=20;star.style.marginRight=5;badge.Add(star);badge.Add(Text($"{stars}/{count*StarRating.Max}",15,Kit.Ink));
            }
            var grid=HudRow();grid.pickingMode=PickingMode.Ignore;grid.style.flexWrap=Wrap.Wrap;grid.style.justifyContent=Justify.Center;panel.Add(grid);
            // A few points to spare: cells that fill the row exactly wrapped
            // to one column once a phone scaled them to its pixels.
            float inner=width-20-4;int columns=Mathf.Max(2,Mathf.FloorToInt((inner+10)/160f));float cell=Mathf.Floor(inner/columns)-10;
            AddSceneCard(grid,world,inner-10,built,count,open,paper);
            for(int i=start;i<start+count;i++)
            {
                bool done=IsCollected(i),can=open&&(i<=unlocked||done),big=levels[i].PartCount>LargeModelParts;AddLevelTile(grid,i,big?inner-10:cell,big?158:164,big,done,can,paper);
            }
        }
        // The world's scene at the top of its panel: what is built stands in
        // colour, the rest as shadows. A tap opens it.
        void AddSceneCard(VisualElement grid,int world,float width,int built,int count,bool open,Color paper)
        {
            float height=Mathf.Round(Mathf.Clamp(width*.46f,150,250));
            var card=new UiButton(()=>{Play(false);OpenScene(world);}){text=""};card.tooltip="Scene: "+Worlds.Name(world);
            card.style.width=width;card.style.height=height;Margins(card,5);card.style.marginTop=0;card.style.marginBottom=10;Pad(card,0);card.style.flexShrink=0;
            Mould(card,Color.Lerp(paper,Color.white,.55f),22);Springy(card);grid.Add(card);
            var art=new UiImage{scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};HudPosition(art,10,6,width-20,height-40);card.Add(art);
            var line=HudRow();line.pickingMode=PickingMode.Ignore;line.style.position=Position.Absolute;line.style.left=14;line.style.right=12;line.style.bottom=8;line.style.height=24;line.style.alignItems=Align.Center;card.Add(line);
            var name=ToyLabel(built==count?"Scene complete!":"The scene",16,Kit.Ink);name.style.flexGrow=1;name.style.unityTextAlign=TextAnchor.MiddleLeft;line.Add(name);
            line.Add(Text($"{built} of {count} in place",14,Color.Lerp(Kit.Ink,paper,.25f)));
            var go=SymbolLabel("Next",20,Kit.Ink);if(go!=null){go.style.marginLeft=4;line.Add(go);}
            sceneCards.Add(new SceneCard{world=world,view=card,art=art});
        }
        UiImage Art(VisualElement parent,int index,bool colour)
        {
            var art=new UiImage{scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore,tintColor=colour?Color.white:shadowTint};parent.Add(art);return art;
        }

        void AddLevelTile(VisualElement grid,int index,float width,float height,bool big,bool done,bool can,Color paper)
        {
            bool current=!done&&index==unlocked;var tile=new UiButton(()=>{LoadLevel(index);EnterBuild();}){text=""};tile.tooltip=$"Level {index+1}";
            tile.style.width=width;tile.style.height=height;Margins(tile,5);tile.style.marginTop=0;tile.style.marginBottom=10;Pad(tile,0);tile.style.flexShrink=0;
            if(can)Mould(tile,current?Kit.Sun:Kit.Cream,22);else{Border(tile,0,Color.clear);tile.style.backgroundColor=new Color(1,1,1,.26f);RoundElement(tile,22);}
            tile.SetEnabled(can);tile.style.opacity=1;if(can)Springy(tile);grid.Add(tile);

            var art=Art(tile,index,can);if(big)HudPosition(art,8,8,width*.48f,height-20);else HudPosition(art,14,8,width-28,height-58);
            var number=ToyLabel((index+1).ToString(),15,can?Kit.Ink:Color.Lerp(Kit.Ink,paper,.35f));HudPosition(number,10,8,30,24);number.style.unityTextAlign=TextAnchor.MiddleLeft;number.style.marginLeft=4;tile.Add(number);

            var words=new VisualElement{pickingMode=PickingMode.Ignore};words.style.position=Position.Absolute;words.style.alignItems=Align.Center;tile.Add(words);
            if(big){words.style.left=width*.48f+8;words.style.right=14;words.style.top=22;words.style.bottom=18;words.style.justifyContent=Justify.Center;}
            else{words.style.left=6;words.style.right=6;words.style.bottom=10;}
            var ink=can?Kit.Ink:Color.Lerp(Kit.Ink,paper,.3f);
            if(big){var tag=Text("Big build",14,can?Kit.Soft:ink);tag.style.height=19;words.Add(tag);}
            var name=ToyLabel(can?levels[index].Name:"???",big?22:16,ink);name.style.height=big?30:22;name.style.maxWidth=Length.Percent(100);words.Add(name);
            if(done)words.Add(StarRow(StarsOf(index),big?26:21));
            else
            {
                string text=can?$"{levels[index].PartCount} bricks":"";var line=HudRow();line.pickingMode=PickingMode.Ignore;line.style.height=big?26:21;line.style.alignItems=Align.Center;words.Add(line);
                var icon=SymbolLabel(current?"Play":can?"Bricks":"Lock",17,ink);if(icon!=null)line.Add(icon);if(can){var label=Text(current?"Play":text,14,ink);label.style.marginLeft=3;line.Add(label);}
            }
            if(current){libraryCurrent=tile;Idle(tile,t=>{if(libraryOpen)art.style.scale=new Scale(Vector3.one*(1f+.03f*Mathf.Sin(t*3f)));});}
            levelTiles.Add(new LevelTile{index=index,view=tile,art=art});
        }
        // Opens at the level to play instead of at the top of a long list.
        void ScrollToCurrent()
        {
            if(libraryScrollTries<=0||libraryCurrent==null)return;float height=libraryScrollView.contentViewport.layout.height;
            if(!(height>0)||!(libraryCurrent.layout.height>0))return;libraryScrollTries--;
            float y=libraryList.WorldToLocal(libraryCurrent.worldBound.center).y;libraryScrollView.scrollOffset=new Vector2(0,Mathf.Max(0,y-height*.45f));
        }
    }
}
