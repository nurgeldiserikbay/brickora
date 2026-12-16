using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Brickora.Core;

internal static class LevelAssetChecks
{
    public static void Run()
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root!=null&&!File.Exists(Path.Combine(root.FullName,"ProjectSettings","ProjectVersion.txt")))root=root.Parent;
        if(root==null)throw new Exception("Cannot find repository root.");
        var folder=Path.Combine(root.FullName,"Assets","Brickora","Resources","BrickoraLevels");
        var names=new HashSet<string>(Levels.All.Select(p=>p.Name),StringComparer.OrdinalIgnoreCase);
        var filenames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count=0;
        var catalog=new List<Puzzle>(Levels.All);
        if(Directory.Exists(folder)){
            foreach(var file in Directory.EnumerateFiles(folder,"*",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.Ordinal)){
                if(!string.Equals(Path.GetExtension(file),".txt",StringComparison.OrdinalIgnoreCase))continue;
                if(!filenames.Add(Path.GetFileNameWithoutExtension(file)))throw new Exception("Duplicate Unity resource filename: "+file);
                if(new FileInfo(file).Length>65536)throw new Exception("Oversize level asset: "+file);
                if(!LevelFile.TryDecode(File.ReadAllText(file),out var puzzle,out var error))throw new Exception(file+": "+error);
                if(!names.Add(puzzle.Name))throw new Exception("Duplicate puzzle name: "+puzzle.Name);
                var authored=new Assembly(puzzle);
                foreach(var brick in puzzle.Target)if(!authored.Place(brick))throw new Exception("Illegal authored sequence: "+puzzle.Name);
                if(!authored.Complete)throw new Exception("Authored model incomplete: "+puzzle.Name);
                var guided=new Assembly(puzzle);
                for(int i=0;i<puzzle.Target.Count;i++)if(!AssemblyHint.TryNext(guided,out var hint)||!guided.Place(hint))throw new Exception("Hint dead end: "+puzzle.Name);
                if(!guided.Complete)throw new Exception("Hint model incomplete: "+puzzle.Name);
                if(!AssemblySave.TryDecode(AssemblySave.Encode(guided.Bricks),puzzle,out var restored)||!guided.TryRestore(restored)||!guided.Complete)
                    throw new Exception("Save round trip failed: "+puzzle.Name);
                catalog.Add(puzzle);
                count++;Console.WriteLine("PASS level asset "+puzzle.Name+" ("+puzzle.Target.Count+" parts)");
            }
        }
        Console.WriteLine("PASS imported level assets: "+count+"; total unique puzzles: "+names.Count);
        CoreRegression.Run(catalog);
        HintPerformanceChecks.Run(catalog);
        HistoryChecks.Run(catalog);
        SaveRobustnessChecks.Run(catalog);
        // Structural proxies only: actual difficulty depends on camera, controls,
        // visibility and playtesting. Preserve the existing unlock order.
        Console.WriteLine("Catalog difficulty proxy: "+catalog.Count(p=>p.Target.Count<=6)+" short (1–6 parts), "+
            catalog.Count(p=>p.Target.Count>=7&&p.Target.Count<=12)+" medium (7–12 parts), "+
            catalog.Count(p=>p.Target.Count>=13)+" extended (13+ parts).");
        Console.WriteLine("Catalog maximum part count: "+catalog.Max(p=>p.Target.Count)+
            "; maximum occupied height: "+catalog.Max(p=>p.Target.Max(b=>b.Top))+" plate units.");
        for(int i=0;i<catalog.Count;i++){
            var p=catalog[i];
            Console.WriteLine("Catalog "+(i+1)+": "+p.Name+" | parts "+p.Target.Count+
                " | types "+p.Target.Select(b=>b.Part).Distinct().Count()+
                " | layers "+p.Target.Select(b=>b.Y).Distinct().Count());
        }
    }
}
