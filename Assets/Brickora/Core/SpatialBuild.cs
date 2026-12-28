using System;
using System.Collections.Generic;

namespace Brickora.Core
{
    public readonly struct SpatialStock
    {
        public string Key { get; }
        public Ink Ink { get; }
        public int Count { get; }
        public SpatialStock(string key, Ink ink, int count)
        { Key = key; Ink = ink; Count = count; }
    }

    // Gameplay-facing facade: all edits pass stock and geometry checks.
    // Stock is derived from immutable assembly snapshots, so undo/redo,
    // resets and rejected operations cannot desynchronize a separate counter.
    public sealed class SpatialBuild
    {
        readonly SpatialAssembly assembly = new SpatialAssembly();
        readonly Dictionary<(string, Ink), int> stock = new Dictionary<(string, Ink), int>();
        public SpatialCatalog Catalog { get; }
        public IReadOnlyList<SpatialStock> Supply { get; }
        public IReadOnlyList<SpatialPart> Parts => assembly.Parts;
        public SpatialConnectivity Graph => assembly.Graph;
        public bool CanUndo => assembly.CanUndo;
        public bool CanRedo => assembly.CanRedo;

        public SpatialBuild(SpatialCatalog catalog, IEnumerable<SpatialStock> supply)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            var entries = new List<SpatialStock>();
            foreach (var entry in supply ?? throw new ArgumentNullException(nameof(supply)))
            {
                if (!catalog.TryGet(entry.Key, out _) || !PartRange.ValidInk(entry.Ink) ||
                    entry.Count <= 0 || stock.ContainsKey((entry.Key, entry.Ink)))
                    throw new ArgumentException("Invalid or duplicate stock entry", nameof(supply));
                stock.Add((entry.Key, entry.Ink), entry.Count);
                entries.Add(entry);
            }
            Supply = entries.AsReadOnly();
        }

        // Parts in use per kind and the next free ID, counted once per
        // snapshot (a drag asks for both on every preview).
        IReadOnlyList<SpatialPart> countedFor;
        readonly Dictionary<(string, Ink), int> used = new Dictionary<(string, Ink), int>();
        int nextId;
        void Count()
        {
            var parts = Parts;
            if (ReferenceEquals(parts, countedFor)) return;
            used.Clear();
            var ids = new HashSet<int>();
            foreach (var part in parts)
            {
                var kind = (part.Definition.Key, part.Ink);
                used.TryGetValue(kind, out int n);
                used[kind] = n + 1;
                ids.Add(part.Id);
            }
            nextId = 0;
            if (parts.Count < SpatialAssembly.MaxParts) { nextId = 1; while (ids.Contains(nextId)) nextId++; }
            countedFor = parts;
        }

        public int Remaining(string key, Ink ink)
        {
            if (!stock.TryGetValue((key, ink), out int count)) return 0;
            Count();
            return used.TryGetValue((key, ink), out int taken) ? count - taken : count;
        }

        // Smallest unused positive ID; preview doesn't reserve anything.
        public int NextId
        {
            get { Count(); return nextId; }
        }
        bool Canonical(SpatialPart part) => part != null && part.Definition != null &&
            Catalog.TryGet(part.Definition.Key, out var known) && ReferenceEquals(known, part.Definition);

        public bool TryPreviewPlace(string key, Ink ink, SpatialPose desired, double radius, out SpatialPart preview)
        {
            preview = null;
            return Remaining(key, ink) > 0 && Catalog.TryGet(key, out var definition) &&
                SpatialSnap.TryPlace(assembly, definition, NextId, ink, desired, radius, out preview);
        }
        public bool TryPreviewMove(int id, SpatialPose desired, double radius, out SpatialPart preview)
            => SpatialSnap.TryMove(assembly, id, desired, radius, out preview);
        public bool CanPlace(SpatialPart part) => Canonical(part) && Remaining(part.Definition.Key, part.Ink) > 0 && assembly.CanPlace(part);
        public bool Place(SpatialPart part) => Canonical(part) && Remaining(part.Definition.Key, part.Ink) > 0 && assembly.Place(part);
        public bool CanMove(int id, SpatialPose pose) => assembly.CanMove(id, pose);
        public bool Move(int id, SpatialPose pose) => assembly.Move(id, pose);
        public bool Move(int id, SpatialPart part) => Canonical(part) && assembly.Move(id, part);
        public bool CanRemove(int id) => assembly.CanRemove(id);
        public bool Remove(int id) => assembly.Remove(id);
        public bool Undo() => assembly.Undo();
        public bool Redo() => assembly.Redo();
        public bool Reset() => assembly.Reset();

        // Validate stock for the entire proposed snapshot before touching
        // assembly or history. Foreign catalog definitions cannot spoof stock.
        public bool TryRestore(IEnumerable<SpatialPart> snapshot)
        {
            if (snapshot == null) return false;
            var staged = new List<SpatialPart>();
            var used = new Dictionary<(string, Ink), int>();
            foreach (var part in snapshot)
            {
                if (staged.Count >= SpatialAssembly.MaxParts || !Canonical(part)) return false;
                var key = (part.Definition.Key, part.Ink);
                used.TryGetValue(key, out int count);
                if (!stock.TryGetValue(key, out int available) || count >= available) return false;
                used[key] = count + 1;
                staged.Add(part);
            }
            return assembly.TryRestore(staged);
        }
    }
}
