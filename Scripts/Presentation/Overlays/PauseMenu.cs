namespace FutureDark.Presentation;

public partial class PauseMenu : Overlay
{
    protected override void Build()
    {
        var body = Sheet("Paused", "Signal held.", 480);
        body.AddChild(Ui.Label("Progress is checkpointed when you enter an operation. Resuming a saved run restarts that encounter.", UiTheme.Muted, true));
        body.AddChild(Ui.Button("pause-resume", "RESUME", Game.CloseOverlay, UiTheme.Primary).Min(0, 46));
        body.AddChild(Ui.Button("pause-options", "OPTIONS", () => Game.Open(new OptionsMenu())).Min(0, 42));
        body.AddChild(Ui.Button("pause-guide", "FIELD GUIDE", () => Game.Open(new GuideOverlay())).Min(0, 42));
        body.AddChild(Ui.Button("pause-menu", "SAVE & MAIN MENU", () => Game.SaveAndExit(false)).Min(0, 42));
        body.AddChild(Ui.Button("pause-quit", "SAVE & QUIT", () => Game.SaveAndExit(true)).Min(0, 42));
    }
}
