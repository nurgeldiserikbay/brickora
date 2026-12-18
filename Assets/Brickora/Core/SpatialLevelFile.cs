using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Brickora.Core
{
    // Version 2 levels: free 3D lattice (no board), any of the 24 proper
    // orientations, up to SpatialAssembly.MaxParts parts, and named build
    // stages. One stage per line:
    //
    //   BRICKORA-LEVEL-2
    //   Level name
    //   Stage name|Key,Ink,x,y,z,orientation;Key,Ink,x,y,z,orientation
    //
    // Coordinates are lattice units (100 per stud, 32 per plate layer) of the
    // part pivot (footprint centre, bottom face). Keys are catalog keys.
    public static class SpatialLevelFile
    {
        public const string Header = "BRICKORA-LEVEL-2";
        public const int MaxLength = 262144, MaxStages = 32;

        public static bool ValidStageName(string name) =>
            name != null && name.Length <= 32 && name == name.Trim() &&
            name.All(c => c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == ' ' || c == '-');

        public static string Encode(SpatialPuzzle puzzle)
        {
            if (puzzle == null) throw new ArgumentNullException(nameof(puzzle));
            var text = new StringBuilder(Header).Append('\n').Append(puzzle.Name);
            foreach (var stage in puzzle.Stages)
            {
                text.Append('\n').Append(stage.Name).Append('|');
                for (int i = stage.Start; i < stage.Start + stage.Count; i++)
                {
                    var part = puzzle.Target[i];
                    var p = part.Pose.Position;
                    if (i > stage.Start) text.Append(';');
                    text.Append(FormattableString.Invariant(
                        $"{part.Definition.Key},{part.Ink},{p.X},{p.Y},{p.Z},{part.Pose.OrientationIndex}"));
                }
            }
            return text.ToString();
        }

        public static bool IsVersion2(string text) =>
            text != null && text.StartsWith(Header, StringComparison.Ordinal);

        public static bool TryDecode(string text, SpatialCatalog catalog, out SpatialPuzzle puzzle, out string error)
        {
            puzzle = null; error = "Invalid level file.";
            if (text == null || catalog == null || text.Length > MaxLength) return false;
            var lines = text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            if (lines.Length < 3 || lines[0] != Header) return false;
            if (!LevelFile.ValidName(lines[1])) { error = "Use 1–48 English letters, digits, spaces or hyphens."; return false; }
            if (lines.Length - 2 > MaxStages) { error = "Too many stages."; return false; }
            var stages = new List<(string, IEnumerable<SpatialPart>)>();
            int id = 1;
            for (int l = 2; l < lines.Length; l++)
            {
                int bar = lines[l].IndexOf('|');
                if (bar < 0) return false;
                string stageName = lines[l].Substring(0, bar);
                if (!ValidStageName(stageName)) { error = "Invalid stage name on line " + (l + 1) + "."; return false; }
                var parts = new List<SpatialPart>();
                foreach (string row in lines[l].Substring(bar + 1).Split(';'))
                {
                    if (id > SpatialAssembly.MaxParts) { error = "Too many parts."; return false; }
                    var f = row.Split(',');
                    if (f.Length != 6 || !catalog.TryGet(f[0], out _) ||
                        !Enum.TryParse(f[1], false, out Ink ink) || !Enum.IsDefined(typeof(Ink), ink) || f[1] != ink.ToString() ||
                        !long.TryParse(f[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long x) ||
                        !long.TryParse(f[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long y) ||
                        !long.TryParse(f[4], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long z) ||
                        !int.TryParse(f[5], NumberStyles.None, CultureInfo.InvariantCulture, out int o) ||
                        (uint)o >= SpatialOrientation.All.Count ||
                        !catalog.TryCreate(f[0], id, ink, new SpatialPose(new SpatialPoint(x, y, z), o), out var part))
                    { error = "Invalid part " + id + "."; return false; }
                    parts.Add(part); id++;
                }
                stages.Add((stageName, parts));
            }
            if (!SpatialPuzzle.TryCreateStaged(lines[1], catalog, stages, out puzzle))
            {
                error = "Parts collide, a stage does not attach to the earlier stages, or the model is not connected.";
                return false;
            }
            return true;
        }
    }
}
