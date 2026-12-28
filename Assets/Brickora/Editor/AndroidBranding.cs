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
    // The launcher icon: PNGs drawn by the capture build with the game's own
    // bricks (BrickoraCapture -icon), kept in Assets/Brickora/Branding.
    public static class AndroidBranding
    {
        const string ExportFolder="Assets/Brickora/Branding";
        const string IconFile="brickora-icon-1024.png";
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
                if(required)throw new BuildFailedException("Brickora icon PNGs are missing in "+ExportFolder);
                Debug.LogWarning("Brickora launcher exports missing. Development APK can use the existing icon.");
                return;
            }
            var storeBytes=File.ReadAllBytes(Path.Combine(ExportFolder,StoreFile));
            var foregroundBytes=File.ReadAllBytes(Path.Combine(ExportFolder,ForegroundFile));
            var backgroundBytes=File.ReadAllBytes(Path.Combine(ExportFolder,BackgroundFile));
            Validate(storeBytes,512,false);
            Validate(foregroundBytes,432,true);
            Validate(backgroundBytes,432,false);
            Directory.CreateDirectory(AssetFolder);
            var foreground=Import(ForegroundFile,foregroundBytes);
            var background=Import(BackgroundFile,backgroundBytes);
            // Unity 6.6 removed Legacy and Round icon APIs. The opaque store PNG
            // is validated separately for Play Console, not assigned to obsolete slots.
            Set(AndroidPlatformIconKind.Adaptive,background,foreground);
            // The default icon: older Android launchers and every other platform.
            var icon=Import(IconFile,File.ReadAllBytes(Path.Combine(ExportFolder,IconFile)));
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown,new[]{icon},IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log("BRICKORA_LAUNCHER_BRANDING_APPLIED");
#else
            if(required)throw new BuildFailedException("Switch to Android in Build Profiles and install Android Build Support.");
#endif
        }

        // The daily reminder's icon in the status bar: a white brick, drawn
        // here so it always matches the package's rules (square, alpha only).
        const string NotifyFile="brickora-notify.png",NotifyId="brickora_notify";
        internal static void ConfigureNotifications()
        {
#if UNITY_ANDROID
            Directory.CreateDirectory(AssetFolder);
            var icon=Import(NotifyFile,NotifyIcon(192),true);
            Unity.Notifications.NotificationSettings.AndroidSettings.RemoveDrawableResource(NotifyId);
            Unity.Notifications.NotificationSettings.AndroidSettings.AddDrawableResource(NotifyId,icon,Unity.Notifications.NotificationIconType.Small);
            // Reminders come back after the phone restarts.
            Unity.Notifications.NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart=true;
            Debug.Log("BRICKORA_NOTIFICATION_ICON_APPLIED");
#endif
        }
        static byte[] NotifyIcon(int size)
        {
            // A 2x1 brick from the side: a rounded body and two studs on top.
            bool Inside(float x,float y)
            {
                bool Box(float x0,float y0,float x1,float y1,float r)
                {
                    if(x<x0||x>x1||y<y0||y>y1)return false;
                    float dx=Mathf.Max(x0+r-x,0,x-(x1-r)),dy=Mathf.Max(y0+r-y,0,y-(y1-r));return dx*dx+dy*dy<=r*r;
                }
                return Box(.12f,.22f,.88f,.68f,.07f)||Box(.22f,.62f,.42f,.80f,.04f)||Box(.58f,.62f,.78f,.80f,.04f);
            }
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
            try{
                var pixels=new Color32[size*size];const int n=4;
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                    int hits=0;
                    for(int sy=0;sy<n;sy++)for(int sx=0;sx<n;sx++)if(Inside((x+(sx+.5f)/n)/size,(y+(sy+.5f)/n)/size))hits++;
                    pixels[y*size+x]=new Color32(255,255,255,(byte)(255*hits/(n*n)));
                }
                tex.SetPixels32(pixels);tex.Apply();return tex.EncodeToPNG();
            }finally{UnityEngine.Object.DestroyImmediate(tex);}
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
        static Texture2D Import(string file,byte[] bytes,bool readable=false)
        {
            string path=AssetFolder+"/"+file;
            File.WriteAllBytes(path,bytes);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)throw new BuildFailedException("Launcher texture importer unavailable.");
            importer.textureType=TextureImporterType.Default;
            importer.npotScale=TextureImporterNPOTScale.None;
            importer.mipmapEnabled=false;
            importer.maxTextureSize=1024;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.isReadable=readable;
            if(readable)importer.alphaIsTransparency=true;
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
