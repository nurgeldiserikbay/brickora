using System;
using System.Collections.Generic;
using System.Linq;
using Brickora.Core;

internal static class CoreRegression
{
    static int checks;
    static void Require(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
    // Independent slow oracle: no use of the production height index.
    static bool OraclePlace(IReadOnlyList<Brick> bricks,Puzzle puzzle,Brick b)
    {
        return b.Part.IsValid&&b.X>=0&&b.Y>=0&&b.Z>=0&&b.X<=Assembly.Size-b.W&&b.Z<=Assembly.Size-b.D&&b.Y<=Assembly.MaxHeight-b.Part.Height
            &&bricks.Count(a=>a.Part.Equals(b.Part))<puzzle.Target.Count(a=>a.Part.Equals(b.Part))
            &&!bricks.Any(a=>a.OverlapXZ(b)&&a.Top>b.Y)
            &&(b.Y==0||bricks.Any(a=>a.Top==b.Y&&a.OverlapXZ(b)));
    }
    static bool OracleRemove(IReadOnlyList<Brick> bricks,int index)
    {
        if(index<0||index>=bricks.Count)return false;
        var b=bricks[index];
        return !bricks.Where((_,i)=>i!=index).Any(a=>a.OverlapXZ(b)&&a.Top>b.Top);
    }
    static Brick[] OracleCandidates(Assembly a,Part p,int turn)
    {
        var result=new List<Brick>();
        for(int y=0;y<Assembly.MaxHeight;y++)
            for(int z=0;z<Assembly.Size;z++)
                for(int x=0;x<Assembly.Size;x++){
                    var b=new Brick(p,x,y,z,turn);
                    if(OraclePlace(a.Bricks,a.Puzzle,b))result.Add(b);
                }
        return result.ToArray();
    }
    public static void Run(IReadOnlyList<Puzzle> catalog=null)
    {
        catalog=catalog??Levels.All;
        checks=0;
        var rng=new Random(59173);
        int commands=0;
        foreach(var puzzle in catalog){
            var a=new Assembly(puzzle);
            for(int step=0;step<100;step++){
                var before=a.Bricks.ToArray();
                var part=a.Parts.ElementAt(rng.Next(a.Parts.Count()));
                int rotation=rng.Next(2);
                var candidates=a.Candidates(part,rotation).ToArray();
                Require(candidates.SequenceEqual(OracleCandidates(a,part,rotation)),"candidate oracle "+puzzle.Name);
                foreach(var p in a.Parts)
                    Require(a.Remaining(p)==puzzle.Target.Count(b=>b.Part.Equals(p))-before.Count(b=>b.Part.Equals(p)),"inventory oracle");
                for(int i=-1;i<=before.Length;i++)Require(a.CanRemove(i)==OracleRemove(before,i),"removal oracle");
                int command=rng.Next(8);
                switch(command){
                    case 0:case 1:case 2:
                        if(candidates.Length>0)Require(a.Place(candidates[rng.Next(candidates.Length)]),"legal candidate rejected");
                        break;
                    case 3:
                        int index=rng.Next(-1,before.Length+1);
                        bool expected=OracleRemove(before,index);
                        Require(a.Remove(index)==expected,"remove result");
                        if(!expected)Require(before.SequenceEqual(a.Bricks),"failed remove mutated state");
                        break;
                    case 4:
                        if(a.Undo()){var after=a.Bricks.ToArray();Require(a.Redo()&&before.SequenceEqual(a.Bricks),"undo redo round trip");Require(a.Undo()&&after.SequenceEqual(a.Bricks),"redo undo round trip");}
                        break;
                    case 5:
                        a.Reset();Require(a.Bricks.Count==0,"reset");
                        if(before.Length>0)Require(a.Undo()&&before.SequenceEqual(a.Bricks),"undo reset");
                        break;
                    case 6:
                        Require(AssemblySave.TryDecode(AssemblySave.Encode(before),puzzle,out var decoded),"legal state save");
                        Require(a.TryRestore(decoded)&&before.SequenceEqual(a.Bricks)&&!a.CanUndo&&!a.CanRedo,"restore transaction");
                        break;
                    case 7:
                        var invalid=new Brick(part,int.MaxValue,0,0);
                        bool undo=a.CanUndo,redo=a.CanRedo;
                        Require(!a.Place(invalid)&&before.SequenceEqual(a.Bricks)&&a.CanUndo==undo&&a.CanRedo==redo,"invalid command atomicity");
                        break;
                }
                Require(a.Complete==Assembly.Equivalent(a.Bricks,puzzle.Target),"completion cache");
                commands++;
            }
        }
        var unit=new Part(Shape.One,Ink.Blue);
        var cap=new Part(Shape.PlateTwo,Ink.Red);
        var lower=new Brick(unit,0,0,0);
        var bridge=new Brick(cap,0,3,0,1);
        var blocked=new Brick(unit,1,0,0);
        var fixture=new Puzzle("Overhang",lower,blocked,bridge);
        var overhang=new Assembly(fixture);
        Require(overhang.Place(lower)&&overhang.Place(bridge),"overhang fixture");
        Require(!overhang.CanPlace(blocked),"blocked vertical insertion despite free final space");
        Require(!overhang.CanRemove(0),"blocked support removal");
        Require(!AssemblyHint.TryNext(overhang,out _),"hint refuses matching but obstructed partial assembly");
        var guidedOverhang=new Assembly(fixture);
        Require(guidedOverhang.Place(lower),"guided overhang base");
        Require(AssemblyHint.TryNext(guidedOverhang,out var safeNext)&&safeNext.Y==0&&guidedOverhang.Place(safeNext),"hint places lower support before overhang");
        Require(AssemblyHint.TryNext(guidedOverhang,out var safeCap)&&guidedOverhang.Place(safeCap)&&guidedOverhang.Complete,"hint completes overhang without dead end");
        Require(overhang.Remove(1)&&overhang.CanPlace(blocked),"clear insertion after detach");
        var single=new Assembly(new Puzzle("History",lower));
        for(int i=0;i<Assembly.HistoryLimit+20;i++){Require(single.Place(lower),"history place");Require(single.Remove(0),"history remove");}
        int undos=0;while(single.Undo())undos++;
        Require(undos==Assembly.HistoryLimit,"bounded history");
        int redos=0;while(single.Redo())redos++;
        Require(redos==Assembly.HistoryLimit&&single.Bricks.Count==0,"bounded redo");
        var extremesA=new[]{new Brick(unit,int.MinValue,0,int.MaxValue),new Brick(unit,int.MinValue+1,0,int.MaxValue)};
        var extremesB=new[]{new Brick(unit,int.MaxValue-1,0,int.MinValue),new Brick(unit,int.MaxValue,0,int.MinValue)};
        Require(Assembly.Equivalent(extremesA,extremesB),"extreme translation without overflow");
        var invalidPart=new Part((Shape)999,Ink.Blue);
        var invalidBrick=new Brick(invalidPart,0,0,0);
        Require(!new Assembly(new Puzzle("Invalid",invalidBrick)).CanPlace(invalidBrick),"invalid part identity rejected");
        Require(!AssemblyHint.TryNext(new Assembly(new Puzzle("Empty")),out _),"empty hint target");
        Require(!AssemblyHint.TryNext(new Assembly(new Puzzle("Outside",new Brick(unit,int.MaxValue,0,0))),out _),"invalid hint target");
        int variants=0;
        foreach(var puzzle in catalog){
            var rotated=puzzle.Target.ToArray();
            for(int turn=0;turn<4;turn++){
                int x0=rotated.Min(b=>b.X),z0=rotated.Min(b=>b.Z);
                int width=rotated.Max(b=>b.X+b.W)-x0,depth=rotated.Max(b=>b.Z+b.D)-z0;
                for(int x=0;x<=Assembly.Size-width;x++)for(int z=0;z<=Assembly.Size-depth;z++){
                    var transformed=rotated.Select(b=>new Brick(b.Part,b.X-x0+x,b.Y,b.Z-z0+z,b.Turn)).ToArray();
                    var a=new Assembly(puzzle);
                    var pending=transformed.ToList();
                    while(pending.Count>0){
                        // Physically legal moves may obstruct a future lower insertion.
                        // Randomize only among dependency-respecting moves; the separate
                        // overhang regression proves that unsafe moves remain legal but unguided.
                        var available=pending.Where(b=>a.CanPlace(b)&&!pending.Any(lowerPart=>lowerPart.Y<b.Y&&lowerPart.OverlapXZ(b))).ToArray();
                        Require(available.Length>0,"alternate assembly sequence exists: "+puzzle.Name);
                        var chosen=available[rng.Next(available.Length)];
                        Require(a.Place(chosen),"alternate sequence placement");
                        pending.Remove(chosen);
                    }
                    Require(a.Complete,"all in-bounds rotations/translations accepted");
                    Require(AssemblySave.TryDecode(AssemblySave.Encode(a.Bricks),puzzle,out var restored)&&a.TryRestore(restored)&&a.Complete,"alternate order survives restore");
                    variants++;
                }
                rotated=rotated.Select(b=>new Brick(b.Part,-b.Z-b.D,b.Y,b.X,b.Turn+1)).ToArray();
            }
        }
        var asymmetric=new[]{new Brick(new Part(Shape.One,Ink.Red),0,0,0),new Brick(new Part(Shape.One,Ink.Blue),1,0,0),new Brick(new Part(Shape.One,Ink.Green),0,0,2)};
        var mirrored=asymmetric.Select(b=>new Brick(b.Part,-b.X,b.Y,b.Z,b.Turn)).ToArray();
        Require(!Assembly.Equivalent(asymmetric,mirrored),"reflection is not a rotation");
        var changedColor=asymmetric.Select((b,i)=>i==0?new Brick(new Part(b.Part.Shape,Ink.White),b.X,b.Y,b.Z,b.Turn):b).ToArray();
        Require(!Assembly.Equivalent(asymmetric,changedColor),"different color is not equivalent");
        Console.WriteLine("PASS alternate assemblies: "+variants);
        Console.WriteLine($"PASS core regression: {commands} seeded commands, {checks} assertions");
    }
}
