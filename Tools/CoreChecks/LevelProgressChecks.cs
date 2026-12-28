using System;
using System.Linq;
using Brickora.Core;

internal static class LevelProgressChecks
{
    static void Require(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
    public static void Run()
    {
        Require(StarRating.Compute(0,3)==3&&StarRating.Compute(1,3)==2&&StarRating.Compute(2,3)==1,"small level stars");
        Require(StarRating.Compute(int.MaxValue,3)==1&&StarRating.Compute(0,0)==3,"stars stay between one and three");
        Require(StarRating.Compute(1,37)==2&&StarRating.Compute(2,37)==2&&StarRating.Compute(3,37)==1&&StarRating.Compute(1,40)==2&&StarRating.Compute(3,120)==1,"every hint costs: one or two keep two stars, three leave one");
        Require(StarRating.Compute(1,10)==2&&StarRating.Compute(2,10)==1&&StarRating.Compute(2,16)==2,"on a small figure one hint keeps two stars");
        for(int bricks=1;bricks<=1024;bricks*=2)
            Require(Enumerable.Range(0,bricks).All(h=>StarRating.Compute(h,bricks)>=StarRating.Compute(h+1,bricks)),$"more hints never add stars ({bricks} bricks)");
        foreach(int levels in new[]{0,1,8,9,12,13,56,84,85,120,121,168,169})
            Require(Enumerable.Range(0,Worlds.Count(levels)).Sum(w=>Worlds.Length(w,levels))==levels,$"worlds cover {levels} levels once");
        Require(Worlds.Size==12&&Worlds.Of(0)==0&&Worlds.Of(11)==0&&Worlds.Of(12)==1&&Worlds.Start(1)==12&&Worlds.Count(168)==Worlds.Styles&&Worlds.Count(169)==Worlds.Styles+1,"world boundaries: fourteen worlds of twelve");
        Require(Enumerable.Range(0,21).Select(Worlds.Name).Distinct().Count()==21,"world names stay unique when styles repeat");
    }
}
