using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>The run deck, or during a fight any of its encounter zones.</summary>
public partial class DeckOverlay : Overlay
{
    private static readonly (string Tab, Zone? Zone, string Note)[] Zones =
    [
        ("RUN DECK", null, "Every card in this run. Upgrades persist; defeated troops return next fight."),
        ("DRAW", Zone.Draw, "Sorted by name. Draw order is not revealed."),
        ("DISCARD", Zone.Discard, "Shuffled back when the draw pile runs out."),
        ("LOST", Zone.Unavailable, "Defeated troops. Unavailable until the next fight."),
        ("EXHAUSTED", Zone.Exhausted, "Used once this encounter. Returns next fight.")
    ];

    private int _tab;

    public static DeckOverlay Create(Zone zone) => new() { _tab = Array.FindIndex(Zones, z => z.Zone == zone) };

    protected override void Build()
    {
        var battle = Run.Battle;
        if (battle is null) _tab = 0;
        IEnumerable<Card> cards = Zones[_tab].Zone == Zone.Unavailable && battle is not null ? battle.Fallen :
            Zones[_tab].Zone is { } zone && battle is not null
            ? battle.Zones.Where(pair => pair.Value == zone).Select(pair => battle.GetCard(pair.Key))
            : Run.Deck;
        var ordered = cards.OrderBy(c => c.Definition.Kind).ThenBy(c => c.Definition.Name).ThenBy(c => c.Id).ToArray();

        var body = Sheet("Archive", $"{ordered.Length} cards", 1180, 760);
        if (battle is not null)
            body.AddChild(Ui.Tabs("deck-tab", Zones.Select(z => z.Tab).ToArray(), _tab, tab => { _tab = tab; Refresh(); }));
        body.AddChild(Ui.Label(Zones[_tab].Note, UiTheme.Muted));
        var grid = Ui.Grid(5, 12);
        foreach (var card in ordered) grid.AddChild(CardView.Create("deck-card-" + card.Id, card));
        body.AddChild(ordered.Length == 0 ? Ui.Label("No cards in this zone.", UiTheme.Muted).Expand(false, true) : Ui.Scroll(grid));
        body.AddChild(Footer(CloseButton()));
    }
}
