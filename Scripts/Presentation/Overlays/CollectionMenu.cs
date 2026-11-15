using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>Everything XP has unlocked, per faction, with locked cards shown dimmed beside their unlock tier.</summary>
public partial class CollectionMenu : Overlay
{
    private int _tab;

    protected override void Build()
    {
        var profile = Game.Profile;
        int tier = profile.Tier;
        string next = tier < Unlocks.MaxTier ? $"Next pack: {Unlocks.Names[tier + 1]} at {Unlocks.Thresholds[tier + 1]} XP." : "Every pack is open.";
        var body = Sheet("Collection", "What the city has taught you.", 1180, 760);
        body.AddChild(Ui.Label($"{profile.Experience} XP  /  {Unlocks.Names[tier]}.  {next}  Unlocks add options to future runs, never raw power.", UiTheme.Accent, true));
        string[] tabs = ["SHARED", .. Content.Factions.Select(f => f.Name.ToUpperInvariant())];
        body.AddChild(Ui.Tabs("collection-tab", tabs, _tab, tab => { _tab = tab; Refresh(); }));

        FactionId? faction = _tab == 0 ? null : Content.Factions[_tab - 1].Id;
        var list = Ui.VBox(14);
        var grid = Ui.Grid(5, 12);
        foreach (var card in Content.Cards.Where(c => c.Faction == faction).OrderBy(c => c.Tier).ThenBy(c => c.Kind).ThenBy(c => c.Name))
        {
            bool open = card.Tier <= tier;
            var view = CardView.Create("collection-" + card.Id, new Card(0, card));
            view.Modulate = new Color(1, 1, 1, open ? 1 : .32f);
            grid.AddChild(Ui.VBox(4, view, Ui.Label(open ? Unlocks.Names[card.Tier].ToUpperInvariant() : $"LOCKED / {Unlocks.Thresholds[card.Tier]} XP", UiTheme.Tag)));
        }
        list.AddChild(grid);
        list.AddChild(Ui.Rule());
        list.AddChild(Ui.Label("DOCTRINES", UiTheme.Tag));
        foreach (var doctrine in Content.Doctrines.Where(d => d.Faction == faction).OrderBy(d => d.Tier))
        {
            bool open = doctrine.Tier <= tier;
            var row = Ui.VBox(2,
                Ui.Label(doctrine.Name + (open ? "" : $"   (locked / {Unlocks.Thresholds[doctrine.Tier]} XP)"), UiTheme.Sub),
                Ui.Label(doctrine.Boon, wrap: true), Ui.Label(doctrine.Cost, UiTheme.Warn, true));
            row.Modulate = new Color(1, 1, 1, open ? 1 : .4f);
            list.AddChild(row);
        }
        body.AddChild(Ui.Scroll(list));
        body.AddChild(Footer(CloseButton("BACK")));
    }
}
