using UnityEngine;

namespace Brickora
{
    // Platform feedback is optional, never required for a successful game command.
    public static class HapticFeedback
    {
        public static void Snap() => Perform(3);
        public static void Select() => Perform(4);
        public static void Remove() => Perform(3);
        public static void Complete() => Perform(16);

        static void Perform(int effect)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    activity.Call("runOnUiThread",new AndroidJavaRunnable(() =>
                    {
                        try
                        {
                            using(var p=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                            using(var a=p.GetStatic<AndroidJavaObject>("currentActivity"))
                            using(var window=a.Call<AndroidJavaObject>("getWindow"))
                            using(var view=window.Call<AndroidJavaObject>("getDecorView"))
                                view.Call<bool>("performHapticFeedback",effect);
                        }
                        catch(System.Exception) { /* optional system feedback */ }
                    }));
                }
            }
            catch(System.Exception) { /* no vibrator or activity */ }
#elif UNITY_IOS && !UNITY_EDITOR
            // Avoid long generic vibration for minor UI actions on iOS.
            if(effect==3 || effect==16)Handheld.Vibrate();
#endif
        }
    }
}
