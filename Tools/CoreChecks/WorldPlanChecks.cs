using System;
using System.Collections.Generic;
using System.Linq;
using Brickora.Core;

// Fourteen worlds, each a scene of twelve figures of one theme.
internal static class WorldPlanChecks
{
    static void Require(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }

    public static void Run(IReadOnlyList<Puzzle> catalog)
    {
        var planned = WorldPlan.Names.ToArray();
        Require(WorldPlan.All.Length == WorldPlan.Styles && WorldPlan.All.All(w => w.Levels.Length == Worlds.Size), "the plan has fourteen worlds of twelve");
        Require(planned.Distinct(StringComparer.OrdinalIgnoreCase).Count() == planned.Length, "every planned figure appears once");
        Require(WorldPlan.All.Select(w => w.Name).Distinct().Count() == WorldPlan.All.Length && WorldPlan.All.Select(w => w.Style).Distinct().Count() == WorldPlan.Styles, "worlds have their own names and looks");
        var names = new HashSet<string>(catalog.Select(p => p.Name));
        var missing = planned.Where(n => !names.Contains(n)).ToArray();
        Require(missing.Length == 0, "every planned figure is in the catalog" + (missing.Length > 0 ? ": missing " + string.Join(", ", missing) : ""));
        var unplanned = catalog.Select(p => p.Name).Except(planned).ToArray();
        Require(unplanned.Length == 0, "every figure has a place in a world" + (unplanned.Length > 0 ? ": " + string.Join(", ", unplanned) : ""));
        var arranged = WorldPlan.Arrange(catalog);
        Require(arranged.Select(p => p.Name).SequenceEqual(planned), $"the catalog plays in plan order ({arranged.Length} levels)");
        Require(Worlds.Count(arranged.Length) == WorldPlan.All.Length && Enumerable.Range(0, Worlds.Count(arranged.Length)).All(w => Worlds.Name(w) == WorldPlan.All[w].Name && Worlds.Style(w) == WorldPlan.All[w].Style), "world names and looks follow the plan");

        // Each scene: figures stand apart and fit a sensible ground.
        for (int w = 0; w < WorldPlan.All.Length; w++)
        {
            var sizes = new List<(double w, double d)>();
            for (int i = 0; i < Worlds.Size; i++)
            {
                var puzzle = arranged[Worlds.Start(w) + i];
                var spatial = puzzle.Spatial;
                if (spatial == null && !SpatialPuzzle.TryFromLegacy(puzzle, out spatial)) throw new Exception("No spatial model: " + puzzle.Name);
                var boxes = spatial.Target.SelectMany(p => p.Bounds).ToArray();
                sizes.Add(((boxes.Max(b => b.Max.X) - boxes.Min(b => b.Min.X)) / 100.0, (boxes.Max(b => b.Max.Z) - boxes.Min(b => b.Min.Z)) / 100.0));
            }
            var at = SceneLayout.Arrange(sizes);
            bool apart = true;
            for (int a = 0; a < at.Length; a++)
                for (int b = a + 1; b < at.Length; b++)
                    if (Math.Abs(at[a].x - at[b].x) < (sizes[a].w + sizes[b].w) / 2 && Math.Abs(at[a].z - at[b].z) < (sizes[a].d + sizes[b].d) / 2) apart = false;
            double width = Enumerable.Range(0, at.Length).Max(i => at[i].x + sizes[i].w / 2) - Enumerable.Range(0, at.Length).Min(i => at[i].x - sizes[i].w / 2);
            double depth = Enumerable.Range(0, at.Length).Max(i => at[i].z + sizes[i].d / 2) - Enumerable.Range(0, at.Length).Min(i => at[i].z - sizes[i].d / 2);
            Require(apart && width < depth * 3.2 && depth < width * 3.2, $"{WorldPlan.All[w].Name}: twelve figures stand apart on a {width:0} by {depth:0} ground");
        }
        // Any other set of sizes lays out without overlaps too.
        var random = new Random(7);
        for (int round = 0; round < 200; round++)
        {
            var sizes = Enumerable.Range(0, 1 + random.Next(14)).Select(_ => (1 + random.NextDouble() * 14, 1 + random.NextDouble() * 14)).ToArray();
            var at = SceneLayout.Arrange(sizes);
            for (int a = 0; a < at.Length; a++)
                for (int b = a + 1; b < at.Length; b++)
                    if (Math.Abs(at[a].x - at[b].x) < (sizes[a].Item1 + sizes[b].Item1) / 2 && Math.Abs(at[a].z - at[b].z) < (sizes[a].Item2 + sizes[b].Item2) / 2)
                        throw new Exception("Scene layout overlap in round " + round);
        }
        Require(true, "scene layout never overlaps (200 random sets)");
    }
}
