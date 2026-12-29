#if UNITY_EDITOR
using System;
using System.IO;
using System.Globalization;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Brickora.Editor
{
    public static class AndroidBuild
    {
        [MenuItem("Brickora/Build Android development APK")]
        public static void Build()=>BuildInternal(false);

        // Intentionally not exposed as a one-click menu: release signing and version
        // must be supplied explicitly by the local release operator.
        public static void BuildRelease()=>BuildInternal(true);

        static string Required(string name)
        {
            string value=Environment.GetEnvironmentVariable(name);
            if(string.IsNullOrWhiteSpace(value))throw new BuildFailedException("Missing release environment variable: "+name);
            return value;
        }
        static void BuildInternal(bool release)
        {
#if BRICKORA_ADMOB_TEST
            throw new BuildFailedException("AdMob test checkout: use the isolated AdMob sandbox build, not the game build.");
#endif
            if(EditorApplication.isPlaying)throw new BuildFailedException("Stop Play Mode before building.");
            // The consolidated project now uses Unity 6.6. Keep release builds
            // on the reviewed editor baseline, with an explicit API 36 target.
            // The actual AAB must still pass the external artifact checks.
            if(release){
                if(Application.unityVersion!="6000.6.8f1"||!Enum.IsDefined(typeof(AndroidSdkVersions),36))
                    throw new BuildFailedException("Release requires the reviewed Unity 6000.6.8f1 baseline with Android API 36 support. Review this guard when upgrading Unity.");
            }
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support, SDK, NDK and OpenJDK in Unity Hub.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
                throw new BuildFailedException("Switch to Android in Build Profiles or pass -buildTarget Android in batch mode.");
            if(!Application.isBatchMode&&!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            PrototypeSetup.PrepareForBuild();
            ProjectVerification.ValidatePreparedProject();
            AndroidBranding.Configure(release);
            AndroidBranding.ConfigureNotifications();
            // Release builds refuse Google's sample ad IDs.
            AdMobSetup.Apply(release);
            string extension=release?".aab":".apk";
            string path=Environment.GetEnvironmentVariable(release?"BRICKORA_AAB_PATH":"BRICKORA_APK_PATH");
            if(string.IsNullOrWhiteSpace(path))path=release?"Builds/Android/Brickora-release.aab":"Builds/Android/Brickora-development.apk";
            if(!path.EndsWith(extension,StringComparison.OrdinalIgnoreCase))throw new BuildFailedException("Output must have an "+extension+" extension.");
            path=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(path));
            string keystore=null,alias=null,storePassword=null,keyPassword=null,version=null;
            int versionCode=0;
            if(release){
                keystore=Path.GetFullPath(Required("BRICKORA_KEYSTORE"));
                if(!File.Exists(keystore))throw new BuildFailedException("Release keystore not found.");
                alias=Required("BRICKORA_KEY_ALIAS");
                storePassword=Required("BRICKORA_KEYSTORE_PASSWORD");keyPassword=Required("BRICKORA_KEY_PASSWORD");
                version=Required("BRICKORA_VERSION_NAME");
                if(!System.Text.RegularExpressions.Regex.IsMatch(version,@"^[0-9]+\.[0-9]+\.[0-9]+$"))
                    throw new BuildFailedException("Version name must use MAJOR.MINOR.PATCH.");
                if(!int.TryParse(Required("BRICKORA_VERSION_CODE"),NumberStyles.None,CultureInfo.InvariantCulture,out versionCode)||versionCode<1||versionCode>2100000000)
                    throw new BuildFailedException("Version code must be 1..2100000000 and increase for each upload.");
            }
            bool previousBundle=EditorUserBuildSettings.buildAppBundle,previousCustom=PlayerSettings.Android.useCustomKeystore;
            string previousStore=PlayerSettings.Android.keystoreName,previousAlias=PlayerSettings.Android.keyaliasName;
            string previousStorePass=PlayerSettings.Android.keystorePass,previousKeyPass=PlayerSettings.Android.keyaliasPass;
            string previousVersion=PlayerSettings.bundleVersion;int previousCode=PlayerSettings.Android.bundleVersionCode;
#if UNITY_ANDROID
            var previousSymbols=UnityEditor.Android.UserBuildSettings.DebugSymbols.level;var previousFormat=UnityEditor.Android.UserBuildSettings.DebugSymbols.format;
#endif
            try{
                EditorUserBuildSettings.buildAppBundle=release;
                PlayerSettings.Android.useCustomKeystore=release;
                if(release){
                    PlayerSettings.Android.keystoreName=keystore;PlayerSettings.Android.keyaliasName=alias;
                    PlayerSettings.Android.keystorePass=storePassword;PlayerSettings.Android.keyaliasPass=keyPassword;
                    PlayerSettings.bundleVersion=version;PlayerSettings.Android.bundleVersionCode=versionCode;
                }
                PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
                PlayerSettings.Android.targetSdkVersion=release?(AndroidSdkVersions)36:AndroidSdkVersions.AndroidApiLevelAuto;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
                // Every architecture Unity 6.6 still builds: 32-bit ARM too, for
                // tablets that run a 32-bit Android on a 64-bit chip (Galaxy Tab A
                // 10.1 2019). Play hands each device only its own part, so downloads
                // do not grow. (x86-64 is gone from Unity 6.6; Intel Chromebooks
                // run the ARM build through their own translation.)
                PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64|AndroidArchitecture.ARMv7;
                // Size: keep only reachable code of the engine and the .NET
                // libraries (Assets/Brickora/link.xml keeps the game and the
                // ad, purchase and notification plugins whole), share generic
                // code, and let the release link with whole-program optimisation.
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android,ManagedStrippingLevel.High);
                PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android,Il2CppCodeGeneration.OptimizeSize);
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android,release?Il2CppCompilerConfiguration.Master:Il2CppCompilerConfiguration.Release);
#if UNITY_ANDROID
                // Function names for native crash reports travel inside the AAB;
                // Google Play keeps them and never sends them to phones.
                if(release){
                    UnityEditor.Android.UserBuildSettings.DebugSymbols.level=Unity.Android.Types.DebugSymbolLevel.SymbolTable;
                    UnityEditor.Android.UserBuildSettings.DebugSymbols.format=Unity.Android.Types.DebugSymbolFormat.IncludeInBundle;
                }
#endif
                if(File.Exists(path))File.Delete(path);
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=new[]{PrototypeSetup.ScenePath},locationPathName=path,target=BuildTarget.Android,
                    options=release?BuildOptions.None:BuildOptions.Development
                });
                if(report.summary.result!=BuildResult.Succeeded||!File.Exists(path))
                    throw new BuildFailedException("Android build failed: "+report.summary.result+", errors: "+report.summary.totalErrors);
                Debug.Log((release?"BRICKORA_AAB_READY ":"BRICKORA_APK_READY ")+path+" ("+report.summary.totalSize+" bytes)");
            }finally{
                // Keep signing material out of the persistent project configuration.
                PlayerSettings.Android.keystorePass=previousStorePass;PlayerSettings.Android.keyaliasPass=previousKeyPass;
                PlayerSettings.Android.keystoreName=previousStore;PlayerSettings.Android.keyaliasName=previousAlias;
                PlayerSettings.Android.useCustomKeystore=previousCustom;
                PlayerSettings.bundleVersion=previousVersion;PlayerSettings.Android.bundleVersionCode=previousCode;
                EditorUserBuildSettings.buildAppBundle=previousBundle;
#if UNITY_ANDROID
                UnityEditor.Android.UserBuildSettings.DebugSymbols.level=previousSymbols;UnityEditor.Android.UserBuildSettings.DebugSymbols.format=previousFormat;
#endif
            }
        }
    }
}
#endif
