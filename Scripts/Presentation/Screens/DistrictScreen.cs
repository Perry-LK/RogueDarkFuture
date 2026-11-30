using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>Pick the next operation on the district board and watch the alert level.</summary>
public partial class DistrictScreen : Screen
{
    private string? _selected;

    protected override void Build()
    {
        var run = Run;
        var district = run.District;
        if (district.Find(_selected) is not { } site || run.Completed.Contains(site.Id))
        {
            site = district.Sites.FirstOrDefault(run.IsAvailable) ?? district.Headquarters;
            _selected = site.Id;
        }
        bool done = run.Completed.Contains(site.Id), open = run.IsAvailable(site);

        var page = Page(12);
        page.AddChild(RunBar.Build(Game, "Operations board"));
        var map = DistrictMapView.Create(run, () => _selected, Select, id => { Select(id); Begin(); });

        string state = done ? "Secured." : open ? run.Lockdown ? "Open: the lockdown leaves nothing else to do." : "Open: next to territory you hold." :
            run.Lockdown ? "Closed by the lockdown." : site.IsBoss ? "Out of reach: secure a block beside the headquarters first." : "Out of reach: secure an adjacent block first.";
        var zone = run.Zone;
        var side = Ui.VBox(10,
            Ui.Label($"TIER {zone.Tier} / {zone.Name}".ToUpperInvariant(), UiTheme.Tag),
            Ui.Label(zone.Tagline, wrap: true),
            Ui.Label(zone.Terrain, UiTheme.Muted, true),
            Ui.Rule(),
            Ui.Label("DISTRICT ALERT", UiTheme.Tag),
            AlertMeter.Create(run),
            Ui.Label(RunBar.AlertText(run), run.AlertTier >= 2 ? UiTheme.Warn : UiTheme.Muted, true),
            Ui.Rule(),
            Ui.HBox(12, Ui.Icon(Emblems.Of(site.Kind), 46), Ui.VBox(0, Ui.Label(DistrictMapView.Kind(site.Kind), UiTheme.Tag), Ui.Label(site.Name, UiTheme.Sub, true)).Expand()),
            Ui.Label(site.Brief, wrap: true),
            Ui.Label(Advice(site.Kind), UiTheme.Muted, true),
            Ui.Label(state, open ? UiTheme.Accent : UiTheme.Muted, true),
            Ui.Spacer(),
            Ui.Label($"{run.Completed.Count}/{district.Sites.Count} operations run", UiTheme.Tag),
            Ui.Button("site-begin", site.IsBoss ? "ASSAULT HEADQUARTERS  >" : "BEGIN OPERATION  >", Begin, UiTheme.Primary, open).Min(0, 48));

        page.AddChild(Ui.HBox(20, map.Expand(true, true), Ui.Panel(side).Min(390)).Expand(false, true));
        page.AddChild(Ui.Label(run.Lockdown ? "LOCKDOWN. Every remaining operation is closed. Only the headquarters can be reached."
            : "Click a block to inspect it, click again to begin. Operations open beside secured territory; more operations mean more alert.",
            run.Lockdown ? UiTheme.Warn : UiTheme.Muted));
    }

    private static string Advice(SiteKind kind) => kind switch
    {
        SiteKind.RedZone => "Mutually supporting specialists. Breaking their setup is safer than trading damage.",
        SiteKind.Skirmish => "Plans commit at round start. Intel shows exact values and destinations. Your pieces fire by themselves when you end the turn.",
        SiteKind.Headquarters => "Bring supplies. Taking this command post liberates the district and offers a doctrine.",
        SiteKind.Exchange => "Stock is fixed for this visit and does not refresh on reload.",
        SiteKind.Sabotage => "A normal fight with a different payoff: the district sees less afterwards.",
        _ => "Read every option before committing. Nothing happens until you choose."
    };

    private void Select(string id)
    {
        _selected = id;
        Refresh();
    }

    private void Begin()
    {
        if (_selected is not null) Game.Do(Run.Enter(_selected));
    }

    public override bool OnKey(InputEventKey key)
    {
        (int dx, int dy) = key.Keycode switch
        {
            Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => (0, 0)
        };
        if (dx == 0 && dy == 0) return false;
        var district = Run.District;
        var from = district.Find(_selected) ?? district.Sites[0];
        // Step to the nearest block in the pressed direction, preferring the same row or column.
        var next = district.Sites.Where(s => !Run.Completed.Contains(s.Id))
            .Where(s => dx != 0 ? Math.Sign(s.Column - from.Column) == dx : Math.Sign(s.Row - from.Row) == dy)
            .OrderBy(s => dx != 0 ? Math.Abs(s.Column - from.Column) * 3 + Math.Abs(s.Row - from.Row) : Math.Abs(s.Row - from.Row) * 3 + Math.Abs(s.Column - from.Column))
            .FirstOrDefault();
        if (next is not null) Select(next.Id);
        return true;
    }
}
