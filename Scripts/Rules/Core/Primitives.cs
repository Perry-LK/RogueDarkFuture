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
/// <summary>Command: cards, moves and deployments in any order. Discard: choose what leaves the hand. Enemy: your pieces have acted and the enemy turn is pending.</summary>
public enum Phase { Command, Discard, Enemy, Victory, Defeat }
public enum TileKind { Barricade, Exposed, Lockdown, Trap, Mine, Acid, EnemyHazard, FireRelay, ShieldRelay }
/// <summary>Things on the map a piece can use by standing on them.</summary>
public enum FeatureKind { Cache, Uplink }
/// <summary>What an <see cref="FutureDark.Rules.Impact"/> was, so the presentation can pick the right feedback.</summary>
public enum ImpactKind { Hit, Chip, Break, Blast, Pickup, Heal, Guard, Corrode }

public readonly record struct CommandResult(bool Ok, string Message)
{
    public static CommandResult Success(string message = "") => new(true, message);
    public static CommandResult Reject(string message) => new(false, message);
}

public readonly record struct DamageResult(int Hp, int Block, int Lost);
