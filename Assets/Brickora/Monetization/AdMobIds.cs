using UnityEngine;

namespace Brickora.Monetization
{
    // Everything about the game's AdMob account lives here.
    //
    // The IDs come from the AdMob account (Apps > Brickora > App settings for
    // the app ID, Ad units for the other two). Development builds load
    // Google's sample ad units instead: they always serve test ads, so nobody
    // taps live ads while testing. The release build refuses sample IDs.
    public static class AdMobIds
    {
        public const string SamplePublisher="ca-app-pub-3940256099942544";
        const string Publisher="ca-app-pub-9702825788968948";

        public const string AndroidAppId=Publisher+"~3426610546";
        // "Watch a video for 1 more star" on the level-complete card.
        public const string AndroidRewarded=Publisher+"/8920967032";
        // The rare full-screen break on the way to the next level.
        public const string AndroidBreak=Publisher+"/7174283869";

        // What the game actually loads.
        public static bool TestAds=>Debug.isDebugBuild||UsesSamples;
        public static string Rewarded=>TestAds?SamplePublisher+"/5224354917":AndroidRewarded;
        public static string Break=>TestAds?SamplePublisher+"/1033173712":AndroidBreak;

        public static bool UsesSamples=>
            AndroidAppId.StartsWith(SamplePublisher)||AndroidRewarded.StartsWith(SamplePublisher)||AndroidBreak.StartsWith(SamplePublisher);

        // Who the ads are for. Match the target audience declared in Play
        // Console: Child if the game is made for children under 13, Teen if
        // its audience includes them, Unspecified for a general audience.
        public enum Audience { Unspecified, Teen, Child }
        public static readonly Audience ForAudience=Audience.Unspecified;

        // The most mature ads allowed: "G", "PG", "T" or "MA". A toy-brick
        // game keeps to family-friendly ads.
        public static readonly string MaxContentRating="PG";
    }
}
