using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

public partial class TitleScreen : Screen
{
    protected override void Build()
    {
        var saves = Game.ListSaves();
        bool resumable = saves.Any(entry => entry.Snapshot is not null);

        var future = Ui.Label("FUTURE", UiTheme.Title);
        var dark = Ui.Label("DARK", UiTheme.Title);
        foreach (var word in new[] { future, dark })
        {
            word.AddThemeFontSizeOverride("font_size", Palette.Size(108));
            word.AddThemeConstantOverride("line_spacing", -18);
        }

        var menu = Ui.VBox(10);
        if (resumable) menu.AddChild(Ui.Button("title-continue", "CONTINUE  >", Game.ContinueLatest, UiTheme.Primary).Min(0, 48));
        menu.AddChild(Ui.Button("title-new", "NEW RUN  >", Game.ShowLeaderSelect, resumable ? "" : UiTheme.Primary).Min(0, 48));
        menu.AddChild(Ui.Button("title-slots", $"RUN SLOTS  {saves.Count}/{RunSaveStore.Slots}", () => Game.Open(new SavesMenu())).Min(0, 40));
        menu.AddChild(Ui.HBox(10,
            Ui.Button("title-collection", "COLLECTION", () => Game.Open(new CollectionMenu())).Expand().Min(0, 40),
            Ui.Button("title-options", "OPTIONS", () => Game.Open(new OptionsMenu())).Expand().Min(0, 40)));
        menu.AddChild(Ui.HBox(10,
            Ui.Button("title-guide", "FIELD GUIDE", () => Game.Open(new GuideOverlay())).Expand().Min(0, 40),
            Ui.Button("title-quit", "QUIT", () => Game.SaveAndExit(true), UiTheme.Quiet).Expand().Min(0, 40)));

        var left = Ui.VBox(6,
            Ui.Label("A TACTICAL DECKBUILDING ROGUELIKE", UiTheme.Tag),
            Ui.Rule(),
            Ui.Spacer(),
            future, dark,
            Ui.Spacer(0, 14),
            Ui.Label("Four factions want the city.\nOnly one of them is yours.", UiTheme.Heading),
            Ui.Label("Build connections. Break the pattern.", UiTheme.Muted),
            Ui.Spacer(0, 10),
            Ui.Label($"{Unlocks.Names[Game.Profile.Tier]}  /  {Game.Profile.Experience} XP", UiTheme.Accent),
            Ui.Spacer(0, 6),
            menu,
            Ui.Spacer(0, 8),
            Ui.Label("THE SYSTEM SEES PIECES. YOU SEE CONNECTIONS.", UiTheme.Tag)).Min(430);

        var row = Ui.HBox(64, left, Ui.Margin(new SkylineView().Expand(true, true), 0, 70).Expand(true, true));
        AddChild(Ui.Margin(row, 64, 48).FullRect());
    }
}
