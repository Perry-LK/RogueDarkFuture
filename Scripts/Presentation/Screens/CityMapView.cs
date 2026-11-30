using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>The city: five jagged districts around Central Command, coloured in as the player's faction takes them.</summary>
public partial class CityMapView : Control
{
    private RunState _run = null!;
    private Action<int> _chosen = _ => { };
    private int _hover;

    public static CityMapView Create(RunState run, Action<int> chosen)
    {
        var view = new CityMapView { Name = "city-map", _run = run, _chosen = chosen };
        view.MouseExited += () => { view._hover = 0; view.QueueRedraw(); };
        return view;
    }

    public bool IsOpen(int act) => act == RunState.FinaleAct ? _run.CentreUnlocked :
        !_run.CompletedActs.Contains(act) && (act == 1 || _run.CompletedActs.Contains(act - 1));

    private float Unit => Math.Min(Size.X / 1300f, Size.Y / 580f);
    private Vector2 Point(float angle, float rx, float ry) => Size / 2 + new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry) * Unit;

    /// <summary>Polygon for act 1..5, or the centre for the finale act.</summary>
    public Vector2[] Shape(int act)
    {
        if (act == RunState.FinaleAct)
            return Enumerable.Range(0, 10).Select(i => Point(i * Mathf.Tau / 10, 163, 94)).ToArray();
        var points = new List<Vector2>();
        float start = -Mathf.Pi + (act - 1) * Mathf.Tau / 5 + .025f, end = start + Mathf.Tau / 5 - .05f;
        for (int i = 0; i <= 8; i++)
        {
            float jag = i % 2 == 0 ? 1 : .955f;
            points.Add(Point(Mathf.Lerp(start, end, i / 8f), 590 * jag, 262 * jag));
        }
        for (int i = 5; i >= 0; i--) points.Add(Point(Mathf.Lerp(start, end, i / 5f), 181, 111));
        return points.ToArray();
    }

    public Vector2 LabelPoint(int act)
    {
        if (act == RunState.FinaleAct) return Size / 2;
        return Point(-Mathf.Pi + (act - .5f) * Mathf.Tau / 5, 400, 188);
    }

    private int ActAt(Vector2 point)
    {
        for (int act = RunState.FinaleAct; act >= 1; act--)
            if (Geometry2D.IsPointInPolygon(point, Shape(act))) return act;
        return 0;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            int act = ActAt(motion.Position);
            if (act != _hover) { _hover = act; QueueRedraw(); }
        }
        else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && ActAt(click.Position) is var act and > 0 && IsOpen(act))
        {
            AcceptEvent();
            _chosen(act);
        }
    }

    public override void _Draw()
    {
        Color faction = Palette.Faction(_run.Faction.Id);
        for (int act = 1; act <= RunState.FinaleAct; act++)
        {
            var polygon = Shape(act);
            bool taken = _run.CompletedActs.Contains(act), open = IsOpen(act), hover = _hover == act && open;
            DrawPolygon(polygon, [taken ? faction.Darkened(.72f) : hover ? new Color("#1d272c") : new Color("#171f23")]);
            DrawBlocks(polygon, act, taken ? faction.Darkened(.5f) : Palette.Line.Darkened(.35f));
            this.Outline(polygon, taken ? faction : open ? Palette.Paper.Darkened(hover ? 0 : .2f) : Palette.Line, taken || hover ? 3 : 2);
        }
        for (int act = 1; act <= RunState.FinaleAct; act++)
        {
            bool taken = _run.CompletedActs.Contains(act), open = IsOpen(act);
            bool centre = act == RunState.FinaleAct;
            string title = centre ? "Central Command" : $"{act:00} / {RunState.ActTitle(act)[4..]}";
            // What kind of place this district is in this run, or who is waiting at the centre.
            string kind = centre ? Zones.Nemesis(_run.Faction.Id).Boss.Name : Zones.For(_run.Seed, act).Name;
            string status = taken ? "Liberated" : open ? "Enter district >" : centre ? "Take four districts" : "No connection";
            var box = new Rect2(LabelPoint(act) - new Vector2(112, 44), new Vector2(224, 88));
            this.Box(box, Palette.Ink, taken ? faction : open ? Palette.Paper.Darkened(.3f) : Palette.Line);
            this.Text(title, box.Position.X + 12, box.Position.Y + 27, 17, Palette.Paper, Palette.Bold);
            this.Tag(kind.ToUpperInvariant(), box.Position.X + 12, box.Position.Y + 47, ZoneTheme.Of(centre ? ZoneId.Command : Zones.For(_run.Seed, act).Id).Accent.Lerp(Palette.Muted, .35f));
            this.Text(status, box.Position.X + 12, box.Position.Y + 73, 15, taken ? faction.Lightened(.2f) : open ? Palette.Paper : Palette.Muted);
        }
    }

    private void DrawBlocks(Vector2[] polygon, int act, Color colour)
    {
        var random = new Random(act + 441);
        float minX = polygon.Min(p => p.X), maxX = polygon.Max(p => p.X), minY = polygon.Min(p => p.Y), maxY = polygon.Max(p => p.Y);
        // Outer districts are low and broken; later districts grow taller and denser toward the centre.
        for (int i = 0; i < (act == RunState.FinaleAct ? 50 : 170); i++)
        {
            var corner = new Vector2(Mathf.Snapped(Mathf.Lerp(minX, maxX, random.NextSingle()), 12), Mathf.Snapped(Mathf.Lerp(minY, maxY, random.NextSingle()), 12));
            var size = act == 1 ? new Vector2(random.Next(6, 16), random.Next(6, 12)) : new Vector2(random.Next(10, 23), random.Next(12, 20 + act * 4));
            if (!Geometry2D.IsPointInPolygon(corner, polygon) || !Geometry2D.IsPointInPolygon(corner + size, polygon)) continue;
            if (act == 1 && i % 3 == 0) DrawRect(new Rect2(corner, size), colour, false, 1);
            else DrawRect(new Rect2(corner, size), colour);
        }
    }
}
