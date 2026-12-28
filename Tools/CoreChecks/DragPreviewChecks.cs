using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Brickora.Core;

// Drag previews over big figures: what one finger move costs when the game
// asks for several snaps (the plane, the surface, the magnet, the last pose).
internal static class DragPreviewChecks
{
    static void Require(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }
    static void Quiet(bool ok, string label) { if (!ok) throw new Exception(label); }

    // The quick placement check (only the new part's own connectors, pieces
    // and volumes) must answer exactly as a rebuild of the whole figure.
    static int agreeTrue, agreeFalse, onFloorOnly;
    static void Same(SpatialAssembly a, SpatialPart part, string label)
    {
        bool quick = a.CanPlace(part), full = a.CanPlaceFull(part);
        if (quick != full) throw new Exception($"quick placement check disagrees ({label}): quick {quick}, full {full}, part {part.Definition?.Key} at {part.Pose.Position.X},{part.Pose.Position.Y},{part.Pose.Position.Z}");
        if (full) agreeTrue++; else agreeFalse++;
    }
    static void SameMove(SpatialAssembly a, int id, SpatialPart part, string label)
    {
        bool quick = a.CanMove(id, part), full = a.CanMoveFull(id, part);
        if (quick != full) throw new Exception($"quick move check disagrees ({label}): quick {quick}, full {full}");
        if (full) agreeTrue++; else agreeFalse++;
    }
    // Poses that matter: every connector of the figure (free or taken)
    // against every connector of the part, a layer or a stud off, on the
    // floor beside the figure and a layer below it.
    static IEnumerable<SpatialPose> Poses(IReadOnlyList<SpatialPart> parts, SpatialPartDefinition definition, Random rng, int count)
    {
        long floor = parts.Count == 0 ? 0 : parts.Min(p => SpatialAssembly.Bottom(p));
        var all = parts.SelectMany(p => p.Connectors).ToList();
        for (int i = 0; i < count; i++)
        {
            int orientation = rng.Next(4) == 0 ? rng.Next(24) : (parts.Count > 0 ? parts[rng.Next(parts.Count)].Pose.OrientationIndex : 0);
            var turned = SpatialOrientation.All[orientation];
            var local = definition.Connectors.Select(c => turned.Transform(c)).ToList();
            SpatialPoint at;
            int kind = rng.Next(10);
            if (all.Count > 0 && local.Count > 0 && kind < 7)
            {
                var a = all[rng.Next(all.Count)];
                var match = local.Where(b => a.Compatible(b)).ToList();
                var b = match.Count > 0 ? match[rng.Next(match.Count)] : local[rng.Next(local.Count)];
                at = a.Position - b.Position;
                if (kind == 6) at += new SpatialPoint(rng.Next(-1, 2) * SpatialCatalog.UnitsPerStud, rng.Next(-1, 2) * SpatialCatalog.UnitsPerLayer, rng.Next(-1, 2) * SpatialCatalog.UnitsPerStud);
            }
            else
            {
                var near = parts.Count > 0 ? parts[rng.Next(parts.Count)].Pose.Position : new SpatialPoint(0, 0, 0);
                at = new SpatialPoint(near.X + rng.Next(-3, 4) * SpatialCatalog.UnitsPerStud, near.Y, near.Z + rng.Next(-3, 4) * SpatialCatalog.UnitsPerStud);
                // Put the part's bottom on the floor, or a layer under it.
                if (definition.TryCreate(1, Ink.Red, new SpatialPose(at, orientation), out var probe))
                    at += new SpatialPoint(0, floor - SpatialAssembly.Bottom(probe) - (kind == 9 ? SpatialCatalog.UnitsPerLayer : 0), 0);
            }
            yield return new SpatialPose(at, orientation);
        }
    }

    static void Differential(IReadOnlyList<Puzzle> catalog)
    {
        var rng = new Random(5);
        int states = 0;
        foreach (var level in catalog)
        {
            if (!SpatialPuzzle.TryFromLegacy(level, out var puzzle)) continue;
            var target = puzzle.Target;
            int budget = target.Count > 200 ? 60 : 150;
            var definitions = target.Select(p => p.Definition).Distinct().ToList();
            for (int round = 0; round < 3; round++)
            {
                // A prefix of the build order, or a random subset: a subset
                // is often several pieces that only stand side by side.
                IEnumerable<SpatialPart> chosen = round == 0
                    ? target.Take(rng.Next(target.Count + 1))
                    : target.Where(_ => rng.NextDouble() < (round == 1 ? .75 : .4));
                var a = new SpatialAssembly();
                if (!a.TryRestore(chosen)) continue;
                states++;
                var parts = a.Parts;
                int nextId = parts.Count == 0 ? 1 : parts.Max(p => p.Id) + 1;
                bool pieces = !a.Graph.IsConnected;
                foreach (var definition in definitions.OrderBy(_ => rng.Next()).Take(3))
                    foreach (var pose in Poses(parts, definition, rng, budget / 3))
                    {
                        int id = parts.Count > 0 && rng.Next(40) == 0 ? parts[rng.Next(parts.Count)].Id : nextId;
                        if (!definition.TryCreate(id, (Ink)rng.Next(8), pose, out var part)) continue;
                        int before = agreeTrue;
                        Same(a, part, level.Name);
                        if (pieces && agreeTrue > before && !Joins(a, part)) onFloorOnly++;
                    }
                // Moving one part of the snapshot somewhere else.
                if (parts.Count >= 2)
                    for (int m = 0; m < 3; m++)
                    {
                        var moving = parts[rng.Next(parts.Count)];
                        foreach (var pose in Poses(parts, moving.Definition, rng, budget / 3))
                        {
                            if (pose.Equals(moving.Pose) || !moving.Definition.TryCreate(moving.Id, moving.Ink, pose, out var part)) continue;
                            SameMove(a, moving.Id, part, level.Name + " move");
                        }
                    }
            }
        }

        // Hand-made corners: two studs on one spot (a socket there would have
        // two mates), duplicate or invalid connectors, an empty volume.
        var odd = new SpatialAssembly();
        var stud = new SpatialConnector(new SpatialPoint(50, 32, 50), ConnectorFace.PositiveY, ConnectorKind.Stud);
        var socket = new SpatialConnector(new SpatialPoint(50, 32, 50), ConnectorFace.NegativeY, ConnectorKind.Socket);
        SpatialBounds Box(long x, long y, long z) => new SpatialBounds(new SpatialPoint(x, y, z), new SpatialPoint(x + 100, y + 32, z + 100));
        Quiet(odd.TryRestore(new[] { new SpatialPart(1, new[] { Box(0, 0, 0) }, new[] { stud }), new SpatialPart(2, new[] { Box(100, 0, 0) }, new[] { stud }) }), "two studs on one spot");
        Same(odd, new SpatialPart(3, new[] { Box(0, 32, 0) }, new[] { socket }), "socket with two mates");
        Same(odd, new SpatialPart(3, new[] { Box(0, 32, 300) }, new[] { socket, socket }), "duplicate connectors");
        Same(odd, new SpatialPart(3, new[] { Box(0, 0, 300) }, new[] { new SpatialConnector(new SpatialPoint(0, 0, 0), (ConnectorFace)9, ConnectorKind.Stud) }), "invalid connector");
        Same(odd, new SpatialPart(3, new[] { Box(0, 0, 300), default(SpatialBounds) }, Array.Empty<SpatialConnector>()), "empty volume");
        Same(odd, new SpatialPart(3, new[] { Box(0, 0, 300) }, Array.Empty<SpatialConnector>()), "beside on the floor");
        Same(odd, new SpatialPart(3, new[] { Box(0, 64, 300) }, Array.Empty<SpatialConnector>()), "floating beside");
        Same(odd, new SpatialPart(3, new[] { Box(0, -32, 300) }, Array.Empty<SpatialConnector>()), "below the floor");
        Same(odd, new SpatialPart(3, new[] { Box(50, 0, 0) }, Array.Empty<SpatialConnector>()), "overlapping");
        Same(odd, new SpatialPart(2, new[] { Box(0, 0, 300) }, Array.Empty<SpatialConnector>()), "taken id");
        var far = new SpatialPoint(long.MaxValue - 300, long.MinValue + 300, 0);
        Same(odd, new SpatialPart(3, new[] { new SpatialBounds(far, new SpatialPoint(long.MaxValue - 100, long.MinValue + 400, 100)) }, Array.Empty<SpatialConnector>()), "extreme coordinates");
        Same(new SpatialAssembly(), new SpatialPart(1, new[] { Box(0, 0, 0) }, new[] { stud }), "first part");
        Require(agreeTrue > 1000 && agreeFalse > 1000 && onFloorOnly > 20,
            $"quick placement check agrees with the full rebuild ({agreeTrue} fit, {agreeFalse} rejected, {onFloorOnly} only standing on the floor; {states} snapshots)");
    }
    static bool Joins(SpatialAssembly a, SpatialPart part)
    {
        foreach (var c in part.Connectors)
            foreach (var p in a.Parts)
                foreach (var e in p.Connectors)
                    if (c.Mates(e)) return true;
        return false;
    }

    public static void Run(IReadOnlyList<Puzzle> catalog)
    {
        Differential(catalog);
        var staged = catalog.Where(p => p.Spatial != null && p.Spatial.Stages.Count > 1).ToList();
        var fortress = staged.OrderByDescending(p => p.PartCount).First().Spatial;

        // Placing the last part, five asks per finger move as the game does.
        var big = fortress.CreateBuild();
        Quiet(big.TryRestore(fortress.Target.Take(fortress.Target.Count - 1)), "large fixture");
        var last = fortress.Target[fortress.Target.Count - 1];
        var drag = new SpatialDragSession(big);
        Quiet(drag.BeginPlace(1, last.Definition.Key, last.Ink), "begin place");
        var rng = new Random(23);
        int moves = 200, snapped = 0;
        var up = new SpatialPoint(0, SpatialCatalog.UnitsPerLayer, 0);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < moves; i++)
        {
            var jitter = new SpatialPoint(rng.Next(-150, 151), rng.Next(-60, 61), rng.Next(-150, 151));
            var desired = new SpatialPose(last.Pose.Position + jitter, last.Pose.OrientationIndex);
            bool any = drag.Update(1, desired, 155);
            any |= drag.Update(1, new SpatialPose(desired.Position + up, desired.OrientationIndex), 155);
            any |= drag.Update(1, new SpatialPose(desired.Position - up, desired.OrientationIndex), 155);
            any |= drag.Update(1, last.Pose, 40);
            any |= drag.Update(1, desired, 155);
            if (any) snapped++;
        }
        watch.Stop();
        double place = watch.Elapsed.TotalMilliseconds / moves;
        Console.WriteLine($"Finger move placing on {big.Parts.Count}-part figure: {place:0.00} ms ({snapped}/{moves} snapped)");

        // Moving a part in the middle of the finished figure.
        var whole = fortress.CreateBuild();
        Quiet(whole.TryRestore(fortress.Target), "whole fixture");
        var middle = fortress.Target[fortress.Target.Count / 2];
        var moveDrag = new SpatialDragSession(whole);
        Quiet(moveDrag.BeginMove(1, middle.Id), "begin move");
        int moved = 0;
        watch.Restart();
        for (int i = 0; i < moves; i++)
        {
            var jitter = new SpatialPoint(rng.Next(-150, 151), rng.Next(-60, 61), rng.Next(-150, 151));
            var desired = new SpatialPose(middle.Pose.Position + jitter, middle.Pose.OrientationIndex);
            bool any = moveDrag.Update(1, desired, 155);
            any |= moveDrag.Update(1, new SpatialPose(desired.Position + up, desired.OrientationIndex), 155);
            any |= moveDrag.Update(1, new SpatialPose(desired.Position - up, desired.OrientationIndex), 155);
            any |= moveDrag.Update(1, desired, 155);
            if (any) moved++;
        }
        watch.Stop();
        double move = watch.Elapsed.TotalMilliseconds / moves;
        Console.WriteLine($"Finger move moving a part of the {whole.Parts.Count}-part figure: {move:0.00} ms ({moved}/{moves} snapped)");
        Require(snapped > 0 && place < 8, "placing over the largest figure stays within a frame budget");
        Require(moved > 0 && move < 8, "moving a part of the largest figure stays within a frame budget");
    }
}
