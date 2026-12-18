using System;

namespace Brickora.Core
{
    // Spatial-only reinforcements for three shipped V1 models. The legacy
    // asset and stock remain untouched, so old saves still decode against V1.
    // Guard the exact authored geometry as well as the display name; a custom
    // level with the same name must never silently acquire extra pieces.
    internal static class SpatialLevelRepairs
    {
        internal static Brick[] For(Puzzle legacy)
        {
            string signature=AssemblySave.Encode(legacy.Target);
            switch(legacy.Name)
            {
                case "Wind-up Penguin":
                    if(signature!="1|6,5,1,0,1,1;6,5,3,0,1,1;18,7,2,1,1,0;1,4,2,2,1,1;4,7,2,2,2,0;1,7,1,0,2,0;1,7,4,0,2,0;1,4,2,5,1,1;4,7,2,5,2,0;18,7,2,8,1,0;5,7,2,9,1,0;15,4,2,12,1,0;15,4,3,12,1,0;6,5,2,13,1,1")return Array.Empty<Brick>();
                    return new[]{new Brick(new Part(Shape.PlateTwo,Ink.Black),1,-1,1),
                        new Brick(new Part(Shape.PlateTwo,Ink.Black),4,-1,1)};
                case "Coffee Mug":
                    if(signature!="1|18,4,1,0,1,0;6,4,3,0,1,0;15,4,3,0,3,0;2,4,1,1,1,0;2,4,3,1,1,0;0,4,2,1,1,0;0,4,2,1,3,0;16,1,3,4,2,1;2,4,1,4,1,0;2,4,3,5,1,0;0,4,2,4,1,0;0,4,2,4,3,0;0,1,5,5,2,0;16,1,3,8,2,1")return Array.Empty<Brick>();
                    return new[]{new Brick(new Part(Shape.PlateSquare,Ink.White),2,-1,2)};
                case "Moon Rover":
                    if(signature!="1|1,7,1,0,1,0;1,7,4,0,1,0;1,7,1,0,3,0;1,7,4,0,3,0;19,7,1,3,1,0;19,7,3,3,1,0;10,4,1,4,1,0;19,4,3,4,1,0;4,1,2,7,2,0;7,4,2,10,2,0;0,4,3,5,4,0;15,7,3,8,4,0;16,1,2,9,4,1;15,0,4,5,1,0;15,2,1,7,1,0;15,2,2,7,1,0")return Array.Empty<Brick>();
                    return new[]{new Brick(new Part(Shape.PlateSquare,Ink.Black),2,2,2)};
                default:return Array.Empty<Brick>();
            }
        }
    }
}
