namespace FutureDark.Rules;

public enum PieceKind { Runner, Marksman, Breacher, Sapper, Medic, Sentinel, Trooper, Drone, Operator, Bruiser, Fixer }
public enum MoveRule { Step, Diagonal, King, Knight }
public enum AttackPattern { Cross, Adjacent, Column, Row, Forward, Burst, Diagonals }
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

public enum EnemyActionKind { Attack, Reinforce, Lockdown, Rest, Mark, Command, Summon, Hazard, Push, Repair, Scramble, Pilfer }
public enum EnemyRole { Standard, Spotter, Sniper, Shield, Controller, Commander, Reinforcer, Pusher, Support }
public enum EnemyMove { Hold, Step, Knight, Diagonal, Tunnel }
/// <summary>How the presentation draws an enemy. Purely cosmetic; Standard falls back to the role.</summary>
public enum EnemyLook { Standard, Thug, Scout, Marksman, Brute, Bomber, Scavenger, Lurker, Shield, Officer, Loader, Rig, Runner, Turret, Jammer, Tech, Drone, Walker, Boss }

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
        AttackPattern.Burst => "Every cell within 2",
        AttackPattern.Diagonals => $"{Range} cells along each diagonal",
        _ => "Its whole row"
    };

    /// <summary>What the piece does on its own in the action phase, after the discard.</summary>
    public string ActionName => Aura switch { Aura.Heal => "TREAT", Aura.Guard => "SHIELD", Aura.Corrode => "DISRUPT", _ => "ATTACK" };

    public string TraitText => string.Join(" ", new[]
    {
        Aura switch
        {
            Aura.Heal => "Default action TREAT: heals adjacent troops 1 HP, then attacks.",
            Aura.Guard => "Default action SHIELD: adjacent troops gain 2 block, then attacks.",
            Aura.Corrode => "Default action DISRUPT: enemies within 2 cells gain 1 corrosion, then attacks.",
            Aura.Supply => "+1 supply use each round while deployed.",
            _ => ""
        },
        HitCorrosion > 0 ? $"Hits apply {HitCorrosion} corrosion." : ""
    }.Where(text => text.Length > 0));
}

public sealed record EnemyStep(EnemyActionKind Kind, int Power, AttackPattern Pattern, string Name);
public sealed record EnemyDef(string Id, string Name, int Hp, EnemyStep[] Routine,
    EnemyRole Role = EnemyRole.Standard, EnemyMove Movement = EnemyMove.Hold)
{
    public EnemyLook Look { get; init; }
    /// <summary>What a Summon step calls in. Null means the standard response drone.</summary>
    public EnemyDef? Spawns { get; init; }
}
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
            AttackPattern.Burst => Math.Max(dx, dy) <= 2,
            AttackPattern.Diagonals => dx == dy && dx <= range,
            _ => false
        };
    }
}
