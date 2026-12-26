#if UNITY_ANDROID && !BRICKORA_ADMOB_TEST
using System;
using System.Collections;
using System.Collections.Concurrent;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace Brickora.Monetization
{
    // Google AdMob behind IBrickoraAds. It asks for consent first where the
    // law requires it, then keeps one rewarded video and one full-screen break
    // loaded. When to offer or show them is the game's decision (AdPolicy);
    // this class only loads, shows and reports back: once, on the main thread.
    public sealed class AdMobAds : MonoBehaviour, IBrickoraAds
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if(Application.isEditor||BrickoraGame.Ads!=null)return;
            var host=new GameObject("AdMob");DontDestroyOnLoad(host);
            BrickoraGame.Ads=host.AddComponent<AdMobAds>();
        }

        const float Lifetime=55*60;   // Google keeps a loaded ad for an hour
        readonly ConcurrentQueue<Action> inbox=new ConcurrentQueue<Action>();
        Keeper<RewardedAd> rewards;Keeper<InterstitialAd> breaks;
        bool sdkStarted,sdkReady,privacy,destroyed;
        // The ad on screen: what to do once it is gone, and how we know it is.
        Action pending;float shownAt,closeAt=-1;bool appeared;

        public bool RewardReady=>sdkReady&&pending==null&&rewards.Ready;
        public bool BreakReady=>sdkReady&&pending==null&&breaks.Ready;
        public bool PrivacyOptionsRequired=>privacy&&pending==null;

        // SDK callbacks may come on any thread; they all run in Update.
        void Post(Action action)=>inbox.Enqueue(action);
        static void Note(string text)=>Debug.Log("Brickora ads: "+text);

        void Awake()
        {
            rewards=new Keeper<RewardedAd>(this,"rewarded",done=>RewardedAd.Load(AdMobIds.Rewarded,new AdRequest(),done),ad=>ad.Destroy());
            breaks=new Keeper<InterstitialAd>(this,"break",done=>InterstitialAd.Load(AdMobIds.Break,new AdRequest(),done),ad=>ad.Destroy());
        }

        IEnumerator Start()
        {
            // Let the home screen draw before a consent form may cover it.
            yield return null;yield return null;
            try
            {
                MobileAds.SetRequestConfiguration(new RequestConfiguration{MaxAdContentRating=Rating(),AgeRestrictedTreatment=Age()});
                // Consent given on an earlier visit lets ads load right away.
                if(ConsentInformation.CanRequestAds())StartSdk();
                var request=new ConsentRequestParameters{TagForUnderAgeOfConsent=AdMobIds.ForAudience==AdMobIds.Audience.Child};
                ConsentInformation.Update(request,error=>Post(()=>
                {
                    if(error!=null){Note("consent update failed: "+error.Message);AfterConsent();return;}
                    ConsentForm.LoadAndShowConsentFormIfRequired(formError=>Post(()=>
                    {
                        if(formError!=null)Note("consent form failed: "+formError.Message);
                        AfterConsent();
                    }));
                }));
            }
            catch(Exception error){Note("start failed: "+error.Message);}
        }
        static MaxAdContentRating Rating()
        {
            switch(AdMobIds.MaxContentRating){case "G":return MaxAdContentRating.G;case "T":return MaxAdContentRating.T;case "MA":return MaxAdContentRating.MA;default:return MaxAdContentRating.PG;}
        }
        static AgeRestrictedTreatment Age()=>
            AdMobIds.ForAudience==AdMobIds.Audience.Child?AgeRestrictedTreatment.Child:
            AdMobIds.ForAudience==AdMobIds.Audience.Teen?AgeRestrictedTreatment.Teen:AgeRestrictedTreatment.Unspecified;

        void AfterConsent()
        {
            try
            {
                privacy=ConsentInformation.PrivacyOptionsRequirementStatus==PrivacyOptionsRequirementStatus.Required;
                if(ConsentInformation.CanRequestAds())StartSdk();else Note("no consent to request ads");
            }
            catch(Exception error){Note("consent check failed: "+error.Message);}
        }
        void StartSdk()
        {
            if(sdkStarted)return;sdkStarted=true;
            try{MobileAds.Initialize(_=>Post(()=>{sdkReady=true;Note(AdMobIds.TestAds?"ready, Google test ads":"ready");}));}
            catch(Exception error){sdkStarted=false;Note("initialize failed: "+error.Message);}
        }

        public void ShowReward(Action<bool> earned)
        {
            var ad=pending==null?rewards.Take():null;
            if(ad==null||!ad.CanShowAd()){ad?.Destroy();earned?.Invoke(false);return;}
            bool got=false;
            Watch(()=>{ad.Destroy();earned?.Invoke(got);});
            ad.OnAdFullScreenContentOpened+=()=>Post(()=>appeared=true);
            ad.OnAdFullScreenContentClosed+=()=>Post(Closed);
            ad.OnAdFullScreenContentFailed+=error=>Post(()=>{Note("rewarded did not show: "+error?.GetMessage());Closed();});
            try{ad.Show(_=>Post(()=>got=true));}
            catch(Exception error){Note("rewarded did not show: "+error.Message);Closed();}
        }
        public void ShowBreak(Action closed)
        {
            var ad=pending==null?breaks.Take():null;
            if(ad==null||!ad.CanShowAd()){ad?.Destroy();closed?.Invoke();return;}
            Watch(()=>{ad.Destroy();closed?.Invoke();});
            ad.OnAdFullScreenContentOpened+=()=>Post(()=>appeared=true);
            ad.OnAdFullScreenContentClosed+=()=>Post(Closed);
            ad.OnAdFullScreenContentFailed+=error=>Post(()=>{Note("break did not show: "+error?.GetMessage());Closed();});
            try{ad.Show();}
            catch(Exception error){Note("break did not show: "+error.Message);Closed();}
        }
        void Watch(Action finish){pending=finish;shownAt=Time.realtimeSinceStartup;closeAt=-1;appeared=false;}
        // The reward may be reported just after the close, so wait a moment.
        void Closed(){if(pending==null)return;float at=Time.realtimeSinceStartup+.3f;closeAt=closeAt<0?at:Mathf.Min(closeAt,at);}
        void OnApplicationPause(bool paused)
        {
            if(pending==null)return;
            if(paused)appeared=true;
            // Back in the game means the ad is gone, even if the SDK never said so.
            else if(closeAt<0)closeAt=Time.realtimeSinceStartup+3f;
        }

        public void ShowPrivacyOptions()
        {
            if(pending!=null)return;
            try{ConsentForm.ShowPrivacyOptionsForm(error=>Post(()=>{if(error!=null)Note("privacy form failed: "+error.Message);AfterConsent();}));}
            catch(Exception error){Note("privacy form failed: "+error.Message);}
        }

        void Update()
        {
            while(inbox.TryDequeue(out var action))
                try{action();}catch(Exception error){Note("callback failed: "+error.Message);}
            float now=Time.realtimeSinceStartup;
            if(pending!=null)
            {
                // An ad that never covered the game did not show at all.
                if(!appeared&&closeAt<0&&now-shownAt>8f)Closed();
                if(closeAt>=0&&now>=closeAt)
                {
                    var finish=pending;pending=null;closeAt=-1;
                    try{finish();}catch(Exception error){Note("after the ad: "+error.Message);}
                }
                return;
            }
            if(!sdkReady||destroyed)return;
            rewards.Tick(now);
            // After "Remove ads" no break is fetched again; videos for a star stay.
            if(BrickoraGame.AdsRemoved)breaks.Clear();else breaks.Tick(now);
        }
        void OnDestroy()
        {
            destroyed=true;rewards?.Clear();breaks?.Clear();
            if(ReferenceEquals(BrickoraGame.Ads,this))BrickoraGame.Ads=null;
        }

        // One kind of ad kept loaded: retried with growing pauses after a
        // failure, and renewed before it expires.
        sealed class Keeper<T> where T:class
        {
            readonly AdMobAds owner;readonly string name;
            readonly Action<Action<T,LoadAdError>> load;readonly Action<T> destroy;
            T ad;bool loading;float loadedAt,retryAt;int fails;
            public Keeper(AdMobAds owner,string name,Action<Action<T,LoadAdError>> load,Action<T> destroy)
            {this.owner=owner;this.name=name;this.load=load;this.destroy=destroy;}
            public bool Ready=>ad!=null;
            public T Take(){var taken=ad;ad=null;return taken;}
            public void Clear(){if(ad!=null)destroy(ad);ad=null;}
            public void Tick(float now)
            {
                if(ad!=null&&now-loadedAt>Lifetime){Clear();retryAt=now;}
                if(ad!=null||loading||now<retryAt)return;
                loading=true;
                try{load((loaded,error)=>owner.Post(()=>Loaded(loaded,error)));}
                catch(Exception error){loading=false;Failed(error.Message);}
            }
            void Loaded(T loaded,LoadAdError error)
            {
                loading=false;
                if(owner.destroyed){if(loaded!=null)destroy(loaded);return;}
                if(error!=null||loaded==null){if(loaded!=null)destroy(loaded);Failed(error!=null?error.GetMessage():"no ad");return;}
                fails=0;ad=loaded;loadedAt=Time.realtimeSinceStartup;
            }
            void Failed(string why)
            {
                fails++;float wait=Mathf.Min(300f,15f*Mathf.Pow(2,fails-1));
                retryAt=Time.realtimeSinceStartup+wait;Note(name+" not loaded ("+why+"), next try in "+wait+" s");
            }
        }
    }
}
#endif
