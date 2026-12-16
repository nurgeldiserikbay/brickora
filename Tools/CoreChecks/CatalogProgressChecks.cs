using System;
using System.Linq;
using System.Collections.Generic;
using Brickora.Core;

internal static class CatalogProgressChecks
{
    static void Require(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
    public static void Run()
    {
        var old=Levels.All.Take(3).ToArray();
        var added=new Puzzle("New model",old[0].Target.ToArray());
        var inserted=new[]{old[0],added,old[1],old[2]};
        var completed=new HashSet<string>(StringComparer.Ordinal){old[0].Name};
        bool Collected(string name)=>completed.Contains(name);
        var migrated=CatalogProgress.Resolve(old,null,null,1,1,Collected);
        Require(migrated==(1,1),"legacy index migration");
        Require(CatalogProgress.Resolve(inserted,old[1].Name,old[1].Name,1,1,Collected)==(2,2),"inserted level preserves unlocked and active identities");
        Require(CatalogProgress.Resolve(old,old[1].Name,added.Name,2,2,Collected)==(1,1),"removed active identity falls back to unlocked frontier");
        Require(CatalogProgress.Resolve(old,added.Name,old[0].Name,2,0,Collected)==(1,0),"removed frontier uses collection evidence not stale index");
        completed.Add(old[1].Name);completed.Add(old[2].Name);
        Require(CatalogProgress.Resolve(old.Append(added).ToArray(),old[2].Name,old[2].Name,2,2,Collected)==(3,2),"completed catalog unlocks newly appended level");
        Require(CatalogProgress.Resolve(old,null,null,int.MaxValue,int.MinValue,_=>false)==(2,0),"corrupt legacy indices bounded");
        Require(CatalogProgress.Resolve(Array.Empty<Puzzle>(),null,null,0,0,_=>false)==(-1,-1),"empty catalog safe");
        Require(CatalogProgress.Resolve(old,old[0].Name,old[2].Name,0,2,_=>false)==(0,0),"locked active level not opened");
        Require(CatalogProgress.Resolve(new[]{old[2],old[0],old[1]},old[1].Name,old[0].Name,1,0,_=>false)==(2,1),"reordered catalog preserves named active level");
    }
}
