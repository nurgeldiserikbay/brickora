using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    // Classic shapes (One..PlateLong) and inks (Red..Black) are the V1 board
    // set; their numeric identities are stable and tested. Later values are
    // free-space (V2) only: tiles, slopes and round parts, plus extra colours.
    public enum Shape { One, Two, Three, Four, Square, Wide, PlateTwo, PlateSquare, Five, Six, WideFour, WideFive, WideSix, SquareThree, WideThreeFour, PlateOne, PlateThree, PlateFour, PlateWide, PlateLong,
        TileTwo, TileSquare, SlopeTwo, SlopeSquare, RoundOne, RoundPlate, TileOne, SlopeWide,
        // Character parts (append only): each one makes a model readable at a glance.
        Wheels, RoundTwo, RoundTwoPlate, Cone, ConeTwo, Dome, CurveTwo, CurveSquare, CurveWide, Barrel, BarrelSquare, Arch, Eye, Lamp, Window, PlateSix,
        // Free build extras (append only): long beams, big bases, smooth floors, a long roof, a wide arch.
        Eight, PlateEight, PlateBig, PlateHuge, TileFour, TileLong, SlopeLong, ArchSix,
        // Clear stands (append only): a thin pole that holds a bird or a plane up in the air.
        Stand, TallStand }
    // Gold, Clear and Glitter are special finishes (append only); free build
    // earns them with stars (see SpecialInks).
    public enum Ink { Red, Blue, Yellow, Green, White, Orange, Purple, Black, Tan, Gray, Azure, Lime, Brown, Pink, Gold, Clear, Glitter }
    // Brick: studs on every cell. Tile: smooth top. Slope: studs on the back
    // row (+Z) only, sloping down to the front. Round: a 1x1 cylinder.
    // Curve: a slope with a rounded face. Barrel: a half cylinder lying along Z
    // with studs on its centre line. Face: a brick with a round lens on both X sides.
    // Stand: a clear pole on a round foot, one stud on top.
    public enum PartStyle { Brick, Tile, Slope, Round, Wheels, Cone, Dome, Curve, Barrel, Arch, Face, Window, Stand }
    public static class PartRange
    {
        public const Shape LastClassicShape = Shape.PlateLong, LastShape = Shape.TallStand;
        public const Ink LastClassicInk = Ink.Black, LastInk = Ink.Glitter;
        public static bool ValidInk(Ink ink) => (uint)ink <= (uint)LastInk;
    }
    public readonly struct Part : IEquatable<Part>
    {
        public readonly Shape Shape;
        public readonly Ink Ink;
        public Part(Shape shape, Ink ink) { Shape = shape; Ink = ink; }
        // V1 board validity: classic shapes and inks only. V1 enums are
        // contiguous and their stable numeric identities are tested.
        public bool IsValid => (uint)Shape <= (uint)PartRange.LastClassicShape && (uint)Ink <= (uint)PartRange.LastClassicInk;
        // Free-space (V2) validity: every shape and ink.
        public bool IsSpatial => (uint)Shape <= (uint)PartRange.LastShape && PartRange.ValidInk(Ink);
        public int Width => Shape switch {
            Shape.Square or Shape.Wide or Shape.PlateSquare or Shape.WideFour or Shape.WideFive or Shape.WideSix or Shape.PlateWide or Shape.PlateLong
                or Shape.TileSquare or Shape.SlopeSquare or Shape.SlopeWide or Shape.Wheels or Shape.RoundTwo or Shape.RoundTwoPlate or Shape.ConeTwo
                or Shape.Dome or Shape.CurveSquare or Shape.CurveWide or Shape.Barrel or Shape.BarrelSquare or Shape.PlateSix
                or Shape.TileLong or Shape.SlopeLong => 2,
            Shape.SquareThree or Shape.WideThreeFour => 3, Shape.PlateBig => 4, Shape.PlateHuge => 6, _ => 1 };
        public int Depth => Shape switch {
            Shape.One or Shape.PlateOne or Shape.RoundOne or Shape.RoundPlate or Shape.TileOne or Shape.Wheels or Shape.Cone or Shape.Eye or Shape.Lamp
                or Shape.Stand or Shape.TallStand => 1,
            Shape.Three or Shape.Wide or Shape.SquareThree or Shape.PlateThree or Shape.PlateWide or Shape.SlopeWide or Shape.CurveWide or Shape.Barrel => 3,
            Shape.Four or Shape.WideFour or Shape.WideThreeFour or Shape.PlateFour or Shape.PlateLong or Shape.Arch
                or Shape.PlateBig or Shape.TileFour or Shape.TileLong or Shape.SlopeLong => 4,
            Shape.Five or Shape.WideFive => 5, Shape.Six or Shape.WideSix or Shape.PlateSix or Shape.ArchSix => 6,
            Shape.Eight or Shape.PlateEight or Shape.PlateHuge => 8, _ => 2 };
        public int Height => Shape switch {
            Shape.PlateTwo or Shape.PlateSquare or Shape.PlateOne or Shape.PlateThree or Shape.PlateFour or Shape.PlateWide or Shape.PlateLong
                or Shape.TileTwo or Shape.TileSquare or Shape.TileOne or Shape.RoundPlate or Shape.RoundTwoPlate or Shape.PlateSix
                or Shape.PlateEight or Shape.PlateBig or Shape.PlateHuge or Shape.TileFour or Shape.TileLong => 1,
            Shape.Stand => 9, Shape.TallStand => 18, _ => 3 };
        public PartStyle Style => Shape switch {
            Shape.TileOne or Shape.TileTwo or Shape.TileSquare or Shape.TileFour or Shape.TileLong => PartStyle.Tile,
            Shape.SlopeTwo or Shape.SlopeSquare or Shape.SlopeWide or Shape.SlopeLong => PartStyle.Slope,
            Shape.RoundOne or Shape.RoundPlate or Shape.RoundTwo or Shape.RoundTwoPlate => PartStyle.Round,
            Shape.Wheels => PartStyle.Wheels,
            Shape.Cone or Shape.ConeTwo => PartStyle.Cone,
            Shape.Dome => PartStyle.Dome,
            Shape.CurveTwo or Shape.CurveSquare or Shape.CurveWide => PartStyle.Curve,
            Shape.Barrel or Shape.BarrelSquare => PartStyle.Barrel,
            Shape.Arch or Shape.ArchSix => PartStyle.Arch,
            Shape.Eye or Shape.Lamp => PartStyle.Face,
            Shape.Window => PartStyle.Window,
            Shape.Stand or Shape.TallStand => PartStyle.Stand,
            _ => PartStyle.Brick };
        // Local cell (x, z) in the unturned footprint carries a top stud.
        public bool StudAt(int x, int z) => Style switch {
            PartStyle.Tile or PartStyle.Dome or PartStyle.Barrel => false,
            PartStyle.Cone => Width == 1,
            PartStyle.Slope or PartStyle.Curve => z == Depth - 1,
            _ => true };
        // Local cell (x, z) takes a stud from below.
        public bool SocketAt(int x, int z) => Style switch {
            PartStyle.Wheels => false,
            PartStyle.Arch => z == 0 || z == Depth - 1,
            _ => true };
        public string Kind => Style switch {
            PartStyle.Tile => "tile", PartStyle.Slope => "slope",
            PartStyle.Round => Height == 1 ? "round plate" : "round brick",
            PartStyle.Wheels => "wheels", PartStyle.Cone => "cone", PartStyle.Dome => "dome", PartStyle.Curve => "curve",
            PartStyle.Barrel => "barrel", PartStyle.Arch => "arch", PartStyle.Window => "window",
            PartStyle.Face => Shape == Shape.Eye ? "eye" : "lamp",
            PartStyle.Stand => Shape == Shape.TallStand ? "tall stand" : "stand",
            _ => Height == 1 ? "plate" : "brick" };
        public bool Equals(Part other) => Shape == other.Shape && Ink == other.Ink;
        public override bool Equals(object obj) => obj is Part p && Equals(p);
        public override int GetHashCode() => ((int)Shape * 397) ^ (int)Ink;
        // Compact tray caption, e.g. "2×4", "2×2 plate", "1×2 slope", "1×1 round", "1×6 arch".
        public string TrayLabel => Style == PartStyle.Wheels || Style == PartStyle.Face || Style == PartStyle.Dome || Style == PartStyle.Window || Style == PartStyle.Stand ? char.ToUpperInvariant(Kind[0]) + Kind.Substring(1)
            : Width + "\u00d7" + Depth + (Style == PartStyle.Round ? (Height == 1 ? " round plate" : " round") : Style == PartStyle.Brick && Height == 3 ? "" : " " + Kind);
        public override string ToString() => Ink + " " + Width + "x" + Depth + " " + Kind;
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
        // Free-space (V2) levels have no board layout: Target is empty and the
        // spatial model, with its build stages, is the level.
        public SpatialPuzzle Spatial { get; }
        public Puzzle(string name, params Brick[] target) { Name = name; Target = Array.AsReadOnly((Brick[])target.Clone()); }
        public Puzzle(SpatialPuzzle spatial)
        {
            Spatial = spatial ?? throw new ArgumentNullException(nameof(spatial));
            Name = spatial.Name; Target = Array.AsReadOnly(Array.Empty<Brick>());
        }
        public int PartCount => Spatial != null ? Spatial.Target.Count : Target.Count;
    }

    public sealed class Assembly
    {
        public const int Size = 6, MaxHeight = 18, HistoryLimit = 256;
        readonly List<Brick> bricks = new List<Brick>();
        readonly IReadOnlyList<Brick> view;
        // A placement/removal stores one brick and its original list index.
        // Only Reset needs a full snapshot. The two stacks share edit values.
        enum EditKind : byte { Place, Remove, Reset, Move }
        readonly struct Edit
        {
            public readonly EditKind Kind;
            public readonly Brick Brick;
            public readonly int Index;
            public readonly Brick[] Snapshot;
            public readonly Brick Destination;
            public Edit(EditKind kind,Brick brick,int index,Brick[] snapshot=null,Brick destination=default)
            {Kind=kind;Brick=brick;Index=index;Snapshot=snapshot;Destination=destination;}
        }
        readonly List<Edit> undo = new List<Edit>(), redo = new List<Edit>();
        readonly Dictionary<Part,int> supply;
        readonly Dictionary<Part,int> used = new Dictionary<Part,int>();
        readonly IReadOnlyList<Part> parts;
        readonly int[,] top = new int[Size,Size];
        bool completionDirty=true, complete;
        public Puzzle Puzzle { get; }
        public IReadOnlyList<Brick> Bricks => view;
        public IEnumerable<Part> Parts => parts;
        public bool CanUndo => undo.Count != 0;
        public bool CanRedo => redo.Count != 0;
        public Assembly(Puzzle puzzle)
        {
            Puzzle = puzzle ?? throw new ArgumentNullException(nameof(puzzle));
            supply = puzzle.Target.GroupBy(b => b.Part).ToDictionary(g => g.Key, g => g.Count());
            parts=Array.AsReadOnly(supply.Keys.OrderBy(p => p.Shape).ThenBy(p => p.Ink).ToArray());
            view=bricks.AsReadOnly();
        }
        public int Remaining(Part p) => supply.TryGetValue(p,out int n) ? n-(used.TryGetValue(p,out int count)?count:0) : 0;
        static bool InBounds(Brick b) => b.Part.IsValid && b.X>=0 && b.Z>=0 && b.Y>=0 &&
            b.X<=Size-b.W && b.Z<=Size-b.D && b.Y<=MaxHeight-b.Part.Height;

        // Vertical insertion: the highest occupied surface under the footprint
        // is the only possible landing height. A lower position is obstructed;
        // a higher one is unsupported. The board supports height zero.
        int LandingHeight(Brick b)
        {
            int height=0;
            for(int x=b.X;x<b.X+b.W;x++)
                for(int z=b.Z;z<b.Z+b.D;z++)
                    height=Math.Max(height,top[x,z]);
            return height;
        }
        public bool CanPlace(Brick b) => Remaining(b.Part)>0 && InBounds(b) && LandingHeight(b)==b.Y;
        public IEnumerable<Brick> Candidates(Part p,int turn)
        {
            if(Remaining(p)<=0||!p.IsValid)return Array.Empty<Brick>();
            var footprint=new Brick(p,0,0,0,turn);
            var result=new List<Brick>((Size-footprint.W+1)*(Size-footprint.D+1));
            for(int z=0;z<=Size-footprint.D;z++)
                for(int x=0;x<=Size-footprint.W;x++){
                    int y=LandingHeight(new Brick(p,x,0,z,turn));
                    if(y<=MaxHeight-p.Height)result.Add(new Brick(p,x,y,z,turn));
                }
            // Preserve the original deterministic height / z / x ordering.
            result.Sort(CompareCandidate);
            return result.ToArray();
        }
        static int CompareCandidate(Brick a,Brick b)
        {
            int order=a.Y.CompareTo(b.Y);if(order!=0)return order;
            order=a.Z.CompareTo(b.Z);return order!=0?order:a.X.CompareTo(b.X);
        }
        void AddUnchecked(Brick b)
        {
            bricks.Add(b);
            used[b.Part]=used.TryGetValue(b.Part,out int count)?count+1:1;
            for(int x=b.X;x<b.X+b.W;x++)
                for(int z=b.Z;z<b.Z+b.D;z++)top[x,z]=Math.Max(top[x,z],b.Top);
            completionDirty=true;
        }
        static void Push(List<Edit> history,Edit edit)
        {
            if(history.Count>=HistoryLimit)history.RemoveAt(0);
            history.Add(edit);
        }
        static Edit Pop(List<Edit> history)
        {
            int last=history.Count-1;var result=history[last];history.RemoveAt(last);return result;
        }
        void Checkpoint(Edit edit){Push(undo,edit);redo.Clear();}
        public bool Place(Brick b){if(!CanPlace(b))return false;Checkpoint(new Edit(EditKind.Place,b,bricks.Count));AddUnchecked(b);return true;}
        public bool CanRemove(int i)
        {
            if(i<0||i>=bricks.Count)return false;
            var b=bricks[i];
            // Any higher brick over this footprint blocks upward extraction,
            // including overhangs that are supported by a different brick.
            return LandingHeight(b)==b.Top;
        }
        public bool Remove(int i){if(!CanRemove(i))return false;Checkpoint(new Edit(EditKind.Remove,bricks[i],i));bricks.RemoveAt(i);Reindex();return true;}
        // Evaluate a move without mutating stock, history or the live model.
        public bool CanMove(int index, Brick destination)
        {
            if(!CanRemove(index)||!destination.Part.Equals(bricks[index].Part)||destination.Equals(bricks[index])||!InBounds(destination))return false;
            int height=0;
            for(int i=0;i<bricks.Count;i++)
                if(i!=index&&destination.OverlapXZ(bricks[i]))height=Math.Max(height,bricks[i].Top);
            return height==destination.Y;
        }
        public bool Move(int index, Brick destination)
        {
            if(!CanMove(index,destination))return false;
            Checkpoint(new Edit(EditKind.Move,bricks[index],index,destination:destination));
            bricks.RemoveAt(index);bricks.Add(destination);Reindex();return true;
        }
        public void Reset(){if(bricks.Count==0)return;Checkpoint(new Edit(EditKind.Reset,default,0,bricks.ToArray()));bricks.Clear();Reindex();}
        public bool Undo()
        {
            if(!CanUndo)return false;
            var edit=Pop(undo);
            switch(edit.Kind){
                case EditKind.Place:bricks.RemoveAt(edit.Index);break;
                case EditKind.Remove:bricks.Insert(edit.Index,edit.Brick);break;
                case EditKind.Reset:bricks.Clear();bricks.AddRange(edit.Snapshot);break;
                case EditKind.Move:bricks.RemoveAt(bricks.Count-1);bricks.Insert(edit.Index,edit.Brick);break;
            }
            Reindex();Push(redo,edit);return true;
        }
        public bool Redo()
        {
            if(!CanRedo)return false;
            var edit=Pop(redo);
            switch(edit.Kind){
                case EditKind.Place:bricks.Insert(edit.Index,edit.Brick);break;
                case EditKind.Remove:bricks.RemoveAt(edit.Index);break;
                case EditKind.Reset:bricks.Clear();break;
                case EditKind.Move:bricks.RemoveAt(edit.Index);bricks.Add(edit.Destination);break;
            }
            Reindex();Push(undo,edit);return true;
        }
        public bool TryRestore(IEnumerable<Brick> snapshot)
        {
            if(snapshot==null)return false;
            var staged=new Assembly(Puzzle);
            foreach(var b in snapshot){if(!staged.CanPlace(b))return false;staged.AddUnchecked(b);}
            Restore(staged.bricks.ToArray());undo.Clear();redo.Clear();return true;
        }
        void Restore(Brick[] snapshot){bricks.Clear();bricks.AddRange(snapshot);Reindex();}
        void Reindex()
        {
            Array.Clear(top,0,top.Length);used.Clear();
            foreach(var b in bricks){
                used[b.Part]=used.TryGetValue(b.Part,out int count)?count+1:1;
                for(int x=b.X;x<b.X+b.W;x++)
                    for(int z=b.Z;z<b.Z+b.D;z++)top[x,z]=Math.Max(top[x,z],b.Top);
            }
            completionDirty=true;
        }
        public bool Complete
        {
            get
            {
                if(completionDirty){complete=bricks.Count==Puzzle.Target.Count&&Equivalent(bricks,Puzzle.Target);completionDirty=false;}
                return complete;
            }
        }
        // Compare a multiset of exact part identities and normalized coordinates.
        // Long arithmetic keeps translation/rotation safe even for external coordinates.
        public static bool Equivalent(IEnumerable<Brick> actual,IEnumerable<Brick> target)
        {
            if(actual==null||target==null)return false;
            var a=actual.ToArray();var t=target.ToArray();
            if(a.Length!=t.Length||a.Length==0||a.Any(b=>!b.Part.IsValid)||t.Any(b=>!b.Part.IsValid))return false;
            var key=Key(t,0);
            for(int rotation=0;rotation<4;rotation++)if(Key(a,rotation).SequenceEqual(key))return true;
            return false;
        }
        static (int shape,int ink,long x,int y,long z,int turn)[] Key(Brick[] set,int rotation)
        {
            var entries=new (int shape,int ink,long x,int y,long z,int turn)[set.Length];
            long minX=long.MaxValue,minZ=long.MaxValue;
            for(int i=0;i<set.Length;i++){
                var b=set[i];long x=b.X,z=b.Z;int w=b.W,d=b.D;
                for(int r=0;r<rotation;r++){long nx=-z-d;z=x;x=nx;int old=w;w=d;d=old;}
                minX=Math.Min(minX,x);minZ=Math.Min(minZ,z);
                int turn=b.Part.Width==b.Part.Depth?0:(b.Turn+rotation)%2;
                entries[i]=((int)b.Part.Shape,(int)b.Part.Ink,x,b.Y,z,turn);
            }
            for(int i=0;i<entries.Length;i++){entries[i].x-=minX;entries[i].z-=minZ;}
            Array.Sort(entries);return entries;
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
