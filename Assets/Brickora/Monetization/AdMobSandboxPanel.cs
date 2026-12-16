#if BRICKORA_ADMOB_TEST && UNITY_ANDROID
using UnityEngine;

namespace Brickora.Monetization
{
    // Separate engineering scene. Never part of the player-facing game UI.
    [RequireComponent(typeof(AdMobTestProbe))]
    public sealed class AdMobSandboxPanel : MonoBehaviour
    {
        AdMobTestProbe probe;
        string result="No request made.";
        void Awake()=>probe=GetComponent<AdMobTestProbe>();

        void OnGUI()
        {
            if(!Debug.isDebugBuild||Application.identifier!=AdMobTestProbe.SandboxPackage||probe==null)return;
            var old=GUI.matrix;var safe=Screen.safeArea;
            float scale=Mathf.Max(.1f,Mathf.Min(safe.width/360f,safe.height/600f));
            GUI.matrix=Matrix4x4.TRS(new Vector3(safe.x,Screen.height-safe.yMax,0),Quaternion.identity,new Vector3(scale,scale,1));
            try{
                GUI.Box(new Rect(8,8,344,584),"Brickora — developer ad sandbox");
                GUI.Label(new Rect(20,48,320,60),"Test ads only. No game data or rewards.\nState: "+probe.Current);
                GUI.enabled=probe.Current==AdMobTestProbe.State.Idle||probe.Current==AdMobTestProbe.State.Failed;
                if(GUI.Button(new Rect(20,128,320,60),"Request sample rewarded ad"))
                    result=probe.RequestTestAd()?"Request started.":"Request refused.";
                GUI.enabled=probe.Current==AdMobTestProbe.State.Ready;
                if(GUI.Button(new Rect(20,208,320,60),"Show sample ad"))
                    result=probe.TryShowTest(earned=>result=earned?"Test reward callback received.":"Closed or failed without reward.")?"Showing requested.":"Show refused.";
                GUI.enabled=probe.PrivacyOptionsRequired&&(probe.Current==AdMobTestProbe.State.Ready||probe.Current==AdMobTestProbe.State.Idle||probe.Current==AdMobTestProbe.State.Failed);
                if(GUI.Button(new Rect(20,288,320,60),"Privacy options"))
                    result=probe.ShowPrivacyOptions()?"Privacy form requested.":"Privacy form unavailable.";
                GUI.enabled=true;
                GUI.Label(new Rect(20,370,320,70),result);
                GUI.Label(new Rect(20,450,320,64),"Do not distribute this APK. Exit to retest cold start.");
            }finally{GUI.enabled=true;GUI.matrix=old;}
        }
    }
}
#endif
