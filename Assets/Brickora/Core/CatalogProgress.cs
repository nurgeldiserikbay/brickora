using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    // Stable catalog names are already the save/collection identity in V1.
    // Keep legacy indices only for the first migration from index-only saves.
    public static class CatalogProgress
    {
        public static (int unlocked,int active) Resolve(
            IReadOnlyList<Puzzle> levels, string unlockedName, string activeName,
            int legacyUnlocked, int legacyActive, Func<string,bool> isCollected)
        {
            if(levels==null||levels.Count==0)return (-1,-1);
            if(isCollected==null)throw new ArgumentNullException(nameof(isCollected));
            int last=levels.Count-1;
            int Clamp(int index)=>Math.Max(0,Math.Min(last,index));
            int Find(string name){
                if(string.IsNullOrEmpty(name))return -1;
                for(int i=0;i<levels.Count;i++)
                    if(string.Equals(levels[i].Name,name,StringComparison.Ordinal))return i;
                return -1;
            }
            int unlocked=string.IsNullOrEmpty(unlockedName)?Clamp(legacyUnlocked):Math.Max(0,Find(unlockedName));
            for(int i=0;i<levels.Count;i++)
                if(isCollected(levels[i].Name))unlocked=Math.Max(unlocked,Math.Min(last,i+1));
            int active=string.IsNullOrEmpty(activeName)?Clamp(legacyActive):Find(activeName);
            if(active<0||active>unlocked)active=unlocked;
            return (unlocked,active);
        }
    }
}
