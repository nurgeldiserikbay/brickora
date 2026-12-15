using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    public enum Shape { One, Two, Three, Four, Square, Wide, PlateTwo, PlateSquare, Five, Six, WideFour, WideFive, WideSix, SquareThree, WideThreeFour, PlateOne, PlateThree, PlateFour, PlateWide, PlateLong }
    public enum Ink { Red, Blue, Yellow, Green, White, Orange, Purple, Black }
    public readonly struct Part : IEquatable<Part>
    {
        public readonly Shape Shape;
        public readonly Ink Ink;
        public Part(Shape shape, Ink ink) { Shape = shape; Ink = ink; }
        public int Width => Shape switch {
            Shape.Square or Shape.Wide or Shape.PlateSquare or Shape.WideFour or Shape.WideFive or Shape.WideSix or Shape.PlateWide or Shape.PlateLong => 2,
            Shape.SquareThree or Shape.WideThreeFour => 3, _ => 1 };
        public int Depth => Shape switch {
            Shape.One or Shape.PlateOne => 1,
            Shape.Three or Shape.Wide or Shape.SquareThree or Shape.PlateThree or Shape.PlateWide => 3,
            Shape.Four or Shape.WideFour or Shape.WideThreeFour or Shape.PlateFour or Shape.PlateLong => 4,
            Shape.Five or Shape.WideFive => 5, Shape.Six or Shape.WideSix => 6, _ => 2 };
        public int Height => Shape switch {
            Shape.PlateTwo or Shape.PlateSquare or Shape.PlateOne or Shape.PlateThree or Shape.PlateFour or Shape.PlateWide or Shape.PlateLong => 1, _ => 3 };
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
            new Puzzle("Bridge", B(Shape.Square,Ink.Blue,0,0,2),B(Shape.Square,Ink.Blue,4,0,2),B(Shape.Square,Ink.White,0,3,2),B(Shape.Square,Ink.White,4,3,2),B(Shape.Four,Ink.Orange,0,6,2,1),B(Shape.Four,Ink.Orange,2,6,3,1),B(Shape.Square,Ink.Yellow,2,9,2)),
            new Puzzle("Mini Train", B(Shape.WideFour,Ink.Blue,2,0,1),B(Shape.Wide,Ink.Red,2,3,1),B(Shape.Square,Ink.White,2,6,1),B(Shape.One,Ink.Black,2,6,3),B(Shape.One,Ink.Yellow,2,9,1)),
            new Puzzle("Sailboat", B(Shape.WideFive,Ink.Blue,2,0,0),B(Shape.PlateLong,Ink.White,2,3,0),B(Shape.Four,Ink.White,2,4,0),B(Shape.Three,Ink.Red,2,7,0),B(Shape.Two,Ink.Red,2,10,0),B(Shape.One,Ink.Yellow,2,13,0)),
            new Puzzle("Beach Chair", B(Shape.WideFour,Ink.Orange,1,0,1,1),B(Shape.PlateLong,Ink.White,1,3,1,1),B(Shape.Two,Ink.Blue,1,4,1,1),B(Shape.Two,Ink.Blue,1,7,1,1),B(Shape.Two,Ink.Blue,1,10,1,1)),
            new Puzzle("Piano", B(Shape.WideFour,Ink.Black,1,0,2,1),B(Shape.PlateFour,Ink.White,1,3,2,1),B(Shape.PlateFour,Ink.Black,1,3,3,1),B(Shape.PlateOne,Ink.Black,2,4,2),B(Shape.PlateOne,Ink.Black,4,4,2)),
            new Puzzle("Toy Truck", B(Shape.WideFive,Ink.Blue,2,0,0),B(Shape.Wide,Ink.Red,2,3,0),B(Shape.Square,Ink.Yellow,2,3,3),B(Shape.Square,Ink.White,2,6,3),B(Shape.PlateSquare,Ink.Red,2,9,3)),
            new Puzzle("Lighthouse", B(Shape.SquareThree,Ink.Green,1,0,1),B(Shape.Square,Ink.White,2,3,2),B(Shape.Square,Ink.Red,2,6,2),B(Shape.Square,Ink.White,2,9,2),B(Shape.PlateSquare,Ink.Black,2,12,2),B(Shape.One,Ink.Yellow,2,13,2),B(Shape.One,Ink.Yellow,3,13,3),B(Shape.PlateSquare,Ink.Red,2,16,2)),
            new Puzzle("Butterfly", B(Shape.WideThreeFour,Ink.Green,1,0,1),B(Shape.PlateLong,Ink.Purple,1,3,1),B(Shape.One,Ink.Yellow,2,4,2),B(Shape.PlateTwo,Ink.Blue,0,4,2,1),B(Shape.PlateTwo,Ink.Blue,2,4,3,1)),
            new Puzzle("Stone Gate", B(Shape.WideSix,Ink.Green,2,0,0),B(Shape.Square,Ink.White,2,3,0),B(Shape.Square,Ink.White,2,3,4),B(Shape.Square,Ink.White,2,6,0),B(Shape.Square,Ink.White,2,6,4),B(Shape.Six,Ink.Black,2,9,0),B(Shape.PlateWide,Ink.Red,2,12,0),B(Shape.PlateWide,Ink.Red,2,12,3)),
            new Puzzle("Space Pod", B(Shape.SquareThree,Ink.Blue,1,0,1),B(Shape.Wide,Ink.White,1,3,1),B(Shape.Three,Ink.White,3,3,1),B(Shape.Square,Ink.Red,1,6,1),B(Shape.One,Ink.Black,3,6,2),B(Shape.PlateSquare,Ink.Yellow,1,9,1)),
            new Puzzle("Pixel Heart", B(Shape.WideFour,Ink.Red,1,0,2,1),B(Shape.WideSix,Ink.Red,0,3,2,1),B(Shape.Wide,Ink.Red,0,6,2,1),B(Shape.Wide,Ink.Red,3,6,2,1),B(Shape.Square,Ink.Red,0,9,2),B(Shape.Square,Ink.Red,4,9,2)),
            new Puzzle("Pagoda", B(Shape.WideThreeFour,Ink.Green,1,0,1,1),B(Shape.Square,Ink.White,2,3,2),B(Shape.WideFour,Ink.Red,1,6,2,1),B(Shape.Square,Ink.Yellow,2,9,2),B(Shape.PlateLong,Ink.Red,1,12,2,1),B(Shape.One,Ink.Yellow,2,13,2)),
            new Puzzle("Giraffe", B(Shape.Wide,Ink.Yellow,2,0,1),B(Shape.One,Ink.Orange,2,3,1),B(Shape.One,Ink.Orange,2,3,3),B(Shape.Three,Ink.Yellow,2,6,1),B(Shape.One,Ink.Yellow,2,9,1),B(Shape.One,Ink.Yellow,2,12,1),B(Shape.Two,Ink.Orange,2,15,1,1)),
            new Puzzle("Caterpillar", B(Shape.WideSix,Ink.Green,2,0,0),B(Shape.Square,Ink.Yellow,2,3,0),B(Shape.Square,Ink.Green,2,3,2),B(Shape.Square,Ink.Yellow,2,3,4),B(Shape.One,Ink.Black,2,6,0),B(Shape.One,Ink.Black,3,6,0)),
            new Puzzle("Mountain Cabin", B(Shape.WideThreeFour,Ink.Green,1,0,1),B(Shape.Wide,Ink.White,1,3,1),B(Shape.Wide,Ink.White,2,6,1),B(Shape.PlateLong,Ink.Red,1,9,1),B(Shape.PlateLong,Ink.Red,2,10,1),B(Shape.One,Ink.Black,2,11,1)),
            new Puzzle("Windmill", B(Shape.SquareThree,Ink.Green,1,0,1),B(Shape.Square,Ink.White,2,3,2),B(Shape.Square,Ink.White,2,6,2),B(Shape.Square,Ink.White,2,9,2),B(Shape.Four,Ink.Red,1,12,2,1),B(Shape.One,Ink.Blue,2,15,2)),
            new Puzzle("Turtle", B(Shape.WideThreeFour,Ink.Green,1,0,1),B(Shape.Wide,Ink.Green,1,3,1),B(Shape.One,Ink.Yellow,3,3,2),B(Shape.PlateSquare,Ink.Green,1,6,2),B(Shape.One,Ink.Black,3,6,2)),
            new Puzzle("Double Tower", B(Shape.WideSix,Ink.Blue,2,0,0),B(Shape.Square,Ink.White,2,3,0),B(Shape.Square,Ink.White,2,3,4),B(Shape.Square,Ink.Red,2,6,0),B(Shape.Square,Ink.Blue,2,6,4),B(Shape.Square,Ink.White,2,9,0),B(Shape.Square,Ink.White,2,9,4),B(Shape.PlateSquare,Ink.Yellow,2,12,0),B(Shape.PlateSquare,Ink.Yellow,2,12,4)),
            new Puzzle("Color Mosaic", B(Shape.WideThreeFour,Ink.White,1,0,1),B(Shape.PlateWide,Ink.Red,1,3,1),B(Shape.PlateThree,Ink.Blue,3,3,1),B(Shape.PlateFour,Ink.Yellow,1,4,1),B(Shape.PlateThree,Ink.Green,2,4,1),B(Shape.PlateTwo,Ink.Purple,3,4,1),B(Shape.PlateOne,Ink.Black,3,4,3)),
            new Puzzle("Garden Pavilion", B(Shape.WideSix,Ink.Green,0,0,2,1),B(Shape.One,Ink.White,0,3,2),B(Shape.One,Ink.White,5,3,2),B(Shape.One,Ink.White,0,6,2),B(Shape.One,Ink.White,5,6,2),B(Shape.Six,Ink.Red,0,9,2,1),B(Shape.PlateFour,Ink.Yellow,1,12,2,1),B(Shape.PlateTwo,Ink.Red,2,13,2,1)),
            new Puzzle("Grand Castle", B(Shape.WideSix,Ink.Green,0,0,2,1),B(Shape.Square,Ink.White,0,3,2),B(Shape.Square,Ink.White,4,3,2),B(Shape.Square,Ink.White,0,6,2),B(Shape.Square,Ink.White,4,6,2),B(Shape.Six,Ink.Red,0,9,2,1),B(Shape.PlateSquare,Ink.Blue,0,12,2),B(Shape.PlateSquare,Ink.Blue,4,12,2),B(Shape.One,Ink.Yellow,0,13,2),B(Shape.One,Ink.Yellow,5,13,2))
        };
    }
}
