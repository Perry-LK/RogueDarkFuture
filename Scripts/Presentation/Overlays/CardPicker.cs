using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>Pick one card from a list: upgrades, removals and refits all use this.</summary>
public partial class CardPicker : Overlay
{
    private string _title = "", _hint = "";
    private Func<IEnumerable<Card>> _cards = () => [];
    private bool _previewUpgrade;
    private Action<int> _chosen = _ => { };

    public static CardPicker Create(string title, string hint, Func<IEnumerable<Card>> cards, bool previewUpgrade, Action<int> chosen)
        => new() { _title = title, _hint = hint, _cards = cards, _previewUpgrade = previewUpgrade, _chosen = chosen };

    protected override void Build()
    {
        var body = Sheet("Choose a card", _title, 1180, 760);
        body.AddChild(Ui.Label(_hint, UiTheme.Muted, true));
        var grid = Ui.Grid(5, 12);
        foreach (var card in _cards().OrderBy(c => c.Definition.Kind).ThenBy(c => c.Definition.Name).ThenBy(c => c.Id))
        {
            int id = card.Id;
            grid.AddChild(CardView.Create("pick-" + id, _previewUpgrade ? card with { Upgraded = true } : card, () => { Game.CloseOverlay(); _chosen(id); }));
        }
        body.AddChild(grid.GetChildCount() == 0 ? Ui.Label("No eligible cards.", UiTheme.Muted).Expand(false, true) : Ui.Scroll(grid));
        body.AddChild(Footer(Ui.Button("overlay-close", "CANCEL", Game.CloseOverlay).Min(180, 42)));
    }
}
