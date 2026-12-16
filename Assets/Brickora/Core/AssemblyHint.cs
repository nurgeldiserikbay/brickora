using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    // Explicit opt-in hint. Match the player's partial model against every legal
    // rotation and translation of the target, then offer a reachable next brick.
    public static class AssemblyHint
    {
        public static bool TryNext(Assembly game,out Brick next)
        {
            next=default;
            if(game==null||game.Puzzle.Target.Count==0||game.Complete)return false;
            // Only a valid authored model can be transformed into a playable hint.
            if(game.Puzzle.Target.Any(b=>!b.Part.IsValid||b.X<0||b.Z<0||b.Y<0||b.X>Assembly.Size-b.W||b.Z>Assembly.Size-b.D||b.Y>Assembly.MaxHeight-b.Part.Height))return false;
            var actual=new HashSet<Brick>(game.Bricks);
            var rotated=game.Puzzle.Target.ToArray();
            for(int turn=0;turn<4;turn++){
                int minX=rotated.Min(b=>b.X),minZ=rotated.Min(b=>b.Z);
                int width=rotated.Max(b=>b.X+b.W)-minX;
                int depth=rotated.Max(b=>b.Z+b.D)-minZ;
                // Prefer the original target placement when it still fits.
                var offsets=new List<(int x,int z)>();
                if(turn==0&&minX>=0&&minZ>=0&&minX+width<=Assembly.Size&&minZ+depth<=Assembly.Size)offsets.Add((minX,minZ));
                for(int z=0;z<=Assembly.Size-depth;z++)for(int x=0;x<=Assembly.Size-width;x++)
                    if(!offsets.Contains((x,z)))offsets.Add((x,z));
                foreach(var offset in offsets){
                    var model=rotated.Select(b=>new Brick(b.Part,b.X-minX+offset.x,b.Y,b.Z-minZ+offset.z,b.Turn)).ToArray();
                    var target=new HashSet<Brick>(model);
                    if(!actual.IsSubsetOf(target))continue;
                    var missing=model.Where(brick=>!actual.Contains(brick)).ToArray();
                    // A geometrically matching partial build may already block insertion
                    // of a missing lower brick. Do not recommend a dead-end continuation.
                    if(missing.Any(b=>actual.Any(a=>a.OverlapXZ(b)&&a.Top>b.Y)))continue;
                    foreach(var brick in missing)
                        if(game.CanPlace(brick)&&!missing.Any(b=>b.Y<brick.Y&&b.OverlapXZ(brick))){next=brick;return true;}
                }
                rotated=rotated.Select(b=>new Brick(b.Part,-b.Z-b.D,b.Y,b.X,b.Turn+1)).ToArray();
            }
            return false;
        }
    }
}
