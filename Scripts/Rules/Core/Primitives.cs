namespace FutureDark.Rules;

public readonly record struct Cell(int X, int Y)
{
    public int Distance(Cell other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
    public override string ToString() => $"{(char)('A' + X)}{Y + 1}";
}

public enum FactionId { Resistance, Security, Collective, Syndicate }
public enum CardKind { Troop, Action, Block, Board }
public enum TargetKind { None, Deployment, Troop, EmptyCell, Cell, Enemy }
public enum Zone { Draw, Hand, Discard, InPlay, Unavailable, Exhausted }
public enum Phase { Cards, Movement, Discard, Victory, Defeat }
public enum TileKind { Barricade, Exposed, Lockdown, Trap, Mine, Acid, EnemyHazard }

public readonly record struct CommandResult(bool Ok, string Message)
{
    public static CommandResult Success(string message = "") => new(true, message);
    public static CommandResult Reject(string message) => new(false, message);
}

public readonly record struct DamageResult(int Hp, int Block, int Lost);
