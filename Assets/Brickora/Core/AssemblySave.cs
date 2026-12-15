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
            if(raw==null || raw.Length>65536 || !raw.StartsWith("1|",StringComparison.Ordinal)) return false;
            if(raw.Length==2)return true;
            var rows=raw.Substring(2).Split(';');
            if(rows.Length>maxParts)return false;
            var result=new List<Brick>();
            foreach(var row in rows)
            {
                var fields=row.Split(',');
                if(fields.Length!=6)return false;
                var n=new int[6];
                for(int i=0;i<6;i++) if(!int.TryParse(fields[i],NumberStyles.Integer,CultureInfo.InvariantCulture,out n[i]))return false;
                if(!Enum.IsDefined(typeof(Shape),n[0]) || !Enum.IsDefined(typeof(Ink),n[1]) || n[5]<0 || n[5]>1)return false;
                var part=new Part((Shape)n[0],(Ink)n[1]);
                if(part.Width==part.Depth && n[5]!=0)return false;
                result.Add(new Brick(part,n[2],n[3],n[4],n[5]));
            }
            bricks=result.ToArray();return true;
        }
    }
}
