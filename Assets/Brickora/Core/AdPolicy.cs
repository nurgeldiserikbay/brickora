using System;

namespace Brickora.Core
{
    // When an ad may be shown. Pure rules without any SDK, so they can be
    // tested. Ads the player asks for are always allowed; a full-screen ad
    // between levels is rare, never interrupts building and never comes early.
    public sealed class AdPolicy
    {
        public const int FirstLevels = Worlds.Size;   // the first world has none
        public const int LevelsBetween = 3;          // new results since the last one
        public const double SecondsBetween = 240;
        public const double SecondsAfterStart = 120; // of the session
        public const double SecondsAfterReward = 300;
        public const int PerSession = 5;
        // Opening or making a build once the player keeps more than one.
        public const double SecondsBetweenBuildBreaks = 90;

        readonly double started;
        double lastBreak = double.NegativeInfinity, lastReward = double.NegativeInfinity;
        int results, shown;
        public bool AdsRemoved;                      // a later purchase

        public AdPolicy(double now) { started = now; }
        public void LevelFinished() => results++;
        public void RewardWatched(double now) => lastReward = now;
        public void BreakShown(double now) { lastBreak = now; results = 0; shown++; }
        // A break on the way into a build keeps level breaks away for a while,
        // but does not use up the level breaks of the session.
        public void BuildBreakShown(double now) => lastBreak = now;

        // Asked only on the way from a finished level to the next one.
        // `finished` is the zero-based index of the level just completed.
        public bool MayShowBreak(int finished, double now) =>
            !AdsRemoved && finished >= FirstLevels && results >= LevelsBetween && shown < PerSession
            && now - started >= SecondsAfterStart && now - lastBreak >= SecondsBetween && now - lastReward >= SecondsAfterReward;

        // On the way into a build, before any brick is placed: allowed once the
        // player keeps at least two builds (the first one is free), not too
        // often, and not soon after a video the player chose to watch.
        // `builds` is how many builds there are once this one is open.
        public bool MayShowBuildBreak(int builds, double now) =>
            !AdsRemoved && builds >= 2 && now - lastBreak >= SecondsBetweenBuildBreaks && now - lastReward >= SecondsAfterReward;

        // A video for one more star: only where a hint has cost one, once per result.
        public static bool MayOfferStar(int stars, bool alreadyUsed) => stars > 0 && stars < StarRating.Max && !alreadyUsed;
    }
}
