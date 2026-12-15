#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Brickora.Editor
{
    public static class AndroidBuild
    {
        [MenuItem("Brickora/Build Android development APK")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new BuildFailedException("Stop Play Mode before building.");
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support, SDK, NDK and OpenJDK in Unity Hub.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
                throw new BuildFailedException("Switch to Android in Build Profiles or pass -buildTarget Android in batch mode.");
            if(!Application.isBatchMode&&!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            PrototypeSetup.PrepareForBuild();
            ProjectVerification.ValidatePreparedProject();
            string path=Environment.GetEnvironmentVariable("BRICKORA_APK_PATH");
            if(string.IsNullOrWhiteSpace(path))path="Builds/Android/Brickora-development.apk";
            if(!path.EndsWith(".apk",StringComparison.OrdinalIgnoreCase))throw new BuildFailedException("Output must have an .apk extension.");
            path=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(path));
            EditorUserBuildSettings.buildAppBundle=false;
            PlayerSettings.Android.useCustomKeystore=false;
            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{PrototypeSetup.ScenePath},locationPathName=path,target=BuildTarget.Android,options=BuildOptions.Development
            });
            if(report.summary.result!=BuildResult.Succeeded||!File.Exists(path))
                throw new BuildFailedException("Android build failed: "+report.summary.result+", errors: "+report.summary.totalErrors);
            Debug.Log("BRICKORA_APK_READY "+path+" ("+report.summary.totalSize+" bytes)");
        }
    }
}
#endif
