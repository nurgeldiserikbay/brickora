using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Brickora.Core
{
    // Versioned, bounded save format. Never trust persisted coordinates or part IDs.
    public static class AssemblySave
    {
        public static string Encode(IEnumerable<Brick> bricks) => "1|" + string.Join(";",bricks.Select(b=>FormattableString.Invariant($"{(int)b.Part.Shape},{(int)b.Part.Ink},{b.X},{b.Y},{b.Z},{b.Turn}")));
        public static bool TryDecode(string raw, Puzzle puzzle, out Brick[] bricks)
        {
            bricks=Array.Empty<Brick>();
            if(puzzle==null||!TryParse(raw,puzzle.Target.Count,out var parsed))return false;
            var check=new Assembly(puzzle);
            if(!check.TryRestore(parsed))return false;
            bricks=parsed;return true;
        }
        internal static bool TryParse(string raw,int maxParts,out Brick[] bricks)
        {
            bricks=Array.Empty<Brick>();
            if(raw==null||raw.Length>65536||!raw.StartsWith("1|",StringComparison.Ordinal))return false;
            if(raw.Length==2)return true;
            // Count rows before allocating anything. No per-row strings, arrays,
            // or boxed enum values, even for a corrupt oversized payload.
            var remaining=raw.AsSpan(2);
            int count=1;
            if(count>maxParts)return false;
            foreach(char c in remaining)if(c==';'&&++count>maxParts)return false;
            var result=new Brick[count];
            Span<int> n=stackalloc int[6];
            for(int rowIndex=0;rowIndex<count;rowIndex++){
                int separator=remaining.IndexOf(';');
                var row=separator<0?remaining:remaining.Slice(0,separator);
                for(int i=0;i<6;i++){
                    int comma=row.IndexOf(',');
                    if(i<5&&comma<0||i==5&&comma>=0)return false;
                    var field=comma<0?row:row.Slice(0,comma);
                    if(!int.TryParse(field,NumberStyles.Integer,CultureInfo.InvariantCulture,out n[i]))return false;
                    if(comma>=0)row=row.Slice(comma+1);
                }
                var part=new Part((Shape)n[0],(Ink)n[1]);
                if(!part.IsValid||n[5]<0||n[5]>1||part.Width==part.Depth&&n[5]!=0)return false;
                result[rowIndex]=new Brick(part,n[2],n[3],n[4],n[5]);
                if(separator>=0)remaining=remaining.Slice(separator+1);
            }
            bricks=result;return true;
        }
    }
}
