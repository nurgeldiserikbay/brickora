namespace Brickora.Monetization
{
    // Everything about the game's AdMob account lives here.
    //
    // These are Google's public sample IDs: they always serve test ads and
    // never earn money. Before a release, replace all three with the IDs from
    // your AdMob account (Apps > Brickora > App settings for the app ID,
    // Ad units for the other two). The release build refuses sample IDs.
    public static class AdMobIds
    {
        public const string SamplePublisher="ca-app-pub-3940256099942544";

        public const string AndroidAppId=SamplePublisher+"~3347511713";
        // "Watch a video for 1 more star" on the level-complete card.
        public const string AndroidRewarded=SamplePublisher+"/5224354917";
        // The rare full-screen break on the way to the next level.
        public const string AndroidBreak=SamplePublisher+"/1033173712";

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
