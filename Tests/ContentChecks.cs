using FutureDark.Rules;
using static Kit;

internal static class ContentChecks
{
    private static readonly string[] NewCards =
    [
        "hitrun", "trooper", "shieldwall", "suppress", "recall", "kettle", "barrage", "drone", "operator", "overclock",
        "spread", "blackout", "bruiser", "fixer", "shakedown", "hush", "smuggle", "contract", "liquidate"
    ];

    public static void Lint()
    {
        string[] problems = Content.Validate().ToArray();
        Check(problems.Length == 0, "Content lint failed: " + string.Join(" | ", problems));

        Equal(59, Content.Cards.Length, "Card count.");
        Equal(4, Content.Factions.Count, "Faction count.");
        Check(NewCards.All(Content.HasCard) && NewCards.Distinct().Count() == 19, "All nineteen new cards must be registered.");
        Check(Content.Cards.Select(c => c.Id).Distinct().Count() == Content.Cards.Length, "Card ids must be unique.");
        Throws<KeyNotFoundException>(() => Content.Card("nonsense"), "Unknown cards must be reported, not invented.");
        Throws<KeyNotFoundException>(() => Content.Doctrine("nonsense"), "Unknown doctrines must be reported.");
        Throws<KeyNotFoundException>(() => Content.Supply("nonsense"), "Unknown supplies must be reported.");
        Check(!Content.HasCard("nonsense") && !Content.HasDoctrine("nonsense") && !Content.HasSupply("nonsense"), "Lookups must not match unknown ids.");

        // Every card has exactly one owner: one faction file, or the shared pool that all four factions draw from.
        foreach (var card in Content.Cards)
        {
            var files = Content.Factions.Where(f => f.Cards.Any(c => c.Id == card.Id)).Select(f => (FactionId?)f.Id).ToArray();
            Check(card.Faction is null ? files.Length == 0 : files.SequenceEqual([card.Faction]), $"Card '{card.Id}' must be owned by exactly the faction that defines it.");
            int pools = Content.Factions.Count(f => Unlocks.Cards(Unlocks.MaxTier, f.Id).Count(c => c.Id == card.Id) == 1);
            Equal(card.Faction is null ? 4 : 1, pools, $"Card '{card.Id}' must appear exactly once per owner at the top tier.");
            Check(Content.Card(card.Id) == card && Unlocks.Pack(card.Tier).Contains(card), $"Card '{card.Id}' must resolve by id and sit in its tier pack.");
        }
        int shared = Content.Cards.Count(c => c.Faction is null);
        Equal(16, shared, "Shared card count.");
        foreach (var faction in Content.Factions)
        {
            var top = Unlocks.Cards(Unlocks.MaxTier, faction.Id);
            Check(top.Count == shared + faction.Cards.Length && top.Select(c => c.Id).Distinct().Count() == top.Count,
                $"{faction.Name}'s top-tier pool must be the shared cards plus its own, once each.");
            Check(top.All(c => c.Faction is null || c.Faction == faction.Id), $"{faction.Name}'s pool must not leak another faction's cards.");
            for (int tier = 0; tier <= Unlocks.MaxTier; tier++)
            {
                var pool = Unlocks.Cards(tier, faction.Id);
                Check(pool.All(c => c.Tier <= tier) && pool.Count == top.Count(c => c.Tier <= tier), $"{faction.Name} tier {tier} pool must hold exactly the cards unlocked so far.");
                Check(pool.Any(c => c.Tier == tier && c.Faction == faction.Id), $"{faction.Name} gains nothing of its own at tier {tier}.");
            }
            Check(faction.StarterDeck.All(id => Unlocks.Cards(0, faction.Id).Any(c => c.Id == id)), $"{faction.Name}'s starter must come from its tier 0 pool.");
            Check(faction.Leader.Ability.Cooldown >= 1 && faction.Leader.Passive.Length > 0 && faction.Leader.Passive.All(mod => mod.Amount > 0) &&
                faction.Leader.PassiveText.Length > 0 && faction.Colour.StartsWith('#'), $"{faction.Name} needs a complete leader.");

            var doctrines = Unlocks.Doctrines(Unlocks.MaxTier, faction.Id);
            Check(doctrines.Count == 6 + faction.Doctrines.Length && doctrines.Select(d => d.Id).Distinct().Count() == doctrines.Count &&
                doctrines.All(d => d.Faction is null || d.Faction == faction.Id), $"{faction.Name}'s doctrine pool must be six shared plus its own.");
            Check(Unlocks.Doctrines(0, faction.Id).Count(d => d.Faction == faction.Id) >= 1, $"{faction.Name} needs a doctrine of its own from the first run.");
        }
        Check(Enumerable.Range(0, Unlocks.MaxTier + 1).Sum(tier => Unlocks.Pack(tier).Count) == Content.Cards.Length &&
            Enumerable.Range(0, Unlocks.MaxTier + 1).All(tier => Unlocks.Pack(tier).All(c => c.Tier == tier)), "Tier packs must partition the card pool.");
        Check(Content.Doctrines.Length == 18 && Content.Doctrines.All(d => Content.Doctrine(d.Id) == d && d.Boon.Length > 0 && d.Cost.Length > 0),
            "Eighteen doctrines, each with a stated boon and cost.");
        Check(Content.Factions.Select(f => f.Leader.Name).Distinct().Count() == 4 && Content.Factions.Select(f => f.Leader.Ability.Effect).Distinct().Count() == 4,
            "Each faction has its own leader and its own ability.");

        // Pieces are data: every kind has a definition and exactly one troop card generated from it.
        foreach (var kind in Enum.GetValues<PieceKind>())
        {
            Check(Content.Pieces.ContainsKey(kind), $"Piece {kind} has no definition.");
            var card = Content.Cards.Single(c => c.Piece == kind);
            Check(card is { Kind: CardKind.Troop, Target: TargetKind.Deployment, Effect: EffectKind.Deploy, Text: "" } && card.Name == Content.Pieces[kind].Name,
                $"Piece {kind} needs exactly one troop card named after it.");
        }
        Check(Content.Cards.Count(c => c.Kind == CardKind.Troop) == 11 && Content.Cards.Where(c => c.Kind != CardKind.Troop).All(c => c.Piece is null),
            "Eleven troop cards, one per piece.");

        Check(Content.Supplies.Select(s => s.Id).Distinct().Count() == 8 && Content.Supplies.All(s => Content.Supply(s.Id) == s && s.Price > 0 &&
            s.Power > 0 && s.AmplifyDivisor >= 1 && s.Description.Length > 0), "Eight supplies with a price, a power and a description.");

        // Events are data: every id the run can ask for exists, and every flag a choice sets is one a save accepts.
        string[] story = ["courier", "relay", "aftermath", "broker", "dividend"];
        Check(Events.Pool.Concat(story).All(Events.All.ContainsKey) && Events.All.Count == Events.Pool.Length + story.Length &&
            Events.Pool.Contains("informant"), "Every story and pool event must be defined, and nothing else.");
        var fresh = new RunState(1);
        var seasoned = RunState.Restore(fresh.SnapshotForSave() with { StoryFlags = Events.StoryFlags });
        var flags = new HashSet<string>();
        foreach (var (id, definition) in Events.All)
        foreach (var run in new[] { fresh, seasoned })
        {
            var choices = definition.Choices(run);
            Check(definition.Id == id && definition.Story(run).Length > 0 && choices.Length >= 2 && choices.Select(c => c.Id).Distinct().Count() == choices.Length,
                $"Event '{id}' needs a story and at least two distinct choices.");
            Check(choices.All(c => c.Cost >= 0 && c.Title.Length > 0 && c.Detail.Length > 0 && c.NeedsCard == (c.Result.Upgrade || c.Result.Remove)),
                $"Event '{id}' has an incomplete choice.");
            Check(choices.Any(c => c.Cost == 0 && !c.NeedsCard && !c.Result.NeedsSlot),
                $"Event '{id}' needs one choice that can always be taken, or a broke run with a minimal upgraded deck is stuck.");
            flags.UnionWith(choices.Select(c => c.Result.Flag).OfType<string>());
        }
        Check(flags.SetEquals(Events.StoryFlags), "Story flags set by events and accepted by saves must be the same set.");
        var deal = Events.All["deal"].Choices(fresh);
        Check(deal.All(c => c.Id != "relic") && deal.Single(c => c.Id == "prototype") is { Cost: 40, NeedsCard: true, Result.Upgrade: true },
            "The old relic purchase is now a 40-fund prototype upgrade.");
        foreach (string id in new[] { "shelter", "relay", "sabotage", "heal", "cash", "upgrade", "invest", "steal", "dividend", "risk", "supply", "remove", "both" })
            Check(Events.All.Values.Any(e => e.Choices(seasoned).Any(c => c.Id == id)), $"Event choice '{id}' disappeared.");
    }
}
