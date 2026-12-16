using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    // Explicit opt-in hint. Match the player's partial model against legal
    // rotations/translations, preserving the original deterministic preference.
    public static class AssemblyHint
    {
        public static bool TryNext(Assembly game,out Brick next)
        {
            next=default;
            if(game==null||game.Puzzle.Target.Count==0||game.Complete)return false;
            if(game.Puzzle.Target.Any(b=>!b.Part.IsValid||b.X<0||b.Z<0||b.Y<0||b.X>Assembly.Size-b.W||b.Z>Assembly.Size-b.D||b.Y>Assembly.MaxHeight-b.Part.Height))return false;
            Brick found=default;
            var actual=new HashSet<Brick>(game.Bricks);
            var rotated=game.Puzzle.Target.ToArray();
            // Reuse buffers for every attempted translation. In particular, do
            // not allocate a model and a hash set for each rejected position.
            var model=new Brick[rotated.Length];
            var target=new HashSet<Brick>();
            var missing=new List<Brick>(rotated.Length);
            for(int turn=0;turn<4;turn++){
                int minX=rotated.Min(b=>b.X),minZ=rotated.Min(b=>b.Z);
                int width=rotated.Max(b=>b.X+b.W)-minX;
                int depth=rotated.Max(b=>b.Z+b.D)-minZ;
                if(turn==0&&TryOffset(minX,minZ)){next=found;return true;}
                for(int z=0;z<=Assembly.Size-depth;z++)for(int x=0;x<=Assembly.Size-width;x++){
                    if(turn==0&&x==minX&&z==minZ)continue;
                    if(TryOffset(x,z)){next=found;return true;}
                }
                for(int i=0;i<rotated.Length;i++){
                    var b=rotated[i];rotated[i]=new Brick(b.Part,-b.Z-b.D,b.Y,b.X,b.Turn+1);
                }
                bool TryOffset(int x,int z)
                {
                    target.Clear();missing.Clear();
                    for(int i=0;i<rotated.Length;i++){
                        var b=rotated[i];var moved=new Brick(b.Part,b.X-minX+x,b.Y,b.Z-minZ+z,b.Turn);
                        model[i]=moved;target.Add(moved);
                    }
                    if(!actual.IsSubsetOf(target))return false;
                    foreach(var b in model)if(!actual.Contains(b))missing.Add(b);
                    // A matching partial model may block a missing lower brick.
                    foreach(var b in missing)foreach(var a in actual)
                        if(a.OverlapXZ(b)&&a.Top>b.Y)return false;
                    foreach(var b in missing){
                        if(!game.CanPlace(b))continue;
                        bool blocked=false;
                        foreach(var lower in missing)
                            if(lower.Y<b.Y&&lower.OverlapXZ(b)){blocked=true;break;}
                        if(!blocked){found=b;return true;}
                    }
                    return false;
                }
            }
            return false;
        }
    }
}
