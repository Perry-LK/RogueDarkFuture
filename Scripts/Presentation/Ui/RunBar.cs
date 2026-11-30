using Godot;

namespace FutureDark.Presentation;

/// <summary>The strip shared by every in-run screen: who you are, where you are, and what you carry.</summary>
public static class RunBar
{
    public static Control Build(Game game, string context)
    {
        var run = game.Run!;
        // Inside a district the bar also says what kind of place it is in this run.
        if (run.Screen is not (Rules.RunScreen.City or Rules.RunScreen.Doctrine or Rules.RunScreen.Complete or Rules.RunScreen.Defeat)) context = $"{run.Zone.Name} / {context}";
        var row = Ui.HBox(22,
            Ui.Icon(Emblems.Of(run.Faction.Id), 44, Palette.Faction(run.Faction.Id).Lightened(.25f)),
            Ui.VBox(0, Ui.Label(run.ActName, UiTheme.Sub), Ui.Label($"{run.Leader.Name} / {context}".ToUpperInvariant(), UiTheme.Tag)),
            Ui.Spacer(),
            Readout(Emblem.Health, $"{run.Hp}/{run.MaxHp}", "Organisation HP. Persists between operations; at zero the run ends."),
            Readout(Emblem.Funds, run.Funds.ToString(), "Funds. Spent at the Night Exchange."));
        if (run.Act != Rules.RunState.FinaleAct && run.Screen is not Rules.RunScreen.City and not Rules.RunScreen.Doctrine)
            row.AddChild(Readout(Emblem.Recon, $"{run.Alert}/{run.AlertCap}", AlertText(run), run.AlertTier >= 2 ? Palette.Warning : null));
        row.AddChild(Ui.Spacer());
        row.AddChild(Ui.IconButton("bar-deck", Emblem.Deck, "Review your deck", () => game.Open(new DeckOverlay()), run.Deck.Count.ToString()));
        row.AddChild(Ui.IconButton("bar-sheet", Emblem.Relic, "Run sheet: leader, doctrines and supplies", () => game.Open(new RunSheet()), run.Doctrines.Count.ToString()));
        row.AddChild(Ui.IconButton("bar-guide", Emblem.Guide, "Field guide (H)", () => game.Open(new GuideOverlay())));
        row.AddChild(Ui.IconButton("bar-menu", Emblem.Menu, "Pause (Esc)", () => game.Open(new PauseMenu())));
        return Ui.VBox(10, row, Ui.Rule());
    }

    public static string AlertText(Rules.RunState run) => "District alert. " + run.AlertTier switch
    {
        0 => "Quiet: garrisons are at normal strength.",
        1 => "Watchful: every enemy has +2 HP.",
        2 => "Hunted: every enemy has +4 HP and an extra patrol joins each fight.",
        _ => "Lockdown: only the headquarters remains, and its commander is reinforced."
    } + $" Lockdown at {run.AlertCap}.";

    public static Control Readout(Emblem emblem, string value, string tooltip, Color? tint = null)
    {
        var label = Ui.Label(value, UiTheme.Value);
        if (tint.HasValue) label.AddThemeColorOverride("font_color", tint.Value);
        var row = Ui.HBox(8, Ui.Icon(emblem, 30, tint), label);
        row.TooltipText = tooltip;
        row.MouseFilter = Control.MouseFilterEnum.Stop;
        return row;
    }
}
