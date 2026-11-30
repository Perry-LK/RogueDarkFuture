namespace FutureDark.Rules;

public static partial class Content
{
    public static readonly CardDef DeployOrder = new("deploy", "Deploy", CardKind.Action, 1, TargetKind.Deployment, EffectKind.Deploy,
        "Choose a reserve, then a friendly landing tile. Pay the recruit's listed AP.", "Any order can deploy any recruit.");
    public static readonly CardDef ForwardOrder = DeployOrder with { Id = "forward-deploy", Name = "Forward Deploy",
        Text = "Choose a reserve and pay its listed AP. Land in the friendly zone or one row beyond it." };

    /// <summary>Cards every faction can be offered. Tier is the unlock pack (0 = available from the first run).</summary>
    private static CardDef[] SharedCards() =>
    [
        new("fire-relay", "Fire Control Relay", CardKind.Board, 1, TargetKind.EmptyCell, EffectKind.FireRelay,
            "Install +{p} team attack on a free tile. Your commander and troops gain the bonus while the relay stands.", "Protect the relay: enemy fire or entry disrupts it.", 1, 1, Exhaust: true),
        new("shield-relay", "Aegis Relay", CardKind.Board, 1, TargetKind.EmptyCell, EffectKind.ShieldRelay,
            "Install a relay to reduce enemy hits by {p}. Protects troops and commander until enemy fire or entry disrupts it.", "A sheltered position keeps the whole team protected.", 1, 1, Exhaust: true),
        new("network", "Emergency Network", CardKind.Block, 1, TargetKind.None, EffectKind.Network,
            "Give the organisation {p} block.\nDoes not protect troops.", "Silence the attack. Preserve the movement.", 7, 3),
        new("armour", "Field Armour", CardKind.Block, 1, TargetKind.Troop, EffectKind.Armour,
            "Give one troop {p} block.\nDoes not protect the organisation.", "A piece alive is a future combination.", 7, 3),
        new("intercept", "Intercept Package", CardKind.Block, 1, TargetKind.Troop, EffectKind.Intercept,
            "Give the organisation and one troop {p} block each.", "Two independent layers of protection.", 4, 3),
        new("pulse", "Signal Spike", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Pulse,
            "Deal {p} damage. Can also target destructible cover.", "BREACH / Marks amplify direct hits", 6),
        new("barricade", "Barricade", CardKind.Board, 1, TargetKind.EmptyCell, EffectKind.Barricade,
            "Deny movement on an empty tile for {p} enemy phases.\nDoes not block fire.", "Block a committed advance.", 2, 1),
        new("strike", "Coordinated Strike", CardKind.Action, 1, TargetKind.None, EffectKind.Strike,
            "All troops gain +{p} damage this round.\nHits on exposed enemies gain +3 more.", "KILL CIRCUIT / Strike + Exposed Ground", 2, 1),
        new("exposed", "Exposed Ground", CardKind.Board, 1, TargetKind.Cell, EffectKind.Exposed,
            "Mark a tile for 2 enemy phases.\nTroop attacks against enemies there deal +{p} damage.", "KILL CIRCUIT / Exposed Ground + Strike", 2, 1, Tier: 1),
        new("repair", "Field Repairs", CardKind.Action, 1, TargetKind.Troop, EffectKind.Repair,
            "Restore {p} HP to a troop, up to its maximum.", "Keep the anchor of your deck alive.", 6, Tier: 1),
        new("push", "Repulsor Burst", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Push,
            "Deal {p} damage. Push the enemy one cell toward row 1 if legal.", "DEAD END / Push a target onto a trap", 4, Tier: 1),
        new("purge", "Purge Defences", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Purge,
            "Remove all guard from an enemy. Deal {p} damage.", "Expose protected targets before your main hit.", 3, Tier: 2),
        new("execute", "Finish Protocol", CardKind.Action, 2, TargetKind.Enemy, EffectKind.Execute,
            "Deal {p} damage; double it if the target has 10 HP or less.", "EXECUTION / Exploit a weakened target", 10, 3, Tier: 2),
        new("smoke", "Smoke Screen", CardKind.Block, 1, TargetKind.None, EffectKind.Smoke,
            "Gain {p} organisation block. Remove all marks from friendly troops.", "Break a spotter's precision setup.", 5, Tier: 2),
        new("fortify", "Shelter Network", CardKind.Block, 2, TargetKind.None, EffectKind.Fortify,
            "Gain {p} organisation block and give every troop 3 block.", "Cover the whole organisation without merging its pools.", 12, 4, Tier: 3),
        new("siege", "Breach Charge", CardKind.Action, 2, TargetKind.Enemy, EffectKind.Siege,
            "Deal {p} damage. Deal 5 more if a friendly troop is within 2 cells.", "FIRE SUPPORT / Troop proximity + action", 9, 3, Tier: 3),
        new("draw", "Intercept Traffic", CardKind.Action, 0, TargetKind.None, EffectKind.Draw,
            "Draw {p} cards. Overflow still goes to discard.", "Find the missing connection.", 2, 1, Exhaust: true, Tier: 4),
        new("battery", "Reserve Cell", CardKind.Action, 0, TargetKind.None, EffectKind.Battery,
            "Gain {p} AP this round.", "Power a longer action sequence.", 1, 1, Exhaust: true, Tier: 4)
    ];

    public static readonly SupplyDef[] Supplies =
    [
        new("shield", "Portable Shelter", "Gain 10 organisation block.", TargetKind.None, EffectKind.Network, 10),
        new("stim", "Stim Cell", "Gain 1 AP this round.", TargetKind.None, EffectKind.Battery, 1, 50, AmplifyDivisor: 2),
        new("emp", "EMP Capsule", "Jam one enemy for one enemy phase.", TargetKind.Enemy, EffectKind.Jam, 1, 50, AmplifyDivisor: 4),
        new("charge", "Breach Grenade", "Deal 8 damage to one enemy or piece of cover.", TargetKind.Enemy, EffectKind.Pulse, 8),
        new("medkit", "Field Dressing", "Restore 8 HP to one troop.", TargetKind.Troop, EffectKind.Repair, 8),
        new("acid-vial", "Corrosive Vial", "Apply 4 corrosion to an enemy.", TargetKind.Enemy, EffectKind.Corrode, 4),
        new("flare", "Signal Flare", "Reveal every enemy plan for 2 rounds.", TargetKind.None, EffectKind.Recon, 2, 30, AmplifyDivisor: 4),
        new("canister", "Smoke Canister", "Every troop gains 5 block.", TargetKind.None, EffectKind.ShieldWall, 5, 40)
    ];

    /// <summary>Doctrines every faction can be offered at a district milestone.</summary>
    private static DoctrineDef[] SharedDoctrines() =>
    [
        new("mobilise", "Total Mobilisation", "+1 AP every round.", "Draw 1 fewer card each round.",
            [new(Stat.ApPerRound, 1), new(Stat.DrawPerRound, -1)]),
        new("bunker", "Deep Cover", "Start each fight with 8 organisation block and gain 2 more every round.", "Maximum HP -8.",
            [new(Stat.StartBlock, 8), new(Stat.RoundBlock, 2), new(Stat.MaxHp, -8)]),
        new("warchest", "War Economy", "+8 funds after every battle.", "Recover 3 less HP after every victory.",
            [new(Stat.VictoryFunds, 8), new(Stat.VictoryHeal, -3)]),
        new("silence", "Radio Silence", "Lockdown arrives 2 alert later in every district.", "Proximity intel reaches 1 cell less.",
            [new(Stat.AlertCap, 2), new(Stat.IntelRange, -1)], Tier: 1),
        new("veterans", "Veteran Cadre", "Troops gain +1 attack and +3 HP.", "Card rewards offer one fewer choice.",
            [new(Stat.TroopAttack, 1), new(Stat.TroopHp, 3), new(Stat.RewardChoices, -1)], Tier: 2),
        new("saboteurs", "Sabotage Cells", "Traps and mines deal +3. Card damage +1.", "Carry one fewer supply.",
            [new(Stat.TrapDamage, 3), new(Stat.CardDamage, 1), new(Stat.SupplySlots, -1)], Tier: 3)
    ];
}
