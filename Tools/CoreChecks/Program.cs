using System;
using System.Linq;
using Brickora.Core;
static void Check(bool value,string name) { if(!value) throw new Exception(name); Console.WriteLine("PASS "+name); }
foreach(var puzzle in Levels.All) {
    var a=new Assembly(puzzle);
    foreach(var b in puzzle.Target) Check(a.Place(b),puzzle.Name+" legal sequence");
    Check(a.Complete,puzzle.Name+" complete");
    Check(a.Undo()&&!a.Complete,puzzle.Name+" undo");
    Check(a.Redo()&&a.Complete,puzzle.Name+" redo");
    Check(a.Parts.All(p=>a.Remaining(p)==0),puzzle.Name+" inventory");
    a.Reset(); Check(a.Bricks.Count==0&&!a.Complete,puzzle.Name+" reset");
    Check(a.Undo()&&a.Complete,puzzle.Name+" undo reset");
}
var p=Levels.All[0]; var game=new Assembly(p);
var first=p.Target[0]; var second=p.Target[1];
Check(!game.Place(second),"floating part rejected");
Check(game.Place(first),"base accepted");
Check(!game.Place(new Brick(second.Part,first.X,0,first.Z)),"collision rejected");
Check(!game.Place(new Brick(second.Part,-1,0,0)),"out of bounds rejected");
Check(game.Place(second),"stack accepted");
Check(!game.Remove(0),"blocked removal rejected");
Check(game.Remove(1),"top removal accepted");
Check(game.Remaining(second.Part)==1,"remove restores inventory");
Check(game.Undo(),"undo remove");
Check(game.Place(p.Target[2]),"finish");
Check(!game.Place(first),"exhausted supply rejected");
Check(!game.CanRedo,"new command clears redo");
Check(Assembly.Equivalent(p.Target.Select(b=>new Brick(b.Part,b.X+1,b.Y,b.Z+1,b.Turn)),p.Target),"translation equivalence");
Check(Assembly.Equivalent(p.Target.Select(b=>new Brick(b.Part,-b.Z-b.D,b.Y,b.X,b.Turn+1)),p.Target),"rotation equivalence");
Check(!Assembly.Equivalent(p.Target.Select((b,i)=>i==0?new Brick(b.Part,b.X,b.Y,b.Z+1,b.Turn):b),p.Target),"different geometry rejected");
