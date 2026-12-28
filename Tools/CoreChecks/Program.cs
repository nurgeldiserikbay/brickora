using System;
using System.Collections.Generic;
using System.Linq;
using Brickora.Core;
static void Check(bool value,string name) { if(!value) throw new Exception(name); Console.WriteLine("PASS "+name); }
foreach(var puzzle in Levels.All) {
    var a=new Assembly(puzzle);
    foreach(var b in puzzle.Target) Check(a.Place(b),puzzle.Name+" legal sequence");
    Check(a.Complete,puzzle.Name+" complete");
    Check(a.Undo()&&!a.Complete,puzzle.Name+" undo");
    Check(a.Redo()&&a.Complete,puzzle.Name+" redo");
    Check(a.Parts.All(p=>a.Remaining(p)==0),puzzle.Name+" inventory");
    a.Reset(); Check(a.Bricks.Count==0&&!a.Complete,puzzle.Name+" reset");
    Check(a.Undo()&&a.Complete,puzzle.Name+" undo reset");
}
var p=Levels.All[0]; var game=new Assembly(p);
var first=p.Target[0]; var second=p.Target[1];
Check(!game.Place(second),"floating part rejected");
Check(game.Place(first),"base accepted");
Check(!game.Place(new Brick(second.Part,first.X,0,first.Z)),"collision rejected");
Check(!game.Place(new Brick(second.Part,-1,0,0)),"out of bounds rejected");
Check(game.Place(second),"stack accepted");
Check(!game.Remove(0),"blocked removal rejected");
Check(game.Remove(1),"top removal accepted");
Check(game.Remaining(second.Part)==1,"remove restores inventory");
Check(game.Undo(),"undo remove");
Check(game.Place(p.Target[2]),"finish");
Check(!game.Place(first),"exhausted supply rejected");
Check(!game.CanRedo,"new command clears redo");
Check(Assembly.Equivalent(p.Target.Select(b=>new Brick(b.Part,b.X+1,b.Y,b.Z+1,b.Turn)),p.Target),"translation equivalence");
Check(Assembly.Equivalent(p.Target.Select(b=>new Brick(b.Part,-b.Z-b.D,b.Y,b.X,b.Turn+1)),p.Target),"rotation equivalence");
Check(!Assembly.Equivalent(p.Target.Select((b,i)=>i==0?new Brick(b.Part,b.X,b.Y,b.Z+1,b.Turn):b),p.Target),"different geometry rejected");

foreach(var puzzle in Levels.All) {
    var original=new Assembly(puzzle);
    foreach(var b in puzzle.Target.Take(puzzle.Target.Count-1)) Check(original.Place(b),"save fixture "+puzzle.Name);
    var encoded=AssemblySave.Encode(original.Bricks);
    Check(AssemblySave.TryDecode(encoded,puzzle,out var decoded),"decode "+puzzle.Name);
    var restored=new Assembly(puzzle);
    Check(restored.TryRestore(decoded)&&restored.Bricks.SequenceEqual(original.Bricks),"round trip "+puzzle.Name);
    Check(!restored.CanUndo&&!restored.CanRedo,"restored history starts clean");
    Check(restored.Place(puzzle.Target.Last())&&restored.Complete,"resume and complete "+puzzle.Name);
    Check(!restored.TryRestore(new[]{puzzle.Target.Last()})&&restored.Complete,"failed restore is atomic "+puzzle.Name);
}
foreach(var invalid in new[]{"2|","1|999,0,0,0,0,0","1|0,999,0,0,0,0","1|0,0,2147483647,0,0,0","1|0,0,0,2147483647,0,0","1|0,0,0,0,0,2","1|malformed","1|;"}) {
    Check(!AssemblySave.TryDecode(invalid,p,out _),"invalid save rejected: "+invalid);
}
Check(AssemblySave.TryDecode("1|",p,out var empty)&&empty.Length==0,"empty save valid");
Check(Levels.All.Select(l=>l.Name).Distinct().Count()==Levels.All.Length,"unique save keys");

Check(Levels.All.Length==30,"thirty built-in levels");
var classicShapes=Enum.GetValues<Shape>().Where(shape=>shape<=PartRange.LastClassicShape).ToArray();
Check(classicShapes.Length==20&&(int)PartRange.LastClassicShape==19&&(int)PartRange.LastClassicInk==7,"twenty classic shapes, eight classic inks");
Check(Enum.GetValues<Shape>().Last()==PartRange.LastShape&&Enum.GetValues<Ink>().Last()==PartRange.LastInk,"part range covers every enum value");
var footprints=classicShapes.Select(shape=>new Part(shape,Ink.Red)).Select(part=>(part.Width,part.Depth,part.Height)).ToArray();
Check(footprints.Distinct().Count()==20,"unique classic shape dimensions");
Check(classicShapes.All(shape=>new Part(shape,Ink.Red).Style==PartStyle.Brick),"classic shapes are studded bricks and plates");
Check(Enum.GetValues<Shape>().All(shape=>new Part(shape,Ink.Pink).IsSpatial)&&!new Part(Shape.TileTwo,Ink.Red).IsValid&&!new Part(Shape.One,Ink.Tan).IsValid,"free-space parts stay off the V1 board");
Check(!LevelFile.TryDecode("BRICKORA-LEVEL-1\nTest\n1|20,0,0,0,0,0",out _,out _)&&!LevelFile.TryDecode("BRICKORA-LEVEL-1\nTest\n1|0,8,0,0,0,0",out _,out _),"V1 level rejects free-space shapes and inks");
foreach(var puzzle in Levels.All) {
    Check(LevelFile.TryCreate(puzzle.Name,puzzle.Target,out var validated,out _),"valid authoring sequence "+puzzle.Name);
    Check(LevelFile.TryDecode(LevelFile.Encode(validated),out var parsed,out _)&&parsed.Name==puzzle.Name&&parsed.Target.SequenceEqual(puzzle.Target),"level file round trip "+puzzle.Name);
}
Check(!LevelFile.TryCreate("../unsafe",p.Target,out _,out _),"invalid level name");
Check(!LevelFile.TryCreate("Empty",Array.Empty<Brick>(),out _,out _),"empty level rejected");
Check(!LevelFile.TryCreate("Unsupported",new[]{p.Target[1]},out _,out _),"unsupported level rejected");
Check(!LevelFile.TryCreate("Overlap",new[]{p.Target[0],p.Target[0]},out _,out _),"overlapping level rejected");
Check(!LevelFile.TryDecode("BRICKORA-LEVEL-2\nTest\n1|",out _,out _),"unknown level version rejected");
Check(!LevelFile.TryDecode("BRICKORA-LEVEL-1\nTest\n1|999,0,0,0,0,0",out _,out _),"unknown shape rejected");
var added=new Puzzle("Custom Model",p.Target.ToArray());
var duplicate=new Puzzle(p.Name.ToLowerInvariant(),p.Target.ToArray());
Check(LevelFile.Merge(Levels.All,new[]{duplicate,added}).Length==31,"custom level merge rejects duplicate name");

var denseTarget=Enumerable.Range(0,6).SelectMany(layer=>Enumerable.Range(0,6).SelectMany(z=>Enumerable.Range(0,6).Select(x=>new Brick(new Part(Shape.One,Ink.Blue),x,layer*3,z)))).ToArray();
var dense=new Puzzle("Dense stress fixture",denseTarget);
var watch=System.Diagnostics.Stopwatch.StartNew();
var stress=new Assembly(dense);
foreach(var b in dense.Target) {
    if(!stress.Candidates(b.Part,b.Turn).Contains(b)||!stress.Place(b))throw new Exception("Dense fixture placement failed.");
}
Check(stress.Complete&&stress.Bricks.Count==216,"216-brick dense assembly and candidate stress");
Check(AssemblySave.TryDecode(AssemblySave.Encode(stress.Bricks),dense,out var denseDecoded)&&denseDecoded.Length==216,"dense assembly save round trip");
Console.WriteLine("Dense core workload elapsed ms: "+watch.ElapsedMilliseconds+" (diagnostic only; not a rendering benchmark)");

foreach(var puzzle in Levels.All){
    var guided=new Assembly(puzzle);
    for(int i=0;i<puzzle.Target.Count;i++){
        if(!AssemblyHint.TryNext(guided,out var next)||!guided.Place(next))throw new Exception("Hint path failed: "+puzzle.Name);
    }
    Check(guided.Complete&&!AssemblyHint.TryNext(guided,out _),"hint path completes "+puzzle.Name);
}
var hintGame=new Assembly(p);
Check(hintGame.Place(new Brick(first.Part,0,0,0)),"translated hint base");
Check(AssemblyHint.TryNext(hintGame,out var translatedHint)&&hintGame.Place(translatedHint),"hint follows translated base");
Check(AssemblyHint.TryNext(hintGame,out var finalHint)&&hintGame.Place(finalHint)&&hintGame.Complete,"translated hint completes");
var wrong=new Assembly(p);
Check(wrong.Place(new Brick(p.Target[2].Part,0,0,0))&&!AssemblyHint.TryNext(wrong,out _),"hint refuses incompatible partial build");
var rotatedPuzzle=Levels.All[2];
var rotatedTarget=rotatedPuzzle.Target.Select(b=>new Brick(b.Part,-b.Z-b.D,b.Y,b.X,b.Turn+1)).ToArray();
int rx=rotatedTarget.Min(b=>b.X),rz=rotatedTarget.Min(b=>b.Z);
var rotatedGame=new Assembly(rotatedPuzzle);
foreach(var b in rotatedTarget.Take(5))Check(rotatedGame.Place(new Brick(b.Part,b.X-rx,b.Y,b.Z-rz,b.Turn)),"rotated partial fixture");
Check(AssemblyHint.TryNext(rotatedGame,out var rotatedHint)&&rotatedGame.Place(rotatedHint)&&rotatedGame.Complete,"hint completes rotated model");

BrickMeshChecks.Run();
LevelAssetChecks.Run();

CatalogProgressChecks.Run();

LevelProgressChecks.Run();
AdPolicyChecks.Run();
ReviewPolicyChecks.Run();

SaveCompatibilityChecks.Run();

LevelDraftChecks.Run();

// Drag relocation is one command and preserves legal serialization order.
var moveGame=new Assembly(Levels.All[0]);
foreach(var brick in Levels.All[0].Target) Check(moveGame.Place(brick),"move fixture");
var beforeMove=moveGame.Bricks.ToArray();
// All four top studs are rotationally equivalent in Tiny Tower. Move to ground
// to exercise an actually non-equivalent placement.
var moved=new Brick(beforeMove[2].Part,4,0,4);
Check(!moveGame.CanMove(0,new Brick(beforeMove[0].Part,0,0,0)),"blocked move rejected");
Check(!moveGame.Move(2,new Brick(beforeMove[2].Part,3,9,3)),"unsupported move rejected");
Check(moveGame.Bricks.SequenceEqual(beforeMove)&&moveGame.Complete,"failed move preserves state");
Check(moveGame.CanMove(2,moved)&&moveGame.Move(2,moved),"valid move");
Check(moveGame.Bricks.Last().Equals(moved)&&moveGame.Remaining(moved.Part)==0&&!moveGame.Complete,"move preserves inventory");
Check(AssemblySave.TryDecode(AssemblySave.Encode(moveGame.Bricks),moveGame.Puzzle,out var movedSave)&&movedSave.SequenceEqual(moveGame.Bricks),"move save round trip");
Check(moveGame.Undo()&&moveGame.Bricks.SequenceEqual(beforeMove)&&moveGame.Complete,"one undo restores move");
Check(!moveGame.Move(2,beforeMove[2])&&moveGame.CanRedo,"no-op preserves redo");
Check(moveGame.Redo()&&moveGame.Bricks.Last().Equals(moved),"redo restores move");
var reorder=new Assembly(new Puzzle("Move order",new Brick(new Part(Shape.One,Ink.Blue),0,0,0),new Brick(new Part(Shape.One,Ink.Red),2,0,0)));
foreach(var brick in reorder.Puzzle.Target) Check(reorder.Place(brick),"reorder fixture");
var originalOrder=reorder.Bricks.ToArray();
Check(reorder.Move(0,new Brick(originalOrder[0].Part,2,3,0)),"move earlier brick onto later brick");
Check(AssemblySave.TryDecode(AssemblySave.Encode(reorder.Bricks),reorder.Puzzle,out _),"reordered move remains serializable");
Check(reorder.Undo()&&reorder.Bricks.SequenceEqual(originalOrder),"undo restores original order");
Check(reorder.Redo()&&reorder.Bricks[0].Equals(originalOrder[1]),"redo restores insertion order");

var origin3=new SpatialPoint(0,0,0);
var anchor3=new SpatialPoint(-7,23,100);
for(int face=0;face<6;face++){
    var stud3=new SpatialConnector(anchor3,(ConnectorFace)face,ConnectorKind.Stud);
    var socket3=new SpatialConnector(origin3,(ConnectorFace)(face^1),ConnectorKind.Socket);
    Check(stud3.Compatible(socket3),"opposite connector faces "+face);
    Check(!stud3.Mates(socket3),"noncoincident connectors do not mate "+face);
    Check(SpatialConnections.SnapTranslations(new[]{stud3,stud3},new[]{socket3}).SequenceEqual(new[]{anchor3}),"deduplicated unrestricted snap "+face);
    Check(stud3.Mates(new SpatialConnector(anchor3,socket3.Face,socket3.Kind)),"aligned connector mates "+face);
    Check(!stud3.Compatible(new SpatialConnector(anchor3,stud3.Face,ConnectorKind.Socket)),"same direction rejected "+face);
    Check(!stud3.Compatible(new SpatialConnector(anchor3,socket3.Face,ConnectorKind.Stud)),"same kind rejected "+face);
}
var overflowStud=new SpatialConnector(new SpatialPoint(long.MaxValue,0,0),ConnectorFace.PositiveX,ConnectorKind.Stud);
var overflowSocket=new SpatialConnector(new SpatialPoint(-1,0,0),ConnectorFace.NegativeX,ConnectorKind.Socket);
Check(!SpatialConnections.SnapTranslations(new[]{overflowStud},new[]{overflowSocket}).Any(),"overflow snap rejected");
Check(!new SpatialConnector(origin3,(ConnectorFace)99,ConnectorKind.Stud).Compatible(overflowSocket),"invalid connector face rejected");

var rotations3=SpatialOrientation.All;
var asymmetric3=new SpatialPoint(2,3,5);
Check(rotations3.Count==24&&rotations3.Select(o=>o.Transform(asymmetric3)).Distinct().Count()==24,"24 unique proper rotations");
Check(rotations3[0].Transform(asymmetric3).Equals(asymmetric3)&&SpatialOrientation.Identity.Transform(asymmetric3).Equals(asymmetric3),"identity orientation");
foreach(var o in rotations3){
    var u=o.Transform(new SpatialPoint(1,0,0));
    var v=o.Transform(new SpatialPoint(0,1,0));
    var w=o.Transform(new SpatialPoint(0,0,1));
    Check(new SpatialPoint(u.Y*v.Z-u.Z*v.Y,u.Z*v.X-u.X*v.Z,u.X*v.Y-u.Y*v.X).Equals(w),"right handed orientation");
    Check(o.Inverse().Transform(o.Transform(asymmetric3)).Equals(asymmetric3),"inverse rotation round trip");
    for(int face=0;face<6;face++){
        var connector=new SpatialConnector(asymmetric3,(ConnectorFace)face,ConnectorKind.Stud);
        var rotated=o.Transform(connector);
        Check(rotated.Position.Equals(o.Transform(asymmetric3))&&rotated.Kind==connector.Kind&&rotated.Face==o.Transform(connector.Face),"connector rotation");
        Check(((int)o.Transform((ConnectorFace)(face^1))^1)==(int)rotated.Face,"opposite faces preserved");
    }
}

var box3=new SpatialBounds(new SpatialPoint(0,0,0),new SpatialPoint(2,3,5));
Check(!box3.Intersects(new SpatialBounds(new SpatialPoint(2,0,0),new SpatialPoint(4,3,5))),"touching volumes legal");
Check(box3.Intersects(new SpatialBounds(new SpatialPoint(1,2,4),new SpatialPoint(3,4,6))),"positive volume overlap rejected");
Check(!box3.Intersects(default),"invalid bounds do not intersect");
foreach(var o in SpatialOrientation.All){
    var shift=new SpatialPoint(-11,17,23);
    var transformed=box3.Transform(o,shift);
    var corners=(from x in new long[]{0,2} from y in new long[]{0,3} from z in new long[]{0,5} select o.Transform(new SpatialPoint(x,y,z))+shift).ToArray();
    Check(transformed.Min.Equals(new SpatialPoint(corners.Min(p=>p.X),corners.Min(p=>p.Y),corners.Min(p=>p.Z)))&&transformed.Max.Equals(new SpatialPoint(corners.Max(p=>p.X),corners.Max(p=>p.Y),corners.Max(p=>p.Z))),"bounds match transformed corners");
    Check(transformed.Intersects(transformed),"rotated volume overlaps itself");
}

var sideVolume=new SpatialBounds(new SpatialPoint(2,0,0),new SpatialPoint(4,3,5));
var seam=new SpatialPoint(2,1,1);
var sideStud=new SpatialConnector(seam,ConnectorFace.PositiveX,ConnectorKind.Stud);
var sideSocket=new SpatialConnector(seam,ConnectorFace.NegativeX,ConnectorKind.Socket);
Check(SpatialPlacement.CanAttach(Array.Empty<SpatialBounds>(),new[]{sideVolume},Array.Empty<SpatialConnector>(),Array.Empty<SpatialConnector>()),"first part needs no platform");
Check(SpatialPlacement.CanAttach(new[]{box3},new[]{sideVolume},new[]{sideStud},new[]{sideSocket}),"side attachment legal");
Check(!SpatialPlacement.CanAttach(new[]{box3},new[]{sideVolume},Array.Empty<SpatialConnector>(),new[]{sideSocket}),"no free connection rejected");
Check(!SpatialPlacement.CanAttach(new[]{box3},new[]{box3},new[]{sideStud},new[]{sideSocket}),"collision overrides mating connectors");
Check(!SpatialPlacement.CanAttach(new[]{box3},new[]{sideVolume},new[]{sideStud},Array.Empty<SpatialConnector>()),"disconnected part rejected");
Check(!SpatialPlacement.CanAttach(Array.Empty<SpatialBounds>(),new[]{default(SpatialBounds)},Array.Empty<SpatialConnector>(),Array.Empty<SpatialConnector>()),"invalid first part rejected");

IReadOnlyList<SpatialConnector> chainA=new[]{new SpatialConnector(new SpatialPoint(1,0,0),ConnectorFace.PositiveX,ConnectorKind.Stud)};
IReadOnlyList<SpatialConnector> chainB=new[]{
    new SpatialConnector(new SpatialPoint(1,0,0),ConnectorFace.NegativeX,ConnectorKind.Socket),
    new SpatialConnector(new SpatialPoint(2,0,0),ConnectorFace.PositiveX,ConnectorKind.Stud)};
IReadOnlyList<SpatialConnector> chainC=new[]{new SpatialConnector(new SpatialPoint(2,0,0),ConnectorFace.NegativeX,ConnectorKind.Socket)};
var chain3=new[]{chainA,chainB,chainC};
Check(SpatialConnectivity.TryBuild(chain3,out var graph3)&&graph3.IsConnected&&graph3.Joints.Count==2,"connected three part chain");
Check(graph3.IsOccupied(1,0)&&graph3.IsOccupied(1,1)&&graph3.AreConnected(0,2),"occupied endpoints and transitive connectivity");
Check(!SpatialConnectivity.CanDetach(chain3,1)&&SpatialConnectivity.CanDetach(chain3,0)&&SpatialConnectivity.CanDetach(chain3,2),"bridge cannot detach, endpoints can");
Check(!SpatialConnectivity.TryBuild(new[]{chainA,chainB,chainB},out _),"ambiguous multiple mates rejected");
Check(!SpatialConnectivity.TryBuild(new IReadOnlyList<SpatialConnector>[]{new[]{chainA[0],chainA[0]}},out _),"duplicate connector rejected");
Check(SpatialConnectivity.TryBuild(new[]{chainA,chainC},out var separate3)&&!separate3.IsConnected&&separate3.ComponentCount==2&&!separate3.IsOccupied(0,0),"disconnected components tracked");
Check(SpatialConnectivity.TryBuild(Array.Empty<IReadOnlyList<SpatialConnector>>(),out var emptyGraph3)&&emptyGraph3.IsConnected&&emptyGraph3.ComponentCount==0,"empty model legal");
Check(SpatialConnectivity.CanDetach(new[]{chainA},0),"last part can detach");

SpatialPart UnitSpatial(int id,long x) => UnitSpatialY(id,x,0);
SpatialPart UnitSpatialY(int id,long x,long y) => new SpatialPart(id,
    new[]{new SpatialBounds(new SpatialPoint(x,y,0),new SpatialPoint(x+1,y+1,1))},
    new[]{new SpatialConnector(new SpatialPoint(x,y,0),ConnectorFace.NegativeX,ConnectorKind.Socket),
          new SpatialConnector(new SpatialPoint(x+1,y,0),ConnectorFace.PositiveX,ConnectorKind.Stud)});
var spatialModel=new SpatialAssembly();
var unitA=UnitSpatial(1,-20);var unitB=UnitSpatial(2,-19);var unitC=UnitSpatial(3,-18);
Check(spatialModel.Place(unitA)&&spatialModel.Place(unitB)&&spatialModel.Place(unitC),"boardless chain placement");
var spatialBefore=spatialModel.Parts;var graphBefore=spatialModel.Graph;
Check(!spatialModel.Place(UnitSpatial(4,-19))&&!spatialModel.Place(UnitSpatialY(4,20,1))&&!spatialModel.Place(UnitSpatial(1,-17)),"collision, floating and duplicate placements rejected");
Check(spatialModel.CanPlace(UnitSpatial(4,20))&&!spatialModel.CanPlace(UnitSpatialY(4,20,-1)),"a separate part may stand on the floor, not below it");
Check(spatialModel.CanRemove(2)&&spatialModel.CanMove(2,UnitSpatial(2,-21))&&!spatialModel.CanMove(2,UnitSpatialY(2,30,1)),"pieces left standing on the floor stay legal; a floating piece does not");
Check(!spatialModel.Move(3,UnitSpatial(4,-21))&&ReferenceEquals(spatialBefore,spatialModel.Parts)&&ReferenceEquals(graphBefore,spatialModel.Graph),"rejected edits leave model and graph unchanged");
Check(spatialModel.CanMove(3,UnitSpatial(3,-21))&&spatialModel.Move(3,UnitSpatial(3,-21))&&spatialModel.Graph.IsConnected,"atomic relocation to opposite side");
Check(spatialModel.Remove(3)&&spatialModel.Parts.Count==2,"endpoint removal");
Check(spatialModel.TryRestore(new[]{unitC,unitA,unitB})&&spatialModel.Graph.Joints.Count==2,"restore independent of insertion order");
Check(!spatialModel.TryRestore(new[]{unitA,UnitSpatialY(3,-18,1)})&&spatialModel.Parts.Count==3,"invalid restore atomic");
Check(spatialModel.TryRestore(Array.Empty<SpatialPart>())&&spatialModel.Parts.Count==0,"empty spatial restore");

var spatialHistory=new SpatialAssembly();
Check(spatialHistory.Place(unitA)&&spatialHistory.Place(unitB)&&spatialHistory.Place(unitC),"spatial history fixture");
var oldSpatialPose=spatialHistory.Parts[2];
var newSpatialPose=UnitSpatial(3,-21);
Check(spatialHistory.Move(3,newSpatialPose)&&spatialHistory.Undo()&&ReferenceEquals(spatialHistory.Parts[2],oldSpatialPose),"spatial undo relocation");
Check(!spatialHistory.Move(2,UnitSpatialY(2,30,1))&&!spatialHistory.Move(3,oldSpatialPose)&&spatialHistory.CanRedo,"rejected spatial edits preserve redo");
Check(spatialHistory.Redo()&&ReferenceEquals(spatialHistory.Parts[2],newSpatialPose)&&spatialHistory.Graph.IsConnected,"spatial redo relocation");
Check(spatialHistory.Remove(3)&&spatialHistory.Undo()&&spatialHistory.Parts.Count==3&&spatialHistory.Graph.Joints.Count==2,"spatial undo removal restores joints");
Check(spatialHistory.Reset()&&spatialHistory.Parts.Count==0&&!spatialHistory.CanRedo,"spatial reset clears redo");
Check(spatialHistory.Undo()&&spatialHistory.Parts.Count==3&&spatialHistory.Redo()&&spatialHistory.Parts.Count==0,"spatial reset round trip");
Check(!spatialHistory.TryRestore(new[]{unitA,UnitSpatialY(3,-18,1)})&&spatialHistory.CanUndo,"failed restore preserves history");
Check(spatialHistory.TryRestore(new[]{unitA,unitB})&&!spatialHistory.CanUndo&&!spatialHistory.CanRedo,"successful restore clears history");
var boundedSpatial=new SpatialAssembly();
Check(boundedSpatial.Place(unitA),"bounded history root");
for(int i=0;i<SpatialAssembly.HistoryLimit+20;i++){
    if(!boundedSpatial.Move(1,UnitSpatial(1,i)))throw new Exception("bounded history move failed");
}
int spatialUndoCount=0;
while(boundedSpatial.Undo())spatialUndoCount++;
Check(spatialUndoCount==SpatialAssembly.HistoryLimit&&boundedSpatial.Parts.Count==1,"spatial history bounded");
int spatialRedoCount=0;
while(boundedSpatial.Redo())spatialRedoCount++;
Check(spatialRedoCount==SpatialAssembly.HistoryLimit&&boundedSpatial.Parts[0].Bounds[0].Min.X==SpatialAssembly.HistoryLimit+19,"spatial redo bounded");

var catalog3=SpatialCatalog.Standard;
Check(catalog3.Definitions.Count==Enum.GetValues(typeof(Shape)).Length,"catalog covers all original shapes");
foreach(Shape shape3 in Enum.GetValues(typeof(Shape))){
    var legacy=new Part(shape3,Ink.Red);
    int studs3=Enumerable.Range(0,legacy.Width).Sum(x=>Enumerable.Range(0,legacy.Depth).Count(z=>legacy.StudAt(x,z)));
    if(legacy.Style==PartStyle.Barrel)studs3=legacy.Depth;
    int sockets3=Enumerable.Range(0,legacy.Width).Sum(x=>Enumerable.Range(0,legacy.Depth).Count(z=>legacy.SocketAt(x,z)));
    Check(catalog3.TryGet(shape3.ToString(),out var definition3)&&definition3.Connectors.Count==sockets3+studs3
        &&definition3.Connectors.Count(c=>c.Kind==ConnectorKind.Socket)==sockets3,"standard shape ports");
    Check(legacy.Style switch{PartStyle.Tile=>studs3==0,PartStyle.Dome=>studs3==0,PartStyle.Cone=>studs3==(legacy.Width==1?1:0),PartStyle.Barrel=>studs3==legacy.Depth,PartStyle.Slope or PartStyle.Curve=>studs3==legacy.Width,_=>studs3==legacy.Width*legacy.Depth},"part style studs: "+shape3);
    var volume3=definition3.Bounds[0];
    Check(volume3.Max.X-volume3.Min.X==legacy.Width*SpatialCatalog.UnitsPerStud&&volume3.Max.Y==legacy.Height*SpatialCatalog.UnitsPerLayer&&volume3.Max.Z-volume3.Min.Z==legacy.Depth*SpatialCatalog.UnitsPerStud,"standard shape nominal dimensions");
    for(int ori3=0;ori3<24;ori3++){
        var pose3=new SpatialPose(new SpatialPoint(-300,160,80),ori3);
        Check(definition3.TryCreate(1,Ink.Blue,pose3,out var brick3)&&brick3.Definition==definition3&&brick3.Pose.Equals(pose3)&&brick3.Ink==Ink.Blue,"catalog orientation preserves identity");
        Check(brick3.Bounds[0].Min.Equals(volume3.Transform(pose3.Orientation,pose3.Position).Min)&&brick3.Connectors[0].Face==pose3.Orientation.Transform(definition3.Connectors[0].Face),"catalog ports and volumes share pose");
    }
}
var spatialStockModel=new SpatialAssembly();
var rootPose3=new SpatialPose(new SpatialPoint(500,600,-700));
var topPose3=new SpatialPose(new SpatialPoint(500,696,-700));
var bottomPose3=new SpatialPose(new SpatialPoint(500,504,-700));
Check(catalog3.TryCreate("One",1,Ink.Red,rootPose3,out var root3),"catalog root");
Check(catalog3.TryCreate("One",2,Ink.Blue,topPose3,out var upper3),"catalog upper");
Check(spatialStockModel.Place(root3)&&spatialStockModel.Place(upper3)&&spatialStockModel.Graph.Joints.Count==1,"catalog boardless stacked bricks");
Check(!spatialStockModel.CanMove(2,topPose3)&&!spatialStockModel.Move(2,rootPose3),"catalog no-op and overlap rejected");
Check(catalog3.TryCreate("One",2,Ink.Red,bottomPose3,out var wrongInk3)&&!spatialStockModel.Move(2,wrongInk3),"move cannot recolor");
Check(catalog3.TryCreate("Two",2,Ink.Blue,bottomPose3,out var wrongShape3)&&!spatialStockModel.Move(2,wrongShape3),"move cannot change shape");
Check(!spatialStockModel.Move(2,new SpatialPart(2,upper3.Bounds,upper3.Connectors)),"move cannot discard catalog identity");
Check(spatialStockModel.CanMove(2,bottomPose3)&&spatialStockModel.Move(2,bottomPose3)&&spatialStockModel.Parts[1].Pose.Equals(bottomPose3),"catalog pose-only move");
Check(spatialStockModel.Undo()&&spatialStockModel.Parts[1].Pose.Equals(topPose3)&&spatialStockModel.Redo()&&spatialStockModel.Parts[1].Pose.Equals(bottomPose3),"catalog pose survives history");
Check(!catalog3.TryCreate("missing",3,Ink.Red,rootPose3,out _)&&!catalog3.TryCreate("One",3,Ink.Red,new SpatialPose(new SpatialPoint(long.MaxValue,0,0)),out _),"invalid catalog previews rejected");
var customVolumes3=new[]{new SpatialBounds(new SpatialPoint(0,0,0),new SpatialPoint(2,1,1)),new SpatialBounds(new SpatialPoint(0,1,0),new SpatialPoint(1,2,1))};
var stepped3=new SpatialPartDefinition("step",customVolumes3,Array.Empty<SpatialConnector>());
customVolumes3[0]=default;
Check(stepped3.TryCreate(3,Ink.Green,new SpatialPose(default,7),out var compound3)&&compound3.Bounds.Count==2&&compound3.Bounds.All(v=>v.IsValid),"compound shape is immutable and rotates all volumes");

var snapAssembly=new SpatialAssembly();
var snapCatalog=SpatialCatalog.Standard;
Check(snapCatalog.TryGet("One",out var snapOne)&&snapCatalog.TryGet("Two",out _),"snap fixture definitions");
var snapOrigin=new SpatialPose(new SpatialPoint(-500,800,250));
Check(SpatialSnap.TryPlace(snapAssembly,snapOne,1,Ink.Red,snapOrigin,0,out var snapRoot)&&snapRoot.Pose.Equals(snapOrigin)&&snapAssembly.Parts.Count==0,"first drag freely previews without platform");
Check(snapAssembly.Place(snapRoot),"first drag commit");
var snapNearTop=new SpatialPose(new SpatialPoint(-500,900,250));
var snapExactTop=new SpatialPose(new SpatialPoint(-500,896,250));
var snapExactBottom=new SpatialPose(new SpatialPoint(-500,704,250));
var snapBefore=snapAssembly.Parts;
Check(!SpatialSnap.TryPlace(snapAssembly,snapOne,2,Ink.Blue,snapNearTop,3,out _),"snap outside radius rejects");
Check(SpatialSnap.TryPlace(snapAssembly,snapOne,2,Ink.Blue,snapNearTop,4,out var snappedTop)&&snappedTop.Pose.Equals(snapExactTop),"closest snap at exact radius");
Check(ReferenceEquals(snapBefore,snapAssembly.Parts)&&!snapAssembly.CanRedo&&snapAssembly.Parts.Count==1,"snap preview does not edit");
Check(snapAssembly.Place(snappedTop),"snap commit");
Check(!SpatialSnap.TryPlace(snapAssembly,snapOne,3,Ink.Green,snapExactTop,0,out _),"occupied connectors cannot snap");
Check(SpatialSnap.TryMove(snapAssembly,2,snapExactTop,0,out var unchangedSnap)&&ReferenceEquals(snappedTop,unchangedSnap),"no-op preview holds original pose");
Check(SpatialSnap.TryMove(snapAssembly,2,snapOrigin,96,out var tiedSnap)&&tiedSnap.Pose.Equals(snapExactBottom),"equal-distance snaps use deterministic coordinate tie break");
Check(snapAssembly.Move(2,tiedSnap)&&snapAssembly.Undo()&&snapAssembly.Parts[1].Pose.Equals(snapExactTop),"drag commit supports undo");
Check(SpatialSnap.TryMove(snapAssembly,2,snapExactTop,0,out _)&&snapAssembly.CanRedo,"preview preserves redo");
Check(!SpatialSnap.TryMove(snapAssembly,99,snapOrigin,50,out _)&&!SpatialSnap.TryPlace(snapAssembly,snapOne,1,Ink.Blue,snapOrigin,50,out _)&&!SpatialSnap.TryMove(snapAssembly,1,snapOrigin,double.NaN,out _),"invalid drag requests rejected");
var sideSnapAssembly=new SpatialAssembly();
int sideSnapOrientation=Enumerable.Range(0,24).First(i=>SpatialOrientation.All[i].Transform(ConnectorFace.PositiveY)==ConnectorFace.PositiveX);
Check(SpatialSnap.TryPlace(sideSnapAssembly,snapOne,1,Ink.Yellow,new SpatialPose(default,sideSnapOrientation),0,out var sideSnapRoot)&&sideSnapAssembly.Place(sideSnapRoot),"side snap root");
Check(SpatialSnap.TryPlace(sideSnapAssembly,snapOne,2,Ink.Yellow,new SpatialPose(new SpatialPoint(99,0,0),sideSnapOrientation),3,out var sideSnapPart)&&sideSnapPart.Pose.Position.Equals(new SpatialPoint(96,0,0))&&sideSnapAssembly.Place(sideSnapPart),"sideways snap with no board");
var fallbackSnapAssembly=new SpatialAssembly();
Check(snapCatalog.TryCreate("Two",1,Ink.Red,default,out var fallbackRoot)&&fallbackSnapAssembly.Place(fallbackRoot),"fallback two-stud root");
Check(snapCatalog.TryCreate("One",2,Ink.Blue,new SpatialPose(new SpatialPoint(0,96,-50)),out var obstacleSnap),"fallback obstacle fixture");
var obstacleSocket=new SpatialPart(2,obstacleSnap.Bounds,new[]{obstacleSnap.Connectors[0]});
Check(fallbackSnapAssembly.Place(obstacleSocket),"fallback obstructed connector");
Check(snapCatalog.TryGet("Two",out var snapTwo),"fallback two-stud definition");
Check(SpatialSnap.TryPlace(fallbackSnapAssembly,snapTwo,3,Ink.Green,new SpatialPose(new SpatialPoint(0,96,0)),100,out var fallbackSnap)&&fallbackSnap.Pose.Position.Equals(new SpatialPoint(0,96,100)),"colliding nearest candidate skipped for next valid fit");
var floorSnapAssembly=new SpatialAssembly();
Check(snapCatalog.TryCreate("Two",1,Ink.Red,default,out var floorRoot)&&floorSnapAssembly.Place(floorRoot),"floor fixture root");
Check(SpatialSnap.TryPlace(floorSnapAssembly,snapTwo,2,Ink.Blue,new SpatialPose(new SpatialPoint(8,12,212)),200,out var floorBeside)
    &&floorBeside.Pose.Position.Equals(new SpatialPoint(0,0,200))&&floorSnapAssembly.Place(floorBeside)&&floorSnapAssembly.Graph.ComponentCount==2,"brick snaps beside another on the floor");
Check(SpatialSnap.TryPlace(floorSnapAssembly,snapTwo,3,Ink.Green,new SpatialPose(new SpatialPoint(0,100,100)),200,out var floorBridge)&&floorSnapAssembly.Place(floorBridge)&&floorSnapAssembly.Graph.IsConnected,"a brick on top bridges the floor pieces");
var extremeSnapAssembly=new SpatialAssembly();
var extremeSnapOrigin=new SpatialPose(new SpatialPoint(long.MaxValue-200,0,0));
Check(SpatialSnap.TryPlace(extremeSnapAssembly,snapOne,1,Ink.Red,extremeSnapOrigin,0,out var extremeSnapRoot)&&extremeSnapAssembly.Place(extremeSnapRoot),"large coordinate snap root");
Check(!SpatialSnap.TryPlace(extremeSnapAssembly,snapOne,2,Ink.Red,new SpatialPose(new SpatialPoint(long.MaxValue-199,96,0)),0,out _)&&SpatialSnap.TryPlace(extremeSnapAssembly,snapOne,2,Ink.Red,new SpatialPose(new SpatialPoint(long.MaxValue-199,96,0)),1,out _),"large coordinate preserves one-unit radius");

var buildStock=new[]{new SpatialStock("One",Ink.Red,1),new SpatialStock("One",Ink.Blue,2)};
var inventoryBuild=new SpatialBuild(SpatialCatalog.Standard,buildStock);
buildStock[0]=new SpatialStock("One",Ink.Red,99);
var buildRootPose=new SpatialPose(new SpatialPoint(-300,500,200));
var buildTopPose=new SpatialPose(new SpatialPoint(-300,596,200));
var buildBottomPose=new SpatialPose(new SpatialPoint(-300,404,200));
Check(inventoryBuild.Remaining("One",Ink.Red)==1&&inventoryBuild.Remaining("missing",Ink.Red)==0&&inventoryBuild.NextId==1,"spatial stock copied and counted by shape/color");
Check(inventoryBuild.TryPreviewPlace("One",Ink.Red,buildRootPose,0,out var stockRoot)&&inventoryBuild.Remaining("One",Ink.Red)==1&&inventoryBuild.Place(stockRoot),"stock consumed only on commit");
Check(inventoryBuild.Remaining("One",Ink.Red)==0&&!inventoryBuild.TryPreviewPlace("One",Ink.Red,buildTopPose,0,out _),"exhausted stock not previewable");
Check(inventoryBuild.TryPreviewPlace("One",Ink.Blue,buildTopPose,0,out var stockBlue)&&stockBlue.Id==2&&inventoryBuild.Place(stockBlue),"distinct color stock");
Check(inventoryBuild.TryPreviewPlace("One",Ink.Blue,new SpatialPose(new SpatialPoint(-300,692,200)),0,out var stockTip)&&inventoryBuild.Place(stockTip),"second blue available");
Check(inventoryBuild.Remaining("One",Ink.Blue)==0&&!inventoryBuild.Remove(2)&&inventoryBuild.Parts.Count==3,"bridge removal does not refund stock");
Check(inventoryBuild.Remove(3)&&inventoryBuild.Remaining("One",Ink.Blue)==1&&inventoryBuild.NextId==3,"endpoint removal refunds stock");
Check(inventoryBuild.Undo()&&inventoryBuild.Remaining("One",Ink.Blue)==0&&inventoryBuild.Redo()&&inventoryBuild.Remaining("One",Ink.Blue)==1,"undo redo inventory derived");
Check(inventoryBuild.TryPreviewMove(2,buildBottomPose,0,out var stockMoved)&&inventoryBuild.Move(2,stockMoved)&&inventoryBuild.Remaining("One",Ink.Blue)==1,"move preserves inventory");
Check(inventoryBuild.Undo()&&inventoryBuild.CanRedo,"stock move undo");
var stockBefore=inventoryBuild.Parts;
Check(SpatialCatalog.Standard.TryCreate("One",3,Ink.Red,buildBottomPose,out var stockOver)&&!inventoryBuild.Place(stockOver)&&!inventoryBuild.TryRestore(new[]{stockRoot,stockOver})&&ReferenceEquals(stockBefore,inventoryBuild.Parts)&&inventoryBuild.CanRedo,"overstock edits and restores atomic");
var foreignDefinition=new SpatialPartDefinition("One",snapOne.Bounds,snapOne.Connectors);
Check(foreignDefinition.TryCreate(3,Ink.Blue,buildBottomPose,out var foreignPart)&&!inventoryBuild.Place(foreignPart),"foreign geometry cannot spoof inventory identity");
Check(SpatialBuildSave.TryEncode(inventoryBuild,out var buildingSave)&&buildingSave.StartsWith("2|"),"save v2 encode");
var loadedBuild=new SpatialBuild(SpatialCatalog.Standard,inventoryBuild.Supply);
Check(SpatialBuildSave.TryLoad(buildingSave,loadedBuild)&&loadedBuild.Parts.Count==2&&loadedBuild.Parts[0].Pose.Equals(buildRootPose)&&loadedBuild.Parts[1].Pose.Equals(buildTopPose)&&loadedBuild.Remaining("One",Ink.Blue)==1&&!loadedBuild.CanUndo,"save v2 exact pose and stock roundtrip");
Check(SpatialBuildSave.TryEncode(loadedBuild,out var reencodedBuilding)&&reencodedBuilding==buildingSave,"save v2 deterministic roundtrip");
Check(loadedBuild.Move(2,buildBottomPose)&&loadedBuild.CanUndo,"load failure fixture history");
var loadedBefore=loadedBuild.Parts;
Check(!SpatialBuildSave.TryLoad("1|",loadedBuild)&&!SpatialBuildSave.TryLoad(buildingSave+";",loadedBuild)&&!SpatialBuildSave.TryLoad("2|1,!!!!,0,0,0,0,0",loadedBuild)&&!SpatialBuildSave.TryLoad("2|"+new string('x',SpatialBuildSave.MaxLength),loadedBuild)&&ReferenceEquals(loadedBefore,loadedBuild.Parts)&&loadedBuild.CanUndo,"corrupt and oversized saves leave model and history intact");
var insufficientBuild=new SpatialBuild(SpatialCatalog.Standard,new[]{new SpatialStock("One",Ink.Red,1)});
Check(!SpatialBuildSave.TryLoad(buildingSave,insufficientBuild)&&insufficientBuild.Parts.Count==0,"save cannot manufacture inventory");
Check(SpatialBuildSave.TryLoad("2|",loadedBuild)&&loadedBuild.Parts.Count==0&&loadedBuild.Remaining("One",Ink.Red)==1&&!loadedBuild.CanUndo,"empty save resets stock and history");
var recoveryBuild=new SpatialBuild(SpatialCatalog.Standard,inventoryBuild.Supply);
Check(SpatialBuildSave.RestoreLatest("broken",buildingSave,recoveryBuild)==SpatialSaveSource.Backup&&recoveryBuild.Parts.Count==2,"invalid primary recovers last good snapshot");
Check(SpatialBuildSave.RestoreLatest(null,buildingSave,recoveryBuild)==SpatialSaveSource.Backup&&recoveryBuild.Parts.Count==2,"missing primary recovers backup");
Check(recoveryBuild.Move(2,buildBottomPose)&&recoveryBuild.CanUndo,"recovery atomic fixture");
var recoveryBefore=recoveryBuild.Parts;
Check(SpatialBuildSave.RestoreLatest("broken","also broken",recoveryBuild)==SpatialSaveSource.None&&ReferenceEquals(recoveryBefore,recoveryBuild.Parts)&&recoveryBuild.CanUndo,"two invalid slots preserve current model and history");
Check(SpatialBuildSave.RestoreLatest("2|",buildingSave,recoveryBuild)==SpatialSaveSource.Primary&&recoveryBuild.Parts.Count==0,"intentional empty primary never resurrects backup");
Check(SpatialBuildSave.RestoreLatest(buildingSave,"2|",recoveryBuild)==SpatialSaveSource.Primary&&recoveryBuild.Parts.Count==2,"valid primary wins over older backup");
Check(SpatialBuildSave.RestoreLatest("bad",buildingSave,insufficientBuild)==SpatialSaveSource.None&&insufficientBuild.Parts.Count==0,"recovery cannot bypass level stock validation");
Check(inventoryBuild.Reset()&&inventoryBuild.Remaining("One",Ink.Red)==1&&inventoryBuild.Undo()&&inventoryBuild.Remaining("One",Ink.Red)==0,"reset and undo stock");
var unusualDefinition=new SpatialPartDefinition("step;雪,blue",snapOne.Bounds,snapOne.Connectors);
var unusualCatalog=new SpatialCatalog(new[]{unusualDefinition});
var unusualSupply=new[]{new SpatialStock(unusualDefinition.Key,Ink.Purple,1)};
var unusualBuild=new SpatialBuild(unusualCatalog,unusualSupply);
var unusualPose=new SpatialPose(new SpatialPoint(-900,500,750),13);
Check(unusualBuild.TryPreviewPlace(unusualDefinition.Key,Ink.Purple,unusualPose,0,out var unusualPart)&&unusualBuild.Place(unusualPart),"custom shape and orientation fixture");
Check(SpatialBuildSave.TryEncode(unusualBuild,out var unusualSave),"custom key encode");
var unusualLoaded=new SpatialBuild(unusualCatalog,unusualSupply);
Check(SpatialBuildSave.TryLoad(unusualSave,unusualLoaded)&&unusualLoaded.Parts[0].Pose.Equals(unusualPose)&&unusualLoaded.Parts[0].Definition.Key==unusualDefinition.Key,"custom Unicode key and orientation roundtrip");

int spatialCompatibleLevels=0;
foreach(var legacyPuzzle in Levels.All)
{
    if(!SpatialPuzzle.TryFromLegacy(legacyPuzzle,out var converted))continue;
    spatialCompatibleLevels++;
    var levelBuild=converted.CreateBuild();
    foreach(var targetPiece in converted.Target)
        Check(levelBuild.Place(targetPiece),"connected spatial target prefix "+legacyPuzzle.Name);
    Check(converted.IsComplete(levelBuild),"converted spatial level complete "+legacyPuzzle.Name);
}
Check(spatialCompatibleLevels==Levels.All.Length,"all built-in levels can use spatial mode");
Console.WriteLine("Spatial-compatible built-in levels: "+spatialCompatibleLevels+"/"+Levels.All.Length);
var disjointLegacy=new Puzzle("Disjoint",new Brick(new Part(Shape.One,Ink.Red),0,0,0),new Brick(new Part(Shape.One,Ink.Blue),1,0,0));
Check(!SpatialPuzzle.TryFromLegacy(disjointLegacy,out _),"disconnected legacy target stays in V1");
Check(SpatialPuzzle.TryFromLegacy(Levels.All[0],out var spatialGoal),"spatial goal fixture");
for(int globalIndex=0;globalIndex<24;globalIndex++)
{
    var globalOrientation=SpatialOrientation.All[globalIndex];
    var rotatedGoal=spatialGoal.CreateBuild();
    var rotatedPieces=new List<SpatialPart>();
    foreach(var goalPiece in spatialGoal.Target.Reverse())
    {
        var localOrientation=goalPiece.Pose.Orientation;
        int combinedIndex=Enumerable.Range(0,24).First(i=>{
            var candidate=SpatialOrientation.All[i];
            return candidate.X==globalOrientation.Transform(localOrientation.X)&&candidate.Y==globalOrientation.Transform(localOrientation.Y)&&candidate.Z==globalOrientation.Transform(localOrientation.Z);
        });
        var rotatedPose=new SpatialPose(globalOrientation.Transform(goalPiece.Pose.Position)+new SpatialPoint(-400,1200,900),combinedIndex);
        Check(goalPiece.Definition.TryCreate(goalPiece.Id+100,goalPiece.Ink,rotatedPose,out var rotatedPiece),"global transform fixture");
        rotatedPieces.Add(rotatedPiece);
    }
    Check(rotatedGoal.TryRestore(rotatedPieces)&&spatialGoal.IsComplete(rotatedGoal),"spatial completion ignores global rotation, translation, IDs and order");
}
var wrongGoal=spatialGoal.CreateBuild();
foreach(var goalPiece in spatialGoal.Target)
{
    var delta=goalPiece.Ink==Ink.Blue?default:new SpatialPoint(100,0,0);
    Check(goalPiece.Definition.TryCreate(goalPiece.Id,goalPiece.Ink,new SpatialPose(goalPiece.Pose.Position+delta,goalPiece.Pose.OrientationIndex),out var shiftedGoal)&&wrongGoal.Place(shiftedGoal),"wrong but connected shape fixture");
}
Check(!spatialGoal.IsComplete(wrongGoal),"same inventory in wrong relative geometry is not complete");
Check(!spatialGoal.IsComplete(spatialGoal.CreateBuild()),"empty spatial build not complete");

var dragBuild=new SpatialBuild(SpatialCatalog.Standard,new[]{new SpatialStock("One",Ink.Red,1),new SpatialStock("One",Ink.Blue,2)});
var dragSession=new SpatialDragSession(dragBuild);
var dragRootPose=new SpatialPose(new SpatialPoint(300,-400,800));
var dragTopPose=new SpatialPose(new SpatialPoint(300,-304,800));
var dragBottomPose=new SpatialPose(new SpatialPoint(300,-496,800));
Check(dragSession.BeginPlace(7,"One",Ink.Red)&&dragSession.Update(7,dragRootPose,0)&&dragSession.Preview!=null,"drag root preview");
Check(!dragSession.BeginPlace(8,"One",Ink.Blue)&&!dragSession.Update(8,dragTopPose,0)&&dragSession.Release(8)==SpatialDropResult.Rejected&&dragSession.Active&&dragSession.Preview.Pose.Equals(dragRootPose),"other pointer cannot hijack gesture");
Check(dragBuild.Parts.Count==0&&dragSession.Release(7)==SpatialDropResult.Placed&&dragBuild.Parts.Count==1&&!dragSession.Active&&dragSession.Preview==null,"release commits exactly once");
Check(dragSession.Release(7)==SpatialDropResult.Rejected&&!dragSession.BeginPlace(7,"One",Ink.Red),"repeated release and exhausted stock rejected");
Check(dragSession.BeginPlace(7,"One",Ink.Blue)&&dragSession.Update(7,dragTopPose,0),"drag valid preview before invalid");
Check(!dragSession.Update(7,new SpatialPose(new SpatialPoint(999,999,999)),0)&&dragSession.Preview==null&&dragSession.Release(7)==SpatialDropResult.Rejected&&dragBuild.Parts.Count==1,"invalid preview cannot commit prior valid position");
Check(dragSession.BeginPlace(7,"One",Ink.Blue)&&dragSession.Update(7,dragTopPose,0),"drag cancel fixture");
Check(!dragSession.Cancel(8)&&dragSession.Cancel(7)&&dragSession.Release(7)==SpatialDropResult.Rejected&&dragBuild.Remaining("One",Ink.Blue)==2,"cancel does not spend stock");
Check(dragSession.BeginPlace(7,"One",Ink.Blue)&&dragSession.Update(7,dragTopPose,0),"invalid projection fixture");
dragSession.ClearPreview(8);
Check(dragSession.Preview!=null,"foreign pointer cannot clear preview");
dragSession.ClearPreview(7);
Check(dragSession.Preview==null&&dragSession.Release(7)==SpatialDropResult.Rejected,"lost ray cannot commit stale preview");
Check(dragSession.BeginPlace(7,"One",Ink.Blue)&&dragSession.Update(7,dragTopPose,0)&&dragSession.Release(7)==SpatialDropResult.Placed,"drag second brick commit");
Check(dragSession.BeginMove(7,2)&&dragSession.IsMoving&&dragSession.MovingId==2&&dragSession.Update(7,dragTopPose,0)&&dragSession.Release(7)==SpatialDropResult.Unchanged,"original pose release reports no movement");
Check(dragSession.BeginMove(7,2)&&dragSession.Update(7,dragBottomPose,0)&&dragSession.Release(7)==SpatialDropResult.Moved&&dragBuild.Parts[1].Pose.Equals(dragBottomPose),"drag movement commit");
Check(dragSession.BeginMove(7,2)&&dragSession.Update(7,dragTopPose,0)&&dragBuild.Undo()&&dragSession.Release(7)==SpatialDropResult.Rejected&&dragBuild.CanRedo,"external undo invalidates pending release");
Check(dragSession.BeginMove(7,2)&&dragBuild.Redo()&&!dragSession.Update(7,dragTopPose,0)&&!dragSession.Active,"external edit invalidates preview on update");
Check(!dragSession.BeginMove(7,99),"unknown dragged ID rejected");
