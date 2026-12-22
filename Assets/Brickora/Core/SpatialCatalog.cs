using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    // Local coordinates use the mesh pivot (centre of footprint, bottom face).
    // An integer orientation index is stable for serialization (0 = identity).
    public readonly struct SpatialPose : IEquatable<SpatialPose>
    {
        public SpatialPoint Position { get; }
        public int OrientationIndex { get; }
        public SpatialOrientation Orientation => SpatialOrientation.All[OrientationIndex];
        public SpatialPose(SpatialPoint position, int orientationIndex = 0)
        {
            if ((uint)orientationIndex >= SpatialOrientation.All.Count)
                throw new ArgumentOutOfRangeException(nameof(orientationIndex));
            Position = position;
            OrientationIndex = orientationIndex;
        }
        public bool Equals(SpatialPose other) => Position.Equals(other.Position) && OrientationIndex == other.OrientationIndex;
        public override bool Equals(object obj) => obj is SpatialPose other && Equals(other);
        public override int GetHashCode() => unchecked(Position.GetHashCode() * 397 ^ OrientationIndex);
    }

    // Immutable local collision volumes and ports, independent of the renderer.
    // Multiple volumes permit non-rectangular parts (e.g. a stepped brick).
    public sealed class SpatialPartDefinition
    {
        public string Key { get; }
        public IReadOnlyList<SpatialBounds> Bounds { get; }
        public IReadOnlyList<SpatialConnector> Connectors { get; }
        // Visible features that never connect but tell two rotations apart.
        public IReadOnlyList<SpatialConnector> Marks { get; }

        public SpatialPartDefinition(string key, IEnumerable<SpatialBounds> bounds, IEnumerable<SpatialConnector> connectors,
            IEnumerable<SpatialConnector> marks = null)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Missing part key", nameof(key));
            Key = key;
            var volumes = new List<SpatialBounds>(bounds ?? throw new ArgumentNullException(nameof(bounds)));
            if (volumes.Count == 0 || volumes.Exists(v => !v.IsValid))
                throw new ArgumentException("Invalid local volumes", nameof(bounds));
            var ports = new List<SpatialConnector>(connectors ?? throw new ArgumentNullException(nameof(connectors)));
            var seen = new HashSet<SpatialConnector>();
            foreach (var port in ports)
                if (!port.IsValid || !seen.Add(port))
                    throw new ArgumentException("Invalid or duplicate connector", nameof(connectors));
            Bounds = volumes.AsReadOnly();
            Connectors = ports.AsReadOnly();
            Marks = new List<SpatialConnector>(marks ?? Array.Empty<SpatialConnector>()).AsReadOnly();
        }

        // Overflow is an invalid preview, not an exception escaping a drag.
        public bool TryCreate(int id, Ink ink, SpatialPose pose, out SpatialPart part)
        {
            part = null;
            if (id <= 0 || !PartRange.ValidInk(ink)) return false;
            try
            {
                var volumes = new List<SpatialBounds>(Bounds.Count);
                var ports = new List<SpatialConnector>(Connectors.Count);
                var orientation = pose.Orientation;
                foreach (var volume in Bounds) volumes.Add(volume.Transform(orientation, pose.Position));
                foreach (var source in Connectors)
                {
                    var port = orientation.Transform(source);
                    ports.Add(new SpatialConnector(port.Position + pose.Position, port.Face, port.Kind));
                }
                part = new SpatialPart(id, volumes, ports, this, ink, pose);
                return true;
            }
            catch (OverflowException) { return false; }
        }
    }

    public sealed class SpatialCatalog
    {
        // BrickGeometry renders 1 Unity unit per stud and .32 per plate.
        // Collision uses the nominal solid envelope, not cosmetic gaps/stud tips.
        public const int UnitsPerStud = 100, UnitsPerLayer = 32;
        readonly Dictionary<string, SpatialPartDefinition> definitions = new Dictionary<string, SpatialPartDefinition>(StringComparer.Ordinal);
        public IReadOnlyList<SpatialPartDefinition> Definitions { get; }
        public SpatialCatalog(IEnumerable<SpatialPartDefinition> entries)
        {
            var all = new List<SpatialPartDefinition>(entries ?? throw new ArgumentNullException(nameof(entries)));
            foreach (var entry in all)
            {
                if (entry == null || definitions.ContainsKey(entry.Key))
                    throw new ArgumentException("Null or duplicate part definition", nameof(entries));
                definitions.Add(entry.Key, entry);
            }
            Definitions = all.AsReadOnly();
        }
        public bool TryGet(string key, out SpatialPartDefinition definition)
        {
            definition = null;
            return key != null && definitions.TryGetValue(key, out definition);
        }
        public bool TryCreate(string key, int id, Ink ink, SpatialPose pose, out SpatialPart part)
        {
            part = null;
            return TryGet(key, out var definition) && definition.TryCreate(id, ink, pose, out part);
        }
        public static SpatialCatalog Standard { get; } = BuildStandard();
        static SpatialCatalog BuildStandard()
        {
            var all = new List<SpatialPartDefinition>();
            foreach (Shape shape in Enum.GetValues(typeof(Shape)))
            {
                var p = new Part(shape, Ink.Red);
                int halfX = p.Width * UnitsPerStud / 2;
                int halfZ = p.Depth * UnitsPerStud / 2;
                int height = p.Height * UnitsPerLayer;
                var bounds = new[] { new SpatialBounds(new SpatialPoint(-halfX, 0, -halfZ), new SpatialPoint(halfX, height, halfZ)) };
                var ports = new List<SpatialConnector>(p.Width * p.Depth * 2);
                for (int x = 0; x < p.Width; x++)
                    for (int z = 0; z < p.Depth; z++)
                    {
                        int px = x * UnitsPerStud + UnitsPerStud / 2 - halfX;
                        int pz = z * UnitsPerStud + UnitsPerStud / 2 - halfZ;
                        if (p.SocketAt(x, z)) ports.Add(new SpatialConnector(new SpatialPoint(px, 0, pz), ConnectorFace.NegativeY, ConnectorKind.Socket));
                        // Tiles are smooth; slopes keep studs on their back row only.
                        if (p.StudAt(x, z))
                            ports.Add(new SpatialConnector(new SpatialPoint(px, height, pz), ConnectorFace.PositiveY, ConnectorKind.Stud));
                    }
                // A barrel carries one row of studs on its ridge, half a stud off the grid.
                if (p.Style == PartStyle.Barrel)
                    for (int z = 0; z < p.Depth; z++)
                        ports.Add(new SpatialConnector(new SpatialPoint(0, height, z * UnitsPerStud + UnitsPerStud / 2 - halfZ), ConnectorFace.PositiveY, ConnectorKind.Stud));
                // Lenses look the same from both X sides but not from Z.
                var marks = p.Style != PartStyle.Face ? null : new[] {
                    new SpatialConnector(new SpatialPoint(halfX, height / 2, 0), ConnectorFace.PositiveX, ConnectorKind.Stud),
                    new SpatialConnector(new SpatialPoint(-halfX, height / 2, 0), ConnectorFace.NegativeX, ConnectorKind.Stud) };
                all.Add(new SpatialPartDefinition(shape.ToString(), bounds, ports, marks));
            }
            return new SpatialCatalog(all);
        }
    }
}
