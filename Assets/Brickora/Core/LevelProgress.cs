using System;

namespace Brickora.Core
{
    // Stars reward building without help. There is no timer and nothing can be
    // lost: a level always gives at least one star, and the best result stays.
    public static class StarRating
    {
        public const int Max = 3;
        // Big figures include a few hints that do not cost a star.
        public static int FreeHints(int bricks) => Math.Max(0, bricks) / 20;
        public static int Compute(int hints, int bricks)
        {
            int paid = hints - FreeHints(bricks);
            if (paid <= 0) return 3;
            return paid <= Math.Max(1, bricks / 8) ? 2 : 1;
        }
    }

    // The catalog is one long path cut into worlds of twelve levels. A world is
    // only a look and a name; unlocking still follows the level order.
    public static class Worlds
    {
        public const int Size = 12;
        static readonly string[] names =
        {
            "Sunny Meadow", "Seaside", "Sunset Hills", "Candy Land", "Pine Forest", "Snowy Peaks", "Starry Night"
        };
        public static int Styles => names.Length;
        public static int Of(int level) => Math.Max(0, level) / Size;
        public static int Count(int levels) => (Math.Max(0, levels) + Size - 1) / Size;
        public static int Start(int world) => world * Size;
        public static int Length(int world, int levels) => Math.Max(0, Math.Min(Size, levels - Start(world)));
        public static int Style(int world) => Math.Max(0, world) % names.Length;
        public static string Name(int world)
        {
            int round = Math.Max(0, world) / names.Length;
            return names[Style(world)] + (round == 0 ? "" : " " + (round + 1));
        }
    }
}
