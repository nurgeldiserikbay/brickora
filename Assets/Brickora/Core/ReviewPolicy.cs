using System;

namespace Brickora.Core
{
    // When the game asks Google Play for its rating card. Pure rules, so they
    // can be tested. Only on a level newly finished with at least two stars,
    // first at the sixth finished level, then at the 25th and the 60th, with
    // a good stretch of play and a week in between, and never more than three
    // times. Google decides whether the card really shows and how often; the
    // game never asks a question of its own first and never learns the rating.
    public static class ReviewPolicy
    {
        static readonly int[] after = { 6, 25, 60 };
        public const int LevelsBetween = 15;
        public const int DaysBetween = 7;
        public const int LeastStars = 2;

        public static int Times => after.Length;
        // The finished levels the player needs before asking the given time (0 = the first).
        public static int After(int asked) => after[Math.Max(0, Math.Min(asked, after.Length - 1))];

        // `completed`: catalog levels finished, this one included; `stars`: earned
        // on it; `asked`: times asked before; `completedAtLast`: levels finished
        // when last asked; `daysSinceLast`: calendar days since then.
        public static bool MayAsk(int completed, int stars, int asked, int completedAtLast, int daysSinceLast) =>
            asked >= 0 && asked < after.Length && completed >= after[asked] && stars >= LeastStars
            && (asked == 0 || completed - completedAtLast >= LevelsBetween && daysSinceLast >= DaysBetween);
    }
}
