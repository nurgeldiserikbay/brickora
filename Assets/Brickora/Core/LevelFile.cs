using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    public static class LevelFile
    {
        public const int MaxParts=216;
        public static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name)&&name.Length<=48&&name==name.Trim()&&name.All(c=>c>='A'&&c<='Z'||c>='a'&&c<='z'||c>='0'&&c<='9'||c==' '||c=='-');
        public static bool TryCreate(string name,IEnumerable<Brick> parts,out Puzzle puzzle,out string error)
        {
            puzzle=null;error="";
            if(!ValidName(name)){error="Use 1–48 English letters, digits, spaces or hyphens.";return false;}
            if(parts==null){error="Missing parts.";return false;}
            var rows=parts.Take(MaxParts+1).ToArray();
            if(rows.Length==0||rows.Length>MaxParts){error="Add 1–216 bricks.";return false;}
            var target=new Puzzle(name,rows);
            var assembly=new Assembly(target);
            for(int i=0;i<rows.Length;i++){
                var b=rows[i];
                if(!Enum.IsDefined(typeof(Shape),b.Part.Shape)||!Enum.IsDefined(typeof(Ink),b.Part.Ink)||!assembly.Place(b)){
                    error="Brick "+(i+1)+" has an invalid position, collision, unsupported connection or blocked insertion.";return false;
                }
            }
            puzzle=target;return true;
        }
        public static string Encode(Puzzle puzzle)=>"BRICKORA-LEVEL-1\n"+puzzle.Name+"\n"+AssemblySave.Encode(puzzle.Target);
        public static bool TryDecode(string text,out Puzzle puzzle,out string error)
        {
            puzzle=null;error="Invalid level file.";
            if(SpatialLevelFile.IsVersion2(text))
            {
                if(!SpatialLevelFile.TryDecode(text,SpatialCatalog.Standard,out var spatial,out error))return false;
                puzzle=new Puzzle(spatial);return true;
            }
            if(text==null||text.Length>65536)return false;
            var lines=text.Replace("\r\n","\n").TrimEnd('\n').Split('\n');
            if(lines.Length!=3||lines[0]!="BRICKORA-LEVEL-1"||!AssemblySave.TryParse(lines[2],MaxParts,out var parts))return false;
            return TryCreate(lines[1],parts,out puzzle,out error);
        }
        // Swaps in redrawn models by name. Order, names and so progress stay;
        // a redrawn level nobody ships is ignored.
        public static Puzzle[] Upgrade(IEnumerable<Puzzle> catalog,IEnumerable<Puzzle> redrawn)
        {
            var byName=new Dictionary<string,Puzzle>(StringComparer.OrdinalIgnoreCase);
            foreach(var p in redrawn)byName[p.Name]=p;
            return catalog.Select(p=>byName.TryGetValue(p.Name,out var better)?better:p).ToArray();
        }
        public static Puzzle[] Merge(IEnumerable<Puzzle> builtIn,IEnumerable<Puzzle> extra)
        {
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return builtIn.Concat(extra).Where(p=>names.Add(p.Name)).ToArray();
        }
    }
}
