using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    public static class SpatialPlacement
    {
        // All volumes and connectors must be in world coordinates. Supply only
        // currently unoccupied world connectors. The first part needs no anchor.
        public static bool CanAttach(IReadOnlyList<SpatialBounds> existing,
            IReadOnlyList<SpatialBounds> proposed,
            IReadOnlyList<SpatialConnector> available,
            IReadOnlyList<SpatialConnector> incoming)
        {
            if(existing==null||proposed==null||available==null||incoming==null||proposed.Count==0)return false;
            foreach(var a in existing)if(!a.IsValid)return false;
            foreach(var a in proposed){
                if(!a.IsValid)return false;
                foreach(var b in existing)if(a.Intersects(b))return false;
            }
            foreach(var c in available)if(!c.IsValid)return false;
            foreach(var c in incoming)if(!c.IsValid)return false;
            if(existing.Count==0)return true;
            foreach(var a in available)
                foreach(var b in incoming)
                    if(a.Mates(b))return true;
            return false;
        }
    }
}
