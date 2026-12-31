using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using VisualElement = UnityEngine.UIElements.VisualElement;

namespace Brickora
{
    // Bricks that do not match the model. Painting them one colour said
    // nothing when the model itself has a brick of that colour, so they
    // blink, hop and wear a mark instead, and the words name them.
    public sealed partial class BrickoraGame
    {
        const float WrongSeconds=9f;
        readonly List<(int id,Ink ink)> wrongBricks=new List<(int,Ink)>();
        readonly List<VisualElement> wrongMarks=new List<VisualElement>();
        readonly Dictionary<Ink,Material> wrongMaterials=new Dictionary<Ink,Material>();
        IReadOnlyList<SpatialPart> wrongSnapshot;float wrongAt=-10,wrongHop=-10;

        SpatialPart SpatialPartById(int id){foreach(var part in spatialBuild.Parts)if(part.Id==id)return part;return null;}
        // "yellow round plate", "blue brick", "red cone".
        static string BrickName(SpatialPart part)=>part.Ink.ToString().ToLowerInvariant()+" "+VisualPart(part).Kind;
        string WrongMessage(IReadOnlyList<int> ids)
        {
            var names=new List<string>();
            foreach(int id in ids){var part=SpatialPartById(id);if(part!=null)names.Add(BrickName(part));}
            if(names.Count==1)return $"The {names[0]} doesn't match the model. Move it or turn it.";
            if(names.Count==2)return names[0]==names[1]?$"Both {Plural(names[0])} don't match the model. Move them.":$"The {names[0]} and the {names[1]} don't match the model. Move them.";
            return names.Count>2?$"{names.Count} marked bricks don't match the model. Move them.":"Compare your build with the picture. One brick is not in its place.";
        }
        static string Plural(string name)=>name.EndsWith("s")?name:name+"s";
        // The last brick is in, yet the model is not: show which ones at once.
        string AllInMessage(IReadOnlyList<int> ids){var words=WrongMessage(ids);return "All bricks are in, but "+char.ToLowerInvariant(words[0])+words.Substring(1);}

        Material WrongMaterial(Ink ink)
        {
            if(wrongMaterials.TryGetValue(ink,out var m)&&m!=null)return m;
            m=MakeMaterial(Color.Lerp(Colour(ink),Color.white,.55f),.5f);m.SetColor("_Glow",new Color(1f,.8f,.22f,1f));m.name="Brickora wrong "+ink;wrongMaterials[ink]=m;return m;
        }
        void ShowWrong(IReadOnlyList<int> ids)
        {
            ClearWrong();
            foreach(int id in ids){var part=SpatialPartById(id);if(part!=null)wrongBricks.Add((id,part.Ink));}
            // The first hop waits a moment: a brick just dropped is still settling.
            wrongSnapshot=spatialBuild.Parts;wrongAt=Time.unscaledTime;wrongHop=Time.unscaledTime-1f;
        }
        void ClearWrong()
        {
            if(wrongBricks.Count==0)return;
            if(spatialViews!=null)foreach(var (id,ink) in wrongBricks)if(id!=highlightedId)spatialViews.SetMaterial(id,materials[ink]);
            wrongBricks.Clear();wrongSnapshot=null;
            foreach(var mark in wrongMarks)mark.style.display=DisplayStyle.None;
        }
        void UpdateWrong()
        {
            if(wrongBricks.Count==0)return;
            float age=Time.unscaledTime-wrongAt;
            if(completed||!SpatialMode||spatialViews==null||!ReferenceEquals(wrongSnapshot,spatialBuild.Parts)||age>WrongSeconds){ClearWrong();return;}
            bool lit=reducedMotion||Mathf.Repeat(age,.56f)<.3f,hop=!reducedMotion&&Time.unscaledTime-wrongHop>1.4f;if(hop)wrongHop=Time.unscaledTime;
            bool marks=buildCamera!=null&&!modelOverlayOpen&&!pauseOpen&&spatialPointer<0;float fade=Mathf.Clamp01((WrongSeconds-age)/.4f);
            markRects.Clear();float width=buildHud.layout.width>0?buildHud.layout.width:Screen.width/uiScale;
            for(int i=0;i<wrongBricks.Count;i++)
            {
                var mark=WrongMark(i);var part=SpatialPartById(wrongBricks[i].id);var view=part!=null?spatialViews.View(part.Id):null;
                if(view==null){mark.style.display=DisplayStyle.None;continue;}
                if(part.Id!=highlightedId)spatialViews.SetMaterial(part.Id,lit?WrongMaterial(part.Ink):materials[part.Ink]);
                if(hop&&!pops.Exists(p=>p.view==view.transform))pops.Add(new Pop{view=view.transform,rest=SpatialDragProjection.LocalPosition(part.Pose),start=Time.unscaledTime,seconds=.4f,height=.22f,squash=.06f});
                if(!marks||!WrongMarkSpot(part,out var east,out var west)){mark.style.display=DisplayStyle.None;continue;}
                // Right of the brick; left when the right side is off screen
                // or another pin is already there.
                Rect r=new Rect(east.x,east.y-MarkSize*.5f,MarkWidth,MarkSize),l=new Rect(west.x-MarkWidth,west.y-MarkSize*.5f,MarkWidth,MarkSize);
                bool rightFits=r.xMax<=width-4,leftFits=l.xMin>=4;
                bool right=rightFits&&!MarkClash(r)||!(leftFits&&!MarkClash(l))&&rightFits;
                var at=right?east:west;markRects.Add(right?r:l);
                float bob=reducedMotion?0:3f*Mathf.Sin(age*6f);
                mark.style.display=DisplayStyle.Flex;mark.style.opacity=fade;mark.style.top=at.y-MarkSize*.5f;
                mark.style.left=right?at.x+bob:at.x-MarkWidth-bob;
                mark[0].style.left=right?MarkTip:MarkWidth-MarkTip-12;mark[1].style.left=right?MarkWidth-MarkSize:0;
            }
            for(int i=wrongBricks.Count;i<wrongMarks.Count;i++)wrongMarks[i].style.display=DisplayStyle.None;
        }
        // The pin stands beside the brick at its middle height and points at
        // it: a brick's top is often hidden under the next brick.
        const float MarkSize=34,MarkWidth=44,MarkTip=4;
        readonly List<Rect> markRects=new List<Rect>();
        bool MarkClash(Rect rect){foreach(var other in markRects)if(other.Overlaps(rect))return true;return false;}
        // The view is turned, so the brick's outermost point on screen is
        // found on its outline: a circle for round bricks (lower down on a
        // cone or dome), the footprint's edge for the rest.
        // Returns where a pin's point goes on each side of the brick.
        internal bool WrongMarkSpot(SpatialPart part,out Vector2 east,out Vector2 west)
        {
            east=west=default;
            var box=SpatialBoundsOf(new[]{part});var e=box.extents;var style=VisualPart(part).Style;
            bool upright=Mathf.Abs(e.x-e.z)<.01f,round=upright&&(style==PartStyle.Round||style==PartStyle.Cone||style==PartStyle.Dome);
            float lift=round&&style!=PartStyle.Round?.3f:.5f,reach=round&&style==PartStyle.Cone?.72f:1f;
            var middle=new Vector3(box.center.x,box.min.y+box.size.y*lift,box.center.z);
            Vector2 left=new Vector2(float.MaxValue,0),far=new Vector2(float.MinValue,0);
            for(int i=0;i<16;i++)
            {
                float a=i*Mathf.PI/8f,c=Mathf.Cos(a),s=Mathf.Sin(a);
                if(!round){float k=1f/Mathf.Max(Mathf.Abs(c),Mathf.Abs(s));c*=k;s*=k;}
                var screen=buildCamera.WorldToScreenPoint(buildRoot.TransformPoint(middle+new Vector3(c*e.x*reach,0,s*e.z*reach)));if(screen.z<=0)return false;
                var p=HudPoint(screen);if(p.x>far.x)far=p;if(p.x<left.x)left=p;
            }
            east=new Vector2(far.x+4,far.y);west=new Vector2(left.x-4,left.y);return true;
        }
        // A sun-yellow pin with "!" pointing sideways at the brick.
        VisualElement WrongMark(int i)
        {
            while(wrongMarks.Count<=i)
            {
                var mark=new VisualElement{pickingMode=PickingMode.Ignore};mark.style.position=Position.Absolute;mark.style.width=MarkWidth;mark.style.height=MarkSize;mark.style.display=DisplayStyle.None;
                var point=new VisualElement{pickingMode=PickingMode.Ignore};HudPosition(point,MarkTip,11,12,12);point.style.backgroundColor=Kit.Sun;point.style.rotate=new Rotate(45);mark.Add(point);
                var disc=new VisualElement{pickingMode=PickingMode.Ignore};HudPosition(disc,MarkWidth-MarkSize,0,MarkSize,MarkSize);disc.style.backgroundColor=Kit.Sun;RoundElement(disc,17);
                disc.style.borderTopWidth=3;disc.style.borderBottomWidth=3;disc.style.borderLeftWidth=3;disc.style.borderRightWidth=3;
                disc.style.borderTopColor=Color.white;disc.style.borderBottomColor=Color.white;disc.style.borderLeftColor=Color.white;disc.style.borderRightColor=Color.white;
                disc.style.alignItems=Align.Center;disc.style.justifyContent=Justify.Center;mark.Add(disc);
                var bang=ToyLabel("!",20,Kit.Ink);bang.style.height=26;disc.Add(bang);
                wrongMarks.Add(mark);
            }
            var m=wrongMarks[i];if(m.parent!=buildHud)buildHud.Add(m);return m;
        }
        void DestroyMistakes(){foreach(var m in wrongMaterials.Values)if(m!=null)Destroy(m);wrongMaterials.Clear();}
    }
}
