namespace FutureDark.Rules;

public enum PieceKind { Runner, Marksman, Breacher, Sapper, Medic, Sentinel, Trooper, Drone, Operator, Bruiser, Fixer }
public enum MoveRule { Step, Diagonal, King, Knight }
public enum AttackPattern { Cross, Adjacent, Column, Row, Forward }
public enum Aura { None, Heal, Guard, Corrode, Supply }

public enum EffectKind
{
    Deploy, Network, Armour, Intercept, Recon, March, Strike, Barricade, Exposed,
    Pulse, Mark, Jam, Corrode, Detonate, Push, Pull, Volley, Execute, Arc,
    Draw, Battery, Rally, Repair, Fortify, Smoke, Trap, Mine, Acid,
    Advance, Overwatch, RecoverSupply, Amplify, SupplyUse, Purge, Siege,
    HitRun, ShieldWall, Suppress, Recall, Kettle, Barrage, Overclock, Spread, Blackout,
    Shakedown, Hush, Smuggle, Contract, Liquidate,
    Flare, HoldLine, Crash, Favour, FireRelay, ShieldRelay
}

public enum EnemyActionKind { Attack, Reinforce, Lockdown, Rest, Mark, Command, Summon, Hazard, Push, Repair }
public enum EnemyRole { Standard, Spotter, Sniper, Shield, Controller, Commander, Reinforcer, Pusher, Support }
public enum EnemyMove { Hold, Step, Knight, Diagonal }

/// <summary>{p} in <paramref name="Text"/> is replaced by Power (+ UpgradePower when upgraded).</summary>
public sealed record CardDef(string Id, string Name, CardKind Kind, int Cost, TargetKind Target, EffectKind Effect,
    string Text, string Synergy, int Power = 0, int UpgradePower = 2, bool Exhaust = false, PieceKind? Piece = null, int Tier = 0)
{
    /// <summary>Null for the shared pool. Assigned by the catalogue from the owning faction file.</summary>
    public FactionId? Faction { get; init; }
}

public sealed record Card(int Id, CardDef Definition, bool Upgraded = false)
{
    public string Name => Definition.Name + (Upgraded ? " +" : "");
    public int Power => Definition.Power + (Upgraded ? Definition.UpgradePower : 0);
}

public sealed record PieceDef(string Name, int Hp, int Damage, MoveRule Move, AttackPattern Attack, int Range = 1,
    bool Ranged = false, bool Leap = false, int Moves = 1, Aura Aura = Aura.None, int HitCorrosion = 0)
{
    public string MoveText => (Moves > 1 ? $"{Moves} moves of " : "") + Move switch
    {
        MoveRule.Step => "1 orthogonal cell",
        MoveRule.Diagonal => "1 diagonal cell",
        MoveRule.King => "1 cell in any direction",
        _ => "a knight leap (2 + 1)"
    } + (Leap && Move != MoveRule.Knight ? ", ignoring ledges" : "");

    public string AttackText => Attack switch
    {
        AttackPattern.Cross => Range == 1 ? "Adjacent orthogonal cells" : $"{Range} cells in each orthogonal direction",
        AttackPattern.Adjacent => "All 8 adjacent cells",
        AttackPattern.Forward => $"{Range} cells forward (toward row 1)",
        AttackPattern.Column => "Its whole column",
        _ => "Its whole row"
    };

    public string TraitText => string.Join(" ", new[]
    {
        Aura switch
        {
            Aura.Heal => "Heals adjacent troops 1 HP at round start.",
            Aura.Guard => "Adjacent troops gain 2 block at round start.",
            Aura.Corrode => "Enemies within 2 cells gain 1 corrosion at round start.",
            Aura.Supply => "+1 supply use each round while deployed.",
            _ => ""
        },
        HitCorrosion > 0 ? $"Hits apply {HitCorrosion} corrosion." : ""
    }.Where(text => text.Length > 0));
}

public sealed record EnemyStep(EnemyActionKind Kind, int Power, AttackPattern Pattern, string Name);
public sealed record EnemyDef(string Id, string Name, int Hp, EnemyStep[] Routine,
    EnemyRole Role = EnemyRole.Standard, EnemyMove Movement = EnemyMove.Hold);
public sealed record Spawn(EnemyDef Definition, Cell Cell);

public sealed record SupplyDef(string Id, string Name, string Description, TargetKind Target, EffectKind Effect, int Power,
    int Price = 35, int AmplifyDivisor = 1);

/// <summary>A run-long choice with an upside and a cost, expressed purely as stat modifiers.</summary>
public sealed record DoctrineDef(string Id, string Name, string Boon, string Cost, StatMod[] Mods, int Tier = 0)
{
    public FactionId? Faction { get; init; }
}

public sealed record AbilityDef(string Name, string Description, TargetKind Target, EffectKind Effect, int Power, int Cooldown);

public sealed record LeaderDef(string Name, string Title, string Bio, string PassiveName, string PassiveText,
    StatMod[] Passive, AbilityDef Ability);

/// <summary>Everything that makes a playable faction. One file per faction under Content/Factions.</summary>
public sealed record FactionDef(FactionId Id, string Name, string Tagline, string Playstyle, string Colour, LeaderDef Leader,
    string[] StarterDeck, string[] StarterSupplies, CardDef[] Cards, DoctrineDef[] Doctrines);

public static class Patterns
{
    public const int EnemyRange = 2;

    public static bool Moves(MoveRule rule, Cell from, Cell to)
    {
        int dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y);
        return rule switch
        {
            MoveRule.Step => dx + dy == 1,
            MoveRule.Diagonal => dx == 1 && dy == 1,
            MoveRule.King => Math.Max(dx, dy) == 1,
            MoveRule.Knight => dx * dy == 2,
            _ => false
        };
    }

    public static bool Covers(AttackPattern pattern, int range, Cell from, Cell to)
    {
        int dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y);
        return pattern switch
        {
            AttackPattern.Cross => (dx == 0 || dy == 0) && dx + dy <= range,
            AttackPattern.Adjacent => Math.Max(dx, dy) <= 1,
            AttackPattern.Column => dx == 0,
            AttackPattern.Row => dy == 0,
            AttackPattern.Forward => dx == 0 && to.Y < from.Y && dy <= range,
            _ => false
        };
    }
}
