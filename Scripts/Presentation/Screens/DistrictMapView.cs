using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>A district's operations board: blocks on a 5x3 street grid, coloured in as they are secured.</summary>
public partial class DistrictMapView : Control
{
    private RunState _run = null!;
    private Func<string?> _selected = () => null;
    private Action<string> _select = _ => { }, _activate = _ => { };
    private string? _hover;

    public static DistrictMapView Create(RunState run, Func<string?> selected, Action<string> select, Action<string> activate)
    {
        var view = new DistrictMapView { Name = "district-map", _run = run, _selected = selected, _select = select, _activate = activate };
        view.MouseExited += () => { view._hover = null; view.QueueRedraw(); };
        return view;
    }

    private Vector2 CellSize => new(Size.X / District.Columns, Size.Y / District.Rows);
    public Vector2 Centre(Site site) => new((site.Column + .5f) * CellSize.X, (site.Row + .5f) * CellSize.Y);
    private Vector2 Half(Site site) => CellSize * (site.IsBoss ? new Vector2(.4f, .42f) : new Vector2(.37f, .36f));
    public Rect2 Block(Site site) => new(Centre(site) - Half(site), Half(site) * 2);
    private Site? SiteAt(Vector2 point) => _run.District.Sites.FirstOrDefault(site => Block(site).HasPoint(point));

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            string? id = SiteAt(motion.Position)?.Id;
            if (id != _hover) { _hover = id; QueueRedraw(); }
        }
        else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && SiteAt(click.Position) is { } site)
        {
            AcceptEvent();
            if (click.DoubleClick || _selected() == site.Id) _activate(site.Id); else _select(site.Id);
        }
    }

    public override void _Draw()
    {
        var district = _run.District;
        Color faction = Palette.Faction(_run.Faction.Id);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("#0c1216"));
        var random = new Random(unchecked(_run.Seed * 17 + _run.Act));
        for (int i = 0; i < 150; i++)
        {
            var rect = new Rect2(random.NextSingle() * Size.X, random.NextSingle() * Size.Y, random.Next(14, 46), random.Next(12, 34));
            DrawRect(rect, new Color("#10191e"));
            DrawRect(rect, new Color("#172127"), false, 1);
        }

        for (int a = 0; a < district.Sites.Count; a++)
        for (int b = a + 1; b < district.Sites.Count; b++)
        {
            Site from = district.Sites[a], to = district.Sites[b];
            if (!district.Adjacent(from, to)) continue;
            bool secured = _run.Completed.Contains(from.Id) && _run.Completed.Contains(to.Id);
            bool frontier = _run.Completed.Contains(from.Id) != _run.Completed.Contains(to.Id);
            Vector2 start = Centre(from), end = Centre(to);
            DrawLine(start, end, Palette.Ink, 9);
            DrawLine(start, end, secured ? faction : frontier ? faction.Darkened(.3f) : new Color("#3d4a50"), secured ? 4 : 2, true);
        }

        foreach (var site in district.Sites)
        {
            var block = Block(site);
            bool done = _run.Completed.Contains(site.Id), open = _run.IsAvailable(site), chosen = _selected() == site.Id, hover = _hover == site.Id;
            bool closed = _run.Lockdown && !done && !site.IsBoss;
            this.Box(block, done ? faction.Darkened(.7f) : open ? new Color(hover ? "#222d33" : "#1a2328") : new Color("#11171b"),
                done ? faction : open ? Palette.Paper.Darkened(.25f) : Palette.Line.Darkened(.2f));
            if (chosen) DrawRect(block.Grow(4), Palette.Paper, false, 2);
            else if (open) DrawRect(block.Grow(2), new Color(Palette.Paper, .25f), false, 1);

            float icon = Math.Min(block.Size.X, block.Size.Y) * .46f;
            Color tint = done ? faction.Lightened(.35f) : open ? Colors.White : new Color(1, 1, 1, .3f);
            Emblems.Draw(this, Emblems.Of(site.Kind), new Rect2(block.GetCenter() - new Vector2(icon / 2, icon / 2 + 8), new Vector2(icon, icon)), tint);
            this.Tag(Kind(site.Kind), block.Position.X + 9, block.Position.Y + 18, done ? faction.Lightened(.2f) : open ? Palette.Paper : Palette.Muted.Darkened(.3f));
            string name = site.Name.Contains(" / ") ? site.Name[(site.Name.IndexOf(" / ") + 3)..] : site.Name;
            this.Centered(name, block.GetCenter().X, block.End.Y - 12, 13, open || done ? Palette.Paper : Palette.Muted.Darkened(.25f));
            if (done) Emblems.Draw(this, Emblem.Check, new Rect2(block.End - new Vector2(30, 52), new Vector2(22, 22)), faction.Lightened(.3f));
            else if (!site.IsBoss)
            {
                string change = site.AlertChange > 0 ? $"+{site.AlertChange}" : site.AlertChange.ToString();
                this.Text(change, block.End.X - 30, block.Position.Y + 20, 13, site.AlertChange > 1 ? Palette.Warning : site.AlertChange < 0 ? Palette.Paper : Palette.Muted, Palette.Mono);
            }
            if (closed)
            {
                DrawLine(block.Position, block.End, Palette.Warning.Darkened(.3f), 2);
                DrawLine(new Vector2(block.End.X, block.Position.Y), new Vector2(block.Position.X, block.End.Y), Palette.Warning.Darkened(.3f), 2);
            }
        }
        this.Tag("FOOTHOLD", 8, Size.Y - 10);
        this.Tag("HEADQUARTERS", Size.X - 96, Size.Y - 10);
    }

    public static string Kind(SiteKind kind) => kind switch
    {
        SiteKind.Skirmish => "SKIRMISH", SiteKind.RedZone => "RED ZONE", SiteKind.Contact => "CONTACT",
        SiteKind.Exchange => "EXCHANGE", SiteKind.Sabotage => "SABOTAGE", _ => "HEADQUARTERS"
    };
}
