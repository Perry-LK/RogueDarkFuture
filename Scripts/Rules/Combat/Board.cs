namespace FutureDark.Rules;

public sealed class Board
{
    public HashSet<Cell> Cells { get; } = [];
    public HashSet<Cell> Terrain { get; } = [];
    public HashSet<Cell> Deployment { get; } = [];
    public int Width { get; private set; } = 7;
    public int Height { get; private set; } = 6;

    /// <summary>The fixed 7x6 test board. Campaign boards come from <see cref="Generate"/>.</summary>
    public Board(int variant = 0)
    {
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            var cell = new Cell(x, y);
            if ((x == 0 || x == 6) && (y == 0 || y == 5)) continue;
            if (variant == 1 && cell == new Cell(3, 2)) continue;
            Cells.Add(cell);
            if (y >= 4) Deployment.Add(cell);
        }
        Terrain.Add(new Cell(1, 2));
        Terrain.Add(new Cell(5, 2));
        if (variant == 2) Terrain.Add(new Cell(3, 3));
    }

    public HashSet<Cell> Walls { get; } = [];
    public Dictionary<Cell, int> Cover { get; } = [];
    public Dictionary<Cell, int> Elevation { get; } = [];
    public HashSet<(Cell From, Cell To)> Ramps { get; } = [];
    public Dictionary<Cell, int> Hazards { get; } = [];
    /// <summary>Fuel cells: fragile cover that detonates for this much damage within one cell when destroyed.</summary>
    public Dictionary<Cell, int> Volatile { get; } = [];
    public Dictionary<Cell, FeatureKind> Features { get; } = [];
    public int EnemyCapacity { get; private set; } = 6;
    /// <summary>The kind of place this is. Decides the layout, and how the presentation dresses it.</summary>
    public ZoneId Zone { get; init; }
    public static bool InBlast(Cell centre, Cell cell) => Math.Max(Math.Abs(cell.X - centre.X), Math.Abs(cell.Y - centre.Y)) <= 1;
    public int Level(Cell cell) => Elevation.GetValueOrDefault(cell);
    public bool Accessible(Cell cell) => Cells.Contains(cell) && !Terrain.Contains(cell) && !Walls.Contains(cell) && !Cover.ContainsKey(cell);
    public bool CanTraverse(Cell from, Cell to, bool leap = false) => Cells.Contains(from) && Cells.Contains(to) &&
        (Level(from) == Level(to) || Math.Abs(Level(from) - Level(to)) == 1 && (leap || Ramps.Contains((from, to))));
    public bool CanMove(PieceDef piece, Cell from, Cell to) =>
        (Patterns.Moves(piece.Move, from, to) || Ramps.Contains((from, to))) && CanTraverse(from, to, piece.Leap);

    public void AddRamp(Cell a, Cell b)
    {
        if (a.Distance(b) != 1 || !Cells.Contains(a) || !Cells.Contains(b) || Math.Abs(Level(a) - Level(b)) != 1)
            throw new ArgumentException("A ramp must join adjacent cells one level apart.");
        Ramps.Add((a, b));
        Ramps.Add((b, a));
    }

    public bool ClearFire(Cell from, Cell to)
    {
        int x = from.X, y = from.Y, dx = Math.Abs(to.X - x), dy = Math.Abs(to.Y - y);
        int sx = Math.Sign(to.X - x), sy = Math.Sign(to.Y - y), error = dx - dy;
        bool Blocks(Cell c) => Walls.Contains(c) || Cover.ContainsKey(c);
        while (x != to.X || y != to.Y)
        {
            int twice = 2 * error;
            bool stepX = twice > -dy, stepY = twice < dx;
            if (stepX && stepY && Blocks(new Cell(x + sx, y)) && Blocks(new Cell(x, y + sy))) return false;
            if (stepX) { error -= dy; x += sx; }
            if (stepY) { error += dx; y += sy; }
            if ((x != to.X || y != to.Y) && Blocks(new Cell(x, y))) return false;
        }
        return true;
    }

    public bool Connected()
    {
        var walkable = Cells.Where(Accessible).ToHashSet();
        if (walkable.Count == 0) return false;
        var reached = new HashSet<Cell>();
        var queue = new Queue<Cell>();
        queue.Enqueue(walkable.First());
        while (queue.TryDequeue(out var cell))
        {
            if (!reached.Add(cell)) continue;
            foreach (var next in walkable.Where(c => c.Distance(cell) == 1 && CanTraverse(cell, c)))
                if (!reached.Contains(next)) queue.Enqueue(next);
        }
        return reached.Count == walkable.Count;
    }

    private Board(int width, int height) { Width = width; Height = height; }

    /// <summary>A board for the first zone type of a district. Campaign fights pass the run's own zone.</summary>
    public static Board Generate(int seed, int act, int depth) => Generate(seed, Zones.Variants(act)[0], depth);

    /// <summary>Level of a cell in a zone's layout. <paramref name="fx"/> counts columns from the raised flank; <paramref name="edge"/> from the nearest side.</summary>
    private static int Rise(Layout layout, int tier, int x, int y, int fx, int edge, int middle, int width, int height) => layout switch
    {
        Layout.Channel => edge <= 1 && y >= 1 && y <= height - 2 ? edge == 0 && y <= 2 ? 2 : 1 : 0,
        Layout.Courtyard => edge <= 1 && y >= 1 && y <= height - 3 ? 2 - edge : 0,
        Layout.Docks => fx <= 1 && y >= 1 && y <= height - 2 ? fx == 0 && y <= 2 ? 2 : 1 : 0,
        Layout.Platforms => y == 2 ? fx <= 1 ? 2 : 1 : y == height - 3 && x != middle ? 1 : 0,
        Layout.Mound => Math.Abs(fx - 2) <= 1 && y >= 1 && y <= 4 ? fx == 2 && y is 2 or 3 ? 2 : 1 : 0,
        Layout.Steps => Math.Abs(x - middle) >= 2 ? y <= 1 ? 2 : y == 2 ? 1 : 0 : 0,
        Layout.Mezzanine => edge <= 1 && y <= height - 3 ? y <= 1 ? 2 : 1 : 0,
        Layout.Trenches => fx >= middle + 1 && y <= 2 ? y <= 1 && fx >= width - 2 ? 2 : 1 : fx <= 1 && y >= height - 4 && y <= height - 2 ? 1 : 0,
        Layout.Gantry => fx <= 1 && y >= 1 && y <= height - 3 ? 2 - fx : fx >= width - 2 && y <= 1 ? 1 : 0,
        Layout.Citadel => Math.Abs(x - middle) <= 1 && y <= 1 ? 1 : edge <= 1 && y >= 1 && y <= 3 ? 2 - edge : 0,
        _ => fx < middle && y >= 1 && y <= height - 2 ? fx < middle - 1 && y >= 2 && y <= height - 3 ? 2 : 1 : tier >= 3 && fx > middle && y < 3 ? 1 : 0
    };

    public static Board Generate(int seed, ZoneDef zone, int depth)
    {
        int tier = zone.Tier, size = Math.Min(2, (tier - 1) / 2);
        var board = new Board(7 + size, 6 + size) { EnemyCapacity = tier >= 4 ? 8 : 6, Zone = zone.Id };
        var random = new Random(seed);
        int middle = board.Width / 2;
        bool flip = (seed & 1) != 0;
        for (int y = 0; y < board.Height; y++)
        for (int x = 0; x < board.Width; x++)
        {
            if ((x == 0 || x == board.Width - 1) && (y == 0 || y == board.Height - 1)) continue;
            var cell = new Cell(x, y);
            board.Cells.Add(cell);
            if (y >= board.Height - 2) board.Deployment.Add(cell);
            int level = Rise(zone.Layout, tier, x, y, flip ? board.Width - 1 - x : x, Math.Min(x, board.Width - 1 - x), middle, board.Width, board.Height);
            if (level > 0) board.Elevation[cell] = level;
        }
        // Stairs on alternating edges; if that strands a terrace, open every one-level edge.
        foreach (bool every in new[] { false, true })
        {
            foreach (var cell in board.Cells)
            foreach (var next in new[] { cell with { X = cell.X + 1 }, cell with { Y = cell.Y + 1 } })
                if (board.Cells.Contains(next) && Math.Abs(board.Level(cell) - board.Level(next)) == 1 && !board.Ramps.Contains((cell, next)) &&
                    (every || (cell.X == next.X ? cell.X % 2 == 1 : cell.Y % 2 == 0)))
                    board.AddRamp(cell, next);
            if (board.Connected()) break;
        }

        // The middle column is the street: it is never built on, so there is always a road from HQ to the enemy.
        var candidates = board.Cells.Where(c => !board.Deployment.Contains(c) && c.X != middle &&
            !board.Ramps.Any(r => r.From == c || r.To == c)).OrderBy(_ => random.Next()).ToList();
        void Build(int count, Action<Cell> place, Action<Cell> undo)
        {
            foreach (var cell in candidates.ToArray())
            {
                if (count == 0) break;
                place(cell);
                if (!board.Connected()) { undo(cell); continue; }
                candidates.Remove(cell);
                count--;
            }
        }
        Build(zone.Walls, c => { board.Terrain.Add(c); board.Walls.Add(c); }, c => { board.Terrain.Remove(c); board.Walls.Remove(c); });
        Build(zone.Cover, c => board.Cover.Add(c, 5 + tier), c => board.Cover.Remove(c));
        Build(zone.Fuel, c => { board.Cover.Add(c, 2); board.Volatile.Add(c, 5 + (tier + 1) / 2); }, c => { board.Cover.Remove(c); board.Volatile.Remove(c); });

        // Hazards gather where the zone says they should: in the flooded channel, along the live rail.
        if (depth > 0 || tier > 1)
            foreach (var cell in candidates.OrderBy(c => zone.Layout switch
                     {
                         Layout.Channel => Math.Min(c.X, board.Width - 1 - c.X) >= 2 ? 0 : 1,
                         Layout.Platforms => c.Y == 3 ? 0 : 1,
                         _ => 0
                     }).Take(zone.Hazards).ToArray())
            {
                board.Hazards.Add(cell, tier >= 4 ? 3 : 2);
                candidates.Remove(cell);
            }

        // The uplink sits on the best perch; caches lie in contested ground between the lines. Both may stand on a stair landing.
        var open = candidates.Concat(board.Cells.Where(c => !board.Deployment.Contains(c) && c.X != middle && board.Accessible(c) &&
            !board.Hazards.ContainsKey(c) && !candidates.Contains(c)).OrderBy(c => c.Y).ThenBy(c => c.X)).ToList();
        if (open.OrderByDescending(board.Level).Select(c => (Cell?)c).FirstOrDefault() is { } perch)
        {
            board.Features.Add(perch, FeatureKind.Uplink);
            open.Remove(perch);
        }
        foreach (var cell in open.Where(c => c.Y >= 2).Take(tier >= 3 ? 2 : 1))
            board.Features.Add(cell, FeatureKind.Cache);
        return board;
    }
}
