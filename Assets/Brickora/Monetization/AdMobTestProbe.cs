using System;
using UnityEngine;
#if BRICKORA_ADMOB_TEST && UNITY_ANDROID
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
#endif

namespace Brickora.Monetization
{
    // Optional developer-only probe. The first playable build is offline and ad-free.
    // No production ad IDs, rewards, account data or automatic requests.
    public sealed class AdMobTestProbe : MonoBehaviour
    {
        public const string SandboxPackage="com.thelightcome.brickora.admobtest";
        public enum State { Disabled, Idle, Consent, Initializing, Loading, Ready, Showing, Failed }
        public State Current { get; private set; } = State.Disabled;
        public bool PrivacyOptionsRequired { get; private set; }
#if BRICKORA_ADMOB_TEST && UNITY_ANDROID
        const string TestRewardedUnit="ca-app-pub-3940256099942544/5224354917";
        static AdMobTestProbe owner;
        static bool sdkInitialized;
        RewardedAd ad;
        float loadedAt;
        int epoch;
        bool destroyed;
        Action<bool> completion;
        bool earned;
        System.Threading.SynchronizationContext mainThread;

        void Awake()
        {
            mainThread=System.Threading.SynchronizationContext.Current;
            if(!Debug.isDebugBuild || Application.identifier!=SandboxPackage || owner!=null || mainThread==null){enabled=false;return;}
            owner=this;Current=State.Idle;
        }
        void Update()
        {
            if(Current==State.Ready&&Time.realtimeSinceStartup-loadedAt>=3300){ClearAd();Current=State.Idle;}
        }
        // Dispatch through Unity's captured context even after destruction so a late
        // load callback can destroy an SDK ad instead of leaving it stranded.
        void Post(Action action)=>mainThread.Post(_=>{
            try{action();}catch(Exception error){
                Debug.LogWarning("AdMob sandbox callback failed: "+error.GetType().Name);
                if(!destroyed&&owner==this)Fail();
            }
        },null);
        bool Live(int token)=>!destroyed&&owner==this&&token==epoch;
        void ClearAd(){var old=ad;ad=null;old?.Destroy();}
        void Fail(){ClearAd();Current=State.Failed;}
#endif
        // Invoke only from an explicit developer test action, never on startup.
        public bool RequestTestAd()
        {
#if BRICKORA_ADMOB_TEST && UNITY_ANDROID
            if(owner!=this||destroyed||(Current!=State.Idle&&Current!=State.Failed))return false;
            int token=++epoch;
            Current=State.Consent;
            try{
                ConsentInformation.Update(new ConsentRequestParameters(),error=>Post(()=>{
                    if(!Live(token))return;
                    if(error!=null){Fail();return;}
                    PrivacyOptionsRequired=ConsentInformation.PrivacyOptionsRequirementStatus==PrivacyOptionsRequirementStatus.Required;
                    ConsentForm.LoadAndShowConsentFormIfRequired(formError=>Post(()=>{
                        if(!Live(token))return;
                        if(formError!=null||!ConsentInformation.CanRequestAds()){Fail();return;}
                        if(sdkInitialized){Load(token);return;}
                        Current=State.Initializing;
                        MobileAds.Initialize(_=>Post(()=>{
                            if(!Live(token))return;
                            sdkInitialized=true;Load(token);
                        }));
                    }));
                }));
                return true;
            }catch(Exception){Fail();return false;}
#else
            return false;
#endif
        }

        public bool ShowPrivacyOptions()
        {
#if BRICKORA_ADMOB_TEST && UNITY_ANDROID
            if(owner!=this||destroyed||!PrivacyOptionsRequired||
                (Current!=State.Idle&&Current!=State.Failed&&Current!=State.Ready))return false;
            ClearAd();int token=++epoch;Current=State.Consent;
            try{
                ConsentForm.ShowPrivacyOptionsForm(error=>Post(()=>{
                    if(!Live(token))return;
                    PrivacyOptionsRequired=ConsentInformation.PrivacyOptionsRequirementStatus==PrivacyOptionsRequirementStatus.Required;
                    Current=error==null?State.Idle:State.Failed;
                }));
                return true;
            }catch(Exception){Fail();return false;}
#else
            return false;
#endif
        }

#if BRICKORA_ADMOB_TEST && UNITY_ANDROID
        void Load(int token)
        {
            if(!Live(token)||!ConsentInformation.CanRequestAds()){Fail();return;}
            Current=State.Loading;
            try{
                RewardedAd.Load(TestRewardedUnit,new AdRequest(),(loaded,error)=>Post(()=>{
                    if(!Live(token)){loaded?.Destroy();return;}
                    if(error!=null||loaded==null){loaded?.Destroy();Fail();return;}
                    ad=loaded;loadedAt=Time.realtimeSinceStartup;Current=State.Ready;
                }));
            }catch(Exception){Fail();}
        }
        void Finish(int token,bool success)
        {
            if(!Live(token)||Current!=State.Showing)return;
            ++epoch;var callback=completion;completion=null;ClearAd();Current=success?State.Idle:State.Failed;
            callback?.Invoke(success&&earned);
        }
#endif

        // The callback is diagnostic only; it never grants gameplay items.
        public bool TryShowTest(Action<bool> onFinished)
        {
#if BRICKORA_ADMOB_TEST && UNITY_ANDROID
            if(owner!=this||destroyed||Current!=State.Ready||ad==null)return false;
            if(!ConsentInformation.CanRequestAds()||!ad.CanShowAd()||Time.realtimeSinceStartup-loadedAt>=3300){
                ClearAd();Current=State.Idle;return false;
            }
            int token=++epoch;Current=State.Showing;completion=onFinished;earned=false;
            ad.OnAdFullScreenContentClosed+=()=>Post(()=>Finish(token,true));
            ad.OnAdFullScreenContentFailed+=_=>Post(()=>Finish(token,false));
            try{
                ad.Show(_=>Post(()=>{if(Live(token)&&Current==State.Showing)earned=true;}));
                return true;
            }catch(Exception){Finish(token,false);return false;}
#else
            return false;
#endif
        }
#if BRICKORA_ADMOB_TEST && UNITY_ANDROID
        void OnDestroy()
        {
            destroyed=true;++epoch;completion=null;ClearAd();
            if(owner==this)owner=null;
        }
#endif
    }
}
