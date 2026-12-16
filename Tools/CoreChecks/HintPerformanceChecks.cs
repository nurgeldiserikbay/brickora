using System;
using System.Collections.Generic;
using System.Linq;
using Brickora.Core;

internal static class HintPerformanceChecks
{
    // Frozen reference implementation: deliberately allocation-heavy.
    static bool Reference(Assembly game,out Brick next)
    {
        next=default;
        if(game.Complete)return false;
        var actual=new HashSet<Brick>(game.Bricks);
        var rotated=game.Puzzle.Target.ToArray();
        for(int turn=0;turn<4;turn++){
            int minX=rotated.Min(b=>b.X),minZ=rotated.Min(b=>b.Z);
            int width=rotated.Max(b=>b.X+b.W)-minX,depth=rotated.Max(b=>b.Z+b.D)-minZ;
            var offsets=new List<(int x,int z)>();
            if(turn==0)offsets.Add((minX,minZ));
            for(int z=0;z<=Assembly.Size-depth;z++)for(int x=0;x<=Assembly.Size-width;x++)
                if(!offsets.Contains((x,z)))offsets.Add((x,z));
            foreach(var offset in offsets){
                var model=rotated.Select(b=>new Brick(b.Part,b.X-minX+offset.x,b.Y,b.Z-minZ+offset.z,b.Turn)).ToArray();
                var target=new HashSet<Brick>(model);
                if(!actual.IsSubsetOf(target))continue;
                var missing=model.Where(b=>!actual.Contains(b)).ToArray();
                if(missing.Any(b=>actual.Any(a=>a.OverlapXZ(b)&&a.Top>b.Y)))continue;
                foreach(var b in missing)
                    if(game.CanPlace(b)&&!missing.Any(lower=>lower.Y<b.Y&&lower.OverlapXZ(b))){next=b;return true;}
            }
            rotated=rotated.Select(b=>new Brick(b.Part,-b.Z-b.D,b.Y,b.X,b.Turn+1)).ToArray();
        }
        return false;
    }
    static void Check(Assembly a)
    {
        bool expected=Reference(a,out var old),actual=AssemblyHint.TryNext(a,out var next);
        if(expected!=actual||(actual&&!old.Equals(next)))throw new Exception("Hint preference changed: "+a.Puzzle.Name);
    }
    public static void Run(IEnumerable<Puzzle> catalog)
    {
        var rng=new Random(91621);
        int states=0;
        foreach(var puzzle in catalog){
            var guided=new Assembly(puzzle);
            while(!guided.Complete){
                Check(guided);states++;
                if(!AssemblyHint.TryNext(guided,out var next)||!guided.Place(next))throw new Exception("Hint stalled.");
            }
            Check(guided);states++;
            for(int sample=0;sample<20;sample++){
                var a=new Assembly(puzzle);
                for(int i=0;i<Math.Min(12,puzzle.Target.Count);i++){
                    var p=a.Parts.ElementAt(rng.Next(a.Parts.Count()));
                    var candidates=a.Candidates(p,rng.Next(2)).ToArray();
                    if(candidates.Length>0)a.Place(candidates[rng.Next(candidates.Length)]);
                    Check(a);states++;
                }
            }
        }
        // Force a full failed search: the target has two distant colored blocks,
        // but the partial model places them adjacent. No hint may be returned.
        var red=new Part(Shape.One,Ink.Red);var blue=new Part(Shape.One,Ink.Blue);var white=new Part(Shape.One,Ink.White);
        var stress=new Assembly(new Puzzle("Allocation fixture",new Brick(red,0,0,0),new Brick(blue,2,0,0),new Brick(white,2,3,0)));
        if(!stress.Place(new Brick(red,0,0,0))||!stress.Place(new Brick(blue,1,0,0)))throw new Exception("Invalid allocation fixture.");
        Check(stress);
        for(int i=0;i<50;i++){Reference(stress,out _);AssemblyHint.TryNext(stress,out _);}
        const int repeats=200;
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<repeats;i++)Reference(stress,out _);
        long oldBytes=GC.GetAllocatedBytesForCurrentThread()-start;
        start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<repeats;i++)AssemblyHint.TryNext(stress,out _);
        long newBytes=GC.GetAllocatedBytesForCurrentThread()-start;
        if(newBytes>=oldBytes)throw new Exception("Hint allocation regression.");
        Console.WriteLine($"PASS hint equivalence: {states} states; full-search allocated bytes per call {oldBytes/repeats} -> {newBytes/repeats} (.NET diagnostic, not device FPS)");
    }
}
