namespace FutureDark.Rules;

public sealed class Troop
{
    public Card Card { get; }
    public PieceKind Kind { get; }
    public PieceDef Piece { get; }
    public int MaxHp { get; }
    public int Damage { get; }
    public Cell Cell { get; internal set; }
    public int Hp { get; internal set; }
    public int Block { get; internal set; }
    public int MovesLeft { get; internal set; }
    public int MovesMade { get; internal set; }
    /// <summary>Extra attacks armed by cards this turn; each entry is that attack's bonus damage. Spent in the action phase.</summary>
    internal List<int> Orders { get; } = [];
    public int ExtraAttacks => Orders.Count;
    public int OrderId { get; }
    public bool Marched { get; internal set; }
    public int AttackBonus { get; internal set; }
    public int HoldBonus { get; internal set; }
    public int OverclockBonus { get; internal set; }
    public int MarkTurns { get; internal set; }
    public int RootedRounds { get; internal set; }

    public Troop(Card card, Cell cell, int hpBonus = 0, int attackBonus = 0, int? orderId = null)
    {
        Card = card;
        OrderId = orderId ?? card.Id;
        Kind = card.Definition.Piece ?? throw new InvalidOperationException("Troop has no piece.");
        Piece = Content.Pieces[Kind];
        MaxHp = Math.Max(1, Piece.Hp + (card.Upgraded ? 2 : 0) + hpBonus);
        Damage = Math.Max(0, Piece.Damage + (card.Upgraded ? 1 : 0) + attackBonus);
        Cell = cell;
        Hp = MaxHp;
        MovesLeft = Piece.Moves;
    }
}

public sealed class Enemy
{
    public int Id { get; }
    public EnemyDef Definition { get; }
    public Cell Cell { get; internal set; }
    public int Hp { get; internal set; }
    public int Block { get; internal set; }
    public int RoutineIndex { get; internal set; }
    public int Mark { get; internal set; }
    public int Corrosion { get; internal set; }
    public int Jammed { get; internal set; }
    public int Rooted { get; internal set; }
    public int Suppressed { get; internal set; }
    public int Bounty { get; internal set; }
    public int CommandTurns { get; internal set; }
    public EnemyPlan Plan { get; internal set; } = new(spawnCell: default, destination: default, target: default, pushTo: default);
    public EnemyStep Step => Definition.Routine[RoutineIndex];

    public Enemy(int id, Spawn spawn)
    {
        Id = id;
        Definition = spawn.Definition;
        Cell = spawn.Cell;
        Hp = Definition.Hp;
    }
}

public sealed class TileEffect(TileKind kind, Cell cell, int duration, int power = 0)
{
    public TileKind Kind { get; } = kind;
    public Cell Cell { get; } = cell;
    public int Duration { get; internal set; } = duration;
    public int Power { get; } = power;
    public bool IsRelay => Kind is TileKind.FireRelay or TileKind.ShieldRelay;
}

public sealed record EnemyPlan(Cell spawnCell, Cell destination, Cell target, Cell pushTo);
public sealed record Impact(Cell From, Cell To, int Damage, string[] Combos, bool Hostile = false, ImpactKind Kind = ImpactKind.Hit);
public sealed record Intent(bool Observed, string Label, string Detail, IReadOnlySet<Cell> Cells, Cell? MoveTo = null, Cell? Target = null, int? Power = null);

/// <summary>Everything a run brings into a fight besides its deck and HP.</summary>
public sealed record Loadout(StatSheet Stats, IReadOnlyList<string> Supplies, AbilityDef? Ability = null)
{
    public static readonly Loadout None = new(StatSheet.Empty, []);
}
