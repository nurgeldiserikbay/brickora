using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    // The daily figure: one catalog figure a day, the same for everyone on
    // that date, played as a copy with its own save, so the level itself and
    // its stars never change. No figure comes back before every other did.
    public static class DailyFigure
    {
        public const int MinParts = 8, MaxParts = 60;
        public const string Prefix = "Today's ";
        static readonly DateTime Epoch = new DateTime(2024, 1, 1);

        // Days since a fixed date; the local calendar day is what counts.
        public static int Day(DateTime date) => (int)Math.Floor((date.Date - Epoch).TotalDays);

        // Short figures only: a daily build takes a few minutes.
        public static bool Eligible(Puzzle puzzle) =>
            puzzle != null && puzzle.PartCount >= MinParts && puzzle.PartCount <= MaxParts;

        // The catalog index of the day's figure, or -1 when none fits.
        public static int Pick(IReadOnlyList<Puzzle> catalog, int count, int day)
        {
            if (catalog == null) return -1;
            var pool = new List<int>();
            for (int i = 0; i < Math.Min(count, catalog.Count); i++) if (Eligible(catalog[i])) pool.Add(i);
            if (pool.Count == 0) return -1;
            if (pool.Count == 1) return pool[0];
            int n = pool.Count, cycle = FloorDiv(day, n), step = day - cycle * n;
            int pick = Shuffled(pool, cycle)[step];
            // The first day of a round never repeats the last day of the one before.
            if (step == 0 && Shuffled(pool, cycle - 1)[n - 1] == pick) pick = Shuffled(pool, cycle)[1];
            else if (step == 1 && Shuffled(pool, cycle - 1)[n - 1] == Shuffled(pool, cycle)[0]) pick = Shuffled(pool, cycle)[0];
            return pick;
        }

        // Consecutive days in a row a daily figure was finished.
        public static int Streak(int lastDay, int streak, int today)
        {
            if (lastDay == today) return Math.Max(1, streak);
            return lastDay == today - 1 ? Math.Max(0, streak) + 1 : 1;
        }

        // The copy played as the daily figure: same parts and steps, own name.
        public static Puzzle Copy(Puzzle source)
        {
            if (source == null || !SpatialPuzzle.TryFromLegacy(source, out var spatial)) return null;
            return new Puzzle(spatial.Renamed(Prefix + source.Name));
        }

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);
        static List<int> Shuffled(List<int> pool, int seed)
        {
            var list = new List<int>(pool);
            uint state = unchecked((uint)seed * 2654435761u + 0x9e3779b9u);
            for (int i = list.Count - 1; i > 0; i--)
            {
                state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                int j = (int)(state % (uint)(i + 1));
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }

    // Free build: no model, a box with plenty of every kind of brick in every
    // colour. The tray shows one colour at a time.
    public static class FreeBuild
    {
        public const string Name = "Free build";
        public const int Each = 99;
        public static readonly Shape[] Shapes =
        {
            Shape.One, Shape.Two, Shape.Three, Shape.Four, Shape.Six, Shape.Square, Shape.Wide, Shape.WideFour,
            Shape.PlateOne, Shape.PlateTwo, Shape.PlateFour, Shape.PlateSix, Shape.PlateSquare, Shape.PlateWide, Shape.PlateLong,
            Shape.TileOne, Shape.TileTwo, Shape.TileSquare, Shape.SlopeTwo, Shape.SlopeSquare, Shape.CurveTwo,
            Shape.RoundOne, Shape.RoundTwo, Shape.Cone, Shape.Dome, Shape.Arch, Shape.Window, Shape.Eye, Shape.Wheels, Shape.Barrel,
        };

        public static IEnumerable<SpatialStock> Supply()
        {
            foreach (var shape in Shapes)
                foreach (Ink ink in Enum.GetValues(typeof(Ink)))
                    yield return new SpatialStock(shape.ToString(), ink, Each);
        }

        // A sandbox is a puzzle that can never be complete: its one target
        // part is only there because a puzzle needs one.
        public static Puzzle Create(SpatialCatalog catalog)
        {
            catalog ??= SpatialCatalog.Standard;
            if (!catalog.TryCreate(Shape.One.ToString(), 1, Ink.White, new SpatialPose(new SpatialPoint(50, 0, 50), 0), out var seed)) return null;
            var puzzle = SpatialPuzzle.Sandbox(Name, catalog, seed, Supply());
            return puzzle == null ? null : new Puzzle(puzzle);
        }
    }
}
