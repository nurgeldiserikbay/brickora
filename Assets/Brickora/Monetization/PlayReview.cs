#if UNITY_ANDROID
using System;
using System.Threading;
using UnityEngine;

namespace Brickora.Monetization
{
    // Google Play's own rating card (Play In-App Review, library
    // com.google.android.play:review). Google decides whether the card shows
    // at all: not for a player who already rated, not too often, and only for
    // a game installed from Play. The game is never told whether or how the
    // player rated; it only hears that the flow is over.
    public sealed class PlayReview : MonoBehaviour, IBrickoraReview
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if(Application.isEditor||BrickoraGame.Review!=null)return;
            var host=new GameObject("Play Review");DontDestroyOnLoad(host);
            BrickoraGame.Review=host.AddComponent<PlayReview>();
        }

        // Google's tasks answer on Android's own thread; the game hears of
        // it here, on the main thread. A flow that never answers is let go.
        const float GiveUpAfter=30;
        AndroidJavaObject activity,manager;Action done;int finished;float giveUpAt;

        public void Ask(Action closed)
        {
            if(done!=null){closed?.Invoke();return;}
            done=closed??(()=>{});Interlocked.Exchange(ref finished,0);giveUpAt=Time.unscaledTime+GiveUpAfter;
            try
            {
                if(manager==null)
                {
                    using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                    using(var factory=new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory"))manager=factory.CallStatic<AndroidJavaObject>("create",activity);
                }
                var request=manager.Call<AndroidJavaObject>("requestReviewFlow");
                request.Call<AndroidJavaObject>("addOnCompleteListener",new Listener(this,task=>
                {
                    if(!task.Call<bool>("isSuccessful")){Note("no card this time");Finish();return;}
                    var info=task.Call<AndroidJavaObject>("getResult");
                    var flow=manager.Call<AndroidJavaObject>("launchReviewFlow",activity,info);
                    flow.Call<AndroidJavaObject>("addOnCompleteListener",new Listener(this,_=>Finish()));
                }));
            }
            catch(Exception error){Note(error.Message);Finish();}
        }

        void Finish()=>Interlocked.Exchange(ref finished,1);
        static void Note(string text)=>Debug.Log("Brickora review: "+text);

        void Update()
        {
            if(done==null)return;
            if(Volatile.Read(ref finished)==0&&Time.unscaledTime<giveUpAt)return;
            var callback=done;done=null;callback();
        }

        void OnDestroy()
        {
            if(ReferenceEquals(BrickoraGame.Review,this))BrickoraGame.Review=null;
            manager?.Dispose();activity?.Dispose();
        }

        // com.google.android.gms.tasks.OnCompleteListener
        sealed class Listener : AndroidJavaProxy
        {
            readonly PlayReview owner;readonly Action<AndroidJavaObject> then;
            public Listener(PlayReview owner,Action<AndroidJavaObject> then):base("com.google.android.gms.tasks.OnCompleteListener"){this.owner=owner;this.then=then;}
            public void onComplete(AndroidJavaObject task)
            {
                try{then(task);}
                catch(Exception error){Note(error.Message);owner.Finish();}
            }
        }
    }
}
#endif
