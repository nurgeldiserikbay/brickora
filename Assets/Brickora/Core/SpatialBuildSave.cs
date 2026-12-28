using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Brickora.Core
{
    // Version 2 stores canonical catalog keys, identity, color and exact pose.
    // Supply and geometry are always provided by the level, never by the save.
    public enum SpatialSaveSource { None, Primary, Backup }

    public static class SpatialBuildSave
    {
        public const int MaxLength = 65536;
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        public static bool TryEncode(SpatialBuild build, out string raw)
        {
            raw = null;
            if (build == null) return false;
            var result = new StringBuilder("2|");
            try
            {
                foreach (var part in build.Parts)
                {
                    if (part.Definition.Key.Length > MaxLength) return false;
                    string key = Convert.ToBase64String(Utf8.GetBytes(part.Definition.Key));
                    var p = part.Pose.Position;
                    string row = FormattableString.Invariant(
                        $"{part.Id},{key},{(int)part.Ink},{p.X},{p.Y},{p.Z},{part.Pose.OrientationIndex}");
                    if (row.Length > MaxLength - result.Length - (result.Length > 2 ? 1 : 0)) return false;
                    if (result.Length > 2) result.Append(';');
                    result.Append(row);
                }
            }
            catch (EncoderFallbackException) { return false; }
            raw = result.ToString();
            return true;
        }

        // A confirmed empty primary is intentional (restart), not a reason
        // to resurrect an older backup. Both rejected attempts leave the
        // existing assembly and history unchanged.
        public static SpatialSaveSource RestoreLatest(string primary,string backup,SpatialBuild build)
        {
            if(TryLoad(primary,build))return SpatialSaveSource.Primary;
            if(TryLoad(backup,build))return SpatialSaveSource.Backup;
            return SpatialSaveSource.None;
        }

        public static bool TryLoad(string raw, SpatialBuild build)
        {
            if (build == null) return false;
            var staged = new List<SpatialPart>();
            // Atomic stock, unique ID, volume and connectivity validation.
            // Only successful load replaces the snapshot and clears history.
            return TryReadParts(raw, build.Catalog, staged) && build.TryRestore(staged);
        }

        // The parts a save lists, read but not checked against a build: enough
        // to draw a picture of it or count its bricks.
        public static bool TryReadParts(string raw, SpatialCatalog catalog, List<SpatialPart> staged)
        {
            if (catalog == null || staged == null || raw == null || raw.Length > MaxLength ||
                !raw.StartsWith("2|", StringComparison.Ordinal)) return false;
            staged.Clear();
            if (raw.Length == 2) return true;
            int rows = 1;
            for (int i = 2; i < raw.Length; i++)
                if (raw[i] == ';' && ++rows > SpatialAssembly.MaxParts) return false;
            foreach (string row in raw.Substring(2).Split(';'))
            {
                string[] fields = row.Split(',');
                if (fields.Length != 7 ||
                    !int.TryParse(fields[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int id) ||
                    !int.TryParse(fields[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int color) ||
                    !long.TryParse(fields[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long x) ||
                    !long.TryParse(fields[4], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long y) ||
                    !long.TryParse(fields[5], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long z) ||
                    !int.TryParse(fields[6], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int orientation) ||
                    id <= 0 || !PartRange.ValidInk((Ink)color) || (uint)orientation >= SpatialOrientation.All.Count)
                    return false;
                string key;
                try { key = Utf8.GetString(Convert.FromBase64String(fields[1])); }
                catch (FormatException) { return false; }
                catch (DecoderFallbackException) { return false; }
                var pose = new SpatialPose(new SpatialPoint(x, y, z), orientation);
                if (!catalog.TryCreate(key, id, (Ink)color, pose, out var part)) { staged.Clear(); return false; }
                staged.Add(part);
            }
            return true;
        }
    }
}
