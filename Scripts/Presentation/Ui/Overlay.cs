using Godot;

namespace FutureDark.Presentation;

/// <summary>A modal panel over a dimmed screen. Escape closes it unless <see cref="Screen.Cancel"/> is overridden.</summary>
public abstract partial class Overlay : Screen
{
    public override bool Cancel()
    {
        Game.CloseOverlay();
        return true;
    }

    /// <summary>Dim backdrop plus a centred sheet with a tag line, title, body and a footer row of buttons.</summary>
    protected VBoxContainer Sheet(string tag, string title, float width, float height = 0)
    {
        var dim = new ColorRect { Color = new Color(0, 0, 0, .86f), MouseFilter = MouseFilterEnum.Stop };
        AddChild(dim.FullRect());
        var body = Ui.VBox(14);
        body.AddChild(Ui.Label(tag.ToUpperInvariant(), UiTheme.Tag));
        body.AddChild(Ui.Label(title, UiTheme.Heading));
        body.AddChild(Ui.Rule());
        var sheet = Ui.Panel(body, UiTheme.Sheet).Min(width, height);
        AddChild(Ui.Centre(sheet).FullRect());
        return body;
    }

    protected Control Footer(params Control[] buttons)
    {
        var row = Ui.HBox(10);
        row.AddChild(Ui.Spacer());
        foreach (var button in buttons) row.AddChild(button);
        return row;
    }

    protected Button CloseButton(string text = "CLOSE") => Ui.Button("overlay-close", text, Game.CloseOverlay, UiTheme.Primary).Min(180, 42);
}
