using System;
using UnityEngine;
using Brickora.Core;

namespace Brickora
{
    // Where Google Play's rating card plugs in. On Android, Monetization/
    // PlayReview fills `Review` at start-up; elsewhere it stays null and
    // nothing is asked. The game asks no question of its own first (Google
    // forbids that) and never learns whether or how the player rated.
    public interface IBrickoraReview
    {
        // `done` comes once, on the main thread, whether a card showed or not.
        void Ask(Action done);
    }

    public sealed partial class BrickoraGame
    {
        public static IBrickoraReview Review;
        const string ReviewAskedKey="Brickora.ReviewAsked.v1",ReviewLevelsKey="Brickora.ReviewLevels.v1",ReviewDayKey="Brickora.ReviewDay.v1";
        // The card waits until the result has been on screen a moment.
        const float ReviewDelay=1.2f;
        bool reviewDue,reviewOpen,reviewThisResult;float reviewWait;

        // After a level is saved as newly finished: is this a good moment?
        void ConsiderReview()
        {
            reviewDue=false;reviewWait=0;reviewThisResult=false;
            if(Review==null||Special)return;
            int asked=PlayerPrefs.GetInt(ReviewAskedKey,0),days=DailyFigure.Day(Today)-PlayerPrefs.GetInt(ReviewDayKey,int.MinValue/2);
            reviewDue=ReviewPolicy.MayAsk(CompletedCount,EarnedStars,asked,PlayerPrefs.GetInt(ReviewLevelsKey,0),days);
        }

        // Every frame: asks once the result card rests, never over an ad,
        // a scene, settings or help, and never once the player moved on.
        void UpdateReview()
        {
            if(!reviewDue)return;
            if(!completed||Review==null||Special){reviewDue=false;return;}
            if(!FinishCardActive||adOpen||reviewOpen||sceneOpen||settingsOpen||helpOpen){reviewWait=0;return;}
            if((reviewWait+=Time.unscaledDeltaTime)<ReviewDelay)return;
            reviewDue=false;reviewOpen=true;reviewThisResult=true;
            PlayerPrefs.SetInt(ReviewAskedKey,PlayerPrefs.GetInt(ReviewAskedKey,0)+1);
            PlayerPrefs.SetInt(ReviewLevelsKey,CompletedCount);PlayerPrefs.SetInt(ReviewDayKey,DailyFigure.Day(Today));PlayerPrefs.Save();
            CancelAllPointers();
            try{Review.Ask(()=>reviewOpen=false);}
            catch(Exception error){reviewOpen=false;Debug.LogWarning("Brickora review: "+error.Message);}
        }
    }
}
