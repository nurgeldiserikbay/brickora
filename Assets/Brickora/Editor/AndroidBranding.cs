#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif

namespace Brickora.Editor
{
    // Consume the approved S2 PNG exports; no new artwork or runtime textures.
    public static class AndroidBranding
    {
        const string ExportFolder="Builds/Branding";
        const string AssetFolder="Assets/Brickora/GeneratedLauncher";
        const string StoreFile="brickora-store-512.png";
        const string ForegroundFile="brickora-adaptive-foreground.png";
        const string BackgroundFile="brickora-adaptive-background.png";

        [MenuItem("Brickora/Apply Android launcher branding")]
        public static void Apply()=>Configure(true);

        internal static void Configure(bool required)
        {
#if UNITY_ANDROID
            if(!File.Exists(Path.Combine(ExportFolder,StoreFile))||!File.Exists(Path.Combine(ExportFolder,ForegroundFile))){
                if(required)throw new BuildFailedException("Export Brickora branding first: python Branding/export.py");
                Debug.LogWarning("Brickora launcher exports missing. Development APK can use the existing icon.");
                return;
            }
            var storeBytes=File.ReadAllBytes(Path.Combine(ExportFolder,StoreFile));
            var foregroundBytes=File.ReadAllBytes(Path.Combine(ExportFolder,ForegroundFile));
            Validate(storeBytes,512,false);
            Validate(foregroundBytes,432,true);
            Directory.CreateDirectory(AssetFolder);
            var bg=new Texture2D(432,432,TextureFormat.RGB24,false);
            byte[] backgroundBytes;
            try{
                var pixels=new Color32[432*432];
                for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(32,60,72,255);
                bg.SetPixels32(pixels);bg.Apply();backgroundBytes=bg.EncodeToPNG();
            }finally{UnityEngine.Object.DestroyImmediate(bg);}
            var foreground=Import(ForegroundFile,foregroundBytes);
            var background=Import(BackgroundFile,backgroundBytes);
            // Unity 6.6 removed Legacy and Round icon APIs. The opaque store PNG
            // is validated separately for Play Console, not assigned to obsolete slots.
            Set(AndroidPlatformIconKind.Adaptive,background,foreground);
            AssetDatabase.SaveAssets();
            Debug.Log("BRICKORA_LAUNCHER_BRANDING_APPLIED");
#else
            if(required)throw new BuildFailedException("Switch to Android in Build Profiles and install Android Build Support.");
#endif
        }

#if UNITY_ANDROID
        static void Validate(byte[] png,int size,bool transparent)
        {
            if(png.Length<24||png.Length>4*1024*1024||png[0]!=137||png[1]!=80||png[2]!=78||png[3]!=71||
                png[12]!=73||png[13]!=72||png[14]!=68||png[15]!=82||
                ReadInt(png,16)!=size||ReadInt(png,20)!=size)
                throw new BuildFailedException("Unexpected launcher PNG header or dimensions.");
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try{
                if(!ImageConversion.LoadImage(tex,png)||tex.width!=size||tex.height!=size)
                    throw new BuildFailedException("Invalid launcher PNG.");
                bool hasTransparent=false,hasVisible=false;
                foreach(var pixel in tex.GetPixels32()){
                    if(pixel.a==0)hasTransparent=true;
                    if(pixel.a==255)hasVisible=true;
                    if(!transparent&&pixel.a!=255)throw new BuildFailedException("Store icon must be fully opaque.");
                }
                if(transparent&&(!hasTransparent||!hasVisible))throw new BuildFailedException("Adaptive foreground needs transparent and opaque pixels.");
            }finally{UnityEngine.Object.DestroyImmediate(tex);}
        }
        static int ReadInt(byte[] data,int i)=>(data[i]<<24)|(data[i+1]<<16)|(data[i+2]<<8)|data[i+3];
        static Texture2D Import(string file,byte[] bytes)
        {
            string path=AssetFolder+"/"+file;
            File.WriteAllBytes(path,bytes);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)throw new BuildFailedException("Launcher texture importer unavailable.");
            importer.textureType=TextureImporterType.Default;
            importer.npotScale=TextureImporterNPOTScale.None;
            importer.mipmapEnabled=false;
            importer.maxTextureSize=512;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(texture==null)throw new BuildFailedException("Launcher texture not imported.");
            return texture;
        }
        static void Set(PlatformIconKind kind,params Texture2D[] layers)
        {
            var target=NamedBuildTarget.Android;
            var icons=PlayerSettings.GetPlatformIcons(target,kind);
            if(icons==null||icons.Length==0)throw new BuildFailedException("Missing Android icon slots: "+kind);
            foreach(var icon in icons)icon.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(target,kind,icons);
        }
#endif
    }
}
#endif
