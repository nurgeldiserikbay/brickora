using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Brickora.Core;

internal static class SaveRobustnessChecks
{
    // Frozen V1 parser: differential tests preserve even previously accepted
    // non-canonical integer formatting. Gameplay validation remains separate.
    static bool Reference(string raw,int maxParts,out Brick[] bricks)
    {
        bricks=Array.Empty<Brick>();
        if(raw==null||raw.Length>65536||!raw.StartsWith("1|",StringComparison.Ordinal))return false;
        if(raw.Length==2)return true;
        var rows=raw.Substring(2).Split(';');
        if(rows.Length>maxParts)return false;
        var result=new List<Brick>();
        foreach(var row in rows){
            var fields=row.Split(',');
            if(fields.Length!=6)return false;
            var n=new int[6];
            for(int i=0;i<6;i++)if(!int.TryParse(fields[i],NumberStyles.Integer,CultureInfo.InvariantCulture,out n[i]))return false;
            // Frozen V1 ranges: 20 shapes, 8 inks. Later enum values are V2-only.
            if(n[0]<0||n[0]>19||n[1]<0||n[1]>7||n[5]<0||n[5]>1)return false;
            var part=new Part((Shape)n[0],(Ink)n[1]);
            if(part.Width==part.Depth&&n[5]!=0)return false;
            result.Add(new Brick(part,n[2],n[3],n[4],n[5]));
        }
        bricks=result.ToArray();return true;
    }
    static void Require(bool value,string message){if(!value)throw new Exception(message);}
    public static void Run(IReadOnlyList<Puzzle> catalog)
    {
        int checkedInputs=0,accepted=0,rejected=0;
        var rng=new Random(36137);
        void Compare(string raw,Puzzle puzzle)
        {
            bool before=Reference(raw,puzzle.Target.Count,out var old);
            bool after=AssemblySave.TryParse(raw,puzzle.Target.Count,out var parsed);
            Require(before==after&&old.SequenceEqual(parsed),"V1 parser behavior changed: "+puzzle.Name);
            bool expected=before&&new Assembly(puzzle).TryRestore(old);
            bool decoded=AssemblySave.TryDecode(raw,puzzle,out var result);
            Require(expected==decoded,"V1 validation behavior changed");
            if(decoded){Require(result.SequenceEqual(old),"Decoded data changed");accepted++;}
            else{Require(result.Length==0,"Rejected save exposed partial result");rejected++;}
            checkedInputs++;
        }
        foreach(var puzzle in catalog){
            for(int count=0;count<=puzzle.Target.Count;count++){
                var source=puzzle.Target.Take(count).ToArray();
                var raw=AssemblySave.Encode(source);
                Compare(raw,puzzle);
                Require(AssemblySave.TryDecode(raw,puzzle,out var exact)&&exact.SequenceEqual(source),"Valid prefix rejected");
            }
            var full=AssemblySave.Encode(puzzle.Target);
            for(int length=0;length<=full.Length;length++)Compare(full.Substring(0,length),puzzle);
            for(int i=0;i<150;i++){
                var chars=full.ToCharArray();
                const string alphabet="0123456789,;|+-x \t\0\u0661";
                for(int edits=0;edits<1+i%5;edits++)chars[rng.Next(chars.Length)]=alphabet[rng.Next(alphabet.Length)];
                Compare(new string(chars),puzzle);
            }
            var game=new Assembly(puzzle);
            Require(game.Place(puzzle.Target[0]),"Atomicity fixture");
            var before=game.Bricks.ToArray();var undo=game.CanUndo;var redo=game.CanRedo;
            var bad=new Brick(puzzle.Target[0].Part,int.MaxValue,0,0);
            Require(!game.TryRestore(before.Concat(new[]{bad}))&&game.Bricks.SequenceEqual(before)&&game.CanUndo==undo&&game.CanRedo==redo,"Invalid restore changed live state or history");
        }
        var tower=catalog[0];
        foreach(string raw in new[]{null,"","2|","1|;","1|0,0,0,0,0,0;","1|0,0,0,0,0,0,0","1|+0, 0, -0,0,0,0","1|0,0,2147483648,0,0,0","1|0,0,-2147483649,0,0,0","1|0,0,0,0,0,1","1|"+new string(';',65534),"1|"+new string('0',65535),"1|0,0,0,0,0,0\0"})Compare(raw,tower);
        var unit=new Part(Shape.One,Ink.Blue);
        var dense=new Puzzle("Dense save",Enumerable.Range(0,6).SelectMany(y=>Enumerable.Range(0,6).SelectMany(z=>Enumerable.Range(0,6).Select(x=>new Brick(unit,x,y*3,z)))).ToArray());
        var encoded=AssemblySave.Encode(dense.Target);
        Compare(encoded,dense);
        for(int i=0;i<50;i++){Reference(encoded,216,out _);AssemblySave.TryParse(encoded,216,out _);}
        const int repeats=200;
        long start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<repeats;i++)Reference(encoded,216,out _);
        long oldBytes=GC.GetAllocatedBytesForCurrentThread()-start;
        start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<repeats;i++)AssemblySave.TryParse(encoded,216,out _);
        long newBytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Require(newBytes<oldBytes,"V1 parse allocation regression");
        Console.WriteLine($"PASS V1 robustness: {checkedInputs} inputs ({accepted} accepted, {rejected} rejected); dense parse allocations {oldBytes/repeats} -> {newBytes/repeats} bytes (.NET diagnostic)");
    }
}
