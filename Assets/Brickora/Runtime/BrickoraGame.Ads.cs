using System;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using UiButton = UnityEngine.UIElements.Button;

namespace Brickora
{
    // Where ads plug in. On Android, Monetization/AdMobAds fills `Ads` at
    // start-up; elsewhere (the editor, the capture player) it stays null, so
    // nothing is offered and nothing is shown. When to show what is decided
    // here and in AdPolicy, never by the ad network.
    public interface IBrickoraAds
    {
        bool RewardReady { get; }
        bool BreakReady { get; }
        // Each callback comes once, on the main thread, also when showing fails.
        void ShowReward(Action<bool> earned);
        void ShowBreak(Action closed);
        // Where the law asks for it (EEA, UK, some US states) the player can
        // change their ad consent again; Settings shows the button then.
        bool PrivacyOptionsRequired { get; }
        void ShowPrivacyOptions();
    }

    public sealed partial class BrickoraGame
    {
        public static IBrickoraAds Ads;
        AdPolicy adPolicy;bool adOpen,starOffered;UiButton finishStar,privacyButton;
        AdPolicy Policy=>adPolicy??=new AdPolicy(Time.realtimeSinceStartupAsDouble);

        // Runs `next` at once, or after a full-screen ad when the rules allow one.
        void LevelBreak(Action next)
        {
            if(adOpen)return;
            if(Ads==null||!completed||!Ads.BreakReady||!Policy.MayShowBreak(level,Time.realtimeSinceStartupAsDouble)){next();return;}
            QuietForAd(true);Ads.ShowBreak(()=>{QuietForAd(false);Policy.BreakShown(Time.realtimeSinceStartupAsDouble);next();});
        }
        bool StarOffer=>Ads!=null&&completed&&!adOpen&&Ads.RewardReady&&AdPolicy.MayOfferStar(EarnedStars,starOffered);
        void WatchForStar()
        {
            if(!StarOffer)return;
            QuietForAd(true);int forLevel=level;
            Ads.ShowReward(earned=>
            {
                QuietForAd(false);if(!earned||level!=forLevel)return;
                Policy.RewardWatched(Time.realtimeSinceStartupAsDouble);starOffered=true;
                // Forgive hints until the next star is reached.
                int before=EarnedStars,hints=hintsUsed;while(hints>0&&StarRating.Compute(hints,TargetCount)==before)hints--;
                SetHints(hints);PlayerPrefs.SetInt(StarsKey(level),Mathf.Max(StarsOf(level),EarnedStars));PlayerPrefs.Save();celebrationNotes=before;
            });
        }
        void QuietForAd(bool on){adOpen=on;AudioListener.pause=on;CancelAllPointers();}
        bool PrivacyChoices=>Ads!=null&&Ads.PrivacyOptionsRequired;
        void ShowAdPrivacy(){if(PrivacyChoices&&!adOpen)Ads.ShowPrivacyOptions();}
    }
}
