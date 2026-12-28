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
                // Special finishes: the shader adds the metal, the see-through and the sparkle.
                case Ink.Gold: return (214, 164, 52);
                case Ink.Clear: return (180, 215, 235);
                case Ink.Glitter: return (180, 40, 150);
                default: return (255, 0, 255);
            }
        }
        // Display name in English (in-game text stays English).
        public static string Name(Ink ink) => ink.ToString();
    }

    // Gold, Clear and Glitter: free build earns them with the stars of the
    // levels and the daily figure. A stand is always clear and always there.
    public static class SpecialInks
    {
        public static readonly Ink[] All = { Ink.Gold, Ink.Clear, Ink.Glitter };
        public static bool IsSpecial(Ink ink) => ink == Ink.Gold || ink == Ink.Clear || ink == Ink.Glitter;
        public static int StarsFor(Ink ink) => ink switch { Ink.Gold => 50, Ink.Clear => 100, Ink.Glitter => 150, _ => 0 };
        public static bool Unlocked(Ink ink, int stars) => stars >= StarsFor(ink);
        // The special colour the next stars open, if any is still locked.
        public static Ink? Next(int stars)
        {
            foreach (var ink in All) if (!Unlocked(ink, stars)) return ink;
            return null;
        }
        // The colour a number of stars has just opened, going from `before` to `after`.
        public static Ink? Opened(int before, int after)
        {
            foreach (var ink in All) if (!Unlocked(ink, before) && Unlocked(ink, after)) return ink;
            return null;
        }
    }
}
