using System;
using Brickora.Core;

internal static class ReviewPolicyChecks
{
    static void Require(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }
    public static void Run()
    {
        Require(!ReviewPolicy.MayAsk(5, 3, 0, 0, 999), "no rating card before the sixth level");
        Require(ReviewPolicy.MayAsk(6, 3, 0, 0, 0) && ReviewPolicy.MayAsk(6, 2, 0, 0, 0), "the first card comes with the sixth level");
        Require(!ReviewPolicy.MayAsk(6, 1, 0, 0, 0) && !ReviewPolicy.MayAsk(9, 0, 0, 0, 0), "never after a level with one star");
        Require(ReviewPolicy.MayAsk(40, 3, 0, 0, 0), "a player who updates later is asked on the next good level");
        Require(!ReviewPolicy.MayAsk(24, 3, 1, 6, 999) && ReviewPolicy.MayAsk(25, 3, 1, 6, 7), "the second card comes with the 25th level");
        Require(!ReviewPolicy.MayAsk(25, 3, 1, 6, 6), "a week between two cards");
        Require(!ReviewPolicy.MayAsk(54, 3, 1, 40, 99) && ReviewPolicy.MayAsk(55, 3, 1, 40, 99), "a stretch of play between two cards");
        Require(!ReviewPolicy.MayAsk(59, 3, 2, 25, 99) && ReviewPolicy.MayAsk(60, 3, 2, 25, 99), "the third card comes with the 60th level");
        Require(!ReviewPolicy.MayAsk(500, 3, ReviewPolicy.Times, 60, 9999) && ReviewPolicy.Times == 3, "three cards at most");
        Require(!ReviewPolicy.MayAsk(500, 3, -1, 0, 9999), "a broken save asks nothing");
        // Played straight through, one good level a day: asked exactly at 6, 25 and 60.
        int asked = 0, at = 0, day = 0; string when = "";
        for (int completed = 1; completed <= 168; completed++)
            if (ReviewPolicy.MayAsk(completed, 3, asked, at, completed - day)) { asked++; at = completed; day = completed; when += completed + " "; }
        Require(when == "6 25 60 ", $"played through, the card comes at levels {when.Trim()}");
        // Ten good levels a day: the week counts too.
        asked = 0; at = 0; day = 0; when = "";
        for (int completed = 1; completed <= 168; completed++)
            if (ReviewPolicy.MayAsk(completed, 3, asked, at, completed / 10 - day)) { asked++; at = completed; day = completed / 10; when += completed + " "; }
        Require(when == "6 70 140 ", $"played fast, the card comes at levels {when.Trim()}");
    }
}
