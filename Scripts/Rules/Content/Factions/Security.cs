namespace FutureDark.Rules;

public static partial class Content
{
    private static FactionDef Security() => new(FactionId.Security, "District Security",
        "A chief who means to take command from the people who built it.",
        "Formations, shields and controlled advances. Hold a line, keep it alive, and push it forward together.",
        "#6f8fa6",
        new LeaderDef("Halden Rook", "The Inspector",
            "Twenty years enforcing orders he stopped believing in. He kept the precinct. Command kept the lies.",
            "Drilled Ranks", "Troops have +2 HP. Troops next to an ally deal +1 damage.",
            [new(Stat.TroopHp, 2), new(Stat.FormationAttack, 1)],
            new AbilityDef("Hold the Line", "Every troop gains 4 block, and +2 attack when firing before its first move this round.",
                TargetKind.None, EffectKind.HoldLine, 4, Cooldown: 3)),
        StarterDeck: ["trooper", "trooper", "sentinel", "pulse", "pulse", "network", "network", "shield-relay", "shieldwall", "rally"],
        StarterSupplies: ["shield"],
        Cards:
        [
            TroopCard("trooper", PieceKind.Trooper, 1, "Advance in a line; each rank covers the next."),
            TroopCard("sentinel", PieceKind.Sentinel, 2, "Hold a formation. Actions do the heavy lifting."),
            new("shieldwall", "Shield Wall", CardKind.Block, 1, TargetKind.None, EffectKind.ShieldWall,
                "Every troop gains {p} block.", "A formation survives what a lone piece cannot.", 5),
            new("rally", "Rally Formation", CardKind.Action, 1, TargetKind.None, EffectKind.Rally,
                "Troops with an adjacent ally gain +{p} attack this round.", "UNITED FRONT / Formation + attack", 3, 1),
            new("overwatch", "Entrenched Fire", CardKind.Action, 1, TargetKind.Troop, EffectKind.Overwatch,
                "This troop gains +{p} attack when firing before its first move this round.", "HOLD FAST / Defend the firing line", 4, Tier: 1),
            TroopCard("medic", PieceKind.Medic, 1, "Sustain a small, specialised squad.", 1),
            new("suppress", "Suppressing Fire", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Suppress,
                "Deal 3 damage. This enemy's attacks deal {p} less this enemy phase.", "Blunt the committed attack you cannot block.", 3, Tier: 1),
            new("recall", "Second Wave", CardKind.Action, 1, TargetKind.None, EffectKind.Recall,
                "Return the last fallen recruit to reserve and its Deploy order to hand. Gain {p} organisation block.", "No rank stays empty for long.", 4, Exhaust: true, Tier: 2),
            new("kettle", "Kettle", CardKind.Board, 1, TargetKind.Cell, EffectKind.Kettle,
                "Deal {p} damage to every enemy within 1 cell of a tile and root them for this enemy phase.", "Pin a squad where your line can reach it.", 2, Tier: 3),
            new("barrage", "Decisive Push", CardKind.Action, 2, TargetKind.None, EffectKind.Barrage,
                "Every troop immediately attacks its pattern with +{p} damage without spending its attack.", "UNITED FRONT / Whole-line volley", 1, 1, Tier: 4)
        ],
        Doctrines:
        [
            new("phalanx", "Phalanx", "Troops next to an ally deal +1 damage and gain 2 block every round.", "Isolated troops deal 1 less damage.",
                [new(Stat.FormationAttack, 1), new(Stat.FormationBlock, 2), new(Stat.LoneAttack, -1)]),
            new("martial", "Martial Law", "Start each fight with 6 organisation block. Troops gain +3 HP.", "Lockdown arrives 1 alert sooner.",
                [new(Stat.StartBlock, 6), new(Stat.TroopHp, 3), new(Stat.AlertCap, -1)], Tier: 1),
            new("standing", "Standing Orders", "Your leader ability recharges 1 round faster.", "Draw 1 fewer card in the first round.",
                [new(Stat.AbilityHaste, 1), new(Stat.FirstRoundDraw, -1)], Tier: 2)
        ]);
}
