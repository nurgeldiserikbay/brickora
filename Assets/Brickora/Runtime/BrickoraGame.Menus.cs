using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;

namespace Brickora
{
    // Settings and help: sheets of paper over whatever is on screen, so the
    // player never loses the place. Also picture quality and screen fades.
    public sealed partial class BrickoraGame
    {
        // ---------------------------------------------------------------
        // Picture quality
        // ---------------------------------------------------------------
        const string QualityKey="Brickora.Quality";
        static readonly string[] qualityNames={"Saver","Balanced","High"};
        static readonly string[] qualityNotes={"Longest battery life, 30 frames a second.","Smooth and sharp on most phones.","The softest shadows, for fast phones."};
        int quality=1;
        void LoadQuality()
        {
            int memory=SystemInfo.systemMemorySize,fallback=!Application.isMobilePlatform||memory>7000?2:memory>3200?1:0;
            quality=Mathf.Clamp(PlayerPrefs.GetInt(QualityKey,fallback),0,2);ApplyQuality();
        }
        void SetQuality(int next){quality=next;PlayerPrefs.SetInt(QualityKey,next);PlayerPrefs.Save();ApplyQuality();}
        void ApplyQuality()
        {
            QualitySettings.vSyncCount=0;Application.targetFrameRate=quality==0?30:60;
            QualitySettings.antiAliasing=quality==0?2:4;QualitySettings.shadowResolution=quality==2?ShadowResolution.VeryHigh:quality==1?ShadowResolution.High:ShadowResolution.Medium;
        }

        // ---------------------------------------------------------------
        // Sheets
        // ---------------------------------------------------------------
        VisualElement settingsCard,helpCard;ScrollView settingsList;float settingsShownAt=-1,helpShownAt=-1;
        readonly UiButton[] qualityButtons=new UiButton[3];Label qualityNote;

        VisualElement CreateSheetScreen(string title,Action close,out VisualElement card)
        {
            var screen=new VisualElement();screen.style.position=Position.Absolute;homeDocument.rootVisualElement.Add(screen);
            var shade=new VisualElement();Fill(shade,-60,-300,-60,-300);shade.style.backgroundColor=Kit.Shade;screen.Add(shade);
            shade.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());shade.RegisterCallback<PointerUpEvent>(e=>{close();e.StopPropagation();});
            card=new VisualElement();card.style.position=Position.Absolute;Pad(card,22);card.style.paddingBottom=18;screen.Add(card);Sheet(card,Kit.Panel);
            var head=HudRow();head.style.alignItems=Align.Center;head.style.height=46;head.style.flexShrink=0;card.Add(head);
            var name=ToyLabel(title,28,Kit.Ink);name.style.flexGrow=1;name.style.unityTextAlign=TextAnchor.MiddleLeft;head.Add(name);
            Press(head,null,"Close",close,Kit.Sand,44,44).tooltip="Close";return screen;
        }
        void PlaceCard(VisualElement card,ref float shownAt,float w,float h,float width,float height)
        {
            float k=Entrance(ref shownAt,true);width=Mathf.Min(w-28,width);height=Mathf.Min(h-24,height);
            HudPosition(card,(w-width)*.5f,(h-height)*.5f,width,height);Appear(card,k);
        }

        void CreateSettingsScreen()
        {
            settingsHud=CreateSheetScreen("Settings",CloseSettings,out settingsCard);
            settingsList=new ScrollView(ScrollViewMode.Vertical);settingsList.style.flexGrow=1;settingsList.style.flexBasis=0;settingsList.style.marginTop=6;ClipScroll(settingsList);settingsList.verticalScrollerVisibility=ScrollerVisibility.Hidden;settingsList.horizontalScrollerVisibility=ScrollerVisibility.Hidden;settingsCard.Add(settingsList);var list=settingsList.contentContainer;
            if(HasMusic){Switch(list,"Music",null,()=>music,ToggleMusic);Rule(list);}
            Switch(list,"Sounds",null,()=>sound,()=>{sound=!sound;if(!sound&&audioSource!=null)audioSource.Stop();SaveSettings();});
            Slider(list,"Sound volume",()=>volume,(v,done)=>{ChangeVolume(v,done);if(done)Play(false);});Rule(list);
            Switch(list,"Vibration","A light tap when bricks click",()=>haptics,()=>{haptics=!haptics;SaveSettings();});Rule(list);
            Switch(list,"Reduced motion","Fewer moving things on screen",()=>reducedMotion,ToggleMotion);Rule(list);
            Switch(list,"Daily reminder","A note in the evening when a new figure is ready",()=>reminder,ToggleReminder);Rule(list);
            var name=ToyLabel("Graphics",17,Kit.Ink);name.style.unityTextAlign=TextAnchor.MiddleLeft;name.style.height=24;name.style.marginTop=14;list.Add(name);
            var row=HudRow();row.style.height=48;row.style.marginTop=6;row.style.backgroundColor=Kit.Sand;RoundElement(row,24);row.style.paddingLeft=4;row.style.paddingRight=4;row.style.paddingTop=4;list.Add(row);
            for(int i=0;i<3;i++){int n=i;var b=Press(row,qualityNames[i],null,()=>SetQuality(n),Kit.Sand,0,40,20,15);b.style.flexGrow=1;b.style.flexBasis=0;b.style.minWidth=0;b.style.paddingLeft=4;b.style.paddingRight=4;qualityButtons[i]=b;}
            qualityNote=Text("",13,Kit.Soft);qualityNote.style.height=22;qualityNote.style.marginTop=5;list.Add(qualityNote);
            // Only where ad consent has to stay changeable (EEA, UK, ...).
            privacyButton=Press(list,"Privacy options","Lock",ShowAdPrivacy,Kit.Sand,0,48,24,16);privacyButton.style.marginTop=12;privacyButton.style.marginBottom=8;privacyButton.style.display=DisplayStyle.None;
            CreateShop(list);
            // Rows keep their height and scroll instead (a tablet held sideways).
            foreach(var child in list.Children())child.style.flexShrink=0;
        }
        void UpdateRetainedSettings(float w,float h)
        {
            if(retainedHomeFailed||retainedSettingsFailed)return;
            try
            {
                if(!settingsOpen){settingsShownAt=-1;if(settingsHud!=null)settingsHud.style.display=DisplayStyle.None;return;}
                if(homeDocument==null)CreateRetainedHome();if(settingsHud==null)CreateSettingsScreen();if(settingsShownAt<0)settingsHud.BringToFront();
                bool privacy=PrivacyChoices;privacyButton.style.display=privacy?DisplayStyle.Flex:DisplayStyle.None;
                UpdateShop();
                settingsHud.style.display=DisplayStyle.Flex;HudPosition(settingsHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);PlaceCard(settingsCard,ref settingsShownAt,w,h,400,(HasMusic?560:498)+80+(privacy?84:0)+(ShopShown?AdsRemoved?70:196:0));
                for(int i=0;i<3;i++)Paint(qualityButtons[i],i==quality?Color.white:Kit.Sand);if(qualityNote.text!=qualityNotes[quality])qualityNote.text=qualityNotes[quality];
            }
            catch(Exception error){retainedSettingsFailed=true;if(settingsHud!=null)settingsHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained settings unavailable; using legacy settings. "+error);}
        }

        void CreateHelpScreen()
        {
            helpHud=CreateSheetScreen("How to build",CloseHelp,out helpCard);
            var bricko=BrickoView(150,170,false);bricko.style.alignSelf=Align.Center;bricko.style.marginTop=-10;helpCard.Add(bricko);
            void Line(string icon,string text)
            {
                var row=HudRow();row.pickingMode=PickingMode.Ignore;row.style.alignItems=Align.Center;row.style.minHeight=56;row.style.flexShrink=0;helpCard.Add(row);
                var dot=new VisualElement{pickingMode=PickingMode.Ignore};dot.style.width=42;dot.style.height=42;dot.style.flexShrink=0;dot.style.alignItems=Align.Center;dot.style.justifyContent=Justify.Center;dot.style.marginRight=12;row.Add(dot);dot.style.backgroundColor=Kit.Sand;RoundElement(dot,21);
                var glyph=SymbolLabel(icon,23,Kit.Ink);if(glyph!=null)dot.Add(glyph);
                var words=Text(text,16,Kit.Ink);words.style.whiteSpace=WhiteSpace.Normal;words.style.overflow=Overflow.Visible;words.style.unityTextAlign=TextAnchor.MiddleLeft;words.style.flexGrow=1;words.style.flexBasis=0;row.Add(words);
            }
            Line("Bricks","Drag a brick up from the tray. It clicks in where it fits.");
            Line("Turn","Tap a brick to rotate it, flip it or put it back.");
            Line("Expand","Tap the little model to see it from every side.");
            Line("Hint","Stuck? The bulb shows the next brick.");
            var ok=Press(helpCard,"Got it","Check",CloseHelp,Kit.Sun,0,60,26,22);ok.style.marginTop=14;
        }
        void UpdateRetainedHelp(float w,float h)
        {
            if(retainedHomeFailed||retainedHelpFailed)return;
            try
            {
                if(!helpOpen){helpShownAt=-1;if(helpHud!=null)helpHud.style.display=DisplayStyle.None;return;}
                if(homeDocument==null)CreateRetainedHome();if(helpHud==null)CreateHelpScreen();if(helpShownAt<0)helpHud.BringToFront();
                helpHud.style.display=DisplayStyle.Flex;HudPosition(helpHud,uiOrigin.x/uiScale,uiOrigin.y/uiScale,w,h);PlaceCard(helpCard,ref helpShownAt,w,h,390,548);
            }
            catch(Exception error){retainedHelpFailed=true;if(helpHud!=null)helpHud.style.display=DisplayStyle.None;Debug.LogWarning("Brickora retained help unavailable; using legacy help. "+error);}
        }

        // ---------------------------------------------------------------
        // Screen changes fade through the colour of the world's horizon
        // ---------------------------------------------------------------
        VisualElement curtain;float curtainAt=-10,curtainSeconds=.35f;int curtainScreen=-1;
        void Curtain(float seconds){curtainAt=Time.unscaledTime;curtainSeconds=seconds;}
        void UpdateCurtain()
        {
            if(homeDocument==null||retainedHomeFailed)return;
            int screen=(libraryOpen?1:homeOpen?2:3)+level*4;if(screen!=curtainScreen){if(curtainScreen>=0)Curtain(.38f);curtainScreen=screen;}
            float k=reducedMotion?1:Mathf.Clamp01((Time.unscaledTime-curtainAt)/curtainSeconds);
            if(curtain==null){if(k>=1)return;curtain=new VisualElement{pickingMode=PickingMode.Ignore};Fill(curtain,0,0,0,0);homeDocument.rootVisualElement.Add(curtain);}
            curtain.style.display=k<1?DisplayStyle.Flex:DisplayStyle.None;if(k>=1)return;
            curtain.BringToFront();curtain.style.backgroundColor=PaletteOf(CurrentWorld).Horizon;curtain.style.opacity=(1-k)*(1-k);
        }
    }
}
