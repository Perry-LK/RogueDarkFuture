using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>Between districts: choose the next front on the city map.</summary>
public partial class CityScreen : Screen
{
    protected override void Build()
    {
        var run = Run;
        var page = Page(12);
        page.AddChild(RunBar.Build(Game, "City overview"));
        page.AddChild(Ui.Label($"{run.Faction.Name}: a city, taken block by block.", UiTheme.Heading));
        var map = CityMapView.Create(run, Enter);
        page.AddChild(map.Expand(true, true));
        page.AddChild(Ui.Rule());

        int next = Enumerable.Range(1, RunState.MainActCount).FirstOrDefault(map.IsOpen);
        string status = run.CentreUnlocked
            ? run.CompletedActs.Count == RunState.MainActCount ? "Every district is yours. Central Command is the final target."
                : "Central Command is exposed. Strike now, or take the last district to unite the city: +8 max HP, +1 opening AP and two doctrines."
            : "Take four districts to expose Central Command. The fifth is optional.";
        var footer = Ui.HBox(12, Ui.VBox(2,
            Ui.Label($"{run.CompletedActs.Count}/{RunState.MainActCount} districts liberated", UiTheme.Sub),
            Ui.Label(status, UiTheme.Muted)).Expand());
        if (run.CentreUnlocked)
            footer.AddChild(Ui.Button("district-6", "ASSAULT CENTRAL COMMAND  >", () => Enter(RunState.FinaleAct), next == 0 ? UiTheme.Primary : UiTheme.Danger).Min(300, 46));
        if (next > 0)
            footer.AddChild(Ui.Button("district-" + next, $"ENTER {RunState.ActTitle(next)[4..].ToUpperInvariant()}  >", () => Enter(next), UiTheme.Primary).Min(300, 46));
        page.AddChild(footer);
    }

    private void Enter(int act) => Game.Do(Run.StartAct(act));
}
