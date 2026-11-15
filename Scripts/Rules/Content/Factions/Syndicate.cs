namespace FutureDark.Rules;

public static partial class Content
{
    private static FactionDef Syndicate() => new(FactionId.Syndicate, "The Night Exchange",
        "Brokers who intend to own whatever replaces the regime.",
        "Funds, supplies and hired muscle. Out-spend the garrison, then get paid for removing it.",
        "#9a6a86",
        new LeaderDef("Madame Sable", "The Broker",
            "Every faction in the city owes her something. She has decided to collect it all at once.",
            "Deep Pockets", "Start with 35 extra funds. Earn 4 more after every battle. Carry 4 supplies.",
            [new(Stat.StartFunds, 35), new(Stat.VictoryFunds, 4), new(Stat.SupplySlots, 1)],
            new AbilityDef("Call in a Favour", "Gain 1 AP, 1 extra supply use this round, and draw a card.",
                TargetKind.None, EffectKind.Favour, 1, Cooldown: 3)),
        StarterDeck: ["bruiser", "bruiser", "shakedown", "shakedown", "pulse", "network", "network", "network", "hush", "smuggle"],
        StarterSupplies: ["shield", "charge"],
        Cards:
        [
            TroopCard("bruiser", PieceKind.Bruiser, 2, "Expensive, blunt and reliable."),
            new("shakedown", "Shakedown", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Shakedown,
                "Deal {p} damage. If this defeats the enemy, gain 5 funds.", "PAYDAY / Finish a target with it", 5),
            new("hush", "Hush Money", CardKind.Block, 1, TargetKind.None, EffectKind.Hush,
                "Gain {p} organisation block. Draw a card.", "Protection that keeps the hand moving.", 5, 3),
            new("smuggle", "Smuggled Crate", CardKind.Action, 1, TargetKind.None, EffectKind.Smuggle,
                "Gain a random supply if a belt slot is free. Gain {p} organisation block.", "Stock the belt mid-fight.", 3, 3, Exhaust: true),
            TroopCard("fixer", PieceKind.Fixer, 1, "Keeps the supplies flowing while it stays alive.", 1),
            new("amplify", "Hotwired Injector", CardKind.Action, 0, TargetKind.None, EffectKind.Amplify,
                "Amplify the next supply by {p} potency. Damage, block, healing and corrosion gain the full bonus; AP half, jam and intel one quarter (rounded down).",
                "HOTWIRED / Amplify then use a supply", 4, Exhaust: true, Tier: 1),
            new("supply-use", "Rapid Logistics", CardKind.Action, 0, TargetKind.None, EffectKind.SupplyUse,
                "Gain {p} additional supply uses this round.", "Deploy a stored answer at the right time.", 1, 1, Exhaust: true, Tier: 2),
            new("recover-supply", "Scavenge Casing", CardKind.Action, 1, TargetKind.None, EffectKind.RecoverSupply,
                "Return the last supply used this encounter to an empty slot. Gain {p} organisation block.", "Resupply without an infinite recovery loop.", 3, Exhaust: true, Tier: 2),
            new("contract", "Open Contract", CardKind.Action, 1, TargetKind.Enemy, EffectKind.Contract,
                "Apply {p} marks. If this enemy is defeated during this fight, gain 7 funds.", "BREACH / Paid by the body", 1, 1, Tier: 3),
            new("liquidate", "Liquidate Assets", CardKind.Action, 0, TargetKind.None, EffectKind.Liquidate,
                "Destroy the supply in your first belt slot. Gain {p} AP and draw {p} cards.", "Everything on the belt is a resource.", 2, 1, Exhaust: true, Tier: 4)
        ],
        Doctrines:
        [
            new("blackbudget", "Black Budget", "Use 1 more supply per round and carry 1 more.", "Card rewards offer one fewer choice.",
                [new(Stat.SupplyUses, 1), new(Stat.SupplySlots, 1), new(Stat.RewardChoices, -1)]),
            new("hired", "Hired Guns", "Troops gain +2 attack.", "Earn 6 less funds after every battle.",
                [new(Stat.TroopAttack, 2), new(Stat.VictoryFunds, -6)], Tier: 1),
            new("takeover", "Hostile Takeover", "Vendors charge 25% less.", "Maximum HP -6.",
                [new(Stat.VendorDiscount, 25), new(Stat.MaxHp, -6)], Tier: 2)
        ]);
}
