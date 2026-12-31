#if BRICKORA_CAPTURE
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Brickora.Core;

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

        // Marks the start of each frame's updates, so the tour can tell the
        // game's own work in a frame from drawing and waiting.
        [DefaultExecutionOrder(-10000)]
        sealed class FrameStart : MonoBehaviour
        {
            public static readonly System.Diagnostics.Stopwatch Clock=System.Diagnostics.Stopwatch.StartNew();
            public static double At;
            void Update(){At=Clock.Elapsed.TotalMilliseconds;}
        }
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
                gameObject.AddComponent<FrameStart>();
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
                // A staged figure's tray holds only the current step's kinds.
                int staged=Enumerable.Range(0,g.catalogCount).Where(i=>{g.LoadLevel(i);return g.StagedLevel;}).OrderByDescending(i=>{g.LoadLevel(i);return g.trayParts.Length;}).First();
                g.LoadLevel(staged);g.EnterBuild();g.CloseModelCard();
                yield return new WaitForSecondsRealtime(.6f);
                int shown=g.hudParts.Values.Count(i=>i.button.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.Flex);
                Expect(shown>0&&shown<g.trayParts.Length&&shown==g.stageKinds.Count,$"{g.levels[staged].Name}: the tray shows the {shown} kinds of step 1, not all {g.trayParts.Length}");
                yield return Shot("tray-staged",.3f);
                int wide=Enumerable.Range(0,g.catalogCount).Where(i=>g.levels[i].PartCount<=40).OrderByDescending(i=>{g.LoadLevel(i);return g.StagedLevel?0:g.trayParts.Length;}).First();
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
            // Aiming: the last brick of a figure, dragged to where it belongs on
            // screen, must snap there; a drag toward the horizon must not fly off.
            Vector2 PanelOf(Vector3 local){var s=g.buildCamera.WorldToScreenPoint(g.buildRoot.TransformPoint(local));return new Vector2((s.x-g.uiOrigin.x)/g.uiScale,(Screen.height-g.uiOrigin.y-s.y)/g.uiScale);}
            bool BuildAllBut(int keep)
            {
                var t=g.spatialPuzzle.Target;
                for(int i=0;i<t.Count;i++){if(i==keep)continue;var p=t[i];if(!g.spatialBuild.TryPreviewPlace(p.Definition.Key,p.Ink,p.Pose,0,out var copy)||!g.spatialBuild.Place(copy))return false;}
                g.AfterSpatialEdit(VisualPart(t[0]));return true;
            }
            SpatialPose? DragTo(SpatialPart target,Vector2 at,out double ms)=>DragTo(target,at,out ms,out _);
            // old: what the earlier snapping (drag plane, brick under the finger, open floor) gave, for comparison.
            SpatialPose? DragTo(SpatialPart target,Vector2 at,out double ms,out SpatialPose? old)
            {
                int o=target.Pose.OrientationIndex;g.spatialOrientation=o;var drop=g.buildRect.center;ms=0;old=null;
                if(!g.BeginSpatialTray(7,VisualPart(target),new Vector2(drop.x,g.buildRect.yMax+90),null)){Debug.Log($"AIM no lift: completed {g.completed} pointer {g.spatialPointer} left {g.RemainingPart(VisualPart(target))} built {g.BuildCount}");return null;}
                g.spatialOrientation=o;
                var clock=System.Diagnostics.Stopwatch.StartNew();g.UpdateSpatialPointer(7,at);ms=clock.Elapsed.TotalMilliseconds;
                var pose=g.spatialDrag.Preview?.Pose;
                var screen=g.SpatialScreen(at);var proj=g.spatialProjection;
                if(proj!=null&&proj.TryPose(screen,o,out var desired))
                {
                    if(g.spatialDrag.Update(7,desired,155))old=g.spatialDrag.Preview.Pose;
                    else if(g.PickSpatial(at,out var anchor,0)>=0&&proj.TryPoseAtDepth(screen,o,anchor,out var alt)&&g.spatialDrag.Update(7,alt,155))old=g.spatialDrag.Preview.Pose;
                    else if(g.TrySpatialFloor(0,out float fy)&&proj.TryPoseOnFloor(screen,o,fy,out var fp)&&g.spatialDrag.Update(7,fp,155))old=g.spatialDrag.Preview.Pose;
                }
                g.CancelSpatialPointer();return pose;
            }
            // How much farther from the camera than the figure a snap lands, in studs.
            float Deeper(SpatialPose pose)
            {
                var cam=g.buildCamera.transform.position;var box=g.spatialBuildBounds;
                float figure=Vector3.Distance(cam,g.buildRoot.TransformPoint(box.center))+box.extents.magnitude;
                return Vector3.Distance(cam,g.buildRoot.TransformPoint(SpatialDragProjection.LocalPosition(pose)))-figure;
            }
            IEnumerator CheckAim()
            {
                int tried=0,exact=0,near=0,nearTried=0,oldExact=0,oldNear=0;var missed=new System.Collections.Generic.List<string>();
                // A player drops the last brick once the view has settled; reduced
                // motion settles it at once, so the result does not hang on frame times.
                bool motion=g.reducedMotion;g.reducedMotion=true;
                var picks=Enumerable.Range(0,g.catalogCount).Where(i=>g.levels[i].PartCount>=4&&g.levels[i].PartCount<=60).ToArray();
                foreach(int i in picks)
                {
                    g.LoadLevel(i);g.EnterBuild();g.CloseModelCard();var t=g.spatialPuzzle.Target;int last=t.Count-1;
                    if(!BuildAllBut(last))continue;
                    for(int f=0;f<4;f++)yield return null;
                    var goal=t[last];var at=PanelOf(SpatialDragProjection.LocalPosition(goal.Pose));
                    if(!g.SpatialDropArea(at))continue;
                    tried++;var got=DragTo(goal,at,out _,out var was);if(was?.Equals(goal.Pose)==true)oldExact++;
                    if(got?.Equals(goal.Pose)==true)exact++;
                    else{var gp=got?.Position;missed.Add(g.levels[i].Name+(gp==null?" none":$" off {(gp.Value.X-goal.Pose.Position.X)/100f:0.#},{(gp.Value.Y-goal.Pose.Position.Y)/32f:0.#},{(gp.Value.Z-goal.Pose.Position.Z)/100f:0.#}")+(was?.Equals(goal.Pose)==true?" (old hit)":""));}
                    foreach(var d in new[]{new Vector2(8,0),new Vector2(-8,0),new Vector2(0,8),new Vector2(0,-8)})
                    {nearTried++;if(DragTo(goal,at+d,out _,out var w)?.Equals(goal.Pose)==true)near++;if(w?.Equals(goal.Pose)==true)oldNear++;}
                    g.RestartLevel();
                }
                Debug.Log($"AIM old snapping: exact {oldExact} of {tried}, 8 points off {oldNear} of {nearTried}");
                Debug.Log("AIM missed: "+string.Join("; ",missed));
                Expect(tried>=20&&exact>=tried*9/10,$"the last brick, dropped where it belongs, snaps there: {exact} of {tried} figures"+(missed.Count>0?" (missed: "+string.Join(", ",missed.Take(8))+")":""));
                Expect(nearTried>0&&near>=nearTried*3/4,$"8 points off still snaps there: {near} of {nearTried}");
                // Toward the horizon the brick must stay by the figure.
                g.LoadLevel(picks[picks.Length/2]);g.EnterBuild();g.CloseModelCard();var tt=g.spatialPuzzle.Target;BuildAllBut(tt.Count-1);
                for(int f=0;f<4;f++)yield return null;
                float deepest=float.NegativeInfinity,oldDeepest=float.NegativeInfinity;int shown=0;
                for(float y=g.buildRect.yMin+20;y<g.buildRect.yMax-20;y+=12)foreach(float x in new[]{g.buildRect.xMin+30,g.buildRect.center.x,g.buildRect.xMax-30})
                {
                    var pose=DragTo(tt[tt.Count-1],new Vector2(x,y),out _,out var was);
                    if(was!=null)oldDeepest=Mathf.Max(oldDeepest,Deeper(was.Value));
                    if(pose==null)continue;shown++;deepest=Mathf.Max(deepest,Deeper(pose.Value));
                }
                g.RestartLevel();
                Expect(deepest<3f,$"{g.levels[picks[picks.Length/2]].Name}: no snap lands far behind the figure ({shown} snaps, deepest {deepest:0.0} studs behind it; before: {oldDeepest:0.0})");
                // The first brick stays on the island, even dragged to the horizon.
                g.LoadLevel(picks[picks.Length-1]);g.EnterBuild();g.RestartLevel();g.CloseModelCard();for(int f=0;f<30;f++)yield return null;
                bool onIsland=true;int firsts=0;
                for(float y=g.buildRect.yMin+20;y<g.buildRect.yMax-20;y+=24)
                {
                    var pose=DragTo(g.spatialPuzzle.Target[0],new Vector2(g.buildRect.center.x,y),out _);if(pose==null)continue;firsts++;
                    var p=SpatialDragProjection.LocalPosition(pose.Value);if(new Vector2(p.x-g.islandPosition.x,p.z-g.islandPosition.z).magnitude>g.islandRadius+.01f)onIsland=false;
                }
                g.RestartLevel();
                Expect(firsts>0&&onIsland,$"the first brick stays on the island ({firsts} drags checked)");
                // A drag over the biggest figure stays quick.
                int big=Enumerable.Range(0,g.catalogCount).OrderByDescending(i=>g.levels[i].PartCount).First();
                g.LoadLevel(big);g.EnterBuild();g.CloseModelCard();var bt=g.spatialPuzzle.Target;BuildAllBut(bt.Count-1);for(int f=0;f<4;f++)yield return null;
                var times=new System.Collections.Generic.List<double>();
                for(float y=g.buildRect.yMin+40;y<g.buildRect.yMax-40;y+=30){DragTo(bt[bt.Count-1],new Vector2(g.buildRect.center.x,y),out double ms);times.Add(ms);}
                times.Sort();double slow=times.Count>0?times[times.Count-1]:0,mid=times.Count>0?times[times.Count/2]:0;
                g.RestartLevel();g.reducedMotion=motion;
                Expect(times.Count>0&&mid<8,$"{g.levels[big].Name}: a finger move costs {mid:0.0} ms (slowest {slow:0.0} ms)");
            }
            void CheckLevels()
            {
                var tiles=g.levelTiles;bool all=tiles.Count==g.catalogCount;
                bool pair=tiles.Count>1&&Mathf.Abs(tiles[0].view.worldBound.y-tiles[1].view.worldBound.y)<1;
                Expect(all&&pair,$"the level list shows all {tiles.Count} of {g.catalogCount} levels, two to a row");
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
                public int Privacy;public bool PrivacyOptionsRequired=>true;public void ShowPrivacyOptions(){Privacy++;}
            }
            IEnumerator CheckAds()
            {
                var ads=new TestAds();Ads=ads;g.BuildAgain();g.CloseModelCard();PlayerPrefs.DeleteKey(g.StarsKey(1));
                g.ShowHint();g.ShowHint();Build(99);yield return null;while(g.Celebrating)yield return null;yield return Shot("star-offer",2.4f);
                Expect(g.EarnedStars==2&&g.StarOffer,"a star video is offered after a hint");g.WatchForStar();
                Expect(g.StarsOf(1)==3&&ads.Rewards==1&&!g.StarOffer&&!AudioListener.pause,"the video gives the star once");
                // The first figure ever passes its scene on the way.
                g.PlayNextLevel();if(g.sceneOpen)g.SceneGo();Expect(g.level==2&&ads.Breaks==0&&!g.sceneOpen,$"no ad break in the first world (level {g.level}, breaks {ads.Breaks})");Ads=null;
            }
            int Level(string name)=>Array.FindIndex(g.levels,l=>l.Name==name);
            static bool Shown(UnityEngine.UIElements.VisualElement e)=>e!=null&&e.style.display.value==UnityEngine.UIElements.DisplayStyle.Flex;
            static string CaptionOf(UnityEngine.UIElements.VisualElement e)=>e==null?null:UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(e,"Caption")?.text;
            // The daily figure: one a day, a bonus star, a streak; the path stays put.
            IEnumerator CheckDaily()
            {
                int campaign=g.level,unlocked=g.unlocked,active=PlayerPrefs.GetInt("Brickora.ActiveLevel",0);string activeName=PlayerPrefs.GetString("Brickora.ActiveLevelName.v1","");
                clockOverride=new DateTime(2027,3,14,9,0,0);g.RefreshDaily();
                var daily=g.levels[g.DailyIndex];var source=g.DailyReady?g.levels[g.dailySource]:null;
                Expect(source!=null&&daily.Name==Core.DailyFigure.Prefix+source.Name&&daily.PartCount==source.PartCount,$"the daily figure is a copy of a level: {daily.Name}, {daily.PartCount} bricks");
                g.homeOpen=true;yield return Shot("home-daily",1.4f);
                Expect(Shown(g.homeDaily)&&Shown(g.homeFree)&&CaptionOf(g.homeDaily)=="Daily figure","Home offers the daily figure and free build");
                int stars=g.Stars;
                g.OpenDaily();Expect(g.DailyLevel&&!g.homeOpen,"the daily figure opens");yield return Shot("daily-start",1.2f);g.CloseModelCard();
                Build(9999);yield return null;while(g.Celebrating)yield return null;yield return Shot("daily-complete",2.4f);
                Expect(g.completed&&g.DailyDone&&g.DailyStreak==1&&g.DailyStars==1&&g.Stars==stars+1,$"daily done: streak {g.DailyStreak}, bonus stars {g.DailyStars}, stars {stars} -> {g.Stars}");
                Expect(CaptionOf(g.finishGo)=="Done"&&!g.HasNextLevel,"the daily result leads home, not to a next level");
                Expect(g.unlocked==unlocked&&PlayerPrefs.GetInt("Brickora.ActiveLevel",0)==active&&PlayerPrefs.GetString("Brickora.ActiveLevelName.v1","")==activeName,"the daily figure leaves the path alone");
                g.PlayNextLevel();yield return null;yield return null;
                Expect(g.homeOpen&&g.level==campaign,$"Done goes home, back on level {campaign+1} (now {g.level+1})");
                // Once, at home after the first daily figure: a reminder?
                for(int f=0;f<4&&!g.ConfirmOpen;f++)yield return null;
                Expect(g.ConfirmOpen&&g.confirmTitle.text=="Daily reminder"&&!g.reminder&&g.ReminderAsked,"after the first daily figure the game asks once about a reminder");
                yield return Shot("reminder-ask",1f);
                g.CloseConfirm();g.confirmAction?.Invoke();yield return null;
                var notes=g.reminderPlan;
                Expect(g.reminder&&notes.Count==3&&notes[0].At==new DateTime(2027,3,15,18,0,0)&&notes[2].At==new DateTime(2027,3,17,18,0,0)&&notes[0].Text.Contains("2 days in a row"),$"yes plans three evening notes from tomorrow: {(notes.Count>0?notes[0].At+" "+notes[0].Title:"none")}");
                yield return Shot("home-daily-done",1.2f);
                Expect(CaptionOf(g.homeDaily)=="Done today","Home says the daily figure is done");
                // Tomorrow: a new figure; yesterday's copy and its save go.
                clockOverride=new DateTime(2027,3,15,9,0,0);yield return null;yield return null;
                Expect(g.levels[g.DailyIndex].Name!=daily.Name&&!g.DailyDone&&g.DailyStreak==1&&!PlayerPrefs.HasKey("Brickora.Collected.v1."+daily.Name),$"a new day brings a new figure: {g.levels[g.DailyIndex].Name}");
                Expect(CaptionOf(g.homeDaily)=="Make it 2 days"&&!g.ConfirmOpen,$"Home asks to keep the streak, and only once about the reminder: {CaptionOf(g.homeDaily)}");
                g.OpenDaily();g.CloseModelCard();Build(9999);yield return null;while(g.Celebrating)yield return null;
                Expect(g.DailyStreak==2&&g.DailyStars==2,$"two days in a row: streak {g.DailyStreak}");
                g.PlayNextLevel();yield return null;yield return null;yield return Shot("home-daily-streak",1.2f);
                Expect(CaptionOf(g.homeDaily)=="2-day streak","Home shows the streak");
                Expect(g.reminderPlan.Count==3&&g.reminderPlan[0].At==new DateTime(2027,3,16,18,0,0)&&g.reminderPlan[0].Title=="Keep your 2-day streak"&&!g.ConfirmOpen,"a day done moves the first note to tomorrow, with the streak");
                clockOverride=new DateTime(2027,3,17,9,0,0);yield return null;yield return null;
                Expect(g.DailyStreak==0&&g.DailyStars==2,"a missed day starts the streak again, stars stay");
                // A seventh day in a row: three stars more.
                clockOverride=new DateTime(2027,3,21,9,0,0);yield return null;
                int seventh=Core.DailyFigure.Day(clockOverride.Value);PlayerPrefs.SetInt(DailyKey+"Done",seventh-1);PlayerPrefs.SetInt(DailyKey+"Streak",6);
                int bonusBefore=g.DailyStars,starsBefore=g.Stars;yield return null;yield return null;
                Expect(CaptionOf(g.homeDaily)=="Make it 7 days",$"Home before a seventh day: {CaptionOf(g.homeDaily)}");
                g.OpenDaily();g.CloseModelCard();Build(9999);yield return null;while(g.Celebrating)yield return null;yield return null;
                Expect(g.DailyStreak==7&&g.DailyStars==bonusBefore+4&&g.Stars==starsBefore+4&&g.finishCaption.text=="+4 stars. 7 days in a row!"&&PlayerPrefs.GetInt(DailyKey+"Best",0)==7,$"seventh day: {g.finishCaption.text}, bonus {bonusBefore} -> {g.DailyStars}");
                yield return Shot("daily-seventh",2.4f);
                g.PlayNextLevel();yield return null;yield return null;
                g.ToggleReminder();Expect(!g.reminder&&g.reminderPlan.Count==0,"the switch in Settings turns the reminder off");
                g.ToggleReminder();Expect(g.reminder&&g.reminderPlan.Count==3&&g.reminderPlan[0].At==new DateTime(2027,3,22,18,0,0),"and back on");
                clockOverride=null;yield return null;
            }
            // Gold, Clear and Glitter open with stars; a clear stand holds a bird up.
            IEnumerator CheckSpecialInks()
            {
                int stars=g.Stars,daily=g.DailyStars;
                g.paletteOpen=true;yield return null;yield return null;
                UnityEngine.UIElements.Label Lock(Core.Ink ink){var s=g.freeSwatches.Find(x=>x.name=="Swatch "+ink);return s==null?null:UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(s,"Glyph");}
                var shut=Core.SpecialInks.Next(stars);
                Expect(shut!=null,$"a special colour is still locked with {stars} stars");
                if(shut!=null)
                {
                    var ink=shut.Value;int need=Core.SpecialInks.StarsFor(ink);
                    g.TapSwatch(ink);yield return null;yield return null;yield return Shot("free-build-palette-locked",.6f);
                    Expect(g.freeInk==Core.Ink.Azure&&g.paletteOpen&&Shown(Lock(ink))&&g.freePaletteNote.text==$"{ink} opens at {need} stars. You have {stars}.",$"a locked colour stays locked and says what it needs: {g.freePaletteNote.text}");
                    Expect(Core.SpecialInks.All.All(i=>Shown(Lock(i))==!g.InkOpen(i)),"only the colours still locked show a lock");
                    Expect(g.freePalette.worldBound.Contains(g.freePaletteNote.worldBound.center)&&g.freeSwatches.Count==17&&g.freeSwatches.All(s=>g.freePalette.worldBound.Contains(s.worldBound.center)),"seventeen swatches and the note fit in the palette");
                }
                var locked=Lock(Core.Ink.Glitter);
                // Plenty of stars: every special colour opens.
                PlayerPrefs.SetInt(DailyKey+"Stars",daily+150);g.starsDirty=true;yield return null;yield return null;
                Expect(g.InkOpen(Core.Ink.Gold)&&g.InkOpen(Core.Ink.Clear)&&g.InkOpen(Core.Ink.Glitter)&&locked!=null&&!Shown(locked)&&g.freePaletteNote.text=="Gold, Clear and Glitter are yours!","with 150 stars more, all three open");
                PlayerPrefs.DeleteKey("Brickora.Inks.v1.Told");
                Expect(g.InkNews()=="New colours in free build!"&&g.InkNews()==null,"the finish card tells once about colours just opened");
                yield return Shot("free-build-palette-open",.6f);
                // A gold, a glitter and a clear brick, and a bird held up by a stand.
                Expect(g.materials[Core.Ink.Clear].renderQueue>=3000&&g.materials[Core.Ink.Gold].GetFloat("_Metal")>.5f&&g.materials[Core.Ink.Glitter].GetFloat("_Sparkle")>.5f&&g.materials[Core.Ink.Red].renderQueue<3000,"gold is metal, glitter sparkles, clear is see-through");
                int made=0;SpatialPart part;
                foreach(var (key,ink,x,y,z) in new[]{("Square",Core.Ink.Gold,-500,0,-250),("Square",Core.Ink.Glitter,-300,0,-250),("Square",Core.Ink.Clear,-100,0,-250),("Stand",Core.Ink.Clear,-450,0,150),("Square",Core.Ink.Yellow,-400,288,200),("SlopeTwo",Core.Ink.Orange,-450,384,200),("TallStand",Core.Ink.Clear,-150,0,150),("Wide",Core.Ink.Gold,-100,576,150)})
                {
                    if(g.spatialBuild.TryPreviewPlace(key,ink,new SpatialPose(new SpatialPoint(x,y,z),0),140,out part)&&g.spatialBuild.Place(part)){made++;g.AfterSpatialEdit(VisualPart(part));}
                    else Debug.Log($"Capture: special part not placed: {key} {ink} at {x},{y},{z}");
                }
                yield return null;
                var up=g.spatialBuild.Parts.Where(p=>p.Pose.Position.Y>=288&&p.Ink!=Core.Ink.Clear).ToList();
                Expect(made>=6&&up.Count>=2,$"special bricks and stands go in, and bricks sit up in the air on the stands ({made} placed, {up.Count} up high)");
                g.paletteOpen=false;g.ResetView();g.FitSpatialView(g.spatialBuild.Parts);for(int f=0;f<4;f++)yield return null;yield return Shot("free-build-specials",2f);
                PlayerPrefs.SetInt(DailyKey+"Stars",daily);g.starsDirty=true;yield return null;
            }
            // Free build: every kind in every colour, nothing to finish, saved.
            // The lesson hand never covers its own words: first while it
            // carries a brick from the tray, then while it swipes.
            IEnumerator CheckLessonHand()
            {
                g.message="";yield return null;g.message="Drag a brick from the tray.";
                yield return HandClear("carries a brick");
                Build(1);yield return null;
                yield return HandClear("swipes");
                g.Undo();yield return null;
                Expect(g.BuildCount==0,"the lesson goes back to an empty island");
            }
            IEnumerator HandClear(string lesson)
            {
                float start=Time.unscaledTime,worst=0;int seen=0;bool shot=false;
                while(Time.unscaledTime-start<3.4f)
                {
                    yield return null;
                    if(!Shown(g.handCarry)||g.handCarry.resolvedStyle.opacity<.1f||!Shown(g.hudTip)||g.hudTip.resolvedStyle.opacity<.1f)continue;
                    seen++;var tip=g.hudTip.worldBound;
                    foreach(var child in g.handCarry.Children())
                    {
                        if(child.resolvedStyle.display!=UnityEngine.UIElements.DisplayStyle.Flex)continue;
                        var b=child.worldBound;float w=Mathf.Min(b.xMax,tip.xMax)-Mathf.Max(b.xMin,tip.xMin),h=Mathf.Min(b.yMax,tip.yMax)-Mathf.Max(b.yMin,tip.yMin);
                        if(w>0&&h>0)worst=Mathf.Max(worst,w*h);
                    }
                    float phase=Mathf.Repeat(Time.unscaledTime-g.handIdle-.8f,2.4f)/2.4f;
                    if(!shot&&phase>.38f&&phase<.5f){shot=true;yield return Shot("lesson-hand-"+lesson.Split(' ')[0],0);}
                }
                Expect(seen>20&&worst==0,$"the lesson hand {lesson} clear of the words ({seen} frames, overlap {worst:0} px²)");
            }
            // Tiny Tower with the round brick and the round plate swapped. The
            // red cone on top sits right, so a red mark would say nothing.
            IEnumerator CheckWrongBricks()
            {
                Expect(g.level==0&&g.BuildCount==0,"Tiny Tower starts empty");
                var order=new[]{(Core.Shape.Square,Core.Ink.Blue,0),(Core.Shape.RoundTwoPlate,Core.Ink.Yellow,96),(Core.Shape.RoundTwo,Core.Ink.White,128),(Core.Shape.ConeTwo,Core.Ink.Red,224)};
                var ids=new int[order.Length];
                for(int i=0;i<order.Length;i++)
                {
                    var (shape,ink,y)=order[i];var pose=new SpatialPose(new SpatialPoint(100,y,100),0);SpatialPart part;
                    bool ok=g.spatialBuild.Parts.Count==0?g.spatialPuzzle.Catalog.TryCreate(shape.ToString(),g.spatialBuild.NextId,ink,pose,out part)&&g.spatialBuild.Place(part):g.spatialBuild.TryPreviewPlace(shape.ToString(),ink,pose,0,out part)&&g.spatialBuild.Place(part);
                    if(!ok){Expect(false,"swapped tower: the "+shape+" goes in");yield break;}
                    ids[i]=part.Id;g.AfterSpatialEdit(VisualPart(part));g.ReactToBrick(part.Id);g.spatialActiveId=0;
                }
                yield return null;
                var wrong=g.wrongBricks.Select(b=>b.id).ToList();
                Expect(!g.completed&&wrong.Count==2&&wrong.Contains(ids[1])&&wrong.Contains(ids[2])&&!wrong.Contains(ids[3]),$"all bricks in, two swapped: the plate and the round brick are pointed out at once, the red cone is not ({string.Join(",",wrong)})");
                Expect(g.message=="All bricks are in, but the yellow round plate and the white round brick don't match the model. Move them.","the words name them: "+g.message);
                Material Mat(int id){var view=g.spatialViews.View(id);var r=view!=null?view.GetComponentInChildren<Renderer>():null;return r!=null?r.sharedMaterial:null;}
                bool lit=false,plain=false,steady=true;float t0=Time.unscaledTime;
                while(Time.unscaledTime-t0<.8f)
                {
                    yield return null;var m=Mat(ids[1]);
                    if(m==g.WrongMaterial(Core.Ink.Yellow))lit=true;else if(m==g.materials[Core.Ink.Yellow])plain=true;
                    if(Mat(ids[3])!=g.materials[Core.Ink.Red]||Mat(ids[0])!=g.materials[Core.Ink.Blue])steady=false;
                }
                Expect(lit&&plain&&steady,$"the wrong bricks blink in a light of their own (lit {lit}, plain {plain}); the red cone and the blue brick keep their colour ({steady})");
                var marks=g.wrongMarks.Where(Shown).ToList();bool beside=marks.Count==2;string where="";
                for(int i=0;i<2&&beside;i++)
                {
                    var part=g.SpatialPartById(wrong[i]);var box=SpatialBoundsOf(new[]{part});
                    var middle=g.HudPoint(g.buildCamera.WorldToScreenPoint(g.buildRoot.TransformPoint(box.center)));
                    var mark=UnityEngine.UIElements.VisualElementExtensions.WorldToLocal(g.buildHud,g.wrongMarks[i].worldBound.center);
                    bool right=mark.x>middle.x;
                    beside=g.WrongMarkSpot(part,out var east,out var west)&&Mathf.Abs(mark.y-(right?east:west).y)<2&&Mathf.Abs((right?east:west).y-middle.y)<12&&(right?mark.x-22>=east.x-4:mark.x+22<=west.x+4);
                    where+=$" {(right?"right":"left")} {mark.x:0},{mark.y:0} by {middle.x:0},{middle.y:0}";
                }
                bool apart=marks.Count==2&&!marks[0].worldBound.Overlaps(marks[1].worldBound);
                Expect(beside&&apart,$"a pin beside each wrong brick at its height, pointing at it, pins clear of each other ({marks.Count} pins:{where})");
                yield return Shot("wrong-bricks-all-in",.25f);
                g.ShowHint();yield return null;
                Expect(g.message=="The yellow round plate and the white round brick don't match the model. Move them."&&g.wrongBricks.Count==2&&g.hintsUsed==0,"the bulb names them again: "+g.message);
                yield return Shot("wrong-bricks-hint",.4f);
                g.Undo();yield return null;yield return null;
                Expect(g.wrongBricks.Count==0&&!g.wrongMarks.Any(Shown)&&Mat(ids[1])==g.materials[Core.Ink.Yellow]&&Mat(ids[2])==g.materials[Core.Ink.White],"an edit ends the marks and gives the bricks their colour back");
                g.Redo();yield return null;
                g.homeOpen=true;for(int f=0;f<4;f++)yield return null;
                Expect(g.homeInfo.text=="2 bricks to go",$"home counts the misplaced bricks as still to go: {g.homeInfo.text}");
                yield return Shot("home-wrong-bricks",1f);
                g.EnterBuild();g.RestartLevel();g.CloseModelCard();for(int f=0;f<3;f++)yield return null;
                Expect(g.BuildCount==0&&!g.homeOpen,"Tiny Tower starts over");
                g.message="Drag a brick from the tray.";
            }
            IEnumerator CheckFreeBuild()
            {
                int campaign=g.level,campaignBricks=g.BuildCount;g.OpenFreeBuild();yield return Shot("free-build-start",1.4f);
                Expect(g.Sandbox&&Shown(g.hudColour)&&!Shown(g.hudHint)&&!Shown(g.hudSteps)&&!g.ModelWindowActive,"free build: a colour button, no hint, steps or model");
                Expect(g.trayParts.Length==Core.FreeBuild.Shapes.Length&&g.trayParts.All(p=>p.Ink==Core.FreeBuild.InkFor(p.Shape,g.freeInk)),$"free build tray: {g.trayParts.Length} kinds in one colour, stands clear");
                var inks=new[]{Core.Ink.Red,Core.Ink.Yellow,Core.Ink.Azure,Core.Ink.Lime,Core.Ink.Orange,Core.Ink.Purple};int placed=0;
                for(int i=0;i<12;i++)
                {
                    var key=Core.FreeBuild.Shapes[i%4].ToString();var ink=inks[i%inks.Length];int x=(i%3)*200,y=(i/3)*96;
                    var pose=new SpatialPose(new SpatialPoint(x,y,50),0);SpatialPart part;
                    bool ok=g.spatialBuild.Parts.Count==0?g.spatialPuzzle.Catalog.TryCreate(key,g.spatialBuild.NextId,ink,pose,out part)&&g.spatialBuild.Place(part):g.spatialBuild.TryPreviewPlace(key,ink,pose,300,out part)&&g.spatialBuild.Place(part);
                    if(ok){placed++;g.AfterSpatialEdit(VisualPart(part));}
                }
                yield return null;
                Expect(placed>=8&&!g.completed&&g.BuildCount==placed,$"free build takes bricks and never finishes ({placed} placed)");
                g.paletteOpen=true;yield return Shot("free-build-palette",.8f);
                Expect(Shown(g.freePalette)&&g.freeSwatches.Count==Enum.GetValues(typeof(Core.Ink)).Length&&g.freeSwatches.All(s=>s.worldBound.width>20&&g.freePalette.worldBound.Contains(s.worldBound.center)),"the palette shows every colour inside its card");
                var before=g.freeInk;g.SetFreeInk(Core.Ink.Azure);yield return Shot("free-build-blue",1f);
                Expect(g.freeInk==Core.Ink.Azure&&!g.paletteOpen&&g.trayParts.All(p=>p.Ink==Core.FreeBuild.InkFor(p.Shape,Core.Ink.Azure))&&!g.thumbnails.Keys.Any(p=>p.Ink==before&&Core.FreeBuild.Shapes.Contains(p.Shape)),"a new colour fills the tray; the old colour's pictures go");
                Expect(PlayerPrefs.GetInt("Brickora.Free.v1.Ink",-1)==(int)Core.Ink.Azure,"the colour is kept");
                yield return CheckSpecialInks();
                // All bricks: one sheet with every kind; a tap takes one and closes it.
                Expect(Shown(g.hudAllBricksCell)&&g.hudTray.style.right.value.value>0&&g.hudFooter.worldBound.Contains(g.hudAllBricks.worldBound.center),"free build: an All bricks button at the end of the tray");
                g.OpenBrickMenu();for(int f=0;f<6;f++)yield return null;yield return Shot("free-build-all-bricks",1f);
                var cells=g.brickCells;var sheet=g.brickMenuCard.worldBound;
                var groups=g.brickMenuScroll.contentContainer.Children().Where(c=>c.name.StartsWith("Group ")).Select(c=>c.name.Substring(6)).ToList();
                Expect(string.Join(",",groups)=="Bricks,Plates,Tiles,Slopes,Round,Special","the sheet groups the bricks: "+string.Join(", ",groups));
                Expect(Shown(g.brickMenu)&&cells.Count==Core.FreeBuild.Shapes.Length&&cells.All(c=>c.button.worldBound.width>60&&c.image.image!=null),$"All bricks shows every kind ({cells.Count}) with its picture");
                int across=cells.Count(c=>Mathf.Abs(c.button.worldBound.y-cells[0].button.worldBound.y)<1);
                Expect(across>=4&&sheet.Contains(cells[across-1].button.worldBound.center)&&sheet.Contains(cells[0].button.worldBound.center),$"{across} bricks to a row, inside the sheet");
                var first=cells.Find(c=>c.shape==g.selected.Shape);
                Expect(first!=null&&g.brickMenuScroll.contentViewport.worldBound.Contains(first.button.worldBound.center),"the sheet opens at the brick in hand");
                // Down to the end, and take one of the last.
                var pick=cells[cells.Count-3];
                float content=g.brickMenuScroll.contentContainer.layout.height,view=g.brickMenuScroll.contentViewport.layout.height;
                g.brickMenuScroll.scrollOffset=new Vector2(0,Mathf.Max(0,content-view));for(int f=0;f<4;f++)yield return null;
                float scrolled=g.brickMenuScroll.scrollOffset.y;yield return Shot("free-build-all-bricks-end",.6f);
                Expect(content>view+40&&scrolled>40,$"the sheet scrolls ({content:0} high in a {view:0} window, at {scrolled:0})");
                g.PickBrick(pick.shape);for(int f=0;f<4;f++)yield return null;
                Expect(!g.brickMenuOpen&&!Shown(g.brickMenu)&&g.selected.Shape==pick.shape&&g.selected.Ink==g.freeInk&&g.trayPicked,$"a tap takes the {pick.label.text} and closes the sheet");
                Expect(g.hudParts.TryGetValue(g.selected,out var taken)&&g.hudTray.worldBound.Contains(taken.button.worldBound.center),"the tray turns to the brick taken");
                yield return Shot("free-build-picked",.8f);
                g.OpenBrickMenu();for(int f=0;f<6;f++)yield return null;
                Expect(Shown(g.brickMenu)&&Mathf.Abs(g.brickMenuScroll.scrollOffset.y-scrolled)<2,$"the sheet opens where it was left ({g.brickMenuScroll.scrollOffset.y:0} of {scrolled:0})");
                g.BackNavigation();yield return null;yield return null;
                Expect(!g.brickMenuOpen&&!Shown(g.brickMenu)&&!g.pauseOpen&&g.Sandbox,"Back closes the sheet, not the build");
                Expect(PlayerPrefs.GetString("Brickora.Free.v1.Shape","")==pick.shape.ToString(),"the brick taken is kept");
                g.OpenPause();yield return Shot("free-build-pause",.6f);g.ClosePause();
                int count=g.BuildCount;g.homeOpen=true;yield return null;yield return null;
                Expect(g.level==campaign&&!g.Special&&g.BuildCount==campaignBricks,$"Home from free build goes back to the path (level {g.level+1}, {g.BuildCount} of its {campaignBricks} bricks kept)");
                g.OpenFreeBuild();yield return Shot("free-build-again",1f);
                Expect(g.Sandbox&&g.BuildCount==count,$"free build is saved ({g.BuildCount} of {count} bricks back)");
                Expect(g.selected.Shape==pick.shape&&g.hudParts.TryGetValue(g.selected,out var again)&&g.hudTray.worldBound.Contains(again.button.worldBound.center),"free build comes back with the brick taken last, shown in the tray");
                g.homeOpen=true;yield return null;yield return null;
            }
            int PlaceAt(Core.Shape shape,Core.Ink ink,int x,int y,int z)
            {
                var key=shape.ToString();var pose=new SpatialPose(new SpatialPoint(x,y,z),0);SpatialPart part;
                bool ok=g.spatialBuild.Parts.Count==0?g.spatialPuzzle.Catalog.TryCreate(key,g.spatialBuild.NextId,ink,pose,out part)&&g.spatialBuild.Place(part):g.spatialBuild.TryPreviewPlace(key,ink,pose,300,out part)&&g.spatialBuild.Place(part);
                if(ok)g.AfterSpatialEdit(VisualPart(part));return ok?1:0;
            }
            // My builds: several free builds side by side, each with its own save.
            IEnumerator CheckBuilds()
            {
                int campaign=g.level;g.LoadBuilds();
                Expect(g.buildIds.Count==1&&g.buildIds[0]==0,$"the first free build is Build 1 ({string.Join(",",g.buildIds)})");
                int firstBricks=BricksIn(g.BuildSave(0));
                g.OpenBuilds();for(int f=0;f<8;f++)yield return null;yield return Shot("my-builds-one",1f);
                Expect(g.libraryOpen&&g.buildsMode&&Shown(g.buildsHud)&&!Shown(g.libraryHud)&&g.buildTiles.Count==1&&g.buildTiles[0].art.image!=null&&g.buildTiles[0].detail.text==$"{firstBricks} bricks",$"My builds lists Build 1 with its picture ({firstBricks} bricks)");
                // One build: no ad on the way in.
                var ads=new TestAds();Ads=ads;g.adPolicy=new Core.AdPolicy(Time.realtimeSinceStartupAsDouble);
                g.AskOpenBuild(0);yield return null;
                Expect(ads.Breaks==0&&g.Sandbox&&g.ShownName=="Build 1","the only build opens without an ad");
                Ads=null;g.OpenBuilds();for(int f=0;f<4;f++)yield return null;
                // A new build is named first; the number is offered.
                g.AskNewBuild();for(int f=0;f<6;f++)yield return null;
                Expect(g.NameOpen&&g.nameField.value=="Build 2"&&g.buildIds.Count==1&&g.nameField.panel!=null&&g.nameField.worldBound.height>40,$"New build asks for a name, Build 2 offered ({g.nameField.value})");
                yield return Shot("name-new-build",.6f);
                Expect(g.nameField.focusController?.focusedElement!=null,"the name is ready to type over");
                g.SubmitName();yield return null;yield return null;
                Expect(!g.NameOpen&&g.Sandbox&&!g.libraryOpen&&g.BuildCount==0&&g.buildIds.Count==2&&g.ShownName=="Build 2"&&g.hudName.text=="Build 2",$"a new build opens empty ({g.ShownName})");
                // The new kinds of brick go in.
                int second=g.buildId,placed=PlaceAt(Core.Shape.PlateHuge,Core.Ink.Green,0,0,0)+PlaceAt(Core.Shape.Eight,Core.Ink.Red,-250,32,0)+PlaceAt(Core.Shape.ArchSix,Core.Ink.Yellow,250,32,0)
                    +PlaceAt(Core.Shape.SlopeLong,Core.Ink.Blue,0,32,-200)+PlaceAt(Core.Shape.TileLong,Core.Ink.White,0,32,200);
                yield return null;int bricks=g.BuildCount;
                Expect(placed==5&&bricks==5,$"the new kinds build together: 6×8 plate, 1×8, 1×6 arch, 2×4 slope, 2×4 tile ({placed} of 5)");
                g.FitSpatialView(g.spatialBuild.Parts);yield return Shot("build-new-kinds",1.2f);
                g.OpenPause();yield return null;yield return null;
                Expect(g.pauseLevels.tooltip=="My builds"&&g.pauseInfo.text==$"Build 2: {bricks} bricks","in free build the pause menu leads to My builds");
                yield return Shot("build-pause",.5f);g.ClosePause();
                g.OpenBuilds();for(int f=0;f<10;f++)yield return null;yield return Shot("my-builds",1f);
                Expect(g.buildTiles.Count==2&&g.buildTiles[0].id==second&&g.buildTiles.All(t=>t.art.image!=null)&&g.buildTiles[0].detail.text==$"{bricks} bricks","both builds are listed, newest first, each with its picture");
                // Renaming: Cyrillic is kept, markup and emoji are not; Back cancels.
                g.AskRenameBuild(second);for(int f=0;f<4;f++)yield return null;
                g.nameField.value="Nope";g.BackNavigation();yield return null;
                Expect(!g.NameOpen&&BuildTitle(second)=="Build 2"&&g.libraryOpen,"Back closes the name, nothing renamed");
                g.AskRenameBuild(second);for(int f=0;f<4;f++)yield return null;
                g.nameField.value="  Красный  <i>замок \U0001F680";yield return null;yield return null;
                Expect(g.nameField.value=="  Красный  iзамок ","no emoji or markup brackets get into the field: "+g.nameField.value);
                g.nameField.value="  Красный  замок ";g.SubmitName();for(int f=0;f<6;f++)yield return null;
                var named=g.buildTiles.First(t=>t.id==second);
                Expect(BuildTitle(second)=="Красный замок"&&named.title.text=="Красный замок"&&named.title.style.unityFontDefinition.keyword!=UnityEngine.UIElements.StyleKeyword.Null,$"a build takes a name in any of its letters ({BuildTitle(second)})");
                g.RenameBuild(0,"Garden");Expect(BuildTitle(0)=="Garden","Build 1 renamed");
                g.RenameBuild(0,"   ");Expect(BuildTitle(0)=="Build 1","an empty name gives the number back");
                // A copy keeps every brick, and changing it leaves the first alone.
                g.CopyBuild(second);for(int f=0;f<10;f++)yield return null;
                int copy=g.buildIds[0];
                Expect(g.buildIds.Count==3&&copy!=second&&g.BuildSave(copy)==g.BuildSave(second)&&g.buildTiles.Count==3&&g.buildTiles.All(t=>t.art.image!=null)&&BuildTitle(copy)=="Красный замок copy",$"a copy keeps every brick and is named after its source ({BuildTitle(copy)})");
                yield return Shot("my-builds-copy",.6f);
                g.OpenBuild(copy);yield return null;yield return null;
                Expect(g.Sandbox&&g.BuildCount==bricks&&g.ShownName==BuildTitle(copy),"the copy opens with its bricks");
                PlaceAt(Core.Shape.One,Core.Ink.Orange,-150,32,350);yield return null;
                Expect(g.BuildCount==bricks+1&&BricksIn(g.BuildSave(copy))==bricks+1&&BricksIn(g.BuildSave(second))==bricks,"changing the copy leaves the original alone");
                // Deleting asks first; the open build gone, the list leads home.
                g.OpenBuilds();for(int f=0;f<4;f++)yield return null;
                g.AskDeleteBuild(copy);yield return Shot("delete-build",.6f);
                Expect(g.ConfirmOpen,"deleting a build asks first");
                g.CloseConfirm();g.confirmAction?.Invoke();for(int f=0;f<4;f++)yield return null;
                Expect(!g.buildIds.Contains(copy)&&!PlayerPrefs.HasKey(BuildSaveKey(copy))&&!PlayerPrefs.HasKey(BuildSaveKey(copy)+".last-good")&&g.buildTiles.Count==2&&g.level==campaign&&g.homeOpen&&g.libraryOpen&&g.buildsMode,$"a deleted build and its save are gone; the list stays, Back leads home ({g.buildIds.Count} builds, {g.buildTiles.Count} tiles, level {g.level}, home {g.homeOpen}, list {g.libraryOpen})");
                g.libraryOpen=false;yield return null;
                g.OpenBuild(0);yield return null;yield return null;
                Expect(g.Sandbox&&g.BuildCount==firstBricks&&g.ShownName=="Build 1",$"Build 1 is as it was ({g.BuildCount} bricks)");
                g.OpenBuild(second);yield return null;yield return null;
                Expect(g.BuildCount==bricks&&g.ShownName=="Красный замок"&&g.hudName.text=="Красный замок","each build opens with its own bricks and name");
                yield return Shot("build-named",.8f);
                // Two builds: the way into one may pass an ad break, kept apart.
                Ads=ads;g.adPolicy=new Core.AdPolicy(Time.realtimeSinceStartupAsDouble);
                g.OpenBuilds();yield return null;g.AskOpenBuild(0);yield return null;
                Expect(ads.Breaks==1&&g.Sandbox&&g.ShownName=="Build 1"&&!g.adOpen,$"with two builds, opening one may show an ad first (breaks {ads.Breaks})");
                g.OpenBuilds();yield return null;g.AskOpenBuild(second);yield return null;
                Expect(ads.Breaks==1&&g.ShownName=="Красный замок","not again right away");
                g.adPolicy=new Core.AdPolicy(Time.realtimeSinceStartupAsDouble);
                g.OpenBuilds();yield return null;g.AskNewBuild();for(int f=0;f<4;f++)yield return null;g.SubmitName();yield return null;
                Expect(ads.Breaks==2&&g.buildIds.Count==3&&g.Sandbox&&g.BuildCount==0,$"making a new build may show one too (breaks {ads.Breaks})");
                Ads=null;g.DeleteBuild(g.buildId);yield return null;
                g.OpenBuild(second);yield return null;yield return null;
                // Up to twenty builds.
                while(g.buildIds.Count<MaxBuilds){int before=g.buildIds.Count;g.NewBuild();if(g.buildIds.Count==before)break;}
                g.OpenBuilds();for(int f=0;f<6;f++)yield return null;
                int full=g.buildIds.Count;g.NewBuild();g.CopyBuild(second);
                Expect(full==MaxBuilds&&g.buildIds.Count==MaxBuilds&&!g.buildsNew.enabledSelf&&g.libraryOpen&&g.buildIds.Max()==MaxBuilds-1&&g.buildTiles.All(t=>t.detail.text=="No bricks yet"||t.id==0||t.id==second),$"no more than {MaxBuilds} builds, Build 1 to Build {g.buildIds.Max()+1}: a deleted number is used again");
                yield return Shot("my-builds-full",.6f);
                foreach(int id in g.buildIds.Where(i=>i!=0&&i!=second).ToList())g.DeleteBuild(id);
                for(int f=0;f<4;f++)yield return null;
                Expect(g.buildIds.Count==2,"the extra builds are deleted");
                // A player from before this list: the one free build becomes Build 1.
                g.libraryOpen=false;g.homeOpen=true;yield return null;yield return null;
                ForgetDaily(BuildName(second));PlayerPrefs.DeleteKey(BuildsKey);PlayerPrefs.DeleteKey(BuildsKey+".Next");PlayerPrefs.DeleteKey(BuildsKey+".Current");g.buildsLoaded=false;g.LoadBuilds();
                Expect(g.buildIds.Count==1&&g.buildIds[0]==0&&g.buildNext==1&&BricksIn(g.BuildSave(0))==firstBricks,"an earlier free build becomes Build 1 of the list");
                g.homeOpen=true;yield return null;yield return null;
            }
            sealed class TestStore:IBrickoraStore
            {
                public int Bought,Restored;public bool Ready=>true;public bool Busy=>false;public string Price=>"$1.99";
                public void BuyRemoveAds(Action<bool> done){Bought++;GrantAdsRemoved();done(true);}
                public void Restore(Action<bool> done){Restored++;done(AdsRemoved);}
            }
            // "Remove ads": behind a grown-up question; it stops breaks, not videos.
            IEnumerator CheckShop()
            {
                g.settingsOpen=true;yield return null;yield return null;
                Expect(!Shown(g.shopBox),"no shop without Google Play");
                var store=new TestStore();Store=store;yield return Shot("settings-shop",.8f);
                Expect(Shown(g.shopBox)&&Shown(g.shopBuy)&&CaptionOf(g.shopBuy)=="Remove ads for $1.99"&&g.shopBuy.enabledSelf,"the shop shows the price");
                g.AskGrownUp(g.BuyRemoveAds);yield return Shot("grown-up-question",.6f);
                Expect(Shown(g.gateOverlay)&&g.gateValues.Distinct().Count()==3&&g.gateValues.Contains(g.gateRight),"a grown-up question comes first, three different answers");
                g.PickGate(Array.FindIndex(g.gateValues,v=>v!=g.gateRight));
                Expect(store.Bought==0&&!AdsRemoved&&!Shown(g.gateOverlay),"a wrong answer buys nothing");
                g.AskGrownUp(g.BuyRemoveAds);g.PickGate(Array.IndexOf(g.gateValues,g.gateRight));
                Expect(store.Bought==1&&AdsRemoved,"the right answer opens the purchase");
                yield return Shot("settings-ads-off",.8f);
                Expect(!Shown(g.shopBuy)&&!Shown(g.shopRestore)&&g.shopNote.text.StartsWith("Ads are off"),"after buying, Settings says ads are off");
                g.LevelBreak(()=>{});Expect(g.Policy.AdsRemoved&&!g.Policy.MayShowBreak(Core.Worlds.Size*3,99999),"no break after the purchase");
                adsRemoved=-1;Expect(AdsRemoved,"the purchase is kept on the phone");
                PlayerPrefs.DeleteKey(AdsRemovedKey);adsRemoved=-1;Store=null;g.shopMessage=null;g.CloseSettings();
            }
            void Collect(int count)
            {
                for(int i=0;i<count;i++)PlayerPrefs.SetInt(g.CollectionKey(i),1);
                g.unlocked=Mathf.Max(g.unlocked,count);g.completedCache=-1;g.starsDirty=true;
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
            // -icon <folder>: the app icon, drawn with the game's own bricks and light.
            // A brick "B" (the logo's first letter) on the sky, plus the layers
            // Android's adaptive icon wants.
            IEnumerator Icon(string dir)
            {
                yield return null;yield return null;Directory.CreateDirectory(dir);
                if(g.worldPainted<0)g.PaintWorld(0);
                var stage=new GameObject("Icon stage");stage.layer=10;stage.transform.position=new Vector3(0,0,40);
                var rows=logoLetters[0].Split('|');var inks=new[]{Core.Ink.Red,Core.Ink.Orange,Core.Ink.Yellow,Core.Ink.Lime,Core.Ink.Azure,Core.Ink.Blue,Core.Ink.Purple};
                for(int r=0;r<rows.Length;r++)for(int c=0;c<rows[r].Length;c++)if(rows[r][c]=='#')
                {
                    var view=g.MakeBrick(new Core.Brick(new Core.Part(Core.Shape.One,inks[r]),0,0,0),stage.transform).transform;view.GetChild(0).localPosition=Vector3.zero;
                    view.localRotation=Quaternion.Euler(-90,0,0);view.localPosition=new Vector3(c-2f,(rows.Length-1)*.5f-r,0);
                }
                var cam=g.thumbnailCamera;var turn=Quaternion.Euler(14,-24,0);cam.transform.rotation=turn;cam.transform.position=stage.transform.position+new Vector3(-.2f,-.12f,0)-turn*Vector3.forward*30;cam.farClipPlane=80;
                float shadows=QualitySettings.shadowDistance;QualitySettings.shadowDistance=70;
                Texture2D Draw(int size,float frame)
                {
                    var rt=new RenderTexture(size,size,24,RenderTextureFormat.ARGB32){antiAliasing=8};rt.Create();
                    cam.orthographicSize=frame;cam.targetTexture=rt;cam.Render();cam.targetTexture=null;
                    var was=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);tex.ReadPixels(new Rect(0,0,size,size),0,0);tex.Apply();RenderTexture.active=was;rt.Release();
                    return tex;
                }
                Color32[] Sky(int size)
                {
                    var px=new Color32[size*size];Color top=new Color(.33f,.66f,.98f),low=new Color(.70f,.88f,1f);
                    for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                    {
                        float u=x/(float)size,v=y/(float)size;var c=Color.Lerp(low,top,Mathf.SmoothStep(0,1,v));
                        // Two soft clouds and a glow behind the letter.
                        float glow=Mathf.Exp(-((u-.5f)*(u-.5f)+(v-.52f)*(v-.52f))*7f)*.30f;
                        float cloud=Mathf.Max(Blob(u,v,.16f,.20f,.13f,.05f),Blob(u,v,.86f,.83f,.11f,.04f));
                        c=Color.Lerp(c,Color.white,Mathf.Clamp01(glow+cloud*.85f));px[y*size+x]=c;
                    }
                    return px;
                }
                float Blob(float u,float v,float cx,float cy,float rx,float ry){float a=Mathf.Pow((u-cx)/rx,2)+Mathf.Pow((v-cy)/ry,2);float b=Mathf.Pow((u-cx-rx*.45f)/(rx*.6f),2)+Mathf.Pow((v-cy-ry*.9f)/(ry*1.1f),2);return Mathf.Clamp01(1.4f-Mathf.Min(a,b)*1.4f);}
                Color32[] Shadow(Color32[] fg,int size)
                {
                    // The letter's alpha, blurred and dropped a little: it floats over the sky.
                    var a=new float[size*size];for(int i=0;i<a.Length;i++)a[i]=fg[i].a/255f;
                    int rad=Mathf.Max(2,size/48),drop=size/40;var t=new float[a.Length];
                    for(int pass=0;pass<3;pass++)
                    {
                        for(int y=0;y<size;y++){float sum=0;for(int x=-rad;x<size+rad;x++){if(x+rad<size)sum+=a[y*size+x+rad];if(x-rad-1>=0)sum-=a[y*size+x-rad-1];if(x>=0&&x<size)t[y*size+x]=sum/(2*rad+1);}}
                        for(int x=0;x<size;x++){float sum=0;for(int y=-rad;y<size+rad;y++){if(y+rad<size)sum+=t[(y+rad)*size+x];if(y-rad-1>=0)sum-=t[(y-rad-1)*size+x];if(y>=0&&y<size)a[y*size+x]=sum/(2*rad+1);}}
                    }
                    var o=new Color32[a.Length];for(int y=0;y<size;y++)for(int x=0;x<size;x++){int sy=Mathf.Min(size-1,y+drop);o[y*size+x]=new Color(.08f,.18f,.40f,a[sy*size+x]*.45f);}
                    return o;
                }
                Color32 Over(Color32 top,Color32 bottom){float a=top.a/255f;var c=Color.Lerp(bottom,top,a);c.a=Mathf.Max(bottom.a/255f,a+bottom.a/255f*(1-a));return c;}
                void Save(string name,Texture2D tex){File.WriteAllBytes(Path.Combine(dir,name),tex.EncodeToPNG());Debug.Log("ICON "+name+" "+tex.width);}
                Texture2D Compose(int size,float frame,bool sky)
                {
                    var fg=Draw(size,frame);var f=fg.GetPixels32();var sh=Shadow(f,size);var bg=sky?Sky(size):new Color32[size*size];
                    var o=new Color32[f.Length];for(int i=0;i<o.Length;i++)o[i]=Over(f[i],Over(sh[i],bg[i]));
                    fg.SetPixels32(o);fg.Apply();return fg;
                }
                // Full icons: the letter fills about two thirds. Adaptive layer:
                // smaller, inside the 66% circle every launcher mask keeps.
                Save("brickora-icon-1024.png",Compose(1024,5.3f,true));
                Save("brickora-store-512.png",Compose(512,5.3f,true));
                Save("brickora-adaptive-foreground.png",Compose(432,7.3f,false));
                var back=new Texture2D(432,432,TextureFormat.RGBA32,false);back.SetPixels32(Sky(432));back.Apply();Save("brickora-adaptive-background.png",back);
                QualitySettings.shadowDistance=shadows;stage.SetActive(false);Destroy(stage);
                Application.Quit();
            }
            IEnumerator Run()
            {
                string icon=Arg("-icon","");if(icon!=""){yield return Icon(icon);yield break;}
                string acts=Arg("-acts","");if(acts!=""){yield return null;yield return Acts(acts);yield break;}
                string focus=Arg("-scene","");if(focus!=""){yield return null;yield return Focus(focus);yield break;}
                if(Arg("-perf","")!=""){yield return new WaitForSecondsRealtime(1f);yield return CheckSmooth();Application.Quit();yield break;}
                yield return Shot("home-first-launch",2f);
                g.EnterBuild();yield return Shot("level-start");
                g.CloseModelCard();yield return Shot("build-empty",2.35f);
                yield return CheckLessonHand();
                yield return CheckWrongBricks();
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
                foreach(int world in new[]{1,2,3,4,5,10,11,12,13}){g.LoadLevel(Core.Worlds.Start(world)+2);g.EnterBuild();g.CloseModelCard();Build(g.TargetCount*2/3);yield return Shot("world-"+(world+1),1.3f);}
                yield return CheckScenes();
                int staged=Enumerable.Range(0,g.catalogCount).First(i=>{SpatialPuzzleStages(i,out int n);return n>2;});
                g.LoadLevel(staged);g.EnterBuild();yield return Shot("big-level-start");g.CloseModelCard();
                while(Time.unscaledTime-g.toastAt>.5f&&!g.completed)Build(1);
                yield return Shot("step-complete",.6f);Build(3);yield return Shot("big-level-build",1.2f);
                yield return CheckTray();
                yield return CheckAim();
                g.OpenLibrary(false);yield return Shot("levels",1.5f);CheckLevels();
                g.libraryScrollView.scrollOffset=new Vector2(0,900);yield return Shot("levels-scrolled",1.5f);g.libraryScrollView.scrollOffset=new Vector2(0,99999);yield return Shot("levels-end",1.5f);g.libraryOpen=false;
                g.homeOpen=true;yield return Shot("home-in-progress",1.5f);
                yield return CheckDaily();
                yield return CheckFreeBuild();
                yield return CheckBuilds();
                Expect(!g.feedback.Get(ParallelFeedback.FeedbackEnvelope.Cue.Snap,3).name.StartsWith("Brickora-")&&!g.feedback.Get(ParallelFeedback.FeedbackEnvelope.Cue.Complete).name.StartsWith("Brickora-"),"recorded sounds are in the build");
                yield return CheckMusic();
                g.settingsOpen=true;yield return Shot("settings");
                var qualityRow=g.qualityButtons[0].parent.layout;
                Expect(qualityRow.height>=47&&qualityRow.yMax<=g.qualityNote.layout.yMin+1,$"settings rows keep their height and scroll when the screen is short (row {qualityRow.height:0} high)");
                Expect(g.privacyButton!=null&&g.privacyButton.style.display.value==UnityEngine.UIElements.DisplayStyle.None,"no privacy button without ads");
                var consent=new TestAds();Ads=consent;yield return Shot("settings-privacy",.8f);
                Expect(g.privacyButton.style.display.value==UnityEngine.UIElements.DisplayStyle.Flex,"privacy options show where consent asks for them");
                g.ShowAdPrivacy();Expect(consent.Privacy==1,"privacy options open the consent form");Ads=null;g.CloseSettings();
                yield return CheckShop();
                g.helpOpen=true;yield return Shot("how-to-play");g.CloseHelp();
                // The biggest figure must stay smooth, also while it celebrates.
                int big=Enumerable.Range(0,g.catalogCount).OrderByDescending(i=>g.levels[i].PartCount).First();
                g.LoadLevel(big);g.EnterBuild();g.CloseModelCard();
                foreach(var p in g.spatialPuzzle.Target)if(!g.spatialBuild.TryPreviewPlace(p.Definition.Key,p.Ink,p.Pose,0,out var copy)||!g.spatialBuild.Place(copy)){Debug.LogError("Capture: big figure stopped at "+g.BuildCount);break;}
                var clock=System.Diagnostics.Stopwatch.StartNew();g.AfterSpatialEdit(VisualPart(g.spatialPuzzle.Target[0]));long edit=clock.ElapsedMilliseconds;
                var times=new System.Collections.Generic.List<long>();long last=edit;while(clock.ElapsedMilliseconds<4000){yield return null;times.Add(clock.ElapsedMilliseconds-last);last=clock.ElapsedMilliseconds;}
                Expect(g.completed,"biggest figure completes: "+g.levels[big].Name+", "+g.TargetCount+" bricks, last brick "+edit+" ms, slowest frames "+string.Join(" ",times.OrderByDescending(t=>t).Take(6))+" ms, median "+times.OrderBy(t=>t).ElementAt(times.Count/2)+" ms, first frames "+string.Join(" ",times.Take(12)));
                while(g.Celebrating)yield return null;yield return Shot("biggest-level-complete",2.4f);
                g.reducedMotion=true;g.LoadLevel(3);g.EnterBuild();g.CloseModelCard();Build(99);yield return null;yield return null;
                Expect(g.completed&&g.FinishCardActive&&g.pops.Count==0&&g.act==null,"reduced motion: result at once, nothing moves");
                yield return Shot("reduced-motion-complete",.1f);
                yield return CheckReview();
                Application.Quit();
            }
            // Stands in for Google Play: counts the cards, closes one when told.
            sealed class TestReview : IBrickoraReview
            {
                public int Asked;public Action Close;
                public void Ask(Action done){Asked++;Close=done;}
            }
            // The rating card: after the sixth good level, once the result
            // rests, then not again soon; no ad break straight after it.
            IEnumerator CheckReview()
            {
                var review=new TestReview();Review=review;var ads=new TestAds();Ads=ads;
                foreach(var key in new[]{ReviewAskedKey,ReviewLevelsKey,ReviewDayKey})PlayerPrefs.DeleteKey(key);
                for(int i=0;i<g.catalogCount;i++)PlayerPrefs.DeleteKey(g.CollectionKey(i));
                Collect(5);
                // Past the first world, where an ad break could come.
                int sixth=Core.Worlds.Start(1)+1;
                void BreakDue(){g.adPolicy=new Core.AdPolicy(Time.realtimeSinceStartupAsDouble-1000);for(int i=0;i<Core.AdPolicy.LevelsBetween;i++)g.adPolicy.LevelFinished();}
                IEnumerator Finish(){g.CloseModelCard();Build(99);yield return null;while(g.Celebrating)yield return null;}
                BreakDue();g.LoadLevel(sixth);g.EnterBuild();yield return Finish();
                Expect(g.CompletedCount==6&&g.EarnedStars==3&&g.reviewDue&&review.Asked==0,$"the sixth level done well: the rating card waits for the result to rest ({g.CompletedCount} done, {g.EarnedStars} stars)");
                yield return new WaitForSecondsRealtime(1.5f);
                Expect(review.Asked==1&&g.reviewOpen&&PlayerPrefs.GetInt(ReviewAskedKey,0)==1&&PlayerPrefs.GetInt(ReviewLevelsKey,0)==6,"then Google Play's card is asked for once, and that is saved");
                review.Close();Expect(!g.reviewOpen,"the card closes back to the result");
                g.PlayNextLevel();if(g.sceneOpen)g.SceneGo();
                Expect(g.level==sixth+1&&ads.Breaks==0,$"no full-screen ad straight after the rating card (level {g.level}, breaks {ads.Breaks})");
                BreakDue();yield return Finish();yield return new WaitForSecondsRealtime(1.5f);
                Expect(review.Asked==1&&!g.reviewDue,"the seventh level asks nothing");
                g.PlayNextLevel();if(g.sceneOpen)g.SceneGo();Expect(ads.Breaks==1,"and the ad break comes back on the result after");
                // The 25th level, a week on: moving on at once asks nothing; the next good level asks.
                PlayerPrefs.SetInt(ReviewDayKey,Core.DailyFigure.Day(Today)-8);Collect(24);
                g.LoadLevel(24);g.EnterBuild();yield return Finish();
                Expect(g.CompletedCount==25&&g.reviewDue,"the 25th level, a week later, may ask again");
                g.PlayNextLevel();if(g.sceneOpen)g.SceneGo();yield return new WaitForSecondsRealtime(1.5f);
                Expect(review.Asked==1&&!g.reviewDue,"moving on before the result rests asks nothing");
                yield return Finish();yield return new WaitForSecondsRealtime(1.5f);
                Expect(review.Asked==2&&PlayerPrefs.GetInt(ReviewAskedKey,0)==2&&PlayerPrefs.GetInt(ReviewLevelsKey,0)==26,$"the next good level asks the second time ({review.Asked} asked)");
                review.Close();Review=null;Ads=null;
            }
            void SpatialPuzzleStages(int i,out int count){count=Core.SpatialPuzzle.TryFromLegacy(g.levels[i],out var p)?p.Stages.Count:0;}
            static string Stats(System.Collections.Generic.List<double> t)
            {
                if(t.Count==0)return "no frames";var s=t.OrderBy(x=>x).ToList();
                return $"{t.Count} frames, median {s[s.Count/2]:0.0} ms, p90 {s[s.Count*9/10]:0.0} ms, max {s[s.Count-1]:0.0} ms, over 33 ms {t.Count(x=>x>33)}, over 50 ms {t.Count(x=>x>50)}, slowest {string.Join(" ",s.AsEnumerable().Reverse().Take(8).Select(x=>x.ToString("0")))}";
            }
            void ForgetPictures()
            {
                foreach(var t in g.modelThumbnails.Values){t.Release();Destroy(t);}g.modelThumbnails.Clear();g.pendingModelThumbnail=-1;
                foreach(var p in g.scenePictures.Values)if(p.image!=null){p.image.Release();Destroy(p.image);}g.scenePictures.Clear();g.pendingScenePicture=-1;
                foreach(var t in g.levelTiles)t.art.image=null;foreach(var c in g.sceneCards)c.art.image=null;
            }
            // -perf: what each picture costs, and how the level list scrolls
            // while none is drawn yet.
            IEnumerator CheckSmooth()
            {
                g.homeOpen=false;var clock=new System.Diagnostics.Stopwatch();
                var cost=new System.Collections.Generic.List<(double ms,int i)>();
                for(int i=0;i<g.catalogCount;i++){clock.Restart();g.CreateModelThumbnail(i);cost.Add((clock.Elapsed.TotalMilliseconds,i));if(i%6==5)yield return null;}
                double slowestPicture=cost.Max(c=>c.ms);
                Debug.Log($"PERF figure pictures: all {cost.Sum(c=>c.ms):0} ms, median {cost.Select(c=>c.ms).OrderBy(x=>x).ElementAt(cost.Count/2):0.0} ms, slowest "+string.Join(", ",cost.OrderByDescending(c=>c.ms).Take(6).Select(c=>$"{g.levels[c.i].Name} ({g.levels[c.i].PartCount}) {c.ms:0}")));
                ForgetPictures();yield return null;
                // A scene's picture at once (as opening it does), then piece by piece.
                var scenes=new System.Collections.Generic.List<string>();
                for(int w=0;w<Core.Worlds.Count(g.catalogCount);w++){g.ForgetFigures();clock.Restart();g.CreateScenePicture(w);scenes.Add($"{w+1}:{clock.Elapsed.TotalMilliseconds:0}");yield return null;}
                Debug.Log("PERF scene pictures at once, cold (ms): "+string.Join(" ",scenes));
                double slowestPiece=0;int pieces=0,largest=0;
                for(int w=0;w<Core.Worlds.Count(g.catalogCount);w++)
                {
                    g.ForgetFigures();
                    for(int i=Core.Worlds.Start(w);i<Core.Worlds.Start(w)+Core.Worlds.Length(w,g.catalogCount);i++)
                    {
                        var f=g.FigureOf(i);while(!f.Done){clock.Restart();g.StepFigure(f);slowestPiece=System.Math.Max(slowestPiece,clock.Elapsed.TotalMilliseconds);}
                        pieces+=f.pieces.Count;foreach(var p in f.pieces)largest=Mathf.Max(largest,p.mesh.vertexCount);
                    }
                    yield return null;
                }
                Debug.Log($"PERF figure pieces: {pieces} in 14 worlds, largest {largest} vertices, slowest piece {slowestPiece:0.0} ms");
                ForgetPictures();g.ForgetFigures();yield return null;
                var paint=new System.Collections.Generic.List<string>();
                for(int w=0;w<Core.Worlds.Count(g.catalogCount);w++){clock.Restart();g.PaintWorld(w);paint.Add($"{w+1}:{clock.Elapsed.TotalMilliseconds:0}");yield return null;}
                clock.Restart();g.PaintWorld(g.CurrentWorld);double back=clock.Elapsed.TotalMilliseconds;clock.Restart();g.PaintWorld(9);g.PaintWorld(g.CurrentWorld);double twice=clock.Elapsed.TotalMilliseconds;
                Debug.Log($"PERF world scenery new (ms): "+string.Join(" ",paint)+$"; back to the world played {back:0.0} ms, there and back again {twice:0.0} ms");
                var open=new System.Collections.Generic.List<string>();
                for(int w=0;w<Core.Worlds.Count(g.catalogCount);w++){g.CloseScene();g.ForgetFigures();clock.Restart();g.OpenScene(w);g.BuildScene(w);open.Add($"{w+1}:{clock.Elapsed.TotalMilliseconds:0}");yield return null;yield return null;}
                g.CloseScene();g.ForgetFigures();for(int i=0;i<200&&!g.StepWorldFigures(g.CurrentWorld,3f);i++)yield return null;
                g.sceneBuiltKey=-1;clock.Restart();g.OpenScene(g.CurrentWorld);g.BuildScene(g.CurrentWorld);double warm=clock.Elapsed.TotalMilliseconds;yield return null;g.CloseScene();
                Debug.Log("PERF opening scenes cold (ms): "+string.Join(" ",open)+$"; the world played, figures ready: {warm:0.0} ms");
                // The list: a quick fling and a slow drag down the whole of it, with no pictures yet.
                ForgetPictures();g.ForgetFigures();g.libraryDirty=true;clock.Restart();g.OpenLibrary(false);yield return null;double first=clock.Elapsed.TotalMilliseconds;yield return null;yield return null;
                // Opened again, and again after a level: the list is not made anew.
                g.libraryOpen=false;yield return null;yield return null;clock.Restart();g.OpenLibrary(false);yield return null;double again=clock.Elapsed.TotalMilliseconds;
                g.libraryOpen=false;yield return null;PlayerPrefs.SetInt(g.CollectionKey(g.unlocked),1);g.unlocked++;g.completedCache=-1;yield return null;
                clock.Restart();g.OpenLibrary(false);yield return null;double afterLevel=clock.Elapsed.TotalMilliseconds;yield return null;
                Debug.Log($"PERF level list: first open {first:0} ms, opened again {again:0} ms, after a level {afterLevel:0} ms");
                Expect(g.levelTiles.Count==g.catalogCount&&g.sceneCards.Count==Core.Worlds.Count(g.catalogCount)&&g.libraryCurrent!=null&&g.levelTiles.Select(t=>t.index).SequenceEqual(Enumerable.Range(0,g.catalogCount)),"the list made again in part still holds every level once, in order, with the one to play");
                ForgetPictures();g.libraryScrollTries=0;g.libraryScrollView.scrollOffset=Vector2.zero;yield return new WaitForSecondsRealtime(.5f);
                float end=g.libraryScrollView.verticalScroller.highValue;
                var frames=new System.Collections.Generic.List<double>();
                // What happened in each slow frame: pictures, pieces of scenes, garbage collections.
                var why=new System.Collections.Generic.List<string>();
                int Pieces()=>g.figures.Values.Sum(f=>f.pieces.Count);
                IEnumerator Swipe(float step)
                {
                    frames.Clear();why.Clear();double last=FrameStart.Clock.Elapsed.TotalMilliseconds;string before="";
                    for(float y=0;y<end;y+=step)
                    {
                        int pictures=g.modelThumbnails.Count,scenes=g.scenePictures.Count,pieces=Pieces(),gc=System.GC.CollectionCount(0);
                        g.libraryScrollView.scrollOffset=new Vector2(0,y);yield return null;double now=FrameStart.Clock.Elapsed.TotalMilliseconds;frames.Add(now-last);
                        // updates = the game's work this frame; the rest is drawing the frame before and waiting.
                        string work=$"pic {g.modelThumbnails.Count-pictures} scene {g.scenePictures.Count-scenes} pieces {Pieces()-pieces} gc {System.GC.CollectionCount(0)-gc}";
                        if(now-last>30)why.Add($"{now-last:0}ms(updates {now-FrameStart.At:0}, before {FrameStart.At-last:0}; {work}; frame before: {before})");
                        before=work;last=now;
                    }
                }
                int Drawn()=>g.levelTiles.Count(t=>t.art.image!=null)+g.sceneCards.Count(c=>c.art.image!=null);
                int InView(){var v=g.libraryScrollView.contentViewport.worldBound;return g.levelTiles.Count(t=>t.view.worldBound.Overlaps(v))+g.sceneCards.Count(c=>c.view.worldBound.Overlaps(v));}
                int DrawnInView(){var v=g.libraryScrollView.contentViewport.worldBound;return g.levelTiles.Count(t=>t.art.image!=null&&t.view.worldBound.Overlaps(v))+g.sceneCards.Count(c=>c.art.image!=null&&c.view.worldBound.Overlaps(v));}
                yield return Swipe(28);var fling=Stats(frames);int afterFling=Drawn();
                clock.Restart();while(DrawnInView()<InView()&&clock.ElapsedMilliseconds<5000)yield return null;double fill=clock.Elapsed.TotalMilliseconds;
                Debug.Log($"PERF list opens in {first:0} ms; a fling down it ({end:0} points, about 1700 points a second): "+fling+$", pictures drawn meanwhile {afterFling}; once it stops, the {InView()} in view are in after {fill:0} ms; slow frames "+string.Join(" ",why));
                ForgetPictures();g.ForgetFigures();g.libraryScrollView.scrollOffset=Vector2.zero;yield return new WaitForSecondsRealtime(.5f);
                yield return Swipe(9);
                Debug.Log("PERF a slow drag down the list, pictures drawn on the way (about 540 points a second): "+Stats(frames)+$", pictures drawn {Drawn()}; slow frames "+string.Join(" ",why));
                frames.Clear();g.libraryScrollView.scrollOffset=Vector2.zero;yield return null;
                yield return Swipe(9);
                Debug.Log("PERF the same drag over pictures already drawn: "+Stats(frames)+"; slow frames "+string.Join(" ",why));
                Expect(slowestPicture<40&&slowestPiece<40,$"no picture or piece of a scene takes a frame's worth (picture {slowestPicture:0.0} ms, piece {slowestPiece:0.0} ms)");
                // Big level: load, then the first frames.
                int big=Enumerable.Range(0,g.catalogCount).OrderByDescending(i=>g.levels[i].PartCount).First();g.libraryOpen=false;
                clock.Restart();g.LoadLevel(big);g.EnterBuild();double load=clock.Elapsed.TotalMilliseconds;frames.Clear();double before=clock.Elapsed.TotalMilliseconds;
                for(int i=0;i<30;i++){yield return null;double now=clock.Elapsed.TotalMilliseconds;frames.Add(now-before);before=now;}
                Debug.Log($"PERF loading {g.levels[big].Name}: {load:0} ms, then "+Stats(frames));
                g.CloseModelCard();
            }
            // Worlds are scenes: every figure has its place, built ones in colour.
            IEnumerator CheckScenes()
            {
                int worlds=Core.Worlds.Count(g.catalogCount);
                Expect(g.catalogCount==168&&worlds==14&&Enumerable.Range(0,worlds).All(w=>Core.Worlds.Length(w,g.catalogCount)==12),$"168 levels in 14 worlds of 12 (got {g.catalogCount})");
                var planned=Core.WorldPlan.Names.ToArray();int misplaced=Enumerable.Range(0,Mathf.Min(planned.Length,g.catalogCount)).Count(i=>g.levels[i].Name!=planned[i]);
                Expect(misplaced==0,$"every figure stands in its planned world ({misplaced} misplaced)");
                // Every fresh result passes the scene: the figure lands.
                g.CloseScene();int at=Core.Worlds.Start(1)+3;PlayerPrefs.DeleteKey(g.CollectionKey(at));
                for(int i=Core.Worlds.Start(1);i<at;i++)PlayerPrefs.SetInt(g.CollectionKey(i),1);g.unlocked=Mathf.Max(g.unlocked,at);
                g.LoadLevel(at);g.EnterBuild();g.CloseModelCard();Build(99);yield return null;while(g.Celebrating)yield return null;
                yield return Shot("finish-scene-button",1.2f);
                g.PlayNextLevel();Expect(g.sceneOpen&&g.sceneWorld==1&&g.sceneArrival==at,$"a new figure lands in its scene on the way to the next level (open {g.sceneOpen}, world {g.sceneWorld}, arrival {g.sceneArrival})");
                yield return Shot("scene-arrival",.25f);yield return Shot("scene-arrived",1.6f);
                Expect(g.sceneSpots.Count==12&&g.sceneSpots.Count(s=>s.built)==4,"four figures of Toy Room stand in colour, eight as shadows");
                g.SceneGo();Expect(!g.sceneOpen&&g.level==at+1,"Continue goes on to the next level");
                // So does the next one, and Continue may be tapped before it lands.
                for(int i=at+1;i<at+3;i++)PlayerPrefs.DeleteKey(g.CollectionKey(i));
                g.EnterBuild();g.CloseModelCard();Build(99);yield return null;while(g.Celebrating)yield return null;
                g.PlayNextLevel();Expect(g.sceneOpen&&g.sceneArrival==at+1&&CaptionOf(g.sceneGo)!=null,$"the next new figure lands too (open {g.sceneOpen}, arrival {g.sceneArrival})");yield return null;yield return null;
                Expect(CaptionOf(g.sceneGo)=="Continue"&&g.sceneSpots.Count(s=>s.built)==5,"five figures stand in colour, the button says Continue");
                g.SceneGo();Expect(!g.sceneOpen&&g.level==at+2,"Continue works while the figure still falls");
                // Watched from the result already: not shown twice.
                g.EnterBuild();g.CloseModelCard();Build(99);yield return null;while(g.Celebrating)yield return null;
                g.OpenScene(g.CurrentWorld,g.level);g.CloseScene();g.PlayNextLevel();Expect(!g.sceneOpen&&g.level==at+3,"a landing watched from the result is not shown again");
                // Back leaves the scene for the result; the way on stays open.
                PlayerPrefs.DeleteKey(g.CollectionKey(at));g.LoadLevel(at);g.EnterBuild();g.CloseModelCard();Build(99);yield return null;while(g.Celebrating)yield return null;
                g.PlayNextLevel();g.BackNavigation();Expect(!g.sceneOpen&&g.level==at&&g.completed,"Back returns to the result");
                g.PlayNextLevel();Expect(!g.sceneOpen&&g.level==at+1,"and Next level goes on");
                // An old figure built again goes straight on.
                g.LoadLevel(at);g.EnterBuild();g.CloseModelCard();Build(99);yield return null;while(g.Celebrating)yield return null;
                g.PlayNextLevel();Expect(!g.sceneOpen&&g.level==at+1,"a figure built again does not stop at the scene");
                // Every world's scene, with the time it takes to set up.
                var slow=new System.Collections.Generic.List<string>();
                for(int w=0;w<worlds;w++)
                {
                    var clock=System.Diagnostics.Stopwatch.StartNew();g.OpenScene(w);g.BuildScene(w);long ms=clock.ElapsedMilliseconds;
                    int renderers=g.sceneRoot.GetComponentsInChildren<MeshRenderer>().Length;
                    int pieces=0,largest=0;for(int i=Core.Worlds.Start(w);i<Core.Worlds.Start(w)+Core.Worlds.Length(w,g.catalogCount);i++){var f=g.FigureOf(i);pieces+=f.pieces.Count;foreach(var p in f.pieces)largest=Mathf.Max(largest,p.mesh.vertexCount);}
                    Expect(renderers==pieces+2&&largest<=PieceVertices+4000,$"{Core.Worlds.Name(w)}: figures in {pieces} pieces of one colour, the largest {largest} vertices ({renderers} renderers, built in {ms} ms)");
                    if(ms>1500)slow.Add(Core.Worlds.Name(w)+" "+ms+" ms");
                    yield return Shot("scene-"+(w+1),w==0?1.6f:.9f);
                    // No two figures overlap.
                    bool apart=true;for(int a=0;a<g.sceneSpots.Count;a++)for(int b=a+1;b<g.sceneSpots.Count;b++)
                    {
                        Rect Foot(SceneSpot s)=>new Rect(s.at.x+s.box.min.x,s.at.z+s.box.min.z,s.box.size.x,s.box.size.z);
                        if(Foot(g.sceneSpots[a]).Overlaps(Foot(g.sceneSpots[b])))apart=false;
                    }
                    Expect(apart,Core.Worlds.Name(w)+": figures stand apart");
                    g.CloseScene();
                }
                Expect(slow.Count==0,"scenes set up quickly: "+(slow.Count==0?"all under 1.5 s":string.Join(", ",slow)));
                g.OpenScene(0);Expect(g.sceneSpots.All(s=>s.built)&&g.SceneComplete(0),"Sunny Park is complete after its twelve figures");g.CloseScene();
                g.OpenLibrary(false);yield return Shot("levels-scenes",2.5f);
                // The list opens at the current level; its world's scene card
                // sits at the top of the panel, its picture drawn once in view.
                var card=g.sceneCards.FirstOrDefault(c=>c.world==Core.Worlds.Of(g.level));
                if(card!=null){g.libraryScrollTries=0;g.libraryScrollView.scrollOffset=new Vector2(0,Mathf.Max(0,UnityEngine.UIElements.VisualElementExtensions.WorldToLocal(g.libraryList,card.view.worldBound.center).y-220));}
                yield return Shot("levels-scene-card",1.6f);
                Expect(g.sceneCards.Count==worlds&&card!=null&&card.art.image!=null,$"every world panel has its scene card ({g.sceneCards.Count}), pictures drawn");
                g.libraryOpen=false;
            }
        }
    }
}
#endif
