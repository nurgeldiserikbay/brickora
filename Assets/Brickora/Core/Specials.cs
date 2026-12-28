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
        // Every kind there is, grouped as the All bricks sheet shows them:
        // bricks, plates, tiles, slopes, round parts, then the special ones.
        public static readonly Shape[] Shapes =
        {
            Shape.One, Shape.Two, Shape.Three, Shape.Four, Shape.Five, Shape.Six, Shape.Eight,
            Shape.Square, Shape.Wide, Shape.WideFour, Shape.WideFive, Shape.WideSix, Shape.SquareThree, Shape.WideThreeFour,
            Shape.PlateOne, Shape.PlateTwo, Shape.PlateThree, Shape.PlateFour, Shape.PlateEight,
            Shape.PlateSquare, Shape.PlateWide, Shape.PlateLong, Shape.PlateSix, Shape.PlateBig, Shape.PlateHuge,
            Shape.TileOne, Shape.TileTwo, Shape.TileFour, Shape.TileSquare, Shape.TileLong,
            Shape.SlopeTwo, Shape.SlopeSquare, Shape.SlopeWide, Shape.SlopeLong, Shape.CurveTwo, Shape.CurveSquare, Shape.CurveWide,
            Shape.RoundOne, Shape.RoundPlate, Shape.RoundTwo, Shape.RoundTwoPlate, Shape.Cone, Shape.ConeTwo, Shape.Dome, Shape.Barrel, Shape.BarrelSquare,
            Shape.Arch, Shape.ArchSix, Shape.Window, Shape.Eye, Shape.Lamp, Shape.Wheels,
        };

        public static IEnumerable<SpatialStock> Supply()
        {
            foreach (var shape in Shapes)
                foreach (Ink ink in Enum.GetValues(typeof(Ink)))
                    yield return new SpatialStock(shape.ToString(), ink, Each);
        }

        // A sandbox is a puzzle that can never be complete: its one target
        // part is only there because a puzzle needs one.
        // What the player calls a build: at most this many letters.
        public const int NameLength = 20;
        // A name as typed, made safe to show: one line, no markup, only letters
        // the game's fonts draw (Latin and Cyrillic), single spaces, not too long.
        // Empty when nothing is left, which means the build keeps its number.
        public static string CleanName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var text = new System.Text.StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                char k = char.IsWhiteSpace(c) || char.IsControl(c) ? ' ' : c;
                if (!Drawn(k)) continue;
                if (k == ' ' && (text.Length == 0 || text[text.Length - 1] == ' ')) continue;
                text.Append(k);
            }
            string name = text.ToString().Trim();
            return name.Length > NameLength ? name.Substring(0, NameLength).TrimEnd() : name;
        }
        // A letter a name may have: printable Latin without markup brackets,
        // the Latin-1 letters and the Russian and Ukrainian alphabet.
        public static bool Drawn(char k) =>
            k >= ' ' && k <= '~' && k != '<' && k != '>'
            || k >= '\u00a1' && k <= '\u00ff' && k != '\u00ad'
            || k >= '\u0400' && k <= '\u045f' || k == '\u0490' || k == '\u0491';

        // Each of the player's builds is its own sandbox under its own name,
        // which is also what its save is kept under.
        public static Puzzle Create(SpatialCatalog catalog, string name = Name)
        {
            catalog ??= SpatialCatalog.Standard;
            if (!catalog.TryCreate(Shape.One.ToString(), 1, Ink.White, new SpatialPose(new SpatialPoint(50, 0, 50), 0), out var seed)) return null;
            var puzzle = SpatialPuzzle.Sandbox(name, catalog, seed, Supply());
            return puzzle == null ? null : new Puzzle(puzzle);
        }
    }
}
