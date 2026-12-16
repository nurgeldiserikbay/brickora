using System;
using System.Globalization;
using System.Linq;
using Brickora.Core;

internal static class SaveCompatibilityChecks
{
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run()
    {
        // Literal V1 identifiers are persisted, not enum names. Never reorder them.
        string[] legacyShapes={"One","Two","Three","Four","Square","Wide","PlateTwo","PlateSquare","Five","Six","WideFour","WideFive","WideSix","SquareThree","WideThreeFour","PlateOne","PlateThree","PlateFour","PlateWide","PlateLong"};
        string[] legacyInks={"Red","Blue","Yellow","Green","White","Orange","Purple","Black"};
        for(int i=0;i<legacyShapes.Length;i++)Require(Enum.GetName(typeof(Shape),i)==legacyShapes[i],"V1 shape ID changed: "+i);
        for(int i=0;i<legacyInks.Length;i++)Require(Enum.GetName(typeof(Ink),i)==legacyInks[i],"V1 colour ID changed: "+i);
        string[] legacyNames={"Tiny Tower","Little Duck","Garden Arch","Rocket","Color Castle","Rainbow Steps","Flower Pot","Little House","Robot","Bridge","Mini Train","Sailboat","Beach Chair","Piano","Toy Truck","Lighthouse","Butterfly","Stone Gate","Space Pod","Pixel Heart","Pagoda","Giraffe","Caterpillar","Mountain Cabin","Windmill","Turtle","Double Tower","Color Mosaic","Garden Pavilion","Grand Castle"};
        Require(Levels.All.Take(legacyNames.Length).Select(p=>p.Name).SequenceEqual(legacyNames),"Legacy built-in names/order changed without migration");
        var old=CultureInfo.CurrentCulture;
        try{
            foreach(string culture in new[]{"en-US","fr-FR","ar-SA","kk-KZ"}){
                CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(culture);
                var tower=Levels.All.Single(p=>p.Name=="Tiny Tower");
                // V1 save written by the original prototype, independent of encoder.
                const string partial="1|4,1,2,0,2,0;4,2,2,3,2,0";
                const string complete=partial+";0,0,2,6,2,0";
                foreach(var raw in new[]{partial,complete}){
                    Require(AssemblySave.TryDecode(raw,tower,out var decoded),"Legacy V1 decode "+culture);
                    Require(AssemblySave.Encode(decoded)==raw,"Invariant V1 encoding "+culture);
                    var game=new Assembly(tower);
                    Require(game.TryRestore(decoded),"Legacy V1 restore "+culture);
                    if(!game.Complete)Require(game.Place(tower.Target.Last()),"Legacy partial resume "+culture);
                    Require(game.Complete,"Legacy V1 completion "+culture);
                    Require(AssemblySave.Encode(game.Bricks)==complete,"Legacy completed save "+culture);
                }
                var arch=Levels.All.Single(p=>p.Name=="Garden Arch");
                const string archSave="1|0,3,1,0,2,0;0,3,4,0,2,0;0,4,1,3,2,0;0,4,4,3,2,0;3,0,1,6,2,1;6,2,2,9,2,1";
                Require(AssemblySave.TryDecode(archSave,arch,out var archBricks)&&AssemblySave.Encode(archBricks)==archSave,"Legacy rotation and plate save "+culture);
                var archGame=new Assembly(arch);
                Require(archGame.TryRestore(archBricks)&&archGame.Complete,"Legacy rotated plate completion "+culture);
            }
        }finally{CultureInfo.CurrentCulture=old;}
        var a=new Puzzle("A New Imported Level",Levels.All[0].Target.ToArray());
        var z=new Puzzle("Z Existing Imported Level",Levels.All[0].Target.ToArray());
        var before=LevelFile.Merge(Levels.All,new[]{z});
        var after=LevelFile.Merge(Levels.All,new[]{a,z});
        Require(Array.IndexOf(before,z)!=Array.IndexOf(after,z),"Fixture exercises shifted imported index");
        Require(after.Single(p=>p.Name==z.Name)==z,"Stable named lookup after catalog insertion");
        Require(after.Take(legacyNames.Length).Select(p=>p.Name).SequenceEqual(legacyNames),"Imported asset preserves legacy built-in indices");
        Console.WriteLine("PASS V1 save compatibility: 20 shape IDs, 8 colour IDs, 30 legacy names, 4 cultures, fixed save fixtures and imported index shift");
    }
}
