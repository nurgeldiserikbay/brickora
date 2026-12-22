#if BRICKORA_CAPTURE
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Brickora
{
    // Screenshot tour. Compiled only with the BRICKORA_CAPTURE define, which
    // Tools/Build/Capture-Screens.ps1 sets for a separate Windows build with
    // its own save data; it is never part of a store build.
    public sealed partial class BrickoraGame
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CaptureStartFresh(){Application.runInBackground=true;PlayerPrefs.DeleteAll();}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CaptureBegin(){new GameObject("Capture tour").AddComponent<CaptureTour>();}

        sealed class CaptureTour : MonoBehaviour
        {
            BrickoraGame g;string folder;int index;
            static string Arg(string name,string fallback)
            {
                var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,name);
                return i>=0&&i+1<args.Length?args[i+1]:fallback;
            }
            void Start()
            {
                g=FindFirstObjectByType<BrickoraGame>();folder=Arg("-captureDir",Path.Combine(Application.persistentDataPath,"screens"));
                Directory.CreateDirectory(folder);StartCoroutine(Run());
            }
            IEnumerator Shot(string name,float settle=.9f)
            {
                yield return new WaitForSecondsRealtime(settle);yield return new WaitForEndOfFrame();
                var t=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                WriteBmp(Path.Combine(folder,$"{++index:00}-{name}.bmp"),t);Destroy(t);
            }
            // The project ships without Unity's image and screenshot modules.
            static void WriteBmp(string path,Texture2D t)
            {
                int w=t.width,h=t.height,stride=(w*3+3)/4*4;var pixels=t.GetPixels32();var data=new byte[54+stride*h];
                void Int(int at,int v){for(int i=0;i<4;i++)data[at+i]=(byte)(v>>(8*i));}
                data[0]=(byte)'B';data[1]=(byte)'M';Int(2,data.Length);Int(10,54);Int(14,40);Int(18,w);Int(22,h);data[26]=1;data[28]=24;
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){var c=pixels[y*w+x];int at=54+y*stride+x*3;data[at]=c.b;data[at+1]=c.g;data[at+2]=c.r;}
                File.WriteAllBytes(path,data);
            }
            // Builds through the same path a player's drop uses.
            void Build(int count)
            {
                for(int i=0;i<count&&!g.completed;i++)
                {
                    g.RefreshSpatialSnapshot();
                    if(!g.spatialGuide.TryHint(g.spatialBuild,g.spatialGuideState,out var part)||!g.spatialBuild.Place(part)){Debug.LogError("Capture: no next brick");return;}
                    g.AfterSpatialEdit(VisualPart(part));g.ReactToBrick(part.Id);g.spatialActiveId=0;
                }
            }
            // A finger swipe across the tray, sent as touch events the way a phone does.
            static void Touch(UnityEngine.UIElements.VisualElement to,Vector2 at,TouchPhase phase)
            {
                var t=new UnityEngine.Touch{fingerId=0,position=new Vector2(at.x,Screen.height-at.y),phase=phase,pressure=1,maximumPossiblePressure=1,type=TouchType.Direct,tapCount=1};
                UnityEngine.UIElements.EventBase e=phase==TouchPhase.Began?UnityEngine.UIElements.PointerDownEvent.GetPooled(t):phase==TouchPhase.Moved?UnityEngine.UIElements.PointerMoveEvent.GetPooled(t):(UnityEngine.UIElements.EventBase)UnityEngine.UIElements.PointerUpEvent.GetPooled(t);
                using(e){e.target=to;to.SendEvent(e);}
            }
            IEnumerator CheckTray()
            {
                int wide=Enumerable.Range(0,g.levels.Length).Where(i=>g.levels[i].PartCount<=40).OrderByDescending(i=>{g.LoadLevel(i);return g.trayParts.Length;}).First();
                g.LoadLevel(wide);g.EnterBuild();g.CloseModelCard();
                yield return new WaitForSecondsRealtime(.6f);
                float max=g.hudTray.Max;Expect(max>0,$"{g.levels[wide].Name}: {g.trayParts.Length} kinds of brick, tray wider than the screen ({max:0} to scroll)");if(!(max>0))yield break;
                var first=g.hudParts.Values.First(i=>i.button.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.Flex).button;var at=first.worldBound.center;int built=g.BuildCount;
                Touch(first,at,TouchPhase.Began);
                for(int i=1;i<=8;i++){at.x-=30;Touch(first,at,TouchPhase.Moved);yield return null;}
                Touch(first,at,TouchPhase.Ended);float after=g.hudTray.Offset;
                Expect(after>150&&g.spatialPointer<0&&g.BuildCount==built,$"a sideways swipe on a brick scrolls the tray ({after:0}) and lifts nothing");
                yield return Shot("tray-scrolled",.5f);
                Expect(g.hudTray.Offset>=after,"the tray glides on after the finger");
                first=g.hudParts.Values.Last(i=>i.button.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.Flex).button;at=first.worldBound.center;
                Touch(first,at,TouchPhase.Began);for(int i=1;i<=4;i++){at.y-=30;Touch(first,at,TouchPhase.Moved);yield return null;}
                Expect(g.spatialPointer>=0,"a swipe up still lifts the brick");
                Touch(first,new Vector2(at.x,first.worldBound.center.y),TouchPhase.Ended);yield return null;
            }
            void CheckLevels()
            {
                var tiles=g.levelTiles;bool all=tiles.Count==g.levels.Length;
                bool pair=tiles.Count>1&&Mathf.Abs(tiles[0].view.worldBound.y-tiles[1].view.worldBound.y)<1;
                Expect(all&&pair,$"the level list shows all {tiles.Count} of {g.levels.Length} levels, two to a row");
            }
            static void Expect(bool ok,string what){if(ok)Debug.Log("CHECK ok: "+what);else Debug.LogError("Capture: check failed: "+what);}
            IEnumerator CheckMusic()
            {
                Expect(g.HasMusic,"both music tracks are in the build");if(!g.HasMusic)yield break;
                yield return new WaitForSecondsRealtime(2f);
                // Unity's first reading of a source is empty, so listen for a second.
                var data=new float[1024];float heard=0,output=0;
                for(float until=Time.unscaledTime+1f;Time.unscaledTime<until;)
                {
                    g.musicSources[g.musicCurrent].GetOutputData(data,0);heard=Mathf.Max(heard,data.Max(v=>Mathf.Abs(v)));
                    AudioListener.GetOutputData(data,0);output=Mathf.Max(output,data.Max(v=>Mathf.Abs(v)));yield return null;
                }
                Expect(g.music&&g.musicSources.Any(s=>s.isPlaying&&s.volume>.05f)&&heard>.001f&&output>.001f,$"music plays by default: track {heard:0.000}, speakers {output:0.000}, driver {AudioSettings.driverCapabilities}");
                int before=g.musicCurrent;g.musicSources[before].time=g.musicSources[before].clip.length-MusicCrossfade+.05f;yield return new WaitForSecondsRealtime(.3f);
                Expect(g.musicCurrent!=before&&g.musicSources[g.musicCurrent].isPlaying,"the other track follows without a gap");yield return new WaitForSecondsRealtime(2.2f);
                Expect(!g.musicSources[before].isPlaying,"the first track ends by itself");
                g.ToggleMusic();yield return new WaitForSecondsRealtime(.8f);
                Expect(!g.musicSources.Any(s=>s.isPlaying)&&PlayerPrefs.GetInt(MusicKey,1)==0&&g.sound,"music switch silences music only and is saved");
                g.ToggleMusic();yield return new WaitForSecondsRealtime(.8f);
                Expect(g.musicSources[g.musicCurrent].isPlaying&&PlayerPrefs.GetInt(MusicKey,0)==1,"music switch turns it on again");
            }
            // The first brick must land on the island, and a tapped hint must build.
            void CheckControls()
            {
                var part=g.selected;var drop=g.buildRect.center;
                Expect(g.BeginSpatialTray(1,part,new Vector2(drop.x,g.buildRect.yMax+90),null),"lift from the tray");
                g.UpdateSpatialPointer(1,drop);g.EndSpatialPointer(1,drop);
                Expect(g.BuildCount==1,"first brick placed");
                if(g.BuildCount==1)Expect(Mathf.Abs(g.spatialBuildBounds.min.y-g.islandPosition.y)<.02f,"it stands on the island "+g.spatialBuildBounds.min.y+" / "+g.islandPosition.y);
                Expect(g.combo==1,"combo counts");g.Undo();Expect(g.BuildCount==0&&g.combo==0,"undo clears it");
                g.ShowHint();Expect(g.HintShown&&g.hintsUsed==0,"hint is free on level 1");
                g.PickBuildPosition(g.HudPoint(g.buildCamera.WorldToScreenPoint(g.buildRoot.TransformPoint(SpatialBoundsOf(new[]{g.spatialPending}).center))));
                Expect(g.BuildCount==1,"tapping the glowing brick builds it");g.Undo();
                g.ShowHint();g.ShowHint();Expect(g.BuildCount==1,"second tap on the bulb builds it");g.Undo();
            }
            void CheckStars()
            {
                Expect(g.StarsOf(0)==3&&g.IsCollected(0),"level 1 has 3 stars");
                g.LoadLevel(1);g.EnterBuild();g.CloseModelCard();
                while(!g.completed&&g.BuildCount<g.TargetCount){g.ShowHint();g.ShowHint();}
                Expect(g.completed&&g.hintsUsed==g.TargetCount&&g.StarsOf(1)==1,"hints only: 1 star, got "+g.StarsOf(1));
                g.BuildAgain();Expect(g.BuildCount==0&&g.hintsUsed==0&&g.StarsOf(1)==1,"building again keeps the best");
                g.CloseModelCard();Build(99);Expect(g.StarsOf(1)==3&&g.Stars==6,"no hints: 3 stars, total "+g.Stars);
            }
            // Stands in for the SDK: every ad is ready and closes at once.
            sealed class TestAds : IBrickoraAds
            {
                public int Rewards,Breaks;public bool RewardReady=>true;public bool BreakReady=>true;
                public void ShowReward(Action<bool> earned){Rewards++;earned(true);}
                public void ShowBreak(Action closed){Breaks++;closed();}
            }
            IEnumerator CheckAds()
            {
                var ads=new TestAds();Ads=ads;g.BuildAgain();g.CloseModelCard();PlayerPrefs.DeleteKey(g.StarsKey(1));
                g.ShowHint();g.ShowHint();Build(99);yield return null;while(g.Celebrating)yield return null;yield return Shot("star-offer",2.4f);
                Expect(g.EarnedStars==2&&g.StarOffer,"a star video is offered after a hint");g.WatchForStar();
                Expect(g.StarsOf(1)==3&&ads.Rewards==1&&!g.StarOffer&&!AudioListener.pause,"the video gives the star once");
                g.PlayNextLevel();Expect(g.level==2&&ads.Breaks==0,"no ad break in the first world");Ads=null;
            }
            int Level(string name)=>Array.FindIndex(g.levels,l=>l.Name==name);
            void Collect(int count)
            {
                for(int i=0;i<count;i++)PlayerPrefs.SetInt(g.CollectionKey(i),1);
                g.unlocked=Mathf.Max(g.unlocked,count);
            }
            // -scene "Mini Train": a short look at one level, for visual work.
            IEnumerator Focus(string name)
            {
                g.LoadLevel(Level(name));g.homeOpen=true;yield return Shot("home",1.5f);g.EnterBuild();yield return Shot("start");g.CloseModelCard();yield return Shot("empty",1.2f);
                Build(g.TargetCount/2);yield return Shot("half",1.4f);
                var p=g.trayParts.First(x=>g.RemainingPart(x)>0);var at=g.buildRect.center+new Vector2(70,118);
                if(g.BeginSpatialTray(1,p,new Vector2(at.x,g.buildRect.yMax+90),null)){g.UpdateSpatialPointer(1,at);yield return Shot("dragging",.5f);g.EndSpatialPointer(1,new Vector2(at.x,g.buildRect.yMax+90));}
                g.SelectSpatialPart(g.spatialBuild.Parts[0].Id);yield return Shot("picked",.6f);g.SelectSpatialPart(0);
                g.OpenModelCard();yield return Shot("sample");g.CloseModelCard();g.OpenPause();yield return Shot("pause");g.AskRestart();yield return Shot("confirm");g.CloseConfirm();g.ClosePause();
                Build(g.TargetCount-g.BuildCount-1);yield return Shot("almost",1.6f);
                Build(1);yield return Shot("act-1",.6f);yield return Shot("act-2",1f);yield return Shot("act-3",.7f);yield return Shot("act-4",1.6f);
                while(g.Celebrating)yield return null;yield return Shot("result",2.4f);
                g.homeOpen=true;yield return Shot("home-after",1.2f);g.OpenLibrary(false);yield return Shot("levels",2f);g.libraryOpen=false;
                g.settingsOpen=true;yield return Shot("settings",.8f);g.CloseSettings();g.helpOpen=true;yield return Shot("help",.8f);g.CloseHelp();Application.Quit();
            }
            // -acts "Rocket,Little Duck": three pictures of each performance.
            IEnumerator Acts(string names)
            {
                foreach(var name in names.Split(','))
                {
                    g.LoadLevel(Level(name));g.EnterBuild();g.CloseModelCard();Build(9999);
                    if(!g.completed)Debug.LogError("Capture: not finished: "+name);
                    float a=g.actSeconds;foreach(float at in new[]{.3f,.5f,.72f}){while(Time.unscaledTime-g.celebrationStart<a*at)yield return null;yield return Shot(name.Replace(" ","-"),0);}
                    while(g.Celebrating)yield return null;yield return null;
                }
                Application.Quit();
            }
            IEnumerator Run()
            {
                string acts=Arg("-acts","");if(acts!=""){yield return null;yield return Acts(acts);yield break;}
                string focus=Arg("-scene","");if(focus!=""){yield return null;yield return Focus(focus);yield break;}
                yield return Shot("home-first-launch",2f);
                g.EnterBuild();yield return Shot("level-start");
                g.CloseModelCard();yield return Shot("build-empty",2.35f);
                CheckControls();g.message="Drag a brick from the tray.";
                g.ShowHint();yield return Shot("build-hint",.5f);
                g.ClearPreview();Build(2);yield return Shot("build-progress",.3f);
                g.SelectSpatialPart(g.spatialBuild.Parts[1].Id);yield return Shot("brick-picked");
                g.OpenModelCard();yield return Shot("model-card");g.CloseModelCard();
                g.OpenPause();yield return Shot("pause");g.ClosePause();
                Build(99);yield return Shot("level-complete-start",.9f);while(g.Celebrating)yield return null;yield return Shot("level-complete-stars",.8f);yield return Shot("level-complete",2.2f);
                CheckStars();yield return null;while(g.Celebrating)yield return null;yield return Shot("level-2-complete",2.4f);
                yield return CheckAds();
                Collect(12);
                for(int world=1;world<6;world++){g.LoadLevel(Core.Worlds.Start(world)+2);g.EnterBuild();g.CloseModelCard();Build(g.TargetCount*2/3);yield return Shot("world-"+(world+1),1.3f);}
                int staged=Enumerable.Range(0,g.levels.Length).First(i=>{SpatialPuzzleStages(i,out int n);return n>2;});
                g.LoadLevel(staged);g.EnterBuild();yield return Shot("big-level-start");g.CloseModelCard();
                while(Time.unscaledTime-g.toastAt>.5f&&!g.completed)Build(1);
                yield return Shot("step-complete",.6f);Build(3);yield return Shot("big-level-build",1.2f);
                yield return CheckTray();
                g.OpenLibrary(false);yield return Shot("levels",1.5f);CheckLevels();
                g.libraryScrollView.scrollOffset=new Vector2(0,900);yield return Shot("levels-scrolled",1.5f);g.libraryScrollView.scrollOffset=new Vector2(0,99999);yield return Shot("levels-end",1.5f);g.libraryOpen=false;
                g.homeOpen=true;yield return Shot("home-in-progress",1.5f);
                Expect(!g.feedback.Get(ParallelFeedback.FeedbackEnvelope.Cue.Snap,3).name.StartsWith("Brickora-")&&!g.feedback.Get(ParallelFeedback.FeedbackEnvelope.Cue.Complete).name.StartsWith("Brickora-"),"recorded sounds are in the build");
                yield return CheckMusic();
                g.settingsOpen=true;yield return Shot("settings");g.CloseSettings();
                g.helpOpen=true;yield return Shot("how-to-play");g.CloseHelp();
                // The biggest figure must stay smooth, also while it celebrates.
                int big=Enumerable.Range(0,g.levels.Length).OrderByDescending(i=>g.levels[i].PartCount).First();
                g.LoadLevel(big);g.EnterBuild();g.CloseModelCard();
                foreach(var p in g.spatialPuzzle.Target)if(!g.spatialBuild.TryPreviewPlace(p.Definition.Key,p.Ink,p.Pose,0,out var copy)||!g.spatialBuild.Place(copy)){Debug.LogError("Capture: big figure stopped at "+g.BuildCount);break;}
                var clock=System.Diagnostics.Stopwatch.StartNew();g.AfterSpatialEdit(VisualPart(g.spatialPuzzle.Target[0]));long edit=clock.ElapsedMilliseconds;
                var times=new System.Collections.Generic.List<long>();long last=edit;while(clock.ElapsedMilliseconds<4000){yield return null;times.Add(clock.ElapsedMilliseconds-last);last=clock.ElapsedMilliseconds;}
                Expect(g.completed,"biggest figure completes: "+g.levels[big].Name+", "+g.TargetCount+" bricks, last brick "+edit+" ms, slowest frames "+string.Join(" ",times.OrderByDescending(t=>t).Take(6))+" ms, median "+times.OrderBy(t=>t).ElementAt(times.Count/2)+" ms, first frames "+string.Join(" ",times.Take(12)));
                while(g.Celebrating)yield return null;yield return Shot("biggest-level-complete",2.4f);
                g.reducedMotion=true;g.LoadLevel(3);g.EnterBuild();g.CloseModelCard();Build(99);yield return null;yield return null;
                Expect(g.completed&&g.FinishCardActive&&g.pops.Count==0&&g.act==null,"reduced motion: result at once, nothing moves");
                yield return Shot("reduced-motion-complete",.1f);
                Application.Quit();
            }
            void SpatialPuzzleStages(int i,out int count){count=Core.SpatialPuzzle.TryFromLegacy(g.levels[i],out var p)?p.Stages.Count:0;}
        }
    }
}
#endif
