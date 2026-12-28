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

        // Every seventh day in a row brings three more stars.
        public const int BonusEvery = 7, BonusStars = 3;
        public static int StreakBonus(int streak) => streak > 0 && streak % BonusEvery == 0 ? BonusStars : 0;
        // The streak still to be kept on `today`: the one that ended yesterday.
        public static int Alive(int lastDay, int streak, int today) =>
            lastDay == today || lastDay == today - 1 ? Math.Max(0, streak) : 0;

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

    // The daily reminder, only when the player turns it on: one note a day
    // in the early evening for the next few days, none on a day already
    // done. The game plans the notes again each time it goes to the
    // background, so a player who keeps coming back never sees a stale one.
    public static class DailyReminder
    {
        public const int Hour = 18, Days = 3;

        public readonly struct Note
        {
            public readonly DateTime At;
            public readonly string Title, Text;
            public Note(DateTime at, string title, string text) { At = at; Title = title; Text = text; }
        }

        public static IReadOnlyList<Note> Plan(DateTime now, int lastDone, int streak)
        {
            var notes = new List<Note>();
            int today = DailyFigure.Day(now);
            for (int d = 0; notes.Count < Days && d <= Days; d++)
            {
                var at = now.Date.AddDays(d).AddHours(Hour);
                if (d == 0 && (lastDone == today || at <= now.AddMinutes(1))) continue;
                // Only the first day after one done still has a streak to keep.
                int alive = lastDone == today + d - 1 ? Math.Max(0, streak) : 0;
                notes.Add(Words(at, alive));
            }
            return notes;
        }

        static Note Words(DateTime at, int alive)
        {
            const string Ready = "Today's figure is ready";
            if (alive <= 0) return new Note(at, Ready, "A short build and a bonus star. Come and build it!");
            int next = alive + 1, bonus = DailyFigure.StreakBonus(next);
            return new Note(at, alive > 1 ? $"Keep your {alive}-day streak" : Ready,
                bonus > 0 ? $"Build today's figure for {next} days in a row and {bonus} bonus stars." : $"Build today's figure to make it {next} days in a row.");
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
            Shape.Arch, Shape.ArchSix, Shape.Window, Shape.Eye, Shape.Lamp, Shape.Wheels, Shape.Stand, Shape.TallStand,
        };

        // A stand is clear whatever colour the tray shows.
        public static bool IsStand(Shape shape) => shape == Shape.Stand || shape == Shape.TallStand;
        public static Ink InkFor(Shape shape, Ink ink) => IsStand(shape) ? Ink.Clear : ink;

        public static IEnumerable<SpatialStock> Supply()
        {
            foreach (var shape in Shapes)
            {
                if (IsStand(shape)) { yield return new SpatialStock(shape.ToString(), Ink.Clear, Each); continue; }
                foreach (Ink ink in Enum.GetValues(typeof(Ink)))
                    yield return new SpatialStock(shape.ToString(), ink, Each);
            }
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
