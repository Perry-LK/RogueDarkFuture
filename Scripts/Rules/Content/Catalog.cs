namespace FutureDark.Rules;

/// <summary>
/// The content registry. Shared content lives in this folder; each faction owns one file under Factions.
/// Adding a card, doctrine, supply or faction means adding data there; <see cref="Validate"/> lints it.
/// </summary>
public static partial class Content
{
    public static readonly IReadOnlyDictionary<PieceKind, PieceDef> Pieces = new Dictionary<PieceKind, PieceDef>
    {
        [PieceKind.Runner] = new("Runner", 11, 3, MoveRule.Step, AttackPattern.Cross),
        [PieceKind.Marksman] = new("Marksman", 8, 4, MoveRule.Step, AttackPattern.Forward, 4, Ranged: true),
        [PieceKind.Breacher] = new("Breacher", 14, 4, MoveRule.Knight, AttackPattern.Adjacent, Leap: true),
        [PieceKind.Sapper] = new("Sapper", 10, 3, MoveRule.Diagonal, AttackPattern.Cross, 2, Ranged: true),
        [PieceKind.Medic] = new("Field Medic", 10, 2, MoveRule.King, AttackPattern.Cross, Aura: Aura.Heal),
        [PieceKind.Sentinel] = new("Sentinel", 17, 2, MoveRule.Step, AttackPattern.Adjacent, Aura: Aura.Guard),
        [PieceKind.Trooper] = new("Trooper", 13, 3, MoveRule.Step, AttackPattern.Forward, 2, Ranged: true),
        [PieceKind.Drone] = new("Strike Drone", 6, 2, MoveRule.King, AttackPattern.Cross, Leap: true, HitCorrosion: 1),
        [PieceKind.Operator] = new("Operator", 9, 2, MoveRule.Step, AttackPattern.Cross, 2, Ranged: true, Aura: Aura.Corrode),
        [PieceKind.Bruiser] = new("Bruiser", 15, 5, MoveRule.Step, AttackPattern.Cross),
        [PieceKind.Fixer] = new("Fixer", 9, 2, MoveRule.King, AttackPattern.Cross, Aura: Aura.Supply)
    };

    public static readonly IReadOnlyList<FactionDef> Factions;
    public static readonly CardDef[] Cards;
    public static readonly DoctrineDef[] Doctrines;
    private static readonly Dictionary<string, CardDef> CardIndex;
    private static readonly Dictionary<string, DoctrineDef> DoctrineIndex;
    private static readonly Dictionary<string, SupplyDef> SupplyIndex;

    static Content()
    {
        Factions = [Resistance(), Security(), Collective(), Syndicate()];
        Cards = SharedCards().Concat(Factions.SelectMany(f => f.Cards.Select(card => card with { Faction = f.Id }))).ToArray();
        Doctrines = SharedDoctrines().Concat(Factions.SelectMany(f => f.Doctrines.Select(d => d with { Faction = f.Id }))).ToArray();
        CardIndex = Cards.ToDictionary(card => card.Id);
        DoctrineIndex = Doctrines.ToDictionary(doctrine => doctrine.Id);
        SupplyIndex = Supplies.ToDictionary(supply => supply.Id);
    }

    public static FactionDef Faction(FactionId id) => Factions.Single(f => f.Id == id);
    public static CardDef Card(string id) => CardIndex.TryGetValue(id, out var card) ? card : throw new KeyNotFoundException($"Unknown card '{id}'.");
    public static bool HasCard(string id) => CardIndex.ContainsKey(id);
    public static DoctrineDef Doctrine(string id) => DoctrineIndex.TryGetValue(id, out var doctrine) ? doctrine : throw new KeyNotFoundException($"Unknown doctrine '{id}'.");
    public static bool HasDoctrine(string id) => DoctrineIndex.ContainsKey(id);
    public static SupplyDef Supply(string id) => SupplyIndex.TryGetValue(id, out var supply) ? supply : throw new KeyNotFoundException($"Unknown supply '{id}'.");
    public static bool HasSupply(string id) => SupplyIndex.ContainsKey(id);

    public static List<Card> StartingDeck(FactionId faction = FactionId.Resistance)
        => Faction(faction).StarterDeck.Select((id, index) => new Card(index + 1, Card(id))).ToList();

    /// <summary>Shorthand for a troop card; its rules text is generated from the piece definition.</summary>
    private static CardDef TroopCard(string id, PieceKind piece, int cost, string synergy, int tier = 0)
        => new(id, Pieces[piece].Name, CardKind.Troop, cost, TargetKind.Deployment, EffectKind.Deploy, "", synergy, Piece: piece, Tier: tier);

    public static string RulesText(Card card)
    {
        var def = card.Definition;
        if (def.Piece is { } kind)
        {
            var piece = Pieces[kind];
            return $"Deploy {piece.Hp + (card.Upgraded ? 2 : 0)} HP / {piece.Damage + (card.Upgraded ? 1 : 0)} ATK.\n" +
                $"Move: {piece.MoveText}. Attack: {piece.AttackText}." + (piece.TraitText.Length > 0 ? "\n" + piece.TraitText : "") +
                $"\nDefault action: {piece.ActionName}. Starts in reserve; contributes " + (card.Upgraded ? "a Forward Deploy order." : "a generic Deploy order.");
        }
        return def.Text.Replace("{p}", card.Power.ToString()) + (def.Exhaust ? "\nExhaust for this encounter." : "");
    }

    /// <summary>The short summary printed on a card face; full rules stay in the inspector.</summary>
    public static string FaceText(Card card)
    {
        if (card.Definition.Piece is { } kind)
        {
            var piece = Pieces[kind];
            return $"{piece.Hp + (card.Upgraded ? 2 : 0)} HP / {piece.Damage + (card.Upgraded ? 1 : 0)} ATK\n{piece.AttackText.Replace(" (toward row 1)", "")}";
        }
        string text = RulesText(card);
        int end = text.IndexOfAny(['.', '\n']);
        return end < 0 ? text : text[..end];
    }

    /// <summary>Content lint used by the rule tests. Returns one message per problem.</summary>
    public static IEnumerable<string> Validate()
    {
        foreach (var group in Cards.GroupBy(c => c.Id).Where(g => g.Count() > 1)) yield return $"Duplicate card id '{group.Key}'.";
        foreach (var group in Doctrines.GroupBy(d => d.Id).Where(g => g.Count() > 1)) yield return $"Duplicate doctrine id '{group.Key}'.";
        foreach (var card in Cards)
        {
            if (card.Tier is < 0 or > Unlocks.MaxTier) yield return $"Card '{card.Id}' has an invalid unlock tier.";
            if ((card.Effect == EffectKind.Deploy) != card.Piece.HasValue) yield return $"Card '{card.Id}' must pair Deploy with a piece.";
            if (card.Piece is null && card.Text.Contains("{p}") != card.Power > 0) yield return $"Card '{card.Id}' must use {{p}} exactly when it has Power.";
            if (card.Cost is < 0 or > 3) yield return $"Card '{card.Id}' has an unusual cost.";
        }
        foreach (var doctrine in Doctrines)
        {
            if (!doctrine.Mods.Any(m => m.Amount > 0) || !doctrine.Mods.Any(m => m.Amount < 0))
                yield return $"Doctrine '{doctrine.Id}' needs both a boon and a cost.";
            if (doctrine.Tier is < 0 or > Unlocks.MaxTier) yield return $"Doctrine '{doctrine.Id}' has an invalid unlock tier.";
        }
        foreach (var faction in Factions)
        {
            if (faction.StarterDeck.Length != 10) yield return $"{faction.Name} starter must contain ten cards.";
            foreach (string id in faction.StarterDeck)
            {
                if (!HasCard(id)) { yield return $"{faction.Name} starter references unknown card '{id}'."; continue; }
                var card = Card(id);
                if (card.Tier != 0 || (card.Faction is { } owner && owner != faction.Id))
                    yield return $"{faction.Name} starter card '{id}' must be tier 0 and shared or its own.";
            }
            if (!faction.StarterDeck.Any(id => HasCard(id) && Card(id).Kind == CardKind.Troop))
                yield return $"{faction.Name} starter needs a troop.";
            foreach (string id in faction.StarterSupplies.Where(id => !HasSupply(id)))
                yield return $"{faction.Name} starts with unknown supply '{id}'.";
            if (faction.Doctrines.Length < 3) yield return $"{faction.Name} needs at least three doctrines.";
        }
    }
}
