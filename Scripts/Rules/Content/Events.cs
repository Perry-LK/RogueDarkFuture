namespace FutureDark.Rules;

/// <summary>What a choice does when taken. Every field is optional; the run applies them generically.</summary>
public sealed record EventOutcome
{
    public int Heal { get; init; }
    public int Funds { get; init; }
    public int Alert { get; init; }
    public string? Flag { get; init; }
    /// <summary>Grants a random supply when a belt slot is free.</summary>
    public bool Supply { get; init; }
    /// <summary>The choice is refused unless a belt slot is free.</summary>
    public bool NeedsSlot { get; init; }
    public bool Upgrade { get; init; }
    public bool Remove { get; init; }
    public bool Fight { get; init; }
}

public sealed record EventChoice(string Id, string Title, string Detail, int Cost = 0, EventOutcome? Outcome = null)
{
    public EventOutcome Result => Outcome ?? new EventOutcome();
    public bool NeedsCard => Result.Upgrade || Result.Remove;
}

public sealed record EventDef(string Id, Func<RunState, string> Story, Func<RunState, EventChoice[]> Choices);

public static class Events
{
    public static readonly string[] StoryFlags = ["couriers", "relay", "sabotage", "broker", "pursuit", "dividend"];
    /// <summary>Events that can appear at any contact without a story role.</summary>
    public static readonly string[] Pool = ["safehouse", "salvage", "deal", "workshop", "dilemma", "informant"];

    private static EventDef Fixed(string id, string story, params EventChoice[] choices) => new(id, _ => story, _ => choices);

    public static readonly IReadOnlyDictionary<string, EventDef> All = new EventDef[]
    {
        Fixed("courier", "A courier cell is trapped below a checkpoint. Shelter them now and they promise help in the next district.",
            new("shelter", "Shelter the couriers", "Pay 15 funds. Heal 10 HP. Their crew repairs the next district's relay for free.", 15, new() { Heal = 10, Flag = "couriers" }),
            new("cash", "Recover their cargo", "Take 28 funds instead. The relay will require funding.", Outcome: new() { Funds = 28 })),
        new("relay",
            run => run.StoryFlags.Contains("couriers") ? "The couriers kept their word. They can restore a relay that reaches deep into district command." :
                "A damaged relay could give your movement a lasting advantage, if you can fund its repair.",
            run =>
            [
                new("relay", "Restore the relay", "Heal 12 HP and establish a crew. Later command sabotage becomes free.",
                    run.StoryFlags.Contains("couriers") ? 0 : 25, new() { Heal = 12, Flag = "relay" }),
                new("cash", "Strip the equipment", "Gain 28 funds. Leave the relay offline.", Outcome: new() { Funds = 28 })
            ]),
        new("aftermath",
            run => run.StoryFlags.Contains("relay") ? "Your relay crew has found a back door into command logistics. Their next transmission could weaken every remaining district boss." :
                "An independent relay crew offers access to command logistics. Their help is not free.",
            run =>
            [
                new("sabotage", "Undermine command", "All remaining district bosses start with 10 less HP.",
                    run.StoryFlags.Contains("relay") ? 0 : 45, new() { Flag = "sabotage" }),
                new("heal", "Extract the volunteers", "Heal 20 HP instead.", Outcome: new() { Heal = 20 })
            ]),
        Fixed("broker", "A broker needs seed money for a hidden supply route. Invest now for cheaper cards at later vendors, or steal the ledger and attract elite pursuers.",
            new("invest", "Fund the supply route", "Pay 20 funds. Cards at later vendors cost 8 less; a later event pays a dividend.", 20, new() { Flag = "broker" }),
            new("steal", "Steal the ledger", "Gain 40 funds. Future red-zone enemies gain 3 HP.", Outcome: new() { Funds = 40, Flag = "pursuit" })),
        Fixed("dividend", "The supply route you funded is thriving. Your broker has kept a share aside. This payment is available once.",
            new("dividend", "Collect the dividend", "Gain 60 funds. Collect once per run.", Outcome: new() { Funds = 60, Flag = "dividend" }),
            new("donate", "Fund the safehouses", "Heal 25 HP instead. The dividend is consumed.", Outcome: new() { Heal = 25, Flag = "dividend" })),
        Fixed("safehouse", "Behind a sealed door, volunteers keep a generator alive. There are beds, tools, and barely enough time for one.",
            new("heal", "Treat the wounded", "Restore 20 organisation HP.", Outcome: new() { Heal = 20 }),
            new("upgrade", "Refit equipment", "Permanently upgrade one card.", Outcome: new() { Upgrade = true })),
        Fixed("salvage", "A transport lies abandoned across the street. Its cargo is intact. Its silent alarm may not be.",
            new("cash", "Take the loose salvage", "Gain 28 funds; no fight.", Outcome: new() { Funds = 28 }),
            new("risk", "Open the sealed hold", "Fight a tactical squad. Gain 25 funds now plus normal victory rewards.", Outcome: new() { Funds = 25, Fight = true })),
        Fixed("deal", "A broker offers a device stripped of every identifying mark. No questions. Payment before inspection.",
            new("prototype", "Buy the prototype", "Pay 40 funds. Permanently upgrade one card.", 40, new() { Upgrade = true }),
            new("supply", "Trade for supplies", "Pay 12 funds. Gain a random supply; needs a free belt slot.", 12, new() { Supply = true, NeedsSlot = true }),
            new("leave", "Walk away", "Keep your funds. Nothing else changes.")),
        Fixed("workshop", "An old technician offers to make your equipment lighter or better. The workshop will move before dawn.",
            new("upgrade", "Improve a card", "Choose a permanent upgrade.", Outcome: new() { Upgrade = true }),
            new("remove", "Travel lighter", "Remove one card for free; keep at least eight.", Outcome: new() { Remove = true }),
            new("leave", "Move on", "Nothing here you need. Nothing else changes.")),
        Fixed("dilemma", "A trapped courier carries medical supplies and encrypted funds. Saving both will take resources you may need later.",
            new("heal", "Rescue the medics", "Restore 20 HP. Leave the funds behind.", Outcome: new() { Heal = 20 }),
            new("cash", "Recover the ledger", "Gain 28 funds. Leave the medical cache behind.", Outcome: new() { Funds = 28 }),
            new("both", "Arrange extraction", "Pay 20 funds. Restore 16 HP and gain a supply if a slot is free.", 20, new() { Heal = 16, Supply = true })),
        Fixed("informant", "A clerk inside district command can lose a few reports, or sell you what the patrols have been told.",
            new("bribe", "Bury the reports", "Pay 20 funds. Alert -3, on top of this contact's own.", 20, new() { Alert = -3 }),
            new("tipoff", "Sell them a rumour", "Gain 24 funds. Alert +1.", Outcome: new() { Funds = 24, Alert = 1 }),
            new("leave", "Walk away", "Nothing else changes."))
    }.ToDictionary(e => e.Id);
}
