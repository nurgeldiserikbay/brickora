using System;
using System.Collections.Generic;
using System.Linq;
using Brickora.Core;

// The daily figure and free build.
internal static class SpecialsChecks
{
    static void Require(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }

    public static void Run(IReadOnlyList<Puzzle> catalog)
    {
        // Daily figure: the same figure all day, a short one, never twice in a row.
        int today = DailyFigure.Day(new DateTime(2026, 12, 26, 23, 59, 0));
        Require(today == DailyFigure.Day(new DateTime(2026, 12, 26, 0, 1, 0)) && today + 1 == DailyFigure.Day(new DateTime(2026, 12, 27, 0, 0, 1)), "a daily figure lasts one calendar day");
        int pool = catalog.Count(DailyFigure.Eligible);
        Require(pool >= 30, $"many figures can be the daily figure ({pool})");
        var picks = Enumerable.Range(today - 1000, 2400).Select(d => DailyFigure.Pick(catalog, catalog.Count, d)).ToArray();
        Require(picks.All(i => i >= 0 && i < catalog.Count && DailyFigure.Eligible(catalog[i])), "every day picks a short figure from the catalog");
        Require(Enumerable.Range(1, picks.Length - 1).All(i => picks[i] != picks[i - 1]), "no figure is the daily figure two days in a row");
        Require(DailyFigure.Pick(catalog, catalog.Count, today) == DailyFigure.Pick(catalog.ToArray(), catalog.Count, today), "the pick depends only on the date and the catalog");
        // Within one round every figure comes once.
        int start = (int)Math.Ceiling((today + 0.0) / pool) * pool;
        var round = Enumerable.Range(start, pool).Select(d => DailyFigure.Pick(catalog, catalog.Count, d)).ToArray();
        Require(round.Distinct().Count() >= pool - 1, $"a round of {pool} days shows (almost) every figure once ({round.Distinct().Count()})");
        Require(DailyFigure.Pick(catalog, 0, today) == -1 && DailyFigure.Pick(Array.Empty<Puzzle>(), 0, today) == -1, "no catalog, no daily figure");

        // The copy: same model and steps, its own name, so its save and stars are its own.
        var source = catalog[DailyFigure.Pick(catalog, catalog.Count, today)];
        var copy = DailyFigure.Copy(source);
        SpatialPuzzle.TryFromLegacy(source, out var original);
        Require(copy != null && copy.Name == DailyFigure.Prefix + source.Name && copy.Name != source.Name, $"the daily copy has its own name ({copy?.Name})");
        Require(copy.Spatial.Target.Count == original.Target.Count && copy.Spatial.Stages.Count == original.Stages.Count && copy.Spatial.Supply.Count == original.Supply.Count, "the daily copy keeps parts, steps and supply");
        var build = copy.Spatial.CreateBuild();
        Require(build.TryRestore(original.Target) && copy.Spatial.IsComplete(build), "building the figure completes the daily copy");
        Require(catalog.All(p => p.Name != copy.Name), "no catalog figure shares the daily copy's name");

        // Streak: one more for the next day, back to one after a gap, same on the same day.
        Require(DailyFigure.Streak(int.MinValue, 0, today) == 1 && DailyFigure.Streak(today - 1, 4, today) == 5 && DailyFigure.Streak(today - 2, 4, today) == 1 && DailyFigure.Streak(today, 4, today) == 4, "the streak counts days in a row");
        Require(DailyFigure.StreakBonus(7) == 3 && DailyFigure.StreakBonus(14) == 3 && DailyFigure.StreakBonus(6) == 0 && DailyFigure.StreakBonus(8) == 0 && DailyFigure.StreakBonus(0) == 0, "every seventh day in a row brings three stars");
        Require(DailyFigure.Alive(today - 1, 4, today) == 4 && DailyFigure.Alive(today, 5, today) == 5 && DailyFigure.Alive(today - 2, 4, today) == 0 && DailyFigure.Alive(int.MinValue, 0, today) == 0, "a streak is alive until a day is missed");

        // Reminder: early evening, the next three days, none on a day already done.
        var morning = new DateTime(2026, 12, 26, 9, 30, 0); int day = DailyFigure.Day(morning);
        var plan = DailyReminder.Plan(morning, day - 1, 4);
        Require(plan.Count == 3 && plan[0].At == new DateTime(2026, 12, 26, 18, 0, 0) && plan[1].At == plan[0].At.AddDays(1) && plan[2].At == plan[0].At.AddDays(2), "three notes at six in the evening from today");
        Require(plan[0].Title == "Keep your 4-day streak" && plan[0].Text.Contains("5 days") && plan[1].Title == "Today's figure is ready" && plan[2].Title == plan[1].Title, "only the first note keeps a streak");
        var doneToday = DailyReminder.Plan(morning, day, 5);
        Require(doneToday.Count == 3 && doneToday[0].At == new DateTime(2026, 12, 27, 18, 0, 0) && doneToday[0].Title == "Keep your 5-day streak", "a day done skips today's note");
        var evening = DailyReminder.Plan(new DateTime(2026, 12, 26, 18, 30, 0), int.MinValue, 0);
        Require(evening.Count == 3 && evening[0].At == new DateTime(2026, 12, 27, 18, 0, 0) && evening.All(n => n.Title == "Today's figure is ready"), "after six the first note waits for tomorrow");
        var bonus = DailyReminder.Plan(morning, day - 1, 6);
        Require(bonus[0].Text.Contains("7 days") && bonus[0].Text.Contains("3 bonus stars"), "the note before a seventh day tells about the bonus");
        Require(DailyReminder.Plan(morning, day - 1, 4).All(n => n.Title.Length <= 40 && n.Text.Length <= 90), "notes are short enough for one line and two");
        var second = DailyReminder.Plan(morning, day - 1, 1);
        Require(second[0].Title == "Today's figure is ready" && second[0].Text.Contains("2 days in a row"), "a one-day streak gets no streak title");

        // Free build: plenty of every listed brick in every colour, never complete.
        var free = FreeBuild.Create(SpatialCatalog.Standard);
        Require(free != null && free.Name == FreeBuild.Name && catalog.All(p => p.Name != free.Name), "free build is a puzzle of its own");
        int inks = Enum.GetValues(typeof(Ink)).Length;
        int stands = FreeBuild.Shapes.Count(FreeBuild.IsStand);
        Require(stands == 2 && free.Spatial.Supply.Count == (FreeBuild.Shapes.Length - stands) * inks + stands && free.Spatial.Supply.All(s => s.Count == FreeBuild.Each), $"free build has {FreeBuild.Each} of {FreeBuild.Shapes.Length} kinds in {inks} colours, stands in clear only");
        Require(free.Spatial.Supply.Where(s => s.Key == "Stand" || s.Key == "TallStand").All(s => s.Ink == Ink.Clear) && FreeBuild.InkFor(Shape.Stand, Ink.Red) == Ink.Clear && FreeBuild.InkFor(Shape.One, Ink.Gold) == Ink.Gold, "a stand is always clear");
        Require(SpecialInks.All.All(SpecialInks.IsSpecial) && !SpecialInks.IsSpecial(Ink.Pink) && SpecialInks.StarsFor(Ink.Gold) == 50 && SpecialInks.StarsFor(Ink.Clear) == 100 && SpecialInks.StarsFor(Ink.Glitter) == 150 && SpecialInks.StarsFor(Ink.Red) == 0, "gold, clear and glitter cost 50, 100 and 150 stars");
        Require(!SpecialInks.Unlocked(Ink.Gold, 49) && SpecialInks.Unlocked(Ink.Gold, 50) && SpecialInks.Unlocked(Ink.Red, 0) && SpecialInks.Next(0) == Ink.Gold && SpecialInks.Next(120) == Ink.Glitter && SpecialInks.Next(150) == null, "special colours open in order");
        Require(SpecialInks.Opened(49, 51) == Ink.Gold && SpecialInks.Opened(50, 99) == null && SpecialInks.Opened(140, 150) == Ink.Glitter && SpecialInks.Opened(10, 10) == null, "the star that opens a colour is found");
        Require(new Part(Shape.Stand, Ink.Clear).Height == 9 && new Part(Shape.TallStand, Ink.Clear).Height == 18 && new Part(Shape.Stand, Ink.Clear).Width == 1 && new Part(Shape.Stand, Ink.Clear).Depth == 1 && new Part(Shape.Stand, Ink.Clear).StudAt(0, 0) && new Part(Shape.Stand, Ink.Clear).SocketAt(0, 0), "stands are 1x1 poles three and six bricks tall, a stud on top, a socket below");
        Require(FreeBuild.Shapes.Distinct().Count() == FreeBuild.Shapes.Length, "free build lists each kind once");
        Require(FreeBuild.Shapes.Length == Enum.GetValues(typeof(Shape)).Length, $"free build offers every kind of brick ({FreeBuild.Shapes.Length})");
        var named = FreeBuild.Create(SpatialCatalog.Standard, FreeBuild.Name + " #2");
        Require(named != null && named.Name == FreeBuild.Name + " #2" && named.Spatial.Supply.Count == free.Spatial.Supply.Count, "each of the player's builds is a sandbox under its own name");
        // A save read for a picture lists its parts without a build to check them against.
        var drawn = new List<SpatialPart>();
        Require(SpatialBuildSave.TryReadParts("2|", SpatialCatalog.Standard, drawn) && drawn.Count == 0 && !SpatialBuildSave.TryReadParts("2|1,!!!!,0,0,0,0,0", SpatialCatalog.Standard, drawn) && drawn.Count == 0, "a save reads into parts, and a broken one into none");
        Require(FreeBuild.CleanName("  My   castle ") == "My castle" && FreeBuild.CleanName("Замок №1") == "Замок 1" && FreeBuild.CleanName("Café") == "Café", "a build name keeps letters the fonts draw, with single spaces");
        Require(FreeBuild.CleanName("<b>Big</b>\nhouse\t!") == "bBig/b house !" && FreeBuild.CleanName("Rocket \U0001F680") == "Rocket" && FreeBuild.CleanName(" \n ") == "" && FreeBuild.CleanName(null) == "", "a build name has no markup, line breaks or emoji");
        Require(FreeBuild.CleanName(new string('a', 40)).Length == FreeBuild.NameLength && FreeBuild.CleanName("abcdefghijklmnopqrs tuvw") == "abcdefghijklmnopqrs", "a build name is at most " + FreeBuild.NameLength + " letters, with no space left at the end");
        var labels = FreeBuild.Shapes.Select(s => new Part(s, Ink.Red).TrayLabel).ToList();
        Require(labels.Distinct().Count() == labels.Count, "every kind in free build has its own caption: " + string.Join(", ", labels.GroupBy(l => l).Where(g => g.Count() > 1).Select(g => g.Key)));
        // A stand holds a brick up in the air; without it the brick has nothing to sit on.
        var stand = free.Spatial.CreateBuild();
        Require(SpatialCatalog.Standard.TryCreate("Stand", 1, Ink.Clear, new SpatialPose(new SpatialPoint(0, 0, 0), 0), out var pole) && stand.Place(pole), "a stand stands on the floor");
        Require(stand.TryPreviewPlace("Square", Ink.Yellow, new SpatialPose(new SpatialPoint(50, 288, 50), 0), 120, out var bird) && bird.Pose.Position.Y == 288 && stand.Place(bird), "a brick sits on the stand, three bricks up");
        Require(stand.TryPreviewPlace("TallStand", Ink.Clear, new SpatialPose(new SpatialPoint(300, 0, 0), 0), 60, out var tall) && stand.Place(tall) && tall.Pose.Position.Y == 0, "a tall stand stands beside it");
        var nothing = free.Spatial.CreateBuild();
        Require(SpatialCatalog.Standard.TryCreate("One", 1, Ink.Red, new SpatialPose(new SpatialPoint(0, 0, 0), 0), out var foot) && nothing.Place(foot) && !nothing.TryPreviewPlace("Square", Ink.Yellow, new SpatialPose(new SpatialPoint(250, 288, 250), 0), 120, out _), "no brick floats without a stand");
        var sandbox = free.Spatial.CreateBuild();
        int placed = 0;
        foreach (var shape in new[] { Shape.Four, Shape.Two, Shape.SlopeTwo })
        {
            Require(SpatialCatalog.Standard.TryCreate(shape.ToString(), placed + 1, Ink.Blue, new SpatialPose(new SpatialPoint(200, 0, 50), 0), out var first), "free build makes a " + shape);
            if (placed == 0) { Require(sandbox.Place(first), "the first brick stands anywhere in free build"); placed++; }
            else if (sandbox.TryPreviewPlace(shape.ToString(), Ink.Blue, new SpatialPose(new SpatialPoint(200, 96, 50), 0), 300, out var on) && sandbox.Place(on)) placed++;
        }
        Require(placed >= 2 && !free.Spatial.IsComplete(sandbox), $"bricks snap together in free build ({placed})");
        Require(SpatialBuildSave.TryEncode(sandbox, out var raw) && SpatialBuildSave.RestoreLatest(raw, null, free.Spatial.CreateBuild()) == SpatialSaveSource.Primary, "a free build saves and loads");
    }
}
