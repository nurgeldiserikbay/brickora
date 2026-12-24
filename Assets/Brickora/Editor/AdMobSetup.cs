#if UNITY_EDITOR
using System;
using System.Reflection;
using Brickora.Monetization;
using UnityEditor;
using UnityEditor.Build;

namespace Brickora.Editor
{
    // Keeps the Google Mobile Ads plugin settings in step with AdMobIds, so
    // the IDs live in one file. Runs before every Android build.
    public static class AdMobSetup
    {
        public const string SettingsPath="Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";

        public static void Apply(bool release)
        {
            if(release&&AdMobIds.UsesSamples)
                throw new BuildFailedException("AdMob still uses Google's sample IDs, which only show test ads. Put the app ID and both ad unit IDs from your AdMob account in Assets/Brickora/Monetization/AdMobIds.cs.");
            var settings=AssetDatabase.LoadMainAssetAtPath(SettingsPath)??CreateSettings();
            var serialized=new SerializedObject(settings);
            var id=serialized.FindProperty("adMobAndroidAppId");
            if(id==null||id.propertyType!=SerializedPropertyType.String)
                throw new BuildFailedException("Unexpected Google Mobile Ads settings layout. Check the plugin version in Packages/manifest.json.");
            if(id.stringValue==AdMobIds.AndroidAppId)return;
            id.stringValue=AdMobIds.AndroidAppId;serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();
        }

        // The plugin's settings class is internal; it creates the asset itself.
        static UnityEngine.Object CreateSettings()
        {
            var type=Type.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings, GoogleMobileAds.Editor",false);
            var load=type?.GetMethod("LoadInstance",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            if(load==null)throw new BuildFailedException("Google Mobile Ads plugin not found. Let Unity install com.google.ads.mobile from Packages/manifest.json.");
            return (UnityEngine.Object)load.Invoke(null,null);
        }
    }
}
#endif
