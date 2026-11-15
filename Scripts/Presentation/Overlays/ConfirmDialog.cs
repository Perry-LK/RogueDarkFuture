using Godot;

namespace FutureDark.Presentation;

/// <summary>A yes/no question in front of a destructive action.</summary>
public partial class ConfirmDialog : Overlay
{
    private string _title = "", _message = "", _confirm = "";
    private Action _action = () => { };

    public static ConfirmDialog Create(string title, string message, string confirm, Action action)
        => new() { _title = title, _message = message, _confirm = confirm, _action = action };

    protected override void Build()
    {
        var body = Sheet("Confirm", _title, 560);
        body.AddChild(Ui.Label(_message, UiTheme.Muted, true));
        body.AddChild(Footer(
            Ui.Button("confirm-no", "KEEP", Game.CloseOverlay).Min(160, 42),
            Ui.Button("confirm-yes", _confirm, () => { Game.CloseOverlay(); _action(); }, UiTheme.Danger).Min(220, 42)));
    }
}
