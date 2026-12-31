using System;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;
using UiImage = UnityEngine.UIElements.Image;

namespace Brickora
{
    // The first screen: the logo built of real bricks, the current model on
    // stage where a finger spins it, and one big button to go on.
    public sealed partial class BrickoraGame
    {
        VisualElement homeSpin,homeWords,homeBar,homeBarFill,homeStarPill;UiImage homeLogo;Label homeLevel,homeName,homeInfo,homeStarCount;
        UiButton homeGo,homeLevels,homeRestart,homeSettings,homeHelp,homeDaily,homeFree;RenderTexture logoTexture;Rect homeModel;

        void CreateRetainedHome()
        {
            homePanel=ScriptableObject.CreateInstance<PanelSettings>();
            homePanel.name="Brickora runtime menu";homePanel.themeStyleSheet=ScriptableObject.CreateInstance<ThemeStyleSheet>();homePanel.scaleMode=PanelScaleMode.ConstantPixelSize;homePanel.scale=uiScale;
            var host=new GameObject("Brickora retained home");host.SetActive(false);host.transform.SetParent(transform,false);
            homeDocument=host.AddComponent<UIDocument>();homeDocument.panelSettings=homePanel;host.SetActive(true);
            var root=homeDocument.rootVisualElement;root.style.flexGrow=1;root.pickingMode=PickingMode.Ignore;ApplyToyFont(root);
            homeSafe=new VisualElement{pickingMode=PickingMode.Ignore};homeSafe.style.position=Position.Absolute;root.Add(homeSafe);

            homeSpin=new VisualElement();homeSpin.style.position=Position.Absolute;homeSafe.Add(homeSpin);RegisterModelSpin(homeSpin);
            homeLogo=new UiImage{image=LogoPicture(),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};homeLogo.style.position=Position.Absolute;homeSafe.Add(homeLogo);
            Idle(homeLogo,t=>{homeLogo.style.translate=new Translate(0,Mathf.Sin(t*1.1f)*2.5f,0);});

            homeSettings=Press(homeSafe,null,"Settings",()=>settingsOpen=true,Kit.Cream,48,48);homeSettings.tooltip="Settings";
            homeHelp=Press(homeSafe,null,"How to play",()=>helpOpen=true,Kit.Cream,48,48);homeHelp.tooltip="How to play";
            homeStarPill=HudRow();homeStarPill.pickingMode=PickingMode.Ignore;homeStarPill.style.position=Position.Absolute;homeStarPill.style.alignItems=Align.Center;homeStarPill.style.paddingLeft=10;homeStarPill.style.paddingRight=16;homeSafe.Add(homeStarPill);Sheet(homeStarPill,21);
            var star=new UiImage{image=StarArt(),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};star.style.width=26;star.style.height=26;star.style.marginRight=6;homeStarPill.Add(star);
            homeStarCount=ToyLabel("",19,Kit.Ink);homeStarPill.Add(homeStarCount);

            homeWords=new VisualElement{pickingMode=PickingMode.Ignore};homeWords.style.position=Position.Absolute;homeWords.style.alignItems=Align.Center;homeSafe.Add(homeWords);
            homeLevel=OnSky(Text("",15,Color.white));homeLevel.style.height=20;homeWords.Add(homeLevel);
            homeName=OnSky(ToyLabel("",30,Color.white));homeName.style.height=40;homeWords.Add(homeName);
            homeInfo=OnSky(Text("",14,Color.white));homeInfo.style.height=20;homeWords.Add(homeInfo);
            homeBar=Track(homeWords,9,out homeBarFill);homeBar.style.width=210;homeBar.style.marginTop=5;homeBar.style.backgroundColor=new Color(.12f,.18f,.36f,.25f);homeBarFill.style.backgroundColor=Kit.Sun;

            homeGo=Press(homeSafe,"Play","Play",HomeGo,Kit.Sun,0,72,30,29);
            homeLevels=Press(homeSafe,"Levels","Levels",()=>OpenLibrary(false),Kit.Cream,0,56,25,20);
            homeRestart=Press(homeSafe,null,"Restart",AskRestart,Kit.Cream,56,56);homeRestart.tooltip="Start over";
            // Beside the path: a new figure every day, and building anything.
            homeDaily=Press(homeSafe,"Daily figure","Star",OpenDaily,Kit.Cream,0,48,24,17);
            homeFree=Press(homeSafe,"Free build","Bricks",OpenBuilds,Kit.Cream,0,48,24,17);
            foreach(var e in new VisualElement[]{homeSettings,homeHelp,homeGo,homeLevels,homeRestart,homeDaily,homeFree})e.style.position=Position.Absolute;
        }
        void HomeGo()
        {
            if(completed)PlayNextLevel();else EnterBuild();
        }

        // Where the model stands on the home screen, in screen units.
        Rect HomeModelArea(float w,float h)
        {
            if(w>h){float side=Mathf.Min(400,w*.46f);return homeModel=new Rect(20,60,w-side-40,h-130);}
            return homeModel=new Rect(0,66+LogoHeight(w)+4,w,Mathf.Max(140,h-66-LogoHeight(w)-4-HomeFooter));
        }
        const float HomeFooter=324;
        int RightCount
        {
            get
            {
                bool fresh=SpatialMode&&spatialGuideState!=null&&ReferenceEquals(spatialCachedSnapshot,spatialBuild.Parts);
                return fresh?Mathf.Min(spatialGuideState.Matched,BuildCount):BuildCount;
            }
        }
        static float LogoHeight(float w)=>Mathf.Min(w-28,420)*LogoAspect;

        void UpdateRetainedHome(float w,float h)
        {
            if(retainedHomeFailed)return;
            try
            {
                if(homeDocument==null)CreateRetainedHome();homePanel.scale=uiScale;
                bool on=homeOpen&&!libraryOpen&&!sceneOpen;homeSafe.style.display=on?DisplayStyle.Flex:DisplayStyle.None;if(!on)return;
                if(reminderPromptDue)OfferReminder();
                HudPosition(homeSafe,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);var area=HomeModelArea(w,h);HudPosition(homeSpin,area.x,area.y,area.width,area.height);
                bool wide=w>h;float side=Mathf.Min(400,w*.46f),width=wide?side-20:Mathf.Min(w-48,380),x=wide?w-side-6:(w-width)*.5f,logo=wide?side-10:Mathf.Min(w-28,420);
                homeSettings.style.left=Kit.Edge;homeSettings.style.top=8;homeHelp.style.left=Kit.Edge+58;homeHelp.style.top=8;
                homeStarPill.style.right=Kit.Edge;homeStarPill.style.top=11;homeStarPill.style.height=42;
                float top=wide?Mathf.Max(64,h*.5f-190):66;HudPosition(homeLogo,wide?w-side-1:(w-logo)*.5f,top,logo,logo*LogoAspect);
                float y=wide?top+logo*LogoAspect+20:h-HomeFooter+8;HudPosition(homeWords,x,y,width,100);
                bool can=BuildCount>0&&!completed;float go=y+108;
                HudPosition(homeGo,x,go,width,72);HudPosition(homeLevels,x,go+84,can?width-66:width,56);
                homeRestart.style.left=x+width-56;homeRestart.style.top=go+84;homeRestart.style.display=can?DisplayStyle.Flex:DisplayStyle.None;
                // Portrait: a row under Levels. Landscape: under the model.
                if(!DailyLevel)RefreshDaily();
                float rowW=wide?Mathf.Min(w-side-40,440):width,rowX=wide?20+(w-side-40-rowW)*.5f:x,rowY=wide?h-60:go+148;
                bool daily=DailyReady;float half=daily?(rowW-10)*.5f:rowW;
                homeDaily.style.display=daily?DisplayStyle.Flex:DisplayStyle.None;HudPosition(homeDaily,rowX,rowY,half,48);HudPosition(homeFree,daily?rowX+half+10:rowX,rowY,half,48);
                int streak=DailyStreak;bool done=DailyDone;Caption(homeDaily,done?streak>1?$"{streak}-day streak":"Done today":streak>0?$"Make it {streak+1} days":"Daily figure");
                ShowGlyph(homeDaily.Q<Label>("Glyph"),done?"Check":"Star");

                homeStarCount.text=Stars.ToString();homeLevel.text=$"{Worlds.Name(CurrentWorld)}, level {level+1}";homeName.text=game.Puzzle.Name;
                // Bricks that sit where the model has them; a misplaced one still counts as to go.
                int fitted=RightCount,left=TargetCount-fitted;homeInfo.text=completed?"Built! What's next?":can?left<=0?"Almost built!":left==1?"1 brick to go":$"{left} bricks to go":$"{TargetCount} bricks";
                homeBar.style.display=can?DisplayStyle.Flex:DisplayStyle.None;homeBarFill.style.width=Length.Percent(100f*fitted/Mathf.Max(1,TargetCount));
                Caption(homeGo,completed?HasNextLevel?"Next level":"All levels":can?"Continue":"Play");
                SetScale(homeGo,reducedMotion?1f:1f+.014f*Mathf.Sin(Time.unscaledTime*2.6f));
            }
            catch(Exception error){retainedHomeFailed=true;if(homeSafe!=null)homeSafe.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained home unavailable; using legacy home. "+error);}
        }

        // ---------------------------------------------------------------
        // Logo: a mosaic of 1x1 plates, photographed once
        // ---------------------------------------------------------------
        static readonly string[] logoLetters=
        {
            "####.|##.##|##.##|####.|##.##|##.##|####.","####.|##.##|##.##|####.|####.|##.##|##.##","##|##|##|##|##|##|##",".###.|##.##|##...|##...|##...|##.##|.###.",
            "##.##|##.##|####.|###..|####.|##.##|##.##",".###.|##.##|##.##|##.##|##.##|##.##|.###.","####.|##.##|##.##|####.|####.|##.##|##.##",".###.|##.##|##.##|#####|##.##|##.##|##.##",
        };
        static readonly Ink[] logoInks={Ink.Red,Ink.Orange,Ink.Yellow,Ink.Lime,Ink.Azure,Ink.Blue,Ink.Purple,Ink.Red};
        const float LogoAspect=.245f;
        Texture LogoPicture()
        {
            if(logoTexture!=null)return logoTexture;
            var stage=new GameObject("Logo stage");stage.layer=10;stage.transform.position=new Vector3(0,0,40);
            const int height=7;int width=-1;foreach(var letter in logoLetters)width+=letter.IndexOf('|')+1;
            var cells=new int[width+2,height+2];int left=1;
            for(int i=0;i<logoLetters.Length;i++)
            {
                var rows=logoLetters[i].Split('|');for(int r=0;r<height;r++)for(int c=0;c<rows[r].Length;c++)if(rows[r][c]=='#')cells[left+c,height-r]=i+1;
                left+=rows[0].Length+1;
            }
            void Plate(Part part,int x,int y,float depth)
            {
                var view=MakeBrick(new Brick(part,0,0,0),stage.transform).transform;view.GetChild(0).localPosition=Vector3.zero;view.localRotation=Quaternion.Euler(-90,0,0);view.localPosition=new Vector3(x-(width+1)*.5f,y-(height+1)*.5f,depth);
            }
            for(int x=0;x<width+2;x++)for(int y=0;y<height+2;y++)
            {
                // Dark plates peep out around every letter, so it reads on any sky.
                bool near=false;for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){int u=x+dx,v=y+dy;if(u>=0&&v>=0&&u<width+2&&v<height+2&&cells[u,v]>0)near=true;}
                if(near)Plate(new Part(Shape.TileOne,Ink.Black),x,y,.34f);
                if(cells[x,y]>0)Plate(new Part(Shape.One,logoInks[cells[x,y]-1]),x,y,.05f);
            }
            logoTexture=new RenderTexture(1408,(int)(1408*LogoAspect),16,RenderTextureFormat.ARGB32){antiAliasing=4,name="Brickora logo",useMipMap=true,autoGenerateMips=true,filterMode=FilterMode.Trilinear};logoTexture.Create();
            var turn=Quaternion.Euler(16,-9,0);thumbnailCamera.transform.rotation=turn;thumbnailCamera.transform.position=stage.transform.position-turn*Vector3.forward*30;thumbnailCamera.farClipPlane=80;
            thumbnailCamera.orthographicSize=(width+3f)*.5f*LogoAspect;float distance=QualitySettings.shadowDistance;QualitySettings.shadowDistance=70;thumbnailCamera.targetTexture=logoTexture;thumbnailCamera.Render();thumbnailCamera.targetTexture=null;QualitySettings.shadowDistance=distance;
            stage.SetActive(false);Destroy(stage);return logoTexture;
        }
    }
}
