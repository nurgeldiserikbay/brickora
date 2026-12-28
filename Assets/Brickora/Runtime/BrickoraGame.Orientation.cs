using System;
using UnityEngine;

namespace Brickora
{
    // Phones stay upright. Tablets, opened foldables and Chromebooks (the
    // smaller side 600 dp or more) may also turn sideways: the screens have a
    // wide layout. The manifest declares free rotation, so Google Play also
    // offers the game to devices that cannot stand upright.
    public sealed partial class BrickoraGame
    {
        const int WideDevice=600;
        static int fittedWidth=-1,fittedHeight=-1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void FitOrientationAtStart()=>FitOrientation();

        // Again whenever the screen changes size: a foldable opened or closed,
        // a Chromebook window resized.
        static void FitOrientation()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(Screen.width==fittedWidth&&Screen.height==fittedHeight)return;
            fittedWidth=Screen.width;fittedHeight=Screen.height;
            bool wide=SmallestWidthDp()>=WideDevice;
            Screen.autorotateToPortrait=true;Screen.autorotateToPortraitUpsideDown=false;
            Screen.autorotateToLandscapeLeft=wide;Screen.autorotateToLandscapeRight=wide;
            Screen.orientation=wide?ScreenOrientation.AutoRotation:ScreenOrientation.Portrait;
#endif
        }

        // Android's own measure of the device; the screen's dpi if it cannot be read.
        static int SmallestWidthDp()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                using var resources=activity.Call<AndroidJavaObject>("getResources");
                using var configuration=resources.Call<AndroidJavaObject>("getConfiguration");
                int dp=configuration.Get<int>("smallestScreenWidthDp");
                if(dp>0)return dp;
            }
            catch(Exception error){Debug.Log("Brickora orientation: "+error.Message);}
#endif
            float dpi=Screen.dpi>0?Screen.dpi:160;
            return Mathf.RoundToInt(Mathf.Min(Screen.width,Screen.height)*160f/dpi);
        }
    }
}
