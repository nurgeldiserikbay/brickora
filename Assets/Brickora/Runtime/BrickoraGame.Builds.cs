using System;
using System.Collections.Generic;
using System.Linq;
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
    // My builds: free build keeps many builds side by side. Each one is its
    // own sandbox with its own save under its own name, so the one free build
    // saved before this list existed simply becomes Build 1. The list is a
    // page of the level screen, so Back and every guard work as they do there.
    public sealed partial class BrickoraGame
    {
        const string BuildsKey="Brickora.Builds.v1";
        const int MaxBuilds=20;
        readonly List<int> buildIds=new List<int>();
        bool buildsLoaded,buildsMode;int buildId,buildNext,buildsVersion;
        VisualElement buildsHud,buildsList;ScrollView buildsScroll;Label buildsCount;string buildsKey="";
        sealed class BuildTile{public int id;public VisualElement view;public UiButton open,copy,remove;public UiImage art;public Label detail;}
        readonly List<BuildTile> buildTiles=new List<BuildTile>();
        UiButton buildsNew;
        readonly Dictionary<int,RenderTexture> buildPictures=new Dictionary<int,RenderTexture>();
        readonly Dictionary<int,string> buildPictureOf=new Dictionary<int,string>();
        readonly List<SpatialPart> pictureParts=new List<SpatialPart>();

        static string BuildName(int id)=>id==0?FreeBuild.Name:FreeBuild.Name+" #"+(id+1);
        static string BuildTitle(int id)=>"Build "+(id+1);
        static string BuildSaveKey(int id)=>"Brickora.Save.v2."+BuildName(id);
        // What the player calls the model in hand.
        string ShownName=>Sandbox?BuildTitle(buildId):game.Puzzle.Name;
        bool BuildLoaded(int id)=>level==FreeIndex&&levels[FreeIndex].Name==BuildName(id);

        void LoadBuilds()
        {
            if(buildsLoaded)return;buildsLoaded=true;buildIds.Clear();
            if(PlayerPrefs.HasKey(BuildsKey))
            {
                foreach(var item in PlayerPrefs.GetString(BuildsKey,"").Split(','))if(int.TryParse(item,out int id)&&id>=0&&!buildIds.Contains(id))buildIds.Add(id);
                buildNext=Mathf.Max(PlayerPrefs.GetInt(BuildsKey+".Next",0),buildIds.Count>0?buildIds.Max()+1:0);
                buildId=PlayerPrefs.GetInt(BuildsKey+".Current",buildIds.Count>0?buildIds[0]:buildNext);
            }
            else
            {
                // The free build from before this list is Build 1.
                bool earlier=PlayerPrefs.HasKey(BuildSaveKey(0))||PlayerPrefs.HasKey(BuildSaveKey(0)+".last-good");
                if(earlier)buildIds.Add(0);buildNext=earlier?1:0;buildId=0;SaveBuilds();
            }
            if(!buildIds.Contains(buildId)&&buildIds.Count>0)buildId=buildIds[0];
        }
        void SaveBuilds()
        {
            PlayerPrefs.SetString(BuildsKey,string.Join(",",buildIds));PlayerPrefs.SetInt(BuildsKey+".Next",buildNext);PlayerPrefs.SetInt(BuildsKey+".Current",buildId);PlayerPrefs.Save();buildsVersion++;
        }
        string BuildSave(int id)
        {
            string raw=PlayerPrefs.GetString(BuildSaveKey(id),"");
            return raw.Length>0?raw:PlayerPrefs.GetString(BuildSaveKey(id)+".last-good","");
        }
        static int BricksIn(string raw){if(raw==null||raw.Length<=2)return 0;int n=1;foreach(char c in raw)if(c==';')n++;return n;}
        // The lowest number no build has: a deleted build's number is free again,
        // so twenty builds are Build 1 to Build 20 and never Build 21.
        int FreeBuildId(){int id=0;while(buildIds.Contains(id))id++;buildNext=Mathf.Max(buildNext,id+1);return id;}

        // ---------------------------------------------------------------
        // Opening, adding, copying and deleting
        // ---------------------------------------------------------------
        void OpenBuilds()
        {
            if(adOpen)return;
            LoadBuilds();CancelAllPointers();collectionOnly=false;libraryOpen=true;buildsMode=true;buildsKey="";
            if(buildsScroll!=null)buildsScroll.scrollOffset=Vector2.zero;
        }
        // The build played last, or a first one.
        void OpenFreeBuild()
        {
            if(adOpen)return;LoadBuilds();
            if(buildIds.Contains(buildId))OpenBuild(buildId);else NewBuild();
        }
        void OpenBuild(int id)
        {
            if(adOpen)return;LoadBuilds();if(!buildIds.Contains(id))return;
            bool same=BuildLoaded(id);buildId=id;SaveBuilds();
            if(!same){levels[FreeIndex]=FreeBuild.Create(SpatialCatalog.Standard,BuildName(id))??levels[FreeIndex];Play(false);LoadLevel(FreeIndex);}
            buildsMode=false;EnterBuild();
        }
        void NewBuild()
        {
            LoadBuilds();if(buildIds.Count>=MaxBuilds)return;
            int id=FreeBuildId();ForgetDaily(BuildName(id));PlayerPrefs.DeleteKey(BuildSaveKey(id)+".rejected");DropBuildPicture(id);
            buildIds.Insert(0,id);SaveBuilds();OpenBuild(id);
        }
        void CopyBuild(int id)
        {
            LoadBuilds();if(buildIds.Count>=MaxBuilds||!buildIds.Contains(id))return;
            int copy=FreeBuildId();ForgetDaily(BuildName(copy));PlayerPrefs.DeleteKey(BuildSaveKey(copy)+".rejected");DropBuildPicture(copy);
            string raw=BuildSave(id);if(raw.Length>0)PlayerPrefs.SetString(BuildSaveKey(copy),raw);
            buildIds.Insert(buildIds.IndexOf(id),copy);SaveBuilds();
            Play(false);if(haptics)HapticFeedback.Select();
        }
        void AskDeleteBuild(int id)
        {
            int bricks=BuildLoaded(id)?BuildCount:BricksIn(BuildSave(id));
            Confirm("Delete build?",bricks>0?$"{BuildTitle(id)} and its {bricks} bricks will be gone for good.":$"{BuildTitle(id)} will be gone.","Delete",()=>DeleteBuild(id));
        }
        void DeleteBuild(int id)
        {
            LoadBuilds();if(!buildIds.Remove(id))return;
            bool loaded=BuildLoaded(id);
            ForgetDaily(BuildName(id));PlayerPrefs.DeleteKey(BuildSaveKey(id)+".rejected");DropBuildPicture(id);
            if(buildId==id)buildId=buildIds.Count>0?buildIds[0]:0;
            SaveBuilds();Cue(FeedbackEnvelope.Cue.Remove);if(haptics)HapticFeedback.Select();
            // The build in hand is gone: the list stays open over Home, and Back
            // goes home, not into a build that is no more.
            if(loaded){bool open=libraryOpen;ReturnToCampaign();homeOpen=true;libraryOpen=open;buildsMode=open;buildsKey="";}
        }
        void DropBuildPicture(int id)
        {
            buildPictureOf.Remove(id);
            if(buildPictures.TryGetValue(id,out var picture)){buildPictures.Remove(id);if(picture!=null){picture.Release();Destroy(picture);}}
        }

        // A picture of a build, drawn from its save like a level's model.
        void RenderBuildPicture(int id,string raw)
        {
            DropBuildPicture(id);buildPictureOf[id]=raw;
            if(!SpatialBuildSave.TryReadParts(raw,SpatialCatalog.Standard,pictureParts)||pictureParts.Count==0)return;
            var stage=new GameObject("Build picture stage");stage.layer=10;stage.transform.position=new Vector3(0,0,40);
            var target=new RenderTexture(320,320,0,RenderTextureFormat.ARGB32){name=BuildTitle(id)};
            try
            {
                foreach(var part in pictureParts)MakeSpatialBrick(part,stage.transform);
                var box=SpatialBoundsOf(pictureParts);box.center+=stage.transform.position;FrameThumbnail(box,1.08f,1.2f);
                target.Create();RenderSmooth(target);buildPictures[id]=target;
            }
            catch(Exception e){target.Release();Destroy(target);Debug.LogWarning("Build picture failed: "+e.Message);}
            finally{thumbnailCamera.targetTexture=null;stage.SetActive(false);Destroy(stage);pictureParts.Clear();}
        }

        // ---------------------------------------------------------------
        // The list
        // ---------------------------------------------------------------
        void CreateBuildsScreen()
        {
            buildsHud=new VisualElement();buildsHud.style.position=Position.Absolute;homeDocument.rootVisualElement.Add(buildsHud);
            var calm=new VisualElement{pickingMode=PickingMode.Ignore};Fill(calm,-60,-200,-60,-200);calm.style.backgroundColor=new Color(.13f,.20f,.42f,.20f);buildsHud.Add(calm);
            buildsScroll=new ScrollView(ScrollViewMode.Vertical);Fill(buildsScroll,0,68,0,-40);ClipScroll(buildsScroll);buildsScroll.verticalScrollerVisibility=ScrollerVisibility.Hidden;buildsScroll.horizontalScrollerVisibility=ScrollerVisibility.Hidden;buildsHud.Add(buildsScroll);
            var content=buildsScroll.contentContainer;content.style.alignItems=Align.Center;content.style.paddingTop=6;content.style.paddingBottom=70;
            buildsList=HudRow();buildsList.pickingMode=PickingMode.Ignore;buildsList.style.flexWrap=Wrap.Wrap;buildsList.style.flexShrink=0;content.Add(buildsList);
            var header=HudRow();header.pickingMode=PickingMode.Ignore;header.style.position=Position.Absolute;header.style.left=Kit.Edge;header.style.right=Kit.Edge;header.style.top=8;header.style.height=52;header.style.alignItems=Align.Center;buildsHud.Add(header);
            Press(header,null,"Back",()=>libraryOpen=false,Kit.Cream,50,50).tooltip="Back";
            var title=OnSky(ToyLabel("My builds",30,Color.white));title.style.flexGrow=1;title.style.height=44;header.Add(title);
            var pill=HudRow();pill.pickingMode=PickingMode.Ignore;pill.style.height=42;pill.style.alignItems=Align.Center;pill.style.paddingLeft=10;pill.style.paddingRight=13;header.Add(pill);Sheet(pill,21);
            var glyph=SymbolLabel("Bricks",20,Kit.Ink);if(glyph!=null){glyph.style.marginRight=5;pill.Add(glyph);}
            buildsCount=ToyLabel("",17,Kit.Ink);pill.Add(buildsCount);
        }

        void UpdateBuildsScreen(float w,float h)
        {
            if(buildsHud==null)CreateBuildsScreen();LoadBuilds();
            buildsHud.style.display=DisplayStyle.Flex;HudPosition(buildsHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);
            string key=Mathf.RoundToInt(w)+" "+buildsVersion;
            if(key!=buildsKey){buildsKey=key;BuildBuildsList(Mathf.Min(w-20,900));}
            // One picture a frame, nearest first.
            foreach(var tile in buildTiles)
            {
                if(buildPictureOf.ContainsKey(tile.id))continue;
                RenderBuildPicture(tile.id,BuildSave(tile.id));ShowBuildPicture(tile);break;
            }
        }
        void ShowBuildPicture(BuildTile tile)
        {
            bool has=buildPictures.TryGetValue(tile.id,out var picture);tile.art.image=has?picture:null;
            var empty=tile.open.Q<VisualElement>("Empty");if(empty!=null)empty.style.display=has||!buildPictureOf.ContainsKey(tile.id)?DisplayStyle.None:DisplayStyle.Flex;
        }

        void BuildBuildsList(float width)
        {
            buildsList.Clear();buildTiles.Clear();buildsList.style.width=width;
            buildsCount.text=$"{buildIds.Count}/{MaxBuilds}";
            int columns=Mathf.Max(2,Mathf.FloorToInt((width+10)/170f));float cell=Mathf.Floor(width/columns)-10,art=Mathf.Round(cell*.72f),height=art+104;
            // A new build comes first.
            bool full=buildIds.Count>=MaxBuilds;
            buildsNew=new UiButton(NewBuild){text=""};buildsNew.tooltip="New build";buildsNew.style.width=cell;buildsNew.style.height=height;Margins(buildsNew,5);buildsNew.style.marginTop=0;buildsNew.style.marginBottom=10;Pad(buildsNew,0);buildsNew.style.flexShrink=0;
            buildsNew.style.alignItems=Align.Center;buildsNew.style.justifyContent=Justify.Center;Mould(buildsNew,full?Kit.Sand:Kit.Sun,22);Springy(buildsNew);buildsList.Add(buildsNew);
            var plus=new VisualElement{pickingMode=PickingMode.Ignore};plus.style.width=72;plus.style.height=72;plus.style.alignItems=Align.Center;plus.style.justifyContent=Justify.Center;plus.style.backgroundColor=new Color(1,1,1,.55f);RoundElement(plus,36);buildsNew.Add(plus);
            var cross=SymbolLabel("+",44,Kit.Ink);if(cross!=null)plus.Add(cross);
            var caption=ToyLabel(full?"All full":"New build",19,Kit.Ink);caption.style.height=26;caption.style.marginTop=12;buildsNew.Add(caption);
            if(full){var note=Text($"Up to {MaxBuilds} builds. Delete one to make room.",13,Kit.Soft);note.style.whiteSpace=WhiteSpace.Normal;note.style.overflow=Overflow.Visible;note.style.maxWidth=cell-24;note.style.marginTop=4;buildsNew.Add(note);}
            buildsNew.SetEnabled(!full);buildsNew.style.opacity=1;
            foreach(int id in buildIds)AddBuildTile(id,cell,height,art);
            // Pictures of builds changed since they were drawn are drawn again.
            foreach(var tile in buildTiles)
            {
                string raw=BuildSave(tile.id);
                if(buildPictureOf.TryGetValue(tile.id,out var shown)&&shown!=raw)DropBuildPicture(tile.id);
                ShowBuildPicture(tile);
            }
        }

        void AddBuildTile(int id,float cell,float height,float art)
        {
            bool current=id==buildId;string raw=BuildSave(id);int bricks=BuildLoaded(id)?BuildCount:BricksIn(raw);
            var tile=new BuildTile{id=id};
            tile.view=new VisualElement{pickingMode=PickingMode.Ignore};tile.view.style.width=cell;tile.view.style.height=height;Margins(tile.view,5);tile.view.style.marginTop=0;tile.view.style.marginBottom=10;tile.view.style.flexShrink=0;
            Mould(tile.view,current?Color.Lerp(Kit.Cream,Kit.Sun,.45f):Kit.Cream,22);buildsList.Add(tile.view);
            // The picture and the name open the build; the buttons below do the rest.
            tile.open=new UiButton(()=>OpenBuild(id)){text=""};tile.open.tooltip="Open "+BuildTitle(id);tile.open.name="Open "+BuildTitle(id);Fill(tile.open,0,0,0,50);Margins(tile.open,0);Pad(tile.open,0);Border(tile.open,0,Color.clear);tile.open.style.backgroundColor=Color.clear;tile.open.style.backgroundImage=StyleKeyword.None;tile.open.style.overflow=Overflow.Visible;
            Springy(tile.open,false);tile.view.Add(tile.open);
            tile.art=new UiImage{scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};HudPosition(tile.art,10,8,cell-20,art);tile.open.Add(tile.art);
            var empty=new VisualElement{pickingMode=PickingMode.Ignore,name="Empty"};HudPosition(empty,10,8,cell-20,art);empty.style.alignItems=Align.Center;empty.style.justifyContent=Justify.Center;empty.style.display=DisplayStyle.None;tile.open.Add(empty);
            var hole=SymbolLabel("Bricks",44,new Color(Kit.Soft.r,Kit.Soft.g,Kit.Soft.b,.45f));if(hole!=null)empty.Add(hole);
                        var name=ToyLabel(BuildTitle(id),18,Kit.Ink);HudPosition(name,6,art+12,cell-12,24);tile.open.Add(name);
            tile.detail=Text(bricks==0?"No bricks yet":bricks==1?"1 brick":$"{bricks} bricks",13,Kit.Soft);HudPosition(tile.detail,6,art+36,cell-12,18);tile.open.Add(tile.detail);
            var actions=HudRow();actions.pickingMode=PickingMode.Ignore;actions.style.position=Position.Absolute;actions.style.left=0;actions.style.right=0;actions.style.bottom=10;actions.style.height=38;actions.style.justifyContent=Justify.Center;actions.style.alignItems=Align.Center;tile.view.Add(actions);
            tile.copy=Press(actions,"Copy",null,()=>CopyBuild(id),Kit.Cream,0,38,19,15);tile.copy.tooltip="Copy "+BuildTitle(id);tile.copy.style.marginRight=8;Usable(tile.copy,buildIds.Count<MaxBuilds);
            tile.remove=Press(actions,null,"Remove",()=>AskDeleteBuild(id),Kit.Cream,38,38,-1,17,Kit.Coral);tile.remove.tooltip="Delete "+BuildTitle(id);
            buildTiles.Add(tile);
        }
    }
}
