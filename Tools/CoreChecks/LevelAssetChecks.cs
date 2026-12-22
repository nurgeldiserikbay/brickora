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
                string text=File.ReadAllText(file);
                bool v2=SpatialLevelFile.IsVersion2(text);
                if(new FileInfo(file).Length>(v2?SpatialLevelFile.MaxLength:65536))throw new Exception("Oversize level asset: "+file);
                if(!LevelFile.TryDecode(text,out var puzzle,out var error))throw new Exception(file+": "+error);
                if(!names.Add(puzzle.Name))throw new Exception("Duplicate puzzle name: "+puzzle.Name);
                if(v2){
                    // Free-space level: no board layout; checked by SpatialGuideChecks.
                    if(puzzle.Spatial==null||puzzle.Target.Count!=0)throw new Exception("V2 level decoded as board level: "+puzzle.Name);
                    catalog.Add(puzzle);count++;
                    Console.WriteLine("PASS level asset "+puzzle.Name+" ("+puzzle.Spatial.Target.Count+" parts, "+puzzle.Spatial.Stages.Count+" stages)");
                    continue;
                }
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
        // Every shipped level must now be playable without the old platform.
        // The three known repaired variants add only permanent connectors;
        // they leave V1 authored data, stock and save compatibility intact.
        var reinforced=new Dictionary<string,int>(StringComparer.Ordinal){
            {"Wind-up Penguin",2},{"Coffee Mug",1},{"Moon Rover",1}
        };
        int spatialCount=0,reinforcedCount=0;
        foreach(var puzzle in catalog){
            string original=AssemblySave.Encode(puzzle.Target);
            if(!SpatialPuzzle.TryFromLegacy(puzzle,out var spatial))
                throw new Exception("Disconnected spatial target: "+puzzle.Name);
            reinforced.TryGetValue(puzzle.Name,out int extras);
            if((puzzle.Spatial==null?spatial.Target.Count!=puzzle.Target.Count+extras:!ReferenceEquals(spatial,puzzle.Spatial))||AssemblySave.Encode(puzzle.Target)!=original)
                throw new Exception("Unexpected spatial variant or mutation: "+puzzle.Name);
            if(extras>0){
                reinforcedCount++;
                if(!AssemblySave.TryDecode(original,puzzle,out var legacyRestored)||!legacyRestored.SequenceEqual(puzzle.Target))
                    throw new Exception("Original V1 target no longer restores: "+puzzle.Name);
                // All original identities, colors, and exact centers remain.
                for(int i=0;i<puzzle.Target.Count;i++){
                    var b=puzzle.Target[i];
                    var actual=spatial.Target.Single(x=>x.Id==i+1);
                    var expected=new SpatialPoint((long)b.X*100+b.W*50,(long)b.Y*32,(long)b.Z*100+b.D*50);
                    if(actual.Definition.Key!=b.Part.Shape.ToString()||actual.Ink!=b.Part.Ink||!actual.Pose.Position.Equals(expected))
                        throw new Exception("Original part altered in spatial variant: "+puzzle.Name);
                }
                Console.WriteLine("PASS spatial-only reinforcement "+puzzle.Name+" +"+extras+" connector(s)");
            }
            var build=spatial.CreateBuild();
            var drag=new SpatialDragSession(build);
            foreach(var target in spatial.Target){
                if(!drag.BeginPlace(1,target.Definition.Key,target.Ink)||!drag.Update(1,target.Pose,0)||drag.Release(1)!=SpatialDropResult.Placed)
                    throw new Exception("Spatial drag target sequence failed: "+puzzle.Name);
            }
            if(!spatial.IsComplete(build))throw new Exception("Spatial drag completion failed: "+puzzle.Name);
            var loaded=spatial.CreateBuild();
            if(!SpatialBuildSave.TryEncode(build,out var save)||!SpatialBuildSave.TryLoad(save,loaded)||!spatial.IsComplete(loaded))
                throw new Exception("Spatial save round trip failed: "+puzzle.Name);
            spatialCount++;
        }
        if(reinforcedCount!=reinforced.Count||spatialCount!=catalog.Count)throw new Exception("Spatial variant coverage mismatch.");
        var spoofed=new Puzzle("Wind-up Penguin",new Brick(new Part(Shape.One,Ink.Red),0,0,0),new Brick(new Part(Shape.One,Ink.Blue),1,0,0));
        if(SpatialPuzzle.TryFromLegacy(spoofed,out _))throw new Exception("Unexpected repair of custom level by name.");
        Console.WriteLine("PASS spatial drag and save catalog: "+spatialCount+"/"+catalog.Count+" puzzles");
        // Board (V1) oracles apply to board levels only.
        var boardCatalog=catalog.Where(p=>p.Spatial==null).ToList();
        CoreRegression.Run(boardCatalog);
        HintPerformanceChecks.Run(boardCatalog);
        HistoryChecks.Run(boardCatalog);
        SaveRobustnessChecks.Run(boardCatalog);
        SpatialGuideChecks.Run(catalog);
        AdPolicyChecks.Remakes(root.FullName,catalog);
        // Structural proxies only: actual difficulty depends on camera, controls,
        // visibility and playtesting. Preserve the existing unlock order.
        Console.WriteLine("Catalog difficulty proxy: "+catalog.Count(p=>p.PartCount<=6)+" short (1–6 parts), "+
            catalog.Count(p=>p.PartCount>=7&&p.PartCount<=12)+" medium (7–12 parts), "+
            catalog.Count(p=>p.PartCount>=13&&p.PartCount<=40)+" extended (13–40 parts), "+
            catalog.Count(p=>p.PartCount>40)+" large staged figures (41+ parts).");
        Console.WriteLine("Catalog maximum part count: "+catalog.Max(p=>p.PartCount)+
            "; maximum board height: "+boardCatalog.Max(p=>p.Target.Max(b=>b.Top))+" plate units.");
        for(int i=0;i<catalog.Count;i++){
            var p=catalog[i];
            if(p.Spatial!=null){
                Console.WriteLine("Catalog "+(i+1)+": "+p.Name+" | parts "+p.PartCount+
                    " | types "+p.Spatial.Supply.Count+" | stages "+string.Join(", ",p.Spatial.Stages.Select(s=>s.Name+" "+s.Count)));
                continue;
            }
            Console.WriteLine("Catalog "+(i+1)+": "+p.Name+" | parts "+p.Target.Count+
                " | types "+p.Target.Select(b=>b.Part).Distinct().Count()+
                " | layers "+p.Target.Select(b=>b.Y).Distinct().Count());
        }
    }
}
