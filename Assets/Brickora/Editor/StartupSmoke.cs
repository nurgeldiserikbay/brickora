#if UNITY_EDITOR
using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Brickora.Editor
{
    // Entry point for a separate batch-mode editor process. SessionState carries
    // results across the normal domain reload when entering/exiting Play Mode.
    [InitializeOnLoad]
    public static class StartupSmoke
    {
        const string Prefix="Brickora.StartupSmoke.";
        static bool Active=>SessionState.GetBool(Prefix+"active",false);
        static int firstFrame=-1;
        static double started;
        static StartupSmoke(){if(Active)Attach();}
        static void Attach()
        {
            Application.logMessageReceived-=OnLog;
            EditorApplication.playModeStateChanged-=OnPlayState;
            EditorApplication.update-=Tick;
            Application.logMessageReceived+=OnLog;
            EditorApplication.playModeStateChanged+=OnPlayState;
            EditorApplication.update+=Tick;
        }
        public static void Run()
        {
            if(!Application.isBatchMode||EditorApplication.isPlayingOrWillChangePlaymode||Active)
                throw new BuildFailedException("Run startup smoke in a separate batch-mode editor process without -quit.");
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                throw new BuildFailedException("Startup smoke requires a graphics device; do not pass -nographics.");
            if(Environment.GetEnvironmentVariable("BRICKORA_SMOKE_ISOLATED")!="1")
                throw new BuildFailedException("Use a disposable checkout and isolated test account; set BRICKORA_SMOKE_ISOLATED=1 explicitly.");
            PrototypeSetup.PrepareForBuild();
            ProjectVerification.ValidatePreparedProject();
            SessionState.SetString(Prefix+"company",PlayerSettings.companyName);
            SessionState.SetString(Prefix+"product",PlayerSettings.productName);
            SessionState.SetBool(Prefix+"reload",EditorSettings.enterPlayModeOptionsEnabled);
            SessionState.SetString(Prefix+"deadline",DateTime.UtcNow.AddMinutes(3).Ticks.ToString(CultureInfo.InvariantCulture));
            SessionState.SetInt(Prefix+"errors",0);
            SessionState.SetBool(Prefix+"passed",false);
            SessionState.SetBool(Prefix+"spatialChecked",false);
            SessionState.SetBool(Prefix+"active",true);
            Attach();
            // Separate test identity; never clear the production PlayerPrefs store.
            PlayerSettings.companyName="BrickoraSmoke";
            PlayerSettings.productName="Startup-"+Guid.NewGuid().ToString("N");
            EditorSettings.enterPlayModeOptionsEnabled=false;
            AssetDatabase.SaveAssets();
            EditorApplication.EnterPlaymode();
        }
        static void OnLog(string condition,string stackTrace,LogType type)
        {
            if(Active&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))
                SessionState.SetInt(Prefix+"errors",SessionState.GetInt(Prefix+"errors",0)+1);
        }
        static void OnPlayState(PlayModeStateChange state)
        {
            if(!Active)return;
            if(state==PlayModeStateChange.EnteredPlayMode){firstFrame=Time.frameCount;started=EditorApplication.timeSinceStartup;}
            if(state==PlayModeStateChange.EnteredEditMode)Complete();
        }
        static void Tick()
        {
            if(!Active)return;
            if(long.TryParse(SessionState.GetString(Prefix+"deadline","0"),out long deadline)&&DateTime.UtcNow.Ticks>deadline){
                Fail("Startup smoke timed out.");
                if(!EditorApplication.isPlayingOrWillChangePlaymode)Complete();
                return;
            }
            if(!EditorApplication.isPlaying||firstFrame<0)return;
            if(SessionState.GetInt(Prefix+"errors",0)>0){Fail("Runtime reported an error, exception or assertion.");return;}
            if(Time.frameCount-firstFrame<30||EditorApplication.timeSinceStartup-started<2)return;
            try{
                var scene=SceneManager.GetActiveScene();
                var roots=scene.GetRootGameObjects();
                var games=roots.SelectMany(r=>r.GetComponentsInChildren<BrickoraGame>(true)).ToArray();
                var cameras=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).ToArray();
                var listeners=roots.SelectMany(r=>r.GetComponentsInChildren<AudioListener>(true)).Count(l=>l.isActiveAndEnabled);
                var sources=roots.SelectMany(r=>r.GetComponentsInChildren<AudioSource>(true)).ToArray();
                if(games.Length!=1||!games[0].isActiveAndEnabled)throw new Exception("Expected one active game controller.");
                if(!cameras.Any(c=>(c.cullingMask&(1<<8))!=0)||!cameras.Any(c=>(c.cullingMask&(1<<9))!=0))
                    throw new Exception("Reference or build camera missing.");
                if(listeners!=1||sources.Length==0)throw new Exception("Audio scene not initialized.");
                if(!roots.Any(r=>r.name=="Reference model")||!roots.Any(r=>r.name=="Player model"))
                    throw new Exception("Model roots not initialized.");
                if(!SessionState.GetBool(Prefix+"spatialChecked",false))
                {
                    games[0].ValidateSpatialPlayModeSmoke();
                    SessionState.SetBool(Prefix+"spatialChecked",true);
                    // Give runtime callbacks and deferred destruction another
                    // 30 frames to report failures after switching levels.
                    firstFrame=Time.frameCount;started=EditorApplication.timeSinceStartup;
                    return;
                }
                games[0].ValidateSpatialHudSmoke();
                SessionState.SetBool(Prefix+"passed",true);
                firstFrame=-1;
                EditorApplication.ExitPlaymode();
            }catch(Exception e){Fail(e.Message);}
        }
        static void Fail(string reason)
        {
            SessionState.SetBool(Prefix+"passed",false);
            firstFrame=-1;
            Debug.LogError("BRICKORA_STARTUP_SMOKE_FAILURE "+reason);
            if(EditorApplication.isPlayingOrWillChangePlaymode)EditorApplication.ExitPlaymode();
        }
        static void Complete()
        {
            if(!Active)return;
            bool success=SessionState.GetBool(Prefix+"passed",false)&&SessionState.GetInt(Prefix+"errors",0)==0;
            SessionState.SetBool(Prefix+"active",false);
            Application.logMessageReceived-=OnLog;
            EditorApplication.playModeStateChanged-=OnPlayState;
            EditorApplication.update-=Tick;
            PlayerSettings.companyName=SessionState.GetString(Prefix+"company","The Light Come");
            PlayerSettings.productName=SessionState.GetString(Prefix+"product","Brickora");
            EditorSettings.enterPlayModeOptionsEnabled=SessionState.GetBool(Prefix+"reload",false);
            AssetDatabase.SaveAssets();
            if(success)Debug.Log("BRICKORA_STARTUP_SMOKE_PASSED (60+ frames; scene/audio initialization; spatial runtime smoke; no captured errors)");
            EditorApplication.Exit(success?0:1);
        }
    }
}
#endif
