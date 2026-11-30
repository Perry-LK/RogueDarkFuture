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

    public static Board Generate(int seed, int act, int depth)
    {
        int size = Math.Min(2, (act - 1) / 2);
        var board = new Board(7 + size, 6 + size) { EnemyCapacity = act >= 4 ? 8 : 6 };
        var random = new Random(seed);
        int middle = board.Width / 2;
        for (int y = 0; y < board.Height; y++)
        for (int x = 0; x < board.Width; x++)
        {
            if ((x == 0 || x == board.Width - 1) && (y == 0 || y == board.Height - 1)) continue;
            var cell = new Cell(x, y);
            board.Cells.Add(cell);
            if (y >= board.Height - 2) board.Deployment.Add(cell);
            int flank = (seed & 1) == 0 ? x : board.Width - 1 - x;
            if (flank < middle && y >= 1 && y <= board.Height - 2)
                board.Elevation[cell] = flank < middle - 1 && y >= 2 && y <= board.Height - 3 ? 2 : 1;
            else if (act >= 3 && flank > middle && y < 3) board.Elevation[cell] = 1;
        }
        foreach (var cell in board.Cells)
        foreach (var next in new[] { cell with { X = cell.X + 1 }, cell with { Y = cell.Y + 1 } })
        {
            if (board.Cells.Contains(next) && Math.Abs(board.Level(cell) - board.Level(next)) == 1 &&
                (cell.X == next.X ? cell.X % 2 == 1 : cell.Y % 2 == 0))
                board.AddRamp(cell, next);
        }
        var candidates = board.Cells.Where(c => !board.Deployment.Contains(c) && c.X != middle &&
            !board.Ramps.Any(r => r.From == c || r.To == c)).OrderBy(_ => random.Next()).ToArray();
        int placed = 0;
        foreach (var cell in candidates)
        {
            if (placed >= 2 + act) break;
            bool cover = placed % 2 == 1;
            if (cover) board.Cover.Add(cell, 6 + act);
            else { board.Terrain.Add(cell); board.Walls.Add(cell); }
            if (!board.Connected())
            {
                board.Cover.Remove(cell); board.Terrain.Remove(cell); board.Walls.Remove(cell);
                continue;
            }
            placed++;
        }
        if (depth > 0 || act > 1)
            foreach (var cell in candidates.Where(board.Accessible).Where(c => !board.Ramps.Any(r => r.From == c)).Take(Math.Min(3, act)))
                board.Hazards.Add(cell, act >= 4 ? 3 : 2);

        var open = candidates.Where(c => board.Accessible(c) && !board.Hazards.ContainsKey(c)).ToList();
        int cells = 0;
        foreach (var cell in open.Where(c => c.Y >= 1).ToArray())
        {
            if (cells >= (act >= 3 ? 3 : 2)) break;
            board.Cover.Add(cell, 2);
            if (!board.Connected()) { board.Cover.Remove(cell); continue; }
            board.Volatile.Add(cell, 5 + (act + 1) / 2);
            open.Remove(cell);
            cells++;
        }
        // The uplink sits on the best perch; caches lie in contested ground between the lines.
        if (open.OrderByDescending(board.Level).Select(c => (Cell?)c).FirstOrDefault() is { } perch)
        {
            board.Features.Add(perch, FeatureKind.Uplink);
            open.Remove(perch);
        }
        foreach (var cell in open.Where(c => c.Y >= 2).Take(act >= 3 ? 2 : 1))
            board.Features.Add(cell, FeatureKind.Cache);
        return board;
    }
}
