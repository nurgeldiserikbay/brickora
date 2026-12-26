using System;
using System.IO;
using System.Linq;
using Brickora.Core;

internal static class AdPolicyChecks
{
    static void Require(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }
    public static void Run()
    {
        var p = new AdPolicy(0);
        for (int i = 0; i < 20; i++) p.LevelFinished();
        Require(!p.MayShowBreak(Worlds.Size - 1, 9999), "no ad break in the first world");
        Require(!p.MayShowBreak(Worlds.Size, 60), "no ad break right after launch");
        Require(p.MayShowBreak(Worlds.Size, 200), "ad break allowed after enough play");
        p.BreakShown(200);
        Require(!p.MayShowBreak(Worlds.Size + 1, 9999), "a break needs new finished levels");
        for (int i = 0; i < AdPolicy.LevelsBetween; i++) p.LevelFinished();
        Require(!p.MayShowBreak(Worlds.Size + 4, 300), "a break needs time since the last one");
        p.RewardWatched(500);
        Require(!p.MayShowBreak(Worlds.Size + 4, 600) && p.MayShowBreak(Worlds.Size + 4, 801), "no break soon after a rewarded video");
        p.AdsRemoved = true; Require(!p.MayShowBreak(Worlds.Size + 4, 9999), "ads can be removed"); p.AdsRemoved = false;
        int shown = 0; for (double now = 1000; now < 90000; now += 60) { p.LevelFinished(); if (p.MayShowBreak(Worlds.Size + 20, now)) { p.BreakShown(now); shown++; } }
        Require(shown == AdPolicy.PerSession - 1, "a session has a limit");
        Require(!AdPolicy.MayOfferStar(3, false) && AdPolicy.MayOfferStar(2, false) && !AdPolicy.MayOfferStar(1, true) && !AdPolicy.MayOfferStar(0, false), "a star video is offered only when a star is missing");
    }

    // Every redrawn level replaces a shipped one and can be built hint by hint.
    public static void Remakes(string root, System.Collections.Generic.IReadOnlyList<Puzzle> shipped)
    {
        var redrawn = Directory.GetFiles(Path.Combine(root, "Assets", "Brickora", "Resources", "BrickoraRemakes"), "*.txt")
            .Select(f => LevelFile.TryDecode(File.ReadAllText(f), out var p, out var error) ? p : throw new Exception(f + ": " + error)).ToArray();
        var final = LevelFile.Upgrade(shipped, redrawn);
        if (Environment.GetEnvironmentVariable("BRICKORA_STATS") == "1")
            for (int i = 0; i < final.Length; i++) { var s = final[i].Spatial; Console.WriteLine($"STAT {i + 1,3} {final[i].Name,-22} parts {s?.Target.Count ?? final[i].PartCount,4} kinds {s?.Supply.Count ?? 0,3} stages {s?.Stages.Count ?? 0}"); }
        Require(final.Select(p => p.Name).SequenceEqual(shipped.Select(p => p.Name)), "redrawn levels keep names and order");
        Require(redrawn.Select(p => p.Name).Distinct().Count() == redrawn.Length, "each level is redrawn once");
        Require(redrawn.All(final.Contains), redrawn.Length + " redrawn levels are used");
        SpatialGuideChecks.Run(final);
        WorldPlanChecks.Run(final);
        SpecialsChecks.Run(WorldPlan.Arrange(final));
    }
}
