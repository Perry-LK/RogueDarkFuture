namespace FutureDark.Rules;

public static partial class Content
{
    private static FactionDef Resistance() => new(FactionId.Resistance, "The Resistance",
        "Rebels taking the city back street by street.",
        "Mobility, reconnaissance and improvised traps. Reveal the plan, mark the target, strike from an angle.",
        "#a98a55",
        new LeaderDef("Mara Okonkwo", "The Courier",
            "Ran messages under the checkpoints for ten years. Now every safehouse in the Outer Blocks answers to her.",
            "Street Network", "Proximity intel reaches 3 cells. Draw 1 extra card in the first round.",
            [new(Stat.IntelRange, 1), new(Stat.FirstRoundDraw, 1)],
            new AbilityDef("Signal Flare", "Apply 2 marks to an enemy and reveal every enemy plan this round.",
                TargetKind.Enemy, EffectKind.Flare, 2, Cooldown: 3)),
        StarterDeck: ["runner", "marksman", "pulse", "pulse", "pulse", "network", "network", "fire-relay", "recon", "march"],
        StarterSupplies: ["shield"],
        Cards:
        [
            TroopCard("runner", PieceKind.Runner, 1, "MOMENTUM: Forced March + 2 moves gives +3 damage."),
            TroopCard("marksman", PieceKind.Marksman, 2, "GHOST SIGNAL: Recon Sweep gives +3 damage."),
            new("recon", "Recon Sweep", CardKind.Action, 0, TargetKind.None, EffectKind.Recon,
                "Reveal all enemy intentions for {p} round(s).\nMarksmen deal +3 damage while this intel lasts.", "GHOST SIGNAL / Recon + Marksman", 1, 1),
            new("march", "Forced March", CardKind.Action, 1, TargetKind.Troop, EffectKind.March,
                "Give one troop +{p} move(s) this round.\nA Runner that moves twice deals +3 damage.", "MOMENTUM / March + Runner + 2 moves", 1, 1),
            TroopCard("breacher", PieceKind.Breacher, 2, "KILL CIRCUIT: Strike into exposed ground for +3 more.", 1),
            new("mark", "Target Beacon", CardKind.Action, 0, TargetKind.Enemy, EffectKind.Mark,
                "Apply {p} marks. Each mark adds +3 to a direct hit and is consumed by it.", "Prepare a precision breach.", 2, 1, Tier: 1),
            new("trap", "Shock Snare", CardKind.Board, 1, TargetKind.EmptyCell, EffectKind.Trap,
                "Place a trap for 3 enemy phases. An enemy entering it takes {p} damage and is rooted for that phase.", "DEAD END / Displacement + trap", 7, Tier: 1),
            TroopCard("sapper", PieceKind.Sapper, 1, "Trap and displace enemies into your crossfire.", 2),
            new("pull", "Magnetic Hook", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Pull,
                "Deal {p} damage. Pull the enemy one cell toward the deployment edge if legal.", "Break enemy formation and feed your pieces.", 4, Tier: 2),
            new("mine", "Induction Mine", CardKind.Board, 1, TargetKind.EmptyCell, EffectKind.Mine,
                "Place a mine for 3 enemy phases. An enemy entering it takes {p} damage; adjacent enemies take half.", "DEAD END / Intercept a committed move", 9, 3, Tier: 2),
            new("advance", "Advance Order", CardKind.Action, 1, TargetKind.None, EffectKind.Advance,
                "All troops gain {p} extra moves this round. Counts as Forced March for Runners.", "MOMENTUM / Squad-wide repositioning", 1, 1, Tier: 3),
            new("volley", "Crossfire Order", CardKind.Action, 1, TargetKind.Troop, EffectKind.Volley,
                "The selected troop immediately attacks its pattern with +{p} damage without spending its attack.", "A small squad can strike several times.", 2, Tier: 3),
            new("hitrun", "Hit and Run", CardKind.Action, 1, TargetKind.Troop, EffectKind.HitRun,
                "The selected troop attacks its pattern now with +{p} damage, then gains +1 move this round.", "Strike, then slip out of the committed fire lane.", 2, Tier: 4)
        ],
        Doctrines:
        [
            new("ghost", "Ghost Protocol", "Ghost Signal and consumed marks each deal +2 damage.", "1 less AP in the first round of every fight.",
                [new(Stat.GhostSignal, 2), new(Stat.MarkDamage, 2), new(Stat.FirstRoundAp, -1)]),
            new("skirmishers", "Skirmish Doctrine", "Troops that moved this round deal +2 damage.", "Troops that did not move deal 1 less.",
                [new(Stat.MovedAttack, 2), new(Stat.HeldAttack, -1)], Tier: 1),
            new("cells", "Cell Structure", "Draw 1 extra card every round.", "Maximum HP -6.",
                [new(Stat.DrawPerRound, 1), new(Stat.MaxHp, -6)], Tier: 2)
        ]);
}
