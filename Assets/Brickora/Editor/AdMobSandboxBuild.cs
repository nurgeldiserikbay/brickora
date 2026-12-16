#if UNITY_EDITOR && UNITY_ANDROID && BRICKORA_ADMOB_TEST
using System;
using System.IO;
using Brickora.Monetization;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Brickora.Editor
{
    public static class AdMobSandboxBuild
    {
        const string SettingsPath="Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        const string SampleAppId="ca-app-pub-3940256099942544~3347511713";
        const string ScenePath="Assets/Brickora/GeneratedAdMobSandbox/Sandbox.unity";

        [MenuItem("Brickora/Developer/Build isolated AdMob test APK")]
        public static void Build()
        {
            if(EditorApplication.isPlaying||EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
                throw new BuildFailedException("Stop Play Mode and select Android.");
            if(Application.unityVersion!="6000.6.8f1"||!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
                throw new BuildFailedException("Use the pinned editor with Android Build Support.");
            var settings=AssetDatabase.LoadMainAssetAtPath(SettingsPath);
            if(settings==null)throw new BuildFailedException("Import the official Google Mobile Ads Unity plugin in a disposable checkout and configure its sample Android app ID.");
            var id=new SerializedObject(settings).FindProperty("adMobAndroidAppId");
            if(id==null||id.propertyType!=SerializedPropertyType.String||id.stringValue!=SampleAppId)
                throw new BuildFailedException("Only Google's sample Android app ID is allowed for this sandbox.");
            if(Application.isBatchMode){
                if(Environment.GetEnvironmentVariable("BRICKORA_ADMOB_SANDBOX")!="1")
                    throw new BuildFailedException("Set BRICKORA_ADMOB_SANDBOX=1 only in a disposable checkout.");
            }else{
                if(!EditorUtility.DisplayDialog("Isolated ad test","Use only a disposable checkout and adult-owned test device. This creates a separate test application, not a release.","Build test APK","Cancel"))return;
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            }

            var target=NamedBuildTarget.Android;
            string oldId=PlayerSettings.GetApplicationIdentifier(target),oldName=PlayerSettings.productName;
            bool oldBundle=EditorUserBuildSettings.buildAppBundle,oldSigning=PlayerSettings.Android.useCustomKeystore;
            var oldBackend=PlayerSettings.GetScriptingBackend(target);
            var oldArchitectures=PlayerSettings.Android.targetArchitectures;
            string previousScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            string output=Path.GetFullPath("Builds/AdMobSandbox/Brickora-admob-test.apk");
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                AssetDatabase.Refresh();
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var camera=new GameObject("Sandbox camera").AddComponent<Camera>();
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.20f,.24f);
                new GameObject("AdMob sandbox").AddComponent<AdMobSandboxPanel>();
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new BuildFailedException("Unable to save sandbox scene.");
                PlayerSettings.SetApplicationIdentifier(target,AdMobTestProbe.SandboxPackage);
                PlayerSettings.productName="Brickora Ad Test";
                PlayerSettings.Android.useCustomKeystore=false;
                EditorUserBuildSettings.buildAppBundle=false;
                PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                if(File.Exists(output))File.Delete(output);
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=new[]{ScenePath},locationPathName=output,target=BuildTarget.Android,options=BuildOptions.Development
                });
                if(report.summary.result!=BuildResult.Succeeded||!File.Exists(output))
                    throw new BuildFailedException("Ad sandbox build failed: "+report.summary.result);
                Debug.Log("BRICKORA_ADMOB_TEST_APK_READY "+output);
            }finally{
                PlayerSettings.SetApplicationIdentifier(target,oldId);PlayerSettings.productName=oldName;
                PlayerSettings.Android.useCustomKeystore=oldSigning;EditorUserBuildSettings.buildAppBundle=oldBundle;
                PlayerSettings.SetScriptingBackend(target,oldBackend);PlayerSettings.Android.targetArchitectures=oldArchitectures;
                if(!string.IsNullOrEmpty(previousScene)&&File.Exists(previousScene))EditorSceneManager.OpenScene(previousScene);
            }
        }
    }
}
#endif
