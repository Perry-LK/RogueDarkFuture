using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>Victory or defeat: the run's record and the XP it earned.</summary>
public partial class EndScreen : Screen
{
    protected override void Build()
    {
        var run = Run;
        bool victory = run.Screen == RunScreen.Complete;
        var profile = Game.Profile;

        Control Figure(string value, string caption) => Ui.VBox(0, Ui.Label(value, UiTheme.Title), Ui.Label(caption, UiTheme.Tag)).Min(150);
        var headline = Ui.Label(victory ? "THE SILENCE\nBREAKS." : "NO SIGNAL.", UiTheme.Title);
        headline.AddThemeFontSizeOverride("font_size", Palette.Size(72));

        var left = Ui.VBox(12,
            Ui.Label(victory ? "CENTRAL COMMAND / CITY TAKEN" : "TRANSMISSION ENDED / ORGANISATION LOST", UiTheme.Tag),
            Ui.Spacer(),
            headline,
            Ui.Label(victory ? $"{Zones.Nemesis(run.Faction.Id).Boss.Name} is down. For one night the city belongs to {run.Faction.Name}."
                : "The city folds back into its routine. Your combinations were not enough. This time.", UiTheme.Muted, true),
            Ui.Rule(),
            Ui.HBox(24, Figure($"{run.Victories:00}", "OPERATIONS WON"), Figure($"{run.CompletedActs.Count}/{RunState.MainActCount}", "DISTRICTS"),
                Figure($"{run.TotalCombos:00}", "COMBO HITS"), Figure($"{run.Doctrines.Count}", "DOCTRINES")),
            Ui.Label($"+{Game.EarnedXp} XP   /   {Unlocks.Names[profile.Tier]}   /   {profile.Experience} XP total", UiTheme.Accent),
            Ui.Spacer(0, 8),
            Ui.HBox(12,
                Ui.Button("end-new", "NEW RUN  >", Game.ShowLeaderSelect, UiTheme.Primary).Min(240, 48),
                Ui.Button("end-collection", "COLLECTION", () => Game.Open(new CollectionMenu())).Min(180, 48),
                Ui.Button("end-menu", "MAIN MENU", Game.ShowTitle).Min(180, 48)),
            Ui.Spacer()).Min(680);

        AddChild(Ui.Margin(Ui.HBox(56, left, Ui.Margin(new SkylineView().Expand(true, true), 0, 90).Expand(true, true)), 64, 48).FullRect());
    }
}
