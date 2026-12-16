using System;
using System.Collections.Generic;
using System.Linq;
using Brickora.Core;

internal static class HistoryChecks
{
    // Independent snapshot-based reference for command history only. Placement
    // legality is independently checked by CoreRegression.
    sealed class Reference
    {
        public readonly List<Brick> Bricks=new List<Brick>();
        readonly List<Brick[]> undo=new List<Brick[]>(),redo=new List<Brick[]>();
        public bool CanUndo=>undo.Count>0;
        public bool CanRedo=>redo.Count>0;
        static void Push(List<Brick[]> list,Brick[] state){if(list.Count==Assembly.HistoryLimit)list.RemoveAt(0);list.Add(state);}
        void Save(){Push(undo,Bricks.ToArray());redo.Clear();}
        public void Place(Brick b){Save();Bricks.Add(b);}
        public void Remove(int i){Save();Bricks.RemoveAt(i);}
        public void Reset(){if(Bricks.Count==0)return;Save();Bricks.Clear();}
        public bool Undo()=>Move(undo,redo);
        public bool Redo()=>Move(redo,undo);
        bool Move(List<Brick[]> from,List<Brick[]> to)
        {
            if(from.Count==0)return false;
            Push(to,Bricks.ToArray());Bricks.Clear();Bricks.AddRange(from[from.Count-1]);from.RemoveAt(from.Count-1);return true;
        }
        public void Restore(IEnumerable<Brick> state){Bricks.Clear();Bricks.AddRange(state);undo.Clear();redo.Clear();}
    }
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run(IEnumerable<Puzzle> catalog)
    {
        var rng=new Random(73091);int states=0;
        var unit=new Part(Shape.One,Ink.Blue);
        var dense=new Puzzle("Dense history",Enumerable.Range(0,6).SelectMany(y=>Enumerable.Range(0,6).SelectMany(z=>Enumerable.Range(0,6).Select(x=>new Brick(unit,x,y*3,z)))).ToArray());
        foreach(var puzzle in catalog.Concat(new[]{dense})){
            var game=new Assembly(puzzle);var reference=new Reference();var live=game.Bricks;
            void Check()
            {
                Require(ReferenceEquals(live,game.Bricks)&&live.SequenceEqual(reference.Bricks),"History exact order/live view "+puzzle.Name);
                Require(game.CanUndo==reference.CanUndo&&game.CanRedo==reference.CanRedo,"History stack state "+puzzle.Name);
                foreach(var p in game.Parts)Require(game.Remaining(p)==puzzle.Target.Count(b=>b.Part.Equals(p))-live.Count(b=>b.Part.Equals(p)),"History inventory");
                states++;
            }
            for(int step=0;step<700;step++){
                switch(rng.Next(12)){
                    case 0:case 1:case 2:case 3:case 4:
                        var part=game.Parts.ElementAt(rng.Next(game.Parts.Count()));
                        var candidates=game.Candidates(part,rng.Next(2)).ToArray();
                        if(candidates.Length>0){var b=candidates[rng.Next(candidates.Length)];Require(game.Place(b),"Place");reference.Place(b);}
                        break;
                    case 5:case 6:
                        var removable=Enumerable.Range(0,live.Count).Where(game.CanRemove).ToArray();
                        if(removable.Length>0){int i=removable[rng.Next(removable.Length)];Require(game.Remove(i),"Remove");reference.Remove(i);}
                        break;
                    case 7:case 8:Require(game.Undo()==reference.Undo(),"Undo result");break;
                    case 9:Require(game.Redo()==reference.Redo(),"Redo result");break;
                    case 10:game.Reset();reference.Reset();break;
                    case 11:
                        var snapshot=live.ToArray();Require(game.TryRestore(snapshot),"Restore");reference.Restore(snapshot);break;
                }
                Check();
            }
            // Exercise the history cap with real edits, not merely no-op commands.
            foreach(var b in puzzle.Target){if(game.CanPlace(b)){game.Place(b);reference.Place(b);Check();}}
            for(int i=0;i<Assembly.HistoryLimit+20;i++){
                var part=game.Parts.First();var candidate=game.Candidates(part,0).ToArray();
                if(candidate.Length>0){game.Place(candidate[0]);reference.Place(candidate[0]);}
                else {int removableIndex=Enumerable.Range(0,live.Count).Last(game.CanRemove);game.Remove(removableIndex);reference.Remove(removableIndex);}
                Check();
            }
            while(game.CanUndo){Require(game.Undo()&&reference.Undo(),"Drain undo");Check();}
            while(game.CanRedo){Require(game.Redo()&&reference.Redo(),"Drain redo");Check();}
        }
        // Compare identical high-density edit workloads after warm-up.
        var a=new Assembly(dense);var baseline=new Reference();
        foreach(var b in dense.Target){a.Place(b);baseline.Place(b);}
        var last=dense.Target.Last();int index=dense.Target.Count-1;
        void Modern(){Require(a.Remove(index)&&a.Place(last)&&a.Undo()&&a.Redo(),"Dense modern edit");}
        void Legacy(){baseline.Remove(index);baseline.Place(last);baseline.Undo();baseline.Redo();}
        for(int i=0;i<300;i++){Modern();Legacy();}
        const int iterations=300;
        long start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<iterations;i++)Legacy();
        long oldBytes=GC.GetAllocatedBytesForCurrentThread()-start;
        start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<iterations;i++)Modern();
        long newBytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Require(a.Bricks.SequenceEqual(baseline.Bricks)&&newBytes<oldBytes,"Dense history allocation regression");
        Console.WriteLine($"PASS history equivalence: {states} states; dense four-command allocations {oldBytes/iterations} -> {newBytes/iterations} bytes (.NET diagnostic)");
    }
}
