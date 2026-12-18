namespace Brickora.Core
{
    // One sRGB palette for materials, UI swatches and the preview renderer.
    // Classic inks keep their shipped values; the extra inks are tuned to sit
    // between them in hue and value so neighbouring parts stay readable.
    public static class InkPalette
    {
        public static (byte r, byte g, byte b) Rgb(Ink ink)
        {
            switch (ink)
            {
                case Ink.Red: return (211, 42, 52);
                case Ink.Blue: return (29, 94, 205);
                case Ink.Yellow: return (250, 190, 32);
                case Ink.Green: return (36, 155, 86);
                case Ink.White: return (242, 240, 232);
                case Ink.Orange: return (242, 105, 31);
                case Ink.Purple: return (133, 76, 190);
                case Ink.Black: return (34, 39, 48);
                case Ink.Tan: return (222, 196, 142);
                case Ink.Gray: return (150, 156, 163);
                case Ink.Azure: return (92, 182, 232);
                case Ink.Lime: return (166, 206, 57);
                case Ink.Brown: return (124, 78, 48);
                case Ink.Pink: return (240, 140, 182);
                default: return (255, 0, 255);
            }
        }
        // Display name in English (in-game text stays English).
        public static string Name(Ink ink) => ink.ToString();
    }
}
