#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Brickora.Editor
{
    // Builds the Windows screenshot tour. Run it in a copy of the project
    // (Tools/Build/Capture-Screens.ps1 does): it changes player settings.
    public static class CaptureBuild
    {
        public static void Run()
        {
            if(Environment.GetEnvironmentVariable("BRICKORA_CAPTURE_COPY")!="1")throw new BuildFailedException("Use Tools/Build/Capture-Screens.ps1.");
            PrototypeSetup.PrepareForBuild();
            PlayerSettings.companyName="BrickoraCapture";PlayerSettings.productName="BrickoraCapture";
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            // Strip unused code as the Android build does, so the tour runs
            // the same trimmed game code and engine libraries as a phone.
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone,ManagedStrippingLevel.High);
            // Draw shadows the way phones do: straight from the shadow map.
            foreach(var tier in new[]{UnityEngine.Rendering.GraphicsTier.Tier1,UnityEngine.Rendering.GraphicsTier.Tier2,UnityEngine.Rendering.GraphicsTier.Tier3})
            {
                var settings=UnityEditor.Rendering.EditorGraphicsSettings.GetTierSettings(NamedBuildTarget.Standalone,tier);settings.cascadedShadowMaps=false;
                UnityEditor.Rendering.EditorGraphicsSettings.SetTierSettings(NamedBuildTarget.Standalone,tier,settings);
            }
            Directory.CreateDirectory("CaptureOut");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{PrototypeSetup.ScenePath},locationPathName="CaptureOut/BrickoraCapture.exe",
                target=BuildTarget.StandaloneWindows64,extraScriptingDefines=new[]{"BRICKORA_CAPTURE"},options=BuildOptions.None});
            if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new BuildFailedException("Capture build failed.");
            Debug.Log("BRICKORA_CAPTURE_BUILD_OK");
        }
    }
}
#endif
