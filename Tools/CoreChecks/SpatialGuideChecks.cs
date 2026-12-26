using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Brickora.Core;

// Staged V2 levels, the build guide (alignment, stage progress, hints) and
// drag-preview performance on large figures.
internal static class SpatialGuideChecks
{
    static void Require(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }
    static void Quiet(bool ok, string label) { if (!ok) throw new Exception(label); }

    // Same model under a whole-model rotation and translation.
    static SpatialPart Moved(SpatialPart part, int orientation, SpatialPoint offset, int id)
    {
        var o = SpatialOrientation.All[orientation];
        var pose = new SpatialPose(SpatialGuide.Rotate(o, part.Pose.Position) + offset, SpatialGuide.Compose(orientation, part.Pose.OrientationIndex));
        Quiet(part.Definition.TryCreate(id, part.Ink, pose, out var moved), "transform part");
        return moved;
    }

    public static void Run(IReadOnlyList<Puzzle> catalog)
    {
        // Composition table agrees with applying the two rotations in turn.
        var probe = new SpatialPoint(3, -7, 11);
        for (int a = 0; a < 24; a++)
            for (int b = 0; b < 24; b++)
                Quiet(SpatialOrientation.All[SpatialGuide.Compose(a, b)].Transform(probe).Equals(
                    SpatialOrientation.All[a].Transform(SpatialOrientation.All[b].Transform(probe))), "orientation composition");
        Console.WriteLine("PASS orientation composition table (576 pairs)");

        var staged = catalog.Where(p => p.Spatial != null && p.Spatial.Stages.Count > 1).ToList();
        Require(staged.Count >= 5, "at least five staged figures ship");
        Require(staged.Max(p => p.PartCount) >= 500, "a 500+ part figure ships");

        int guided = 0;
        foreach (var level in catalog)
        {
            Quiet(SpatialPuzzle.TryFromLegacy(level, out var puzzle), "spatial puzzle " + level.Name);
            // Stage ranges tile the target in order; every stage prefix is connected.
            int next = 0;
            foreach (var stage in puzzle.Stages) { Quiet(stage.Start == next && stage.Count > 0, "stage ranges " + level.Name); next += stage.Count; }
            Quiet(next == puzzle.Target.Count, "stages cover target " + level.Name);
            for (int s = 0; s < puzzle.Stages.Count; s++)
            {
                var prefix = puzzle.Target.Take(puzzle.Stages[s].Start + puzzle.Stages[s].Count).Select(p => p.Connectors).ToArray();
                Quiet(SpatialConnectivity.TryBuild(prefix, out var graph) && graph.IsConnected, "stage prefix connected " + level.Name);
            }
            if (level.Spatial != null)
            {
                string text = SpatialLevelFile.Encode(puzzle);
                Quiet(SpatialLevelFile.TryDecode(text, SpatialCatalog.Standard, out var again, out _) &&
                    again.Target.Count == puzzle.Target.Count && again.Stages.Select(x => x.Name + x.Count).SequenceEqual(puzzle.Stages.Select(x => x.Name + x.Count)) &&
                    SpatialLevelFile.Encode(again) == text, "V2 round trip " + level.Name);
            }

            // Guided build: place the first part under a whole-model rotation
            // and offset, then only follow hints. Stage progress never skips.
            int orientation = (level.Name.Length * 7) % 24;
            var offset = new SpatialPoint(1300, 96, -700);
            var build = puzzle.CreateBuild();
            var guide = new SpatialGuide(puzzle);
            Quiet(build.Place(Moved(puzzle.Target[0], orientation, offset, 1)), "rotated first part " + level.Name);
            int lastStage = 0;
            while (build.Parts.Count < puzzle.Target.Count)
            {
                var state = guide.Evaluate(build.Parts);
                Quiet(state.Aligned && state.Matched == build.Parts.Count, "aligned guided build " + level.Name);
                Quiet(state.Stage >= lastStage, "stage progress monotonic " + level.Name);
                lastStage = state.Stage;
                Quiet(guide.TryHint(build, state, out var hint) && guide.MissingPoses(state, hint.Definition.Key, hint.Ink).Contains(hint.Pose) && build.Place(hint), "hint places a part " + level.Name + " at " + build.Parts.Count);
            }
            Quiet(puzzle.IsComplete(build), "guided build completes " + level.Name);
            var finalState = guide.Evaluate(build.Parts);
            Quiet(puzzle.Target.All(t => guide.MissingPoses(finalState, t.Definition.Key, t.Ink).Count == 0), "nothing missing when complete " + level.Name);
            Quiet(finalState.Aligned && finalState.Matched == puzzle.Target.Count && finalState.Stage == puzzle.Stages.Count - 1 &&
                finalState.StageMatched == finalState.StageCount, "complete state " + level.Name);
            guided++;
        }
        Console.WriteLine("PASS hint-only guided build from a rotated start: " + guided + "/" + catalog.Count + " levels");

        // Stage boundaries and misplaced parts on the largest figure.
        var fortress = staged.OrderByDescending(p => p.PartCount).First().Spatial;
        var fortressGuide = new SpatialGuide(fortress);
        var partial = fortress.CreateBuild();
        int firstStage = fortress.Stages[0].Count;
        foreach (var part in fortress.Target.Take(firstStage)) Quiet(partial.Place(part), "first stage fixture");
        var boundary = fortressGuide.Evaluate(partial.Parts);
        Require(boundary.Aligned && boundary.Stage == 1 && boundary.StageMatched == 0 && boundary.StageCount == fortress.Stages[1].Count,
            "finishing a stage advances to the next one");
        Require(fortressGuide.TryHint(partial, boundary, out var stageHint) &&
            fortress.Target.Skip(firstStage).Take(fortress.Stages[1].Count).Any(t => t.Pose.Equals(stageHint.Pose) && t.Definition == stageHint.Definition),
            "hint comes from the current stage");

        // A legal part in the wrong place is reported, not silently accepted.
        SpatialPart wrong = null;
        foreach (var t in fortress.Target.Skip(firstStage))
        {
            var shifted = new SpatialPose(t.Pose.Position + new SpatialPoint(0, 0, 100), t.Pose.OrientationIndex);
            if (partial.Catalog.TryCreate(t.Definition.Key, partial.NextId, t.Ink, shifted, out var candidate) && partial.CanPlace(candidate) &&
                !fortress.Target.Any(x => x.Definition == candidate.Definition && x.Ink == candidate.Ink && x.Pose.Equals(candidate.Pose)))
            { wrong = candidate; break; }
        }
        Require(wrong != null && partial.Place(wrong), "misplacement fixture");
        var mismatch = fortressGuide.Evaluate(partial.Parts);
        Require(!mismatch.Aligned && mismatch.Misplaced.Count == 1 && mismatch.Misplaced[0] == wrong.Id && mismatch.Matched == firstStage,
            "misplaced part identified");
        Require(partial.Remove(wrong.Id) && fortressGuide.Evaluate(partial.Parts).Aligned, "removing it restores alignment");

        // Invalid V2 files are rejected with a reason.
        string good = SpatialLevelFile.Encode(staged.First(p => p.Name == "Brick Robot").Spatial);
        var lines = good.Split('\n');
        foreach (var (bad, label) in new[]
        {
            (good.Replace(",Black,", ",Grey,"), "unknown colour"),
            (good.Replace("Wide", "Huge"), "unknown part key"),
            (lines[0] + "\n" + lines[1], "no stages"),
            (lines[0] + "\n../evil\n" + string.Join("\n", lines.Skip(2)), "bad level name"),
            (lines[0] + "\n" + lines[1] + "\n" + lines[2] + "\n" + lines[4], "stage that does not attach"),
            (good + "\n" + lines[2], "duplicate (colliding) stage"),
        })
            Require(!SpatialLevelFile.TryDecode(bad, SpatialCatalog.Standard, out _, out var reason) && reason.Length > 0, "V2 rejects " + label);

        // Performance: drag previews over the largest figure with one part
        // left. Previously every frame rebuilt all open connectors and fully
        // validated each candidate (O(n^2)).
        var big = fortress.CreateBuild();
        Quiet(big.TryRestore(fortress.Target.Take(fortress.Target.Count - 1)), "large fixture");
        var last = fortress.Target[fortress.Target.Count - 1];
        var rng = new Random(17);
        var watch = Stopwatch.StartNew();
        int frames = 300, valid = 0;
        for (int i = 0; i < frames; i++)
        {
            var jitter = new SpatialPoint(rng.Next(-150, 151), rng.Next(-60, 61), rng.Next(-150, 151));
            if (big.TryPreviewPlace(last.Definition.Key, last.Ink, new SpatialPose(last.Pose.Position + jitter, last.Pose.OrientationIndex), 155, out _)) valid++;
        }
        watch.Stop();
        double perFrame = watch.Elapsed.TotalMilliseconds / frames;
        Console.WriteLine($"Drag preview on {big.Parts.Count}-part figure: {perFrame:0.00} ms/frame ({valid}/{frames} snapped)");
        Require(valid > 0 && perFrame < 8, "drag preview stays within a frame budget on the largest figure");

        watch.Restart();
        var evaluations = 0;
        var timing = new SpatialGuide(fortress);
        for (int i = 0; i < 20; i++) { timing.Evaluate(big.Parts); evaluations++; }
        double perEval = watch.Elapsed.TotalMilliseconds / evaluations;
        Console.WriteLine($"Guide evaluation on {big.Parts.Count}-part figure: {perEval:0.00} ms");
        Require(perEval < 50, "guide evaluation is fast enough to run after every edit");

        // Full-size assembly at the new limit: placement and undo stay cheap.
        var tower = new List<SpatialPart>();
        for (int i = 0; i < SpatialAssembly.MaxParts; i++)
        {
            int layer = i / 4, slot = i % 4;
            bool across = layer % 2 == 1;
            int turned = Enumerable.Range(0, 24).First(k => SpatialOrientation.All[k].Y == ConnectorFace.PositiveY && SpatialOrientation.All[k].Z == ConnectorFace.PositiveX);
            // 4x4 courses of 1x4 bricks, alternating direction.
            var position = across ? new SpatialPoint(200, layer * 96, slot * 100 + 50) : new SpatialPoint(slot * 100 + 50, layer * 96, 200);
            Quiet(SpatialCatalog.Standard.TryCreate("Four", i + 1, (Ink)(layer % 8), new SpatialPose(position, across ? turned : 0), out var brick), "tower brick");
            tower.Add(brick);
        }
        Quiet(SpatialPuzzle.TryCreate("Limit Tower", SpatialCatalog.Standard, tower, out var limit), "1024-part figure is valid");
        var full = limit.CreateBuild();
        watch.Restart();
        foreach (var part in limit.Target) Quiet(full.Place(part), "place at scale");
        double placeAll = watch.Elapsed.TotalMilliseconds;
        Quiet(full.Undo() && full.Redo() && limit.IsComplete(full), "undo/redo at scale");
        Quiet(SpatialBuildSave.TryEncode(full, out var save) && SpatialBuildSave.TryLoad(save, limit.CreateBuild()), "save at scale");
        Console.WriteLine($"Placed {SpatialAssembly.MaxParts} parts one by one in {placeAll:0} ms (save {save.Length} chars)");
        Require(placeAll / SpatialAssembly.MaxParts < 20, "average placement under 20 ms at the 1024-part limit");
        Require(full.NextId == 0 && !full.TryPreviewPlace("One", Ink.Red, new SpatialPose(new SpatialPoint(0, 99999, 0)), 1e6, out _), "part limit enforced");
    }
}
