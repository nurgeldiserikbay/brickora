using System;
using System.Linq;
using Brickora.Core;

internal static class LevelDraftChecks
{
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run()
    {
        var draft=new LevelDraft();
        var blue=new Part(Shape.One,Ink.Blue);
        var cap=new Part(Shape.PlateTwo,Ink.Red);
        var lower=new Brick(blue,0,0,0);
        var roof=new Brick(cap,0,3,0,1);
        Require(draft.Candidates(blue,0).Length==36,"draft board candidates");
        Require(!draft.TryAdd(new Brick(blue,0,3,0))&&!draft.CanUndo,"draft floating part rejected atomically");
        Require(draft.TryAdd(lower),"draft base");
        Require(draft.Candidates(cap,1).Contains(roof),"draft automatic landing");
        Require(draft.TryAdd(roof),"draft roof");
        Require(!draft.TryRemove(0),"draft blocked extraction");
        Require(draft.TryRemove(1)&&draft.Bricks.Count==1,"draft exposed removal");
        Require(draft.Undo()&&draft.Bricks.SequenceEqual(new[]{lower,roof}),"draft undo removal");
        Require(draft.Redo()&&draft.Bricks.SequenceEqual(new[]{lower}),"draft redo removal");
        Require(draft.Undo(),"draft undo");
        draft.Clear();
        Require(draft.Bricks.Count==0&&draft.Undo()&&draft.Bricks.Count==2,"draft clear reversible");
        var snapshot=draft.Bricks.ToArray();
        Require(!draft.TryImport(new Puzzle("Invalid",roof))&&draft.Bricks.SequenceEqual(snapshot),"draft invalid import atomic");
        Require(draft.TryImport(Levels.All[0]),"draft import");
        Require(draft.Undo()&&draft.Bricks.SequenceEqual(snapshot),"draft import undo");
        Require(draft.Redo()&&draft.Bricks.SequenceEqual(Levels.All[0].Target),"draft import redo");
        Require(draft.TryExport("Exported Model",out var exported,out _),"draft export");
        Require(LevelFile.TryDecode(LevelFile.Encode(exported),out var parsed,out _)&&parsed.Target.SequenceEqual(exported.Target),"draft export roundtrip");
        Require(draft.TryRemove(draft.Bricks.Count-1)&&!draft.CanRedo,"draft new edit clears redo");
        var plate=new Part(Shape.PlateOne,Ink.Green);
        draft.Clear();
        for(int y=0;y<6;y++)for(int z=0;z<6;z++)for(int x=0;x<6;x++)
            Require(draft.TryAdd(new Brick(plate,x,y,z)),"draft dense placement");
        Require(draft.Bricks.Count==LevelFile.MaxParts&&draft.Candidates(plate,0).Length==0&&!draft.TryAdd(new Brick(plate,0,6,0)),"draft max part limit");
        Require(draft.TryExport("Dense Draft",out var dense,out _)&&dense.Target.Count==216,"draft dense export");
        foreach(var puzzle in Levels.All){
            Require(draft.TryImport(puzzle),"draft import "+puzzle.Name);
            Require(draft.TryExport(puzzle.Name,out var copy,out _)&&copy.Target.SequenceEqual(puzzle.Target),"draft export "+puzzle.Name);
        }
        Console.WriteLine("PASS level authoring: auto landing, legal removal, undo/redo, atomic import, V1 export, 216-part cap and 30 built-in round trips");
    }
}
