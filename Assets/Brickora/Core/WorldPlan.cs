using System;
using System.Collections.Generic;
using System.Linq;

namespace Brickora.Core
{
    // The catalog as fourteen themed worlds of twelve. Every figure of a world has
    // its own place in that world's scene: build all twelve and the scene is
    // whole. Progress is kept by level name, so the order here can change
    // without losing anything; it may only open more levels.
    public static class WorldPlan
    {
        public sealed class World
        {
            public readonly string Name;
            // Look of the world: sky, palette and scenery (see ToyScenery.Kind).
            public readonly int Style;
            // Figures in play order, easy to hard; the last is the centrepiece.
            public readonly string[] Levels;
            public World(string name, int style, params string[] levels) { Name = name; Style = style; Levels = levels; }
        }

        public const int Meadow = 0, Seaside = 1, Sunset = 2, Candy = 3, Forest = 4, Snow = 5, Night = 6, Farm = 7, Safari = 8, Kingdom = 9,
            Reef = 10, Sweets = 11, Dino = 12, Spooky = 13;
        public const int Styles = 14;

        public static readonly World[] All =
        {
            new World("Sunny Park", Meadow, "Tiny Tower", "Rainbow Steps", "Flower Pot", "Park Bench", "Little House", "Caterpillar",
                "Garden Arch", "Swing", "Slide", "Garden Fountain", "Garden Pavilion", "Butterfly"),
            new World("Toy Room", Candy, "Pixel Heart", "Desk Lamp", "Arcade Cabinet", "Trophy", "Piano", "Color Mosaic",
                "Workshop Bench", "Instant Camera", "Birthday Cake", "Teddy Bear", "Coffee Mug", "Gingerbread House"),
            new World("Busy Town", Sunset, "Race Car", "Mailbox", "Red Telephone", "Traffic Signal", "Construction Crane", "Toy Truck",
                "Forklift", "Fire Truck", "City Bus", "Excavator", "Ice Cream Cart", "Clock Tower"),
            new World("Countryside", Farm, "Chicken", "Windmill", "Mini Train", "Tractor", "Pig", "Airplane",
                "Helicopter", "Hot Air Balloon", "Scarecrow", "Cow", "Hay Wagon", "Red Barn"),
            new World("Seaside", Seaside, "Little Duck", "Beach Chair", "Sailboat", "Treasure Chest", "Bridge", "Lighthouse",
                "Turtle", "Tugboat", "Sand Castle", "Submarine", "Pirate Ship", "Harbor Lighthouse"),
            new World("Pine Forest", Forest, "Mountain Cabin", "Frog", "Bunny", "Hedgehog", "Ladybug", "Owl",
                "Mushroom House", "Camping Tent", "Snail", "Fox", "Tree House", "Garden Cottage"),
            new World("Safari", Safari, "Palm Tree", "Panda", "Flamingo", "Giraffe", "Monkey", "Zebra",
                "Cactus Pot", "Hippo", "Dinosaur", "Lion", "Safari Jeep", "Elephant"),
            new World("Starry Space", Night, "Rocket", "Space Pod", "Space Observatory", "Robot", "Moon Rover", "Alien",
                "Satellite", "Space Shuttle", "Flying Saucer", "Brick Robot", "Moon Base", "Star Rocket"),
            new World("Snowy Peaks", Snow, "Gift Box", "Wind-up Penguin", "Snowy Fir", "Seal", "Sled", "Snowman",
                "Reindeer", "Polar Bear", "Ski Gondola", "Snow Plow", "Igloo", "Alpine Chalet"),
            new World("Castle Kingdom", Kingdom, "Double Tower", "Stone Gate", "Color Castle", "Chess Rook", "Castle Well", "Grand Castle",
                "Royal Throne", "Pagoda", "Catapult", "Royal Carriage", "Dragon", "Royal Fortress"),
            new World("Underwater Reef", Reef, "Starfish", "Clownfish", "Pufferfish", "Crab", "Seahorse", "Jellyfish",
                "Octopus", "Angelfish", "Anglerfish", "Shark", "Whale", "Coral Palace"),
            new World("Candy Land", Sweets, "Lollipop", "Candy Cane", "Cupcake", "Donut", "Ice Cream Cone", "Gummy Bear",
                "Chocolate Bar", "Gumball Machine", "Candy Train", "Candy Carousel", "Sweet Shop", "Candy Castle"),
            new World("Dino Valley", Dino, "Dino Egg", "Giant Fern", "Baby Dino", "Stegosaurus", "Pterodactyl", "Triceratops",
                "Stone Hut", "Fossil Dig", "Ankylosaurus", "T-Rex", "Brachiosaurus", "Volcano Island"),
            new World("Spooky Night", Spooky, "Jack-o-Lantern", "Witch Hat", "Little Ghost", "Black Cat", "Night Bat", "Bubbling Cauldron",
                "Friendly Spider", "Flying Broom", "Candelabra", "Potion Shelf", "Crooked Tree", "Haunted House"),
        };

        // The catalog in plan order. A figure the plan does not name keeps its
        // place after the planned ones, and a planned name that is missing is
        // skipped, so a bad file can never hide or duplicate a level.
        public static Puzzle[] Arrange(IReadOnlyList<Puzzle> catalog)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var byName = new Dictionary<string, Puzzle>(StringComparer.Ordinal);
            foreach (var p in catalog) if (p != null && !byName.ContainsKey(p.Name)) byName.Add(p.Name, p);
            var result = new List<Puzzle>(catalog.Count);
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var world in All)
                foreach (var name in world.Levels)
                    if (byName.TryGetValue(name, out var p) && used.Add(name)) result.Add(p);
            foreach (var p in catalog) if (p != null && used.Add(p.Name)) result.Add(p);
            return result.ToArray();
        }

        public static IEnumerable<string> Names => All.SelectMany(w => w.Levels);
    }

    // Where the figures of one world stand in its scene. Sizes are footprints
    // in studs; the result is the centre of each footprint. The centrepiece
    // (the last figure) stands at the back in the middle, the rest in rows in
    // front of it, bigger ones further back, so nothing hides a smaller one.
    public static class SceneLayout
    {
        public const double Gap = 2.5;

        public static (double x, double z)[] Arrange(IReadOnlyList<(double w, double d)> sizes)
        {
            int n = sizes?.Count ?? 0;
            var at = new (double x, double z)[n];
            if (n == 0) return at;
            var w = new double[n]; var d = new double[n];
            for (int i = 0; i < n; i++) { w[i] = Math.Max(1, sizes[i].w); d[i] = Math.Max(1, sizes[i].d); }
            double area = 0, widest = 0;
            for (int i = 0; i < n; i++) { area += (w[i] + Gap) * (d[i] + Gap); widest = Math.Max(widest, w[i]); }
            double limit = Math.Max(widest, Math.Sqrt(area) * 1.45);

            // The centrepiece takes the back row alone when it is big.
            int last = n - 1;
            var rest = Enumerable.Range(0, n - 1).OrderByDescending(i => Math.Max(w[i], d[i])).ThenBy(i => i).ToList();
            var rows = new List<List<int>>();
            var row = new List<int> { last };
            double used = w[last];
            if (w[last] * d[last] >= area / n * 3) { rows.Add(row); row = new List<int>(); used = 0; }
            foreach (int i in rest)
            {
                if (row.Count > 0 && used + Gap + w[i] > limit) { rows.Add(row); row = new List<int>(); used = 0; }
                used += (row.Count > 0 ? Gap : 0) + w[i]; row.Add(i);
            }
            if (row.Count > 0) rows.Add(row);

            // Back to front; inside a row the biggest stand in the middle.
            double z = 0;
            foreach (var r in rows)
            {
                double depth = r.Max(i => d[i]);
                var order = new List<int>();
                foreach (int i in r.OrderByDescending(i => i == last ? double.MaxValue : w[i] * d[i]).ThenBy(i => i))
                    if (order.Count % 2 == 0) order.Add(i); else order.Insert(0, i);
                double width = order.Sum(i => w[i]) + Gap * (order.Count - 1), x = -width / 2;
                foreach (int i in order) { at[i] = (x + w[i] / 2, z - depth / 2); x += w[i] + Gap; }
                z -= depth + Gap;
            }
            // Centre the whole scene on the origin.
            double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                x0 = Math.Min(x0, at[i].x - w[i] / 2); x1 = Math.Max(x1, at[i].x + w[i] / 2);
                z0 = Math.Min(z0, at[i].z - d[i] / 2); z1 = Math.Max(z1, at[i].z + d[i] / 2);
            }
            double cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
            for (int i = 0; i < n; i++) at[i] = (at[i].x - cx, at[i].z - cz);
            return at;
        }
    }
}
