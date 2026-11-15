using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>Character select: four leaders on the left, the chosen leader's full dossier on the right.</summary>
public partial class LeaderSelectScreen : Screen
{
    private int _selected;

    protected override void Build()
    {
        var page = Page(14);
        page.AddChild(Ui.Label("NEW RUN / CHOOSE WHO TAKES THE CITY", UiTheme.Tag));
        page.AddChild(Ui.Label("Select a leader", UiTheme.Title));
        page.AddChild(Ui.Rule());

        var roster = Ui.VBox(10);
        for (int i = 0; i < Content.Factions.Count; i++)
        {
            int index = i;
            var faction = Content.Factions[i];
            var record = Game.Profile.Record(faction.Id);
            var face = Ui.HBox(16,
                Ui.Icon(Emblems.Of(faction.Id), 64, Palette.Faction(faction.Id).Lightened(.3f)),
                Ui.VBox(2,
                    Ui.Label(faction.Leader.Name, UiTheme.Sub),
                    Ui.Label($"{faction.Leader.Title} / {faction.Name}".ToUpperInvariant(), UiTheme.Tag),
                    Ui.Label(record.Runs == 0 ? "No runs yet" : $"{record.Runs} runs  /  {record.Victories} victories  /  best {record.BestDistricts} districts", UiTheme.Muted)));
            roster.AddChild(Ui.Tile("leader-" + faction.Id, face, () => { _selected = index; Refresh(); }, i == _selected, 430, 104));
        }

        var chosen = Content.Factions[_selected];
        var leader = chosen.Leader;
        Color colour = Palette.Faction(chosen.Id).Lightened(.3f);
        var deck = chosen.StarterDeck.GroupBy(id => id).Select(g => (g.Count() > 1 ? $"{g.Count()}x " : "") + Content.Card(g.Key).Name);
        var supplies = chosen.StarterSupplies.Select(id => Content.Supply(id).Name);
        var troops = chosen.Cards.Where(c => c.Piece.HasValue).Select(c => Content.Pieces[c.Piece!.Value]).Select(p => $"{p.Name} {p.Hp} HP / {p.Damage} ATK");
        var factionName = Ui.Label(chosen.Name.ToUpperInvariant(), UiTheme.Tag);
        factionName.AddThemeColorOverride("font_color", colour);
        var dossier = Ui.VBox(12,
            Ui.HBox(20, Ui.Icon(Emblems.Of(chosen.Id), 96, colour),
                Ui.VBox(2, factionName, Ui.Label($"{leader.Name}, {leader.Title}", UiTheme.Heading), Ui.Label(chosen.Tagline, UiTheme.Muted, true)).Expand()),
            Ui.Label(leader.Bio, wrap: true),
            Ui.Rule(),
            Ui.Label("HOW THEY FIGHT", UiTheme.Tag),
            Ui.Label(chosen.Playstyle, UiTheme.Muted, true),
            Ui.HBox(18,
                Ui.Panel(Ui.VBox(6, Ui.Label("PASSIVE", UiTheme.Tag), Ui.Label(leader.PassiveName, UiTheme.Sub), Ui.Label(leader.PassiveText, UiTheme.Muted, true)), UiTheme.Inset).Expand(true, true),
                Ui.Panel(Ui.VBox(6, Ui.Label($"ABILITY / EVERY {leader.Ability.Cooldown} ROUNDS", UiTheme.Tag), Ui.Label(leader.Ability.Name, UiTheme.Sub),
                    Ui.Label(leader.Ability.Description, UiTheme.Muted, true)), UiTheme.Inset).Expand(true, true)),
            Ui.Label("STARTING DECK", UiTheme.Tag),
            Ui.Label(string.Join("  /  ", deck), wrap: true),
            Ui.Label("STARTING SUPPLIES", UiTheme.Tag),
            Ui.Label(string.Join("  /  ", supplies) + $"   ({RunState.BaseFunds + new StatSheet(leader.Passive)[Stat.StartFunds]} funds)", wrap: true),
            Ui.Rule(),
            Ui.Label($"FACTION TROOPS  /  {chosen.Cards.Length} FACTION CARDS IN TOTAL", UiTheme.Tag),
            Ui.Label(string.Join("  /  ", troops), UiTheme.Muted, true),
            Ui.Label("FACTION DOCTRINES", UiTheme.Tag),
            Ui.Label(string.Join("  /  ", chosen.Doctrines.Select(d => d.Name)), UiTheme.Muted, true));

        page.AddChild(Ui.HBox(28, roster, Ui.Panel(dossier).Expand(true, true)).Expand(false, true));
        page.AddChild(Ui.HBox(12,
            Ui.Button("leader-back", "<  BACK", Game.ShowTitle).Min(180, 46),
            Ui.Label("Every leader is available from the start. XP unlocks more cards and doctrines for all of them.", UiTheme.Muted).Expand(),
            Ui.Button("leader-begin", $"BEGIN AS {leader.Name.ToUpperInvariant()}  >", () => Game.BeginRun(chosen.Id), UiTheme.Primary).Min(360, 46)));
    }

    public override bool Cancel()
    {
        Game.ShowTitle();
        return true;
    }
}
