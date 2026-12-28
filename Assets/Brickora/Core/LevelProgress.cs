using System;

namespace Brickora.Core
{
    // Stars reward building without help. There is no timer and nothing can be
    // lost: a level always gives at least one star, and the best result stays.
    public static class StarRating
    {
        public const int Max = 3;
        // Every hint costs: none for three stars; one or two keep two stars on
        // a figure of 16 bricks or more, one on a smaller one; more give one.
        public static int TwoStarHints(int bricks) => bricks >= 16 ? 2 : 1;
        public static int Compute(int hints, int bricks)
        {
            if (hints <= 0) return 3;
            return hints <= TwoStarHints(bricks) ? 2 : 1;
        }
    }

    // The catalog is one long path cut into worlds of twelve levels, each a
    // theme with its own scene (see WorldPlan); unlocking follows the order.
    public static class Worlds
    {
        public const int Size = 12;
        public static int Styles => WorldPlan.Styles;
        public static int Planned => WorldPlan.All.Length;
        public static int Of(int level) => Math.Max(0, level) / Size;
        public static int Count(int levels) => (Math.Max(0, levels) + Size - 1) / Size;
        public static int Start(int world) => world * Size;
        public static int Length(int world, int levels) => Math.Max(0, Math.Min(Size, levels - Start(world)));
        // Worlds past the plan (only if files add levels) borrow its looks.
        public static int Style(int world) => WorldPlan.All[Math.Max(0, world) % Planned].Style;
        public static string Name(int world)
        {
            int round = Math.Max(0, world) / Planned;
            return WorldPlan.All[Math.Max(0, world) % Planned].Name + (round == 0 ? "" : " " + (round + 1));
        }
    }
}
