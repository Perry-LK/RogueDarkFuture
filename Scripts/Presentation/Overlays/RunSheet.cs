using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>Everything that defines this run besides its deck: leader, doctrines and supplies.</summary>
public partial class RunSheet : Overlay
{
    protected override void Build()
    {
        var run = Run;
        var leader = run.Leader;
        var body = Sheet(run.Faction.Name, $"{leader.Name}, {leader.Title}", 900, 640);
        var list = Ui.VBox(12,
            Ui.Label($"{run.Hp}/{run.MaxHp} HP   {run.Funds} funds   {run.Deck.Count} cards   {run.CompletedActs.Count}/{RunState.MainActCount} districts", UiTheme.Accent),
            Ui.HBox(18,
                Ui.Panel(Ui.VBox(6, Ui.Label("PASSIVE", UiTheme.Tag), Ui.Label(leader.PassiveName, UiTheme.Sub), Ui.Label(leader.PassiveText, UiTheme.Muted, true)), UiTheme.Inset).Expand(),
                Ui.Panel(Ui.VBox(6, Ui.Label($"ABILITY / EVERY {leader.Ability.Cooldown} ROUNDS", UiTheme.Tag), Ui.Label(leader.Ability.Name, UiTheme.Sub),
                    Ui.Label(leader.Ability.Description, UiTheme.Muted, true)), UiTheme.Inset).Expand()),
            Ui.Label($"SUPPLIES  {run.Supplies.Count}/{run.SupplySlots}", UiTheme.Tag));
        if (run.Supplies.Count == 0) list.AddChild(Ui.Label("The belt is empty. Buy supplies at the Night Exchange or win them in red zones.", UiTheme.Muted, true));
        foreach (string id in run.Supplies)
        {
            var supply = Content.Supply(id);
            list.AddChild(Ui.HBox(12, Ui.Icon(Emblems.Of(supply), 30), Ui.Label(supply.Name, UiTheme.Sub).Min(220), Ui.Label(supply.Description, UiTheme.Muted, true)));
        }
        list.AddChild(Ui.Label($"DOCTRINES  {run.Doctrines.Count}", UiTheme.Tag));
        if (run.Doctrines.Count == 0) list.AddChild(Ui.Label("None yet. Each district headquarters you take offers a doctrine.", UiTheme.Muted, true));
        foreach (string id in run.Doctrines)
        {
            var doctrine = Content.Doctrine(id);
            list.AddChild(Ui.VBox(2, Ui.Label(doctrine.Name, UiTheme.Sub), Ui.Label(doctrine.Boon, wrap: true), Ui.Label(doctrine.Cost, UiTheme.Warn, true)));
        }
        body.AddChild(Ui.Scroll(list));
        body.AddChild(Footer(Ui.Button("sheet-deck", "REVIEW DECK", () => Game.Open(new DeckOverlay())).Min(180, 42), CloseButton()));
    }
}
