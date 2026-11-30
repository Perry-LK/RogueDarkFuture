namespace FutureDark.Rules;

public static partial class Content
{
    private static FactionDef Collective() => new(FactionId.Collective, "The Signal Collective",
        "Operators who never left the network the city forgot.",
        "Corrosion, jamming and expendable drones. Let the damage build, silence the response, then detonate.",
        "#5a9a94",
        new LeaderDef("Wren", "The Operator",
            "No surname in any registry. Three districts' cameras already report to a server nobody can find.",
            "Ghost in the Grid", "Your cards apply +1 corrosion. Every enemy plan is revealed in the first round.",
            [new(Stat.Corrosion, 1), new(Stat.OpeningIntel, 1)],
            new AbilityDef("System Crash", "Jam an enemy for 1 enemy phase and apply 2 corrosion to it.",
                TargetKind.Enemy, EffectKind.Crash, 2, Cooldown: 4)),
        StarterDeck: ["drone", "operator", "corrode", "corrode", "detonate", "pulse", "pulse", "network", "network", "fire-relay"],
        StarterSupplies: ["shield"],
        Cards:
        [
            TroopCard("drone", PieceKind.Drone, 1, "Cheap, fast and corrosive. Lose them without regret."),
            new("corrode", "Corrosive Payload", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Corrode,
                "Apply {p} corrosion. At enemy phase start it deals its stack count through guard, then loses one stack.", "MELTDOWN / Corrosion + Detonate", 3),
            new("detonate", "Detonate Circuit", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Detonate,
                "Deal {p} damage plus twice the enemy's corrosion. Consume all corrosion.", "MELTDOWN / Convert a lasting status into burst", 4),
            new("jam", "Signal Jam", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Jam,
                "Jam this enemy for {p} enemy phases: no movement, special action or attack.", "Disrupt a squad's setup before it connects.", 1, 1, Exhaust: true, Tier: 1),
            TroopCard("operator", PieceKind.Operator, 2, "Park it near a formation and let the rot spread."),
            new("acid", "Acid Spill", CardKind.Board, 1, TargetKind.Cell, EffectKind.Acid,
                "For 3 enemy phases, enemies entering this tile gain {p} corrosion. Its current enemy occupant gains it now.", "Seed corrosion, then detonate.", 3, 1, Tier: 1),
            new("overclock", "Overclock", CardKind.Action, 0, TargetKind.Troop, EffectKind.Overclock,
                "A troop gains +{p} attack this round and loses 2 HP. This cannot defeat it.", "OVERCLOCK / Burn hardware for a decisive hit", 4, Tier: 2),
            new("arc", "Arc Cascade", CardKind.Action, 2, TargetKind.Enemy, EffectKind.Arc,
                "Deal {p} damage to the target and enemies within 1 cell of it.", "Punish the enemy for maintaining formation.", 6, Tier: 2),
            new("spread", "Contagion", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Spread,
                "Copy this enemy's corrosion to every other enemy within {p} cells.", "One infected unit compromises the squad.", 2, 1, Tier: 3),
            new("blackout", "Blackout", CardKind.Action, 3, TargetKind.None, EffectKind.Blackout,
                "Jam every enemy for 1 enemy phase. Each gains {p} corrosion.", "Buy one silent round.", 1, 2, Exhaust: true, Tier: 4)
        ],
        Doctrines:
        [
            new("viral", "Viral Load", "Your cards apply +2 corrosion.", "Card damage -1.",
                [new(Stat.Corrosion, 2), new(Stat.CardDamage, -1)]),
            new("swarm", "Swarm Logic", "Troops gain +1 attack.", "Troops have 2 less HP.",
                [new(Stat.TroopAttack, 1), new(Stat.TroopHp, -2)], Tier: 1),
            new("darknet", "Dark Net", "Jams last 1 phase longer. Every enemy plan is revealed in the first round.", "Maximum HP -6.",
                [new(Stat.JamDuration, 1), new(Stat.OpeningIntel, 1), new(Stat.MaxHp, -6)], Tier: 2)
        ]);
}
