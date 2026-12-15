using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    public enum Shape { One, Two, Three, Four, Square, Wide, PlateTwo, PlateSquare }
    public enum Ink { Red, Blue, Yellow, Green, White, Orange, Purple, Black }
    public readonly struct Part : IEquatable<Part>
    {
        public readonly Shape Shape;
        public readonly Ink Ink;
        public Part(Shape shape, Ink ink) { Shape = shape; Ink = ink; }
        public int Width => Shape == Shape.Square || Shape == Shape.Wide || Shape == Shape.PlateSquare ? 2 : 1;
        public int Depth => Shape == Shape.One ? 1 : Shape == Shape.Three || Shape == Shape.Wide ? 3 : Shape == Shape.Four ? 4 : 2;
        public int Height => Shape == Shape.PlateTwo || Shape == Shape.PlateSquare ? 1 : 3;
        public bool Equals(Part other) => Shape == other.Shape && Ink == other.Ink;
        public override bool Equals(object obj) => obj is Part p && Equals(p);
        public override int GetHashCode() => ((int)Shape * 397) ^ (int)Ink;
        public override string ToString() => Ink + " " + Width + "x" + Depth + (Height == 1 ? " plate" : " brick");
    }

    public readonly struct Brick : IEquatable<Brick>
    {
        public readonly Part Part;
        public readonly int X, Y, Z, Turn;
        public Brick(Part part, int x, int y, int z, int turn = 0)
        {
            Part = part; X = x; Y = y; Z = z;
            Turn = part.Width == part.Depth ? 0 : ((turn % 2) + 2) % 2;
        }
        public int W => Turn == 0 ? Part.Width : Part.Depth;
        public int D => Turn == 0 ? Part.Depth : Part.Width;
        public int Top => Y + Part.Height;
        public bool OverlapXZ(Brick b) => X < b.X+b.W && b.X < X+W && Z < b.Z+b.D && b.Z < Z+D;
        public bool Overlap(Brick b) => OverlapXZ(b) && Y < b.Top && b.Y < Top;
        public bool Equals(Brick b) => Part.Equals(b.Part) && X == b.X && Y == b.Y && Z == b.Z && Turn == b.Turn;
        public override bool Equals(object obj) => obj is Brick b && Equals(b);
        public override int GetHashCode() => (((Part.GetHashCode()*397+X)*397+Y)*397+Z)*397+Turn;
    }

    public sealed class Puzzle
    {
        public readonly string Name;
        public readonly IReadOnlyList<Brick> Target;
        public Puzzle(string name, params Brick[] target) { Name = name; Target = Array.AsReadOnly((Brick[])target.Clone()); }
    }

    public sealed class Assembly
    {
        public const int Size = 6, MaxHeight = 18;
        readonly List<Brick> bricks = new List<Brick>();
        readonly Stack<Brick[]> undo = new Stack<Brick[]>(), redo = new Stack<Brick[]>();
        readonly Dictionary<Part,int> supply;
        public Puzzle Puzzle { get; }
        public IReadOnlyList<Brick> Bricks => bricks.AsReadOnly();
        public IEnumerable<Part> Parts => supply.Keys.OrderBy(p => p.Shape).ThenBy(p => p.Ink);
        public bool CanUndo => undo.Count != 0;
        public bool CanRedo => redo.Count != 0;
        public Assembly(Puzzle puzzle)
        {
            Puzzle = puzzle ?? throw new ArgumentNullException(nameof(puzzle));
            supply = puzzle.Target.GroupBy(b => b.Part).ToDictionary(g => g.Key, g => g.Count());
        }
        public int Remaining(Part p) => supply.TryGetValue(p, out var n) ? n-bricks.Count(b=>b.Part.Equals(p)) : 0;
        public bool CanPlace(Brick b)
        {
            if (Remaining(b.Part)<=0 || b.X<0 || b.Z<0 || b.Y<0 || b.X>Size-b.W || b.Z>Size-b.D || b.Y>MaxHeight-b.Part.Height) return false;
            // Vertical insertion must be clear all the way down, not merely at the final position.
            if (bricks.Any(a=>a.OverlapXZ(b) && a.Top>b.Y)) return false;
            return b.Y==0 || bricks.Any(a=>a.Top==b.Y && a.OverlapXZ(b));
        }
        public IEnumerable<Brick> Candidates(Part p, int turn)
        {
            if (Remaining(p)<=0) yield break;
            var heights = bricks.Select(b=>b.Top).Append(0).Distinct().OrderBy(y=>y).ToArray();
            foreach (var y in heights)
                for(int z=0;z<Size;z++)
                    for(int x=0;x<Size;x++)
                    {
                        var b=new Brick(p,x,y,z,turn);
                        if(CanPlace(b)) yield return b;
                    }
        }
        void Checkpoint() { undo.Push(bricks.ToArray()); redo.Clear(); }
        public bool Place(Brick b) { if(!CanPlace(b)) return false; Checkpoint(); bricks.Add(b); return true; }
        public bool CanRemove(int i)
        {
            if(i<0 || i>=bricks.Count) return false;
            var b=bricks[i];
            // Only parts with a clear upward removal path may be detached.
            return !bricks.Where((_,j)=>j!=i).Any(a=>a.OverlapXZ(b) && a.Top>b.Top);
        }
        public bool Remove(int i) { if(!CanRemove(i)) return false; Checkpoint(); bricks.RemoveAt(i); return true; }
        public void Reset() { if(bricks.Count==0) return; Checkpoint(); bricks.Clear(); }
        public bool Undo() { if(!CanUndo) return false; redo.Push(bricks.ToArray()); Restore(undo.Pop()); return true; }
        public bool Redo() { if(!CanRedo) return false; undo.Push(bricks.ToArray()); Restore(redo.Pop()); return true; }
        public bool TryRestore(IEnumerable<Brick> snapshot)
        {
            if(snapshot==null) return false;
            var staged=new Assembly(Puzzle);
            foreach(var b in snapshot) if(!staged.Place(b)) return false;
            Restore(staged.bricks.ToArray()); undo.Clear(); redo.Clear(); return true;
        }
        void Restore(Brick[] snapshot) { bricks.Clear(); bricks.AddRange(snapshot); }
        public bool Complete => Equivalent(bricks, Puzzle.Target);
        // Relative geometry is invariant to a whole-model translation and quarter-turn about Y.
        public static bool Equivalent(IEnumerable<Brick> actual, IEnumerable<Brick> target)
        {
            var a=actual.ToArray(); var t=target.ToArray();
            if(a.Length!=t.Length || a.Length==0) return false;
            var key=Key(t);
            for(int r=0;r<4;r++) { if(Key(a)==key) return true; a=a.Select(b=>new Brick(b.Part,-b.Z-b.D,b.Y,b.X,b.Turn+1)).ToArray(); }
            return false;
        }
        static string Key(Brick[] set)
        {
            var x=set.Min(b=>b.X); var z=set.Min(b=>b.Z);
            return string.Join(";",set.Select(b=>$"{(int)b.Part.Shape},{(int)b.Part.Ink},{b.X-x},{b.Y},{b.Z-z},{b.Turn}").OrderBy(s=>s,StringComparer.Ordinal));
        }
    }

    public static class Levels
    {
        static Brick B(Shape s,Ink c,int x,int y,int z,int r=0)=>new Brick(new Part(s,c),x,y,z,r);
        public static readonly Puzzle[] All = {
            new Puzzle("Tiny Tower", B(Shape.Square,Ink.Blue,2,0,2), B(Shape.Square,Ink.Yellow,2,3,2), B(Shape.One,Ink.Red,2,6,2)),
            new Puzzle("Little Duck", B(Shape.Wide,Ink.Yellow,2,0,1), B(Shape.Square,Ink.Yellow,2,3,1), B(Shape.Two,Ink.Orange,2,3,3,1), B(Shape.One,Ink.Black,2,6,2)),
            new Puzzle("Garden Arch", B(Shape.One,Ink.Green,1,0,2),B(Shape.One,Ink.Green,4,0,2), B(Shape.One,Ink.White,1,3,2),B(Shape.One,Ink.White,4,3,2),B(Shape.Four,Ink.Red,1,6,2,1), B(Shape.PlateTwo,Ink.Yellow,2,9,2,1)),
            new Puzzle("Rocket", B(Shape.Wide,Ink.Blue,2,0,1),B(Shape.Square,Ink.White,2,3,2),B(Shape.Square,Ink.White,2,6,2),B(Shape.PlateSquare,Ink.Red,2,9,2),B(Shape.One,Ink.Orange,2,10,2),B(Shape.One,Ink.Yellow,3,10,3)),
            new Puzzle("Color Castle", B(Shape.Wide,Ink.Green,1,0,1),B(Shape.Wide,Ink.Green,3,0,1),B(Shape.Two,Ink.Blue,1,3,1),B(Shape.Two,Ink.Blue,4,3,1),B(Shape.Square,Ink.White,2,3,2),B(Shape.Four,Ink.Red,1,6,2,1),B(Shape.One,Ink.Yellow,1,9,2),B(Shape.One,Ink.Yellow,4,9,2)),
            new Puzzle("Rainbow Steps", B(Shape.Four,Ink.Blue,1,0,2,1),B(Shape.Three,Ink.Green,1,3,2,1),B(Shape.Two,Ink.Yellow,1,6,2,1),B(Shape.One,Ink.Red,1,9,2)),
            new Puzzle("Flower Pot", B(Shape.Square,Ink.Orange,2,0,2),B(Shape.Square,Ink.Orange,2,3,2),B(Shape.One,Ink.Green,2,6,2),B(Shape.One,Ink.Green,2,9,2),B(Shape.Four,Ink.Red,1,12,2,1),B(Shape.One,Ink.Yellow,2,15,2)),
            new Puzzle("Little House", B(Shape.Wide,Ink.Green,2,0,1),B(Shape.Wide,Ink.White,2,3,1),B(Shape.Wide,Ink.White,2,6,1),B(Shape.Wide,Ink.Red,2,9,1),B(Shape.Two,Ink.Red,2,12,2,1),B(Shape.One,Ink.Black,3,12,1)),
            new Puzzle("Robot", B(Shape.One,Ink.Blue,2,0,2),B(Shape.One,Ink.Blue,3,0,2),B(Shape.Two,Ink.White,2,3,2,1),B(Shape.Four,Ink.White,1,6,2,1),B(Shape.One,Ink.Red,1,9,2),B(Shape.One,Ink.Red,4,9,2),B(Shape.Two,Ink.Yellow,2,9,2,1),B(Shape.Two,Ink.Black,2,12,2,1)),
            new Puzzle("Bridge", B(Shape.Square,Ink.Blue,0,0,2),B(Shape.Square,Ink.Blue,4,0,2),B(Shape.Square,Ink.White,0,3,2),B(Shape.Square,Ink.White,4,3,2),B(Shape.Four,Ink.Orange,0,6,2,1),B(Shape.Four,Ink.Orange,2,6,3,1),B(Shape.Square,Ink.Yellow,2,9,2))
        };
    }
}
