using UnityEngine;
using UnityEngine.UIElements;
using VisualElement = UnityEngine.UIElements.VisualElement;
using Label = UnityEngine.UIElements.Label;
using UiButton = UnityEngine.UIElements.Button;
using UiImage = UnityEngine.UIElements.Image;

namespace Brickora
{
    // Menus in the same toy style as the build screen: a sky backdrop with
    // clouds, white cards with a soft rim, red title banners and a blue toy
    // box for the controls at the bottom of the 3D screens.
    public sealed partial class BrickoraGame
    {
        static readonly Color MenuSkyTop=Toy.Hex(0x2f86e0), MenuSkyBottom=Toy.Hex(0x7cc8ff);
        static readonly Color MenuInk=Toy.Hex(0x1d2b5a), MenuSoftInk=Toy.Hex(0x4a5a85), MenuStage=Toy.Hex(0xdff1ff), MenuTrack=Toy.Hex(0xe3e9f5);

        Texture2D MenuSkyArt()=>ToyTexture("menu-sky",4,128,(x,y)=>Color.Lerp(MenuSkyTop,MenuSkyBottom,y/128f));

        // Sky and a few clouds behind a full-screen menu.
        void AddSkyBackdrop(VisualElement root,Texture2D sky=null)
        {
            var layer=new VisualElement();layer.pickingMode=PickingMode.Ignore;Fill(layer,0,0,0,0);layer.style.overflow=Overflow.Hidden;
            var image=new UiImage{image=sky??MenuSkyArt(),scaleMode=ScaleMode.StretchToFill};image.pickingMode=PickingMode.Ignore;Fill(image,0,0,0,0);layer.Add(image);
            void Cloud(float left,float right,float top,float width,float opacity){
                var cloud=new UiImage{image=CloudArt(),scaleMode=ScaleMode.ScaleToFit};cloud.pickingMode=PickingMode.Ignore;cloud.style.position=Position.Absolute;
                if(left>-999)cloud.style.left=left;else cloud.style.right=right;
                cloud.style.top=Length.Percent(top);cloud.style.width=width;cloud.style.height=width*.5f;cloud.style.opacity=opacity;layer.Add(cloud);
            }
            Cloud(-24,0,6,130,.75f);Cloud(-1000,-30,18,110,.6f);Cloud(-1000,-20,62,140,.45f);Cloud(-30,0,78,120,.4f);
            root.Insert(0,layer);
        }

        static void ToyCard(VisualElement e,float radius=20,Color? rim=null)
        {
            e.style.backgroundColor=Color.white;e.style.backgroundImage=StyleKeyword.None;
            Border(e,0,Color.clear);e.style.borderBottomWidth=6;e.style.borderBottomColor=rim??Toy.CardRim;RoundElement(e,radius);
        }

        static void ToyBannerStyle(VisualElement e,Color fill,Color rim)
        {
            e.style.backgroundColor=fill;e.style.backgroundImage=StyleKeyword.None;Border(e,0,Color.clear);e.style.borderBottomWidth=6;e.style.borderBottomColor=rim;RoundElement(e,18);
            e.style.paddingLeft=18;e.style.paddingRight=18;e.style.paddingTop=4;e.style.paddingBottom=5;e.style.justifyContent=Justify.Center;
        }

        // Blue toy box with studs along its top edge.
        static void ToyBox(VisualElement e)
        {
            e.style.backgroundColor=Toy.Box;e.style.backgroundImage=StyleKeyword.None;Border(e,0,Color.clear);e.style.borderTopWidth=4;e.style.borderTopColor=Toy.BoxStud;
            e.style.borderTopLeftRadius=26;e.style.borderTopRightRadius=26;e.style.overflow=Overflow.Visible;
            // Continue the box below the safe area so the home-indicator strip isn't left blank.
            var bleed=new VisualElement();bleed.pickingMode=PickingMode.Ignore;bleed.style.position=Position.Absolute;bleed.style.left=0;bleed.style.right=0;bleed.style.bottom=-300;bleed.style.height=300;bleed.style.backgroundColor=Toy.Box;e.Add(bleed);
            var studs=new VisualElement();studs.pickingMode=PickingMode.Ignore;studs.style.flexDirection=FlexDirection.Row;studs.style.position=Position.Absolute;
            studs.style.left=30;studs.style.right=30;studs.style.top=-14;studs.style.height=12;studs.style.justifyContent=Justify.SpaceBetween;e.Add(studs);
            for(int i=0;i<8;i++){var stud=new VisualElement();stud.style.width=26;stud.style.height=12;stud.style.backgroundColor=Toy.BoxStud;stud.style.borderTopLeftRadius=7;stud.style.borderTopRightRadius=7;stud.pickingMode=PickingMode.Ignore;studs.Add(stud);}
        }

        // White candy button with dark text, for controls on blue surfaces.
        static void SoftButton(UiButton b)
        {
            b.style.backgroundColor=Color.white;b.style.color=MenuInk;b.style.borderBottomColor=Toy.Hex(0x9fb4d8);b.style.borderTopColor=Color.white;
            foreach(var child in b.Children()){if(child is UiImage image)image.tintColor=MenuInk;else if(child is Label label)label.style.color=MenuInk;}
        }

        static void CandyColour(UiButton b,Color fill,Color rim,Color? ink=null)
        {
            b.style.backgroundColor=fill;b.style.borderBottomColor=rim;
            if(ink.HasValue){b.style.color=ink.Value;foreach(var child in b.Children()){if(child is UiImage image)image.tintColor=ink.Value;else if(child is Label label)label.style.color=ink.Value;}}
        }

        // "BRICKORA" with every letter a different brick colour.
        VisualElement ToyLogo(string text,float size)
        {
            var row=new VisualElement();row.style.flexDirection=FlexDirection.Row;row.style.justifyContent=Justify.Center;row.style.height=size*1.3f;row.style.flexShrink=0;row.pickingMode=PickingMode.Ignore;
            Color[] colours={Toy.Red,Toy.Yellow,Toy.Hex(0x5cc8f0),Toy.Done,Toy.Orange,Toy.Hex(0xc792ff),Toy.Red,Toy.Yellow};
            for(int i=0;i<text.Length;i++){
                var cell=new VisualElement();cell.style.width=size*.74f;cell.style.height=size*1.3f;cell.pickingMode=PickingMode.Ignore;cell.style.rotate=new UnityEngine.UIElements.Rotate(new UnityEngine.UIElements.Angle(i%2==0?-4:4));
                var shadow=HomeLabel(text[i].ToString(),size,MenuInk,true);Fill(shadow,0,4,0,0);cell.Add(shadow);
                var letter=HomeLabel(text[i].ToString(),size,colours[i%colours.Length],true);Fill(letter,0,0,0,4);cell.Add(letter);
                row.Add(cell);
            }
            return row;
        }

        UiImage MascotImage(float width)
        {
            var robot=new UiImage{image=RobotArt(),scaleMode=ScaleMode.ScaleToFit};robot.style.width=width;robot.style.height=width*4f/3f;robot.style.flexShrink=0;robot.pickingMode=PickingMode.Ignore;return robot;
        }
    }
}
