using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    // Authoring uses the same placement and removal rules as the game, without
    // limiting supply to an existing puzzle. Undo/redo are bounded by the core.
    public sealed class LevelDraft
    {
        readonly List<Brick> bricks=new List<Brick>();
        readonly IReadOnlyList<Brick> view;
        readonly List<Brick[]> undo=new List<Brick[]>(),redo=new List<Brick[]>();
        public LevelDraft(){view=bricks.AsReadOnly();}
        public IReadOnlyList<Brick> Bricks=>view;
        public bool CanUndo=>undo.Count>0;
        public bool CanRedo=>redo.Count>0;
        Assembly WithSupply(Part extra)
        {
            var model=bricks.Concat(new[]{new Brick(extra,0,0,0)}).ToArray();
            var a=new Assembly(new Puzzle("Draft",model));
            if(!a.TryRestore(bricks))throw new InvalidOperationException("Invalid draft state.");
            return a;
        }
        public Brick[] Candidates(Part part,int turn)
        {
            if(!part.IsValid||bricks.Count>=LevelFile.MaxParts)return Array.Empty<Brick>();
            return WithSupply(part).Candidates(part,turn).ToArray();
        }
        public bool TryAdd(Brick b)
        {
            if(!b.Part.IsValid||bricks.Count>=LevelFile.MaxParts||!WithSupply(b.Part).CanPlace(b))return false;
            Checkpoint();bricks.Add(b);return true;
        }
        public bool CanRemove(int i)
        {
            if(i<0||i>=bricks.Count)return false;
            var b=bricks[i];
            return !bricks.Any(a=>a.Top>b.Top&&a.OverlapXZ(b));
        }
        public bool TryRemove(int i){if(!CanRemove(i))return false;Checkpoint();bricks.RemoveAt(i);return true;}
        public bool TryImport(Puzzle puzzle)
        {
            if(puzzle==null||!LevelFile.TryCreate(puzzle.Name,puzzle.Target,out var valid,out _))return false;
            Checkpoint();Restore(valid.Target);return true;
        }
        public void Clear(){if(bricks.Count==0)return;Checkpoint();bricks.Clear();}
        static void Push(List<Brick[]> list,Brick[] snapshot){if(list.Count>=Assembly.HistoryLimit)list.RemoveAt(0);list.Add(snapshot);}
        static Brick[] Pop(List<Brick[]> list){int i=list.Count-1;var snapshot=list[i];list.RemoveAt(i);return snapshot;}
        void Checkpoint(){Push(undo,bricks.ToArray());redo.Clear();}
        void Restore(IEnumerable<Brick> snapshot){bricks.Clear();bricks.AddRange(snapshot);}
        public bool Undo(){if(!CanUndo)return false;Push(redo,bricks.ToArray());Restore(Pop(undo));return true;}
        public bool Redo(){if(!CanRedo)return false;Push(undo,bricks.ToArray());Restore(Pop(redo));return true;}
        public bool TryExport(string name,out Puzzle puzzle,out string error)=>LevelFile.TryCreate(name,bricks,out puzzle,out error);
    }
}
