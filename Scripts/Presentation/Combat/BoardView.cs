using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>
/// The dimetric battlefield: lit terraces, props, pieces, order previews and combat feedback. Custom-drawn every frame,
/// back to front, so anything behind a raised block is hidden by it (the flat tactical view shows everything).
/// It owns no game state; it reads the fight and the current selection from <see cref="CombatScreen"/>, reports clicks
/// back to it, and plays the effects the screen asks for. Sprites live in <see cref="BoardArt"/>, particles in <see cref="BoardFx"/>.
/// </summary>
public partial class BoardView : Control
{
    private const float Slope = 31f / 63f, Lift = .58f;
    private sealed record Ghost(UnitFigure Figure, bool Hostile, bool Commander, EnemyLook Look, Vector2 Foot, float FadeAt);

    private CombatScreen _screen = null!;
    private readonly BoardFx _fx = new();
    private readonly Dictionary<Cell, float> _struck = new();
    private readonly Dictionary<Cell, (bool Fuel, float Until)> _lingering = new();
    private readonly Dictionary<string, float> _arrivals = new();
    private readonly HashSet<Cell> _scorched = [];
    private readonly List<Ghost> _ghosts = [];
    private Vector2 _mouse = new(-9999, -9999), _origin, _shake;
    private float _step = 48, _now, _outcomeAt = -1;
    private (Vector2 Size, bool Flat, int Cells) _fit;
    private Cell[] _order = [];

    // Selection state for the frame being drawn, shared by the drawing passes.
    private HashSet<Cell> _legal = [], _attacks = [], _lanes = [], _blast = [];
    private IReadOnlySet<Cell> _focus = new HashSet<Cell>();
    private bool _unitOrders;
    private Color _faction;

    public Cell? HoverCell { get; private set; }
    public Enemy? HoverEnemy { get; private set; }
    public int? HoverRecruit { get; private set; }
    public Cell? Cursor { get; set; }
    public bool Flat { get; set; }

    public static BoardView Create(CombatScreen screen)
    {
        var view = new BoardView { Name = "board", _screen = screen, ClipContents = true };
        view.MouseExited += () => view._mouse = new Vector2(-9999, -9999);
        return view;
    }

    private Combat Battle => _screen.Battle;
    private Board Grid => Battle.Board;
    private Settings Options => _screen.Options;
    private float UnitScale => Mathf.Clamp(_step / 56f, .7f, 1.25f);
    private float PropScale => _step / 64f;
    private ZoneTheme Style => ZoneTheme.Of(Grid.Zone);
    private Color TileBase => Style.Ground;

    // ---- Layout and picking ---------------------------------------------------------------------------------

    /// <summary>Scales and centres the board, terraces included, inside the view. Recomputed only when something changes.</summary>
    private void Fit()
    {
        var key = (Size, Flat, Grid.Cells.Count);
        if (key == _fit) return;
        _fit = key;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (var cell in Grid.Cells)
        {
            float x = cell.X - cell.Y, y = (cell.X + cell.Y) * Slope - (Flat ? 0 : Grid.Level(cell) * Lift);
            minX = Mathf.Min(minX, x - 1); maxX = Mathf.Max(maxX, x + 1);
            minY = Mathf.Min(minY, y - Slope); maxY = Mathf.Max(maxY, y + Slope);
        }
        const float top = 96, bottom = 38;
        float height = maxY - minY + .2f;
        _step = Mathf.Max(18, Mathf.Min(86, Mathf.Min((Size.X - 48) / (maxX - minX), (Size.Y - top - bottom) / height)));
        _origin = new Vector2(Size.X / 2 - (minX + maxX) / 2 * _step, top + (Size.Y - top - bottom - height * _step) / 2 - minY * _step);
        _order = Grid.Cells.OrderBy(Rank).ToArray();
    }

    private static int Rank(Cell cell) => (cell.X + cell.Y) * 64 + cell.X;

    public Vector2 CellPoint(Cell cell)
    {
        Fit();
        return _origin + new Vector2(cell.X - cell.Y, (cell.X + cell.Y) * Slope - (Flat ? 0 : Grid.Level(cell) * Lift)) * _step;
    }

    private Vector2[] Diamond(Cell cell, float inset = 0)
    {
        Vector2 p = CellPoint(cell);
        float rise = _step * Slope;
        return [p + new Vector2(0, -rise + inset / 2), p + new Vector2(_step - inset, 0), p + new Vector2(0, rise - inset / 2), p + new Vector2(-_step + inset, 0)];
    }

    private Rect2 Sprite(Vector2 foot) => new(foot - new Vector2(24, 92) * UnitScale, new Vector2(48, 108) * UnitScale);

    /// <summary>Pick the ground under the pointer. A sprite is only a fallback outside the tiled surface.</summary>
    public Cell? CellAt(Vector2 point)
    {
        Fit();
        foreach (var cell in Grid.Cells.OrderBy(c => CellPoint(c).DistanceSquaredTo(point)))
            if (Geometry2D.IsPointInPolygon(point, Diamond(cell))) return cell;
        if (!Flat)
            foreach (var cell in Enumerable.Reverse(_order))
                if (Battle.IsOccupied(cell) && Sprite(CellPoint(cell)).HasPoint(point)) return cell;
        return null;
    }

    private static float Hash(Cell cell, int salt = 0)
    {
        unchecked
        {
            uint h = (uint)(cell.X * 374761393 + cell.Y * 668265263 + salt * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    public override void _Process(double delta)
    {
        Fit();
        _fx.Update(_screen.Delta);
        HoverCell = CellAt(_mouse);
        HoverRecruit = RecruitAt(_mouse);
        if (HoverRecruit.HasValue) HoverCell = null;
        HoverEnemy = Battle.Enemies.FirstOrDefault(e => e.Cell == HoverCell);
        _ghosts.RemoveAll(g => _fx.Clock > g.FadeAt + .5f);
        foreach (var cell in _lingering.Where(p => _fx.Clock >= p.Value.Until).Select(p => p.Key).ToArray()) _lingering.Remove(cell);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion) _mouse = motion.Position;
        else if (@event is InputEventMouseButton { Pressed: true } click)
        {
            _mouse = click.Position;
            AcceptEvent();
            if (click.ButtonIndex == MouseButton.Right) _screen.App.Cancel();
            else if (click.ButtonIndex != MouseButton.Left) return;
            else if (RecruitAt(click.Position) is { } recruit) _screen.ClickRecruit(recruit);
            else if (CellAt(click.Position) is { } cell) { Cursor = null; _screen.ClickCell(cell); }
        }
    }

    // ---- Effects requested by the screen --------------------------------------------------------------------

    /// <summary>A piece that has just entered the field drops onto its tile.</summary>
    public void Arrive(string key, Cell cell)
    {
        Vector2 foot = CellPoint(cell);
        bool calm = Options.ReducedMotion;
        if (!calm) _arrivals[key] = _fx.Clock;
        _fx.At(calm ? 0 : .22f, () =>
        {
            _screen.App.Audio.Deploy();
            if (calm) return;
            _fx.Pulse(foot, 6, _step * .85f, new Color(Palette.Paper, .6f), .4f);
            _fx.Smoke(foot, 4, 14);
        });
    }

    /// <summary>A piece that is already gone from the fight stays on screen until the hit that removed it lands, then breaks up.</summary>
    public void Fade(UnitFigure figure, bool hostile, bool commander, EnemyLook look, Cell cell, float delay)
    {
        Vector2 foot = CellPoint(cell);
        _ghosts.Add(new Ghost(figure, hostile, commander, look, foot, _fx.Clock + delay));
        _fx.At(delay, () =>
        {
            _screen.App.Audio.Down();
            if (Options.ReducedMotion) return;
            Color shard = hostile ? new Color("#6c7677") : _faction.Lightened(.3f);
            Vector2 chest = foot + new Vector2(0, -24 * UnitScale);
            _fx.Debris(chest, shard, 12, 150);
            _fx.Sparks(chest, shard, 10, 170);
            _fx.Pulse(foot, 6, _step * .9f, new Color(shard, .7f), .45f);
        });
    }

    /// <summary>Schedules the shot, the landing and the aftermath of every impact against its start time.</summary>
    public void PlayImpacts(IReadOnlyList<VisualImpact> effects)
    {
        bool calm = Options.ReducedMotion;
        float scale = UnitScale;
        foreach (var effect in effects)
        {
            var impact = effect.Impact;
            Vector2 ground = CellPoint(impact.To), to = ground + new Vector2(0, -24 * scale), from = CellPoint(impact.From) + new Vector2(0, -28 * scale);
            bool combo = impact.Combos.Length > 0;
            // Damage from a blast spreads from the fuel cell; it is not a shot.
            bool wave = effects.Any(e => e.Impact.Kind == ImpactKind.Blast && e.Impact.To == impact.From);
            bool shot = !wave && impact.From != impact.To && impact.Kind is ImpactKind.Hit or ImpactKind.Chip or ImpactKind.Break;
            float flight = shot && !calm ? Mathf.Clamp(from.DistanceTo(to) / 1500f, .05f, .16f) : 0;
            Color tone = combo ? Palette.Amber : impact.Hostile ? Palette.Warning.Lightened(.15f) : Palette.Paper;
            if (impact.Kind == ImpactKind.Break)
            {
                // The prop is already gone from the fight; keep drawing it until the shot lands or the fuel goes up.
                var blast = effects.FirstOrDefault(e => e.Impact.Kind == ImpactKind.Blast && e.Impact.To == impact.To);
                _lingering[impact.To] = (blast is not null, _fx.Clock + (blast?.Start ?? effect.Start + flight));
            }
            if (shot)
                _fx.At(effect.Start, () =>
                {
                    _screen.App.Audio.Shot();
                    if (calm) return;
                    _fx.Trace(from, to, combo ? Palette.Cyan : tone, flight, combo ? 3 : 2);
                    _fx.Flash(from, 10 * scale, tone, .08f);
                });
            _fx.At(effect.Start + flight, () => Land(impact, ground, to, shot ? to - from : Vector2.Zero, tone));
        }
    }

    private void Land(Impact impact, Vector2 ground, Vector2 at, Vector2 heading, Color tone)
    {
        var audio = _screen.App.Audio;
        bool calm = Options.ReducedMotion;
        switch (impact.Kind)
        {
            case ImpactKind.Blast:
                _scorched.Add(impact.To);
                audio.Blast();
                if (calm) _fx.Pulse(ground, 10, _step * 1.9f, Palette.Amber, .5f, 3);
                else _fx.Explosion(ground, Palette.Amber, Palette.Amber.Lightened(.35f), _step / 56f);
                break;
            case ImpactKind.Pickup:
                audio.Pickup();
                _fx.Say("+1 AP  /  +1 CARD", at + new Vector2(0, -30 * UnitScale), Palette.Paper, 15, 1.4f);
                if (calm) break;
                _fx.Sparks(at, _faction.Lightened(.5f), 14, 150, Vector2.Up, .9f);
                _fx.Pulse(ground, 8, _step * .9f, _faction.Lightened(.4f), .5f);
                break;
            case ImpactKind.Break:
                audio.Break();
                if (calm) break;
                _fx.Debris(at, new Color("#77705f"), 14);
                _fx.Smoke(at, 5, 14);
                _fx.Pulse(ground, 6, _step * .8f, new Color(Palette.Muted, .6f), .4f);
                _fx.Shake(.18f);
                break;
            case ImpactKind.Chip:
                audio.Hit();
                if (!calm) _fx.Debris(at, new Color("#77705f"), 4, 110);
                break;
            case ImpactKind.Heal or ImpactKind.Guard:
                bool heal = impact.Kind == ImpactKind.Heal;
                Color aid = heal ? _faction.Lightened(.5f) : Palette.Category(CardKind.Block).Lightened(.3f);
                audio.Pickup();
                _fx.Say(heal ? $"+{impact.Damage} HP" : $"+{impact.Damage} BLOCK", at + new Vector2(0, -26 * UnitScale), aid, 13, 1);
                if (calm) break;
                _fx.Sparks(at, aid, 8, 110, Vector2.Up, .8f);
                _fx.Pulse(ground, 6, _step * .7f, new Color(aid, .7f), .4f);
                break;
            case ImpactKind.Corrode:
                Color rot = Palette.Category(CardKind.Troop).Lightened(.2f);
                audio.Hit();
                _fx.Say("DISRUPT", at + new Vector2(0, -26 * UnitScale), rot, 12, .9f);
                if (!calm) _fx.Smoke(at, 4, 10, new Color(rot, .3f));
                break;
            default:
                _struck[impact.To] = _fx.Clock;
                bool combo = impact.Combos.Length > 0;
                if (combo) audio.Combo(); else audio.Hit();
                if (calm) break;
                bool aimed = heading.LengthSquared() > 1;
                if (impact.Damage == 0) { _fx.Sparks(at, Palette.Muted, 5, 130, aimed ? -heading : null, aimed ? .7f : Mathf.Pi); break; }
                _fx.Sparks(at, tone, 6 + Math.Min(12, impact.Damage), 210, aimed ? -heading : null, aimed ? 1.1f : Mathf.Pi);
                if (!combo) { _fx.Pulse(ground, 4, _step * .55f, new Color(tone, .5f), .28f, 1.5f); break; }
                _fx.Sparks(at, Palette.Cyan, 12, 300);
                _fx.Flash(at, 26 * UnitScale, Palette.Cyan, .16f);
                _fx.Pulse(ground, 8, _step * 1.3f, Palette.Amber, .5f);
                _fx.Shake(.45f * Options.ComboIntensity);
                break;
        }
    }

    // ---- Frame ----------------------------------------------------------------------------------------------

    public override void _Draw()
    {
        Fit();
        var battle = Battle;
        _now = _fx.Clock;
        _faction = Palette.Faction(_screen.Faction);
        bool command = battle.Phase == Phase.Command;
        _legal = [];
        _attacks = [];
        _unitOrders = false;
        Troop? selected = battle.Troops.FirstOrDefault(t => t.Card.Id == _screen.SelectedTroop);
        if (command && _screen.AbilityArmed) _legal = battle.AbilityTargets();
        else if (command && _screen.SelectedSupply is { } slot) _legal = battle.SupplyTargets(slot);
        else if (command && _screen.SelectedCard is { } cardId)
        {
            if (battle.GetCard(cardId).Definition.Effect != EffectKind.Deploy || _screen.SelectedRecruit.HasValue) _legal = battle.CardTargets(cardId);
        }
        else if (_screen.CommanderSelected)
        {
            _legal = battle.CommanderMoves();
            _unitOrders = true;
        }
        else if (selected is not null)
        {
            _legal = battle.LegalMoves(selected);
            _attacks = battle.AttackCells(selected.Kind, selected.Cell);
            _unitOrders = true;
        }

        var intents = battle.Enemies.ToDictionary(e => e, battle.GetIntent);
        Enemy? inspected = HoverEnemy ?? battle.Enemies.FirstOrDefault(e => e.Id == _screen.SelectedEnemy);
        Intent? plan = inspected is not null && intents.TryGetValue(inspected, out var seen) ? seen : null;
        _focus = plan?.Cells ?? new HashSet<Cell>();
        _lanes = [];
        foreach (var (enemy, intent) in intents)
            if (enemy.Step.Kind is EnemyActionKind.Attack or EnemyActionKind.Push) _lanes.UnionWith(intent.Cells);
        Cell? pointed = Cursor ?? HoverCell;
        _blast = [];
        foreach (var fuel in Grid.Volatile.Keys.Where(v => v == pointed || _attacks.Contains(v) && !battle.HoldsFire(v)))
            _blast.UnionWith(Grid.Cells.Where(c => Board.InBlast(fuel, c)));

        DrawBackdrop();
        _shake = Options.ReducedMotion ? Vector2.Zero : _fx.Offset(Options.Shake);
        DrawSetTransform(_shake);
        var badges = new List<(Enemy Enemy, Vector2 At)>();
        foreach (var cell in _order)
        {
            var p = CellPoint(cell);
            DrawTile(cell, p);
            DrawRamps(cell);
            DrawMarks(cell, p);
            DrawOccupants(cell, p, badges);
        }
        _fx.DrawGround(this);
        DrawPreviews(selected, pointed, inspected, plan);
        DrawGhosts();
        foreach (var (enemy, at) in badges) DrawIntent(enemy, intents[enemy], at);
        _fx.DrawAir(this);
        DrawImpacts();

        DrawSetTransform(Vector2.Zero);
        DrawWeather();
        DrawVignette();
        if (battle.Danger && Options.ThreatOverlay)
            DrawRect(new Rect2(Vector2.Zero, Size).Grow(-2), new Color(.5f, .16f, .13f, .3f), false, 2);
        DrawReserves();
        DrawHint(pointed);
        DrawBanner();
        DrawOutcome();
    }

    private void Place(Vector2 at, float scale) => DrawSetTransform(_shake + at, 0, new Vector2(scale, scale));
    private void Unplace() => DrawSetTransform(_shake);
    private void Label(string text, Vector2 p, Color colour) => this.Centered(text, p.X, p.Y + 4, 11, colour, Palette.Bold);

    // ---- World ----------------------------------------------------------------------------------------------

    /// <summary>The city behind the board: a different horizon for every zone type.</summary>
    private void DrawBackdrop()
    {
        var theme = Style;
        Color sky = theme.Sky, haze = TileBase.Darkened(.52f), floor = TileBase.Darkened(.76f), far = sky.Lerp(haze, .5f), accent = theme.Accent;
        float horizon = Size.Y * .3f, w = Size.X;
        bool still = Options.ReducedMotion;
        DrawPolygon([Vector2.Zero, new(w, 0), new(w, horizon), new(0, horizon)], [sky, sky, haze, haze]);

        void Towers(int count, float low, float high, float lit, Color body)
        {
            float width = w / count;
            for (int i = 0; i < count; i++)
            {
                float height = horizon * Mathf.Lerp(low, high, Hash(new Cell(i, 91 + count)));
                var tower = new Rect2(i * width, horizon - height, width * (.7f + Hash(new Cell(i, 17)) * .6f), height);
                DrawRect(tower, body);
                for (int row = 0; row < (int)(height / 13); row++)
                    if (Hash(new Cell(i, row), 5) < lit)
                        DrawRect(new Rect2(tower.Position + new Vector2(3 + Hash(new Cell(row, i), 9) * Mathf.Max(1, tower.Size.X - 9), 5 + row * 13), new Vector2(3, 5)), new Color(accent, .32f));
            }
        }
        void Beam(float x, float sweep)
        {
            float lean = still ? .2f : Mathf.Sin(_now * .35f + sweep) * .55f;
            Vector2 foot = new(x, horizon - 30), tip = foot + new Vector2(Mathf.Sin(lean), -Mathf.Cos(lean)) * horizon * 1.1f, spread = new(26, 0);
            DrawPolygon([foot, tip - spread, tip + spread], [new Color(accent, .16f), new Color(accent, 0), new Color(accent, 0)]);
        }

        switch (theme.Skyline)
        {
            case Skyline.Tunnel:
                DrawRect(new Rect2(0, 0, w, horizon), sky.Lerp(haze, .35f));
                for (int i = 0; i < 7; i++)
                {
                    float x = (i + .5f) * w / 7, r = w / 14 - 8;
                    DrawRect(new Rect2(x + r, horizon * .35f, 16, horizon * .65f), far.Lightened(.05f));
                    DrawArc(new Vector2(x, horizon), r, Mathf.Pi, Mathf.Tau, 24, far.Lightened(.08f), 9);
                    DrawCircle(new Vector2(x, horizon - r * .2f), r * .55f, new Color(0, 0, 0, .35f));
                }
                DrawLine(new Vector2(0, horizon * .22f), new Vector2(w, horizon * .22f), far.Lightened(.1f), 7);
                DrawLine(new Vector2(0, horizon * .3f), new Vector2(w, horizon * .3f), new Color(accent, .16f), 2);
                break;
            case Skyline.Trusses:
                DrawRect(new Rect2(0, 0, w, horizon), sky.Lerp(haze, .3f));
                for (int i = 0; i < 12; i++)
                {
                    float x = i * w / 12;
                    DrawPolyline([new(x, 14), new(x + w / 24, 52), new(x + w / 12, 14)], far.Lightened(.1f), 2);
                    if (i % 2 == 0) continue;
                    var pane = new Rect2(x + 10, horizon * .5f, w / 12 - 20, horizon * .32f);
                    DrawRect(pane, new Color(accent, .1f));
                    DrawPolygon([pane.Position, pane.Position + new Vector2(pane.Size.X, 0), new(pane.End.X - 90, Size.Y * .75f), new(pane.Position.X - 150, Size.Y * .75f)],
                        [new Color(accent, .045f), new Color(accent, .045f), new Color(accent, 0), new Color(accent, 0)]);
                }
                DrawLine(new Vector2(0, 14), new Vector2(w, 14), far.Lightened(.12f), 3);
                DrawLine(new Vector2(0, 52), new Vector2(w, 52), far.Lightened(.12f), 3);
                break;
            case Skyline.Slum:
                Towers(9, .5f, .95f, .08f, far.Darkened(.12f));
                Towers(46, .08f, .32f, .2f, far.Lightened(.03f));
                for (int i = 0; i < 4; i++)
                for (int k = 0; k <= 12; k++)
                {
                    float t = k / 12f, x = (i + t) * w / 4, y = horizon - 22 + Mathf.Sin(t * Mathf.Pi) * 12;
                    DrawCircle(new Vector2(x, y), 1.6f, new Color(accent, .55f));
                }
                break;
            case Skyline.Blocks:
                Towers(11, .55f, 1f, .1f, far.Darkened(.1f));
                Towers(20, .4f, .9f, .4f, far.Lightened(.02f));
                break;
            case Skyline.Canopy:
                Towers(20, .15f, .42f, .12f, far);
                for (int i = 0; i < 9; i++)
                {
                    float x = (i + .5f) * w / 9;
                    DrawLine(new Vector2(x - w / 18, horizon), new Vector2(x - w / 18, horizon * .5f), far.Lightened(.1f), 3);
                    DrawArc(new Vector2(x, horizon * .5f), w / 18, Mathf.Pi, Mathf.Tau, 20, far.Lightened(.1f), 3);
                    DrawCircle(new Vector2(x - w / 18, horizon * .62f), 2.5f, new Color(i % 3 == 0 ? accent : new Color("#6fce8a"), .7f));
                }
                DrawLine(new Vector2(0, horizon * .78f), new Vector2(w, horizon * .78f), far.Lightened(.14f), 1);
                break;
            case Skyline.Masts:
                Towers(28, .08f, .28f, .1f, far);
                for (int i = 0; i < 9; i++)
                {
                    float x = (i + Hash(new Cell(i, 33))) * w / 9, top = horizon * (.08f + Hash(new Cell(i, 34)) * .4f);
                    DrawPolyline([new(x - 9, horizon), new(x, top), new(x + 9, horizon)], far.Lightened(.12f), 1.5f);
                    for (float y = top + 14; y < horizon; y += 16) DrawLine(new Vector2(x - (y - top) / (horizon - top) * 9, y), new Vector2(x + (y - top) / (horizon - top) * 9, y), far.Lightened(.12f), 1);
                    DrawCircle(new Vector2(x, top), 2.5f, new Color(accent, still || Mathf.Sin(_now * 2 + i * 1.7f) > 0 ? .9f : .15f));
                }
                break;
            case Skyline.Civic:
                Towers(16, .25f, .5f, .05f, far.Darkened(.1f));
                for (int i = 0; i < 5; i++)
                {
                    var hall = new Rect2((i + .12f) * w / 5, horizon * .45f, w / 5 * .76f, horizon * .55f);
                    DrawRect(hall, far.Lightened(.05f));
                    DrawPolygon([hall.Position, hall.Position + new Vector2(hall.Size.X / 2, -22), hall.Position + new Vector2(hall.Size.X, 0)], [far.Lightened(.08f)]);
                    for (int k = 1; k < 8; k++) DrawLine(hall.Position + new Vector2(hall.Size.X * k / 8, 8), new Vector2(hall.Position.X + hall.Size.X * k / 8, horizon), far.Darkened(.25f), 3);
                }
                Beam(w * .22f, 0);
                Beam(w * .78f, 2);
                break;
            case Skyline.Glass:
                Towers(26, .4f, 1f, 0, far.Lightened(.03f));
                for (int i = 0; i < 26; i++)
                    if (Hash(new Cell(i, 44)) > .35f)
                        DrawLine(new Vector2((i + .4f) * w / 26, horizon), new Vector2((i + .4f) * w / 26, horizon * (1 - Mathf.Lerp(.4f, 1f, Hash(new Cell(i, 117))))), new Color(accent, .3f), 2);
                break;
            case Skyline.Fence:
                Towers(30, .05f, .16f, .04f, far);
                for (int i = 0; i <= 44; i++) DrawLine(new Vector2(i * w / 44, horizon), new Vector2(i * w / 44, horizon - 30), far.Lightened(.12f), 2);
                for (int i = 0; i < 3; i++) DrawLine(new Vector2(0, horizon - 8 - i * 9), new Vector2(w, horizon - 8 - i * 9), far.Lightened(.1f), 1);
                foreach (float x in new[] { w * .2f, w * .8f })
                {
                    DrawRect(new Rect2(x - 14, horizon - 58, 28, 22), far.Lightened(.08f));
                    DrawLine(new Vector2(x - 11, horizon - 36), new Vector2(x - 16, horizon), far.Lightened(.08f), 3);
                    DrawLine(new Vector2(x + 11, horizon - 36), new Vector2(x + 16, horizon), far.Lightened(.08f), 3);
                    Beam(x, x);
                }
                break;
            case Skyline.Stacks:
                Towers(24, .1f, .3f, .08f, far);
                for (int i = 0; i < 7; i++)
                {
                    float x = (i + .3f + Hash(new Cell(i, 51)) * .4f) * w / 7, top = horizon * (.2f + Hash(new Cell(i, 52)) * .35f);
                    DrawRect(new Rect2(x - 8, top, 16, horizon - top), far.Lightened(.04f));
                    DrawCircle(new Vector2(x, top), 12, new Color(accent, .12f));
                    DrawCircle(new Vector2(x, top), 4, new Color(accent, .6f));
                    for (int k = 0; k < 4; k++)
                    {
                        float rise = still ? k * .25f : (_now * .12f + k * .25f + i * .13f) % 1;
                        this.Ellipse(new Vector2(x + rise * 30, top - rise * 70), new Vector2(10 + rise * 26, 6 + rise * 12), new Color(.5f, .45f, .42f, .1f * (1 - rise)));
                    }
                }
                break;
            default:
                Towers(30, .15f, .5f, .06f, far.Darkened(.05f));
                for (int tier = 0; tier < 5; tier++)
                    DrawRect(new Rect2(w / 2 - 170 + tier * 30, horizon - 26 - tier * 26, 340 - tier * 60, 27), far.Lightened(.03f + tier * .015f));
                DrawPolygon([new(w / 2 - 5, horizon - 130), new(w / 2 + 5, horizon - 130), new(w / 2 + 22, 0), new(w / 2 - 22, 0)],
                    [new Color(accent, .4f), new Color(accent, .4f), new Color(accent, 0), new Color(accent, 0)]);
                DrawCircle(new Vector2(w / 2, horizon - 130), 6, new Color(accent, .8f));
                break;
        }
        DrawPolygon([new(0, horizon - 44), new(w, horizon - 44), new(w, horizon), new(0, horizon)], [new Color(haze, 0), new Color(haze, 0), haze, haze]);
        DrawPolygon([new(0, horizon), new(w, horizon), Size, new(0, Size.Y)], [haze, haze, floor, floor]);
        this.Ellipse(Size / 2 + new Vector2(0, 26), new Vector2(w * .4f, Size.Y * .32f), new Color(0, 0, 0, .12f));
        this.Ellipse(Size / 2 + new Vector2(0, 26), new Vector2(w * .33f, Size.Y * .25f), new Color(0, 0, 0, .14f));
    }

    /// <summary>What is in the air over the whole view: rain in the open districts, drips underground, embers by the furnaces.</summary>
    private void DrawWeather()
    {
        if (Options.ReducedMotion) return;
        var kind = Style.Weather;
        for (int i = 0; i < (kind == Weather.Rain ? 80 : kind == Weather.Drips ? 14 : 38); i++)
        {
            float a = Hash(new Cell(i, 61)), b = Hash(new Cell(i, 62)), c = Hash(new Cell(i, 63));
            switch (kind)
            {
                case Weather.Rain:
                    float fall = (b * Size.Y + _now * (520 + a * 260)) % Size.Y;
                    float x = (c * (Size.X + 160) - fall * .2f + Size.X) % (Size.X + 160) - 80;
                    DrawLine(new Vector2(x, fall), new Vector2(x - 4, fall + 17), new Color(.75f, .82f, .9f, .07f + a * .1f), 1);
                    break;
                case Weather.Drips:
                    float drop = (b + _now * (.25f + a * .3f)) % 1;
                    DrawLine(new Vector2(c * Size.X, drop * Size.Y * .9f), new Vector2(c * Size.X, drop * Size.Y * .9f + 8), new Color(Style.Accent, .3f * (1 - drop)), 1.5f);
                    break;
                case Weather.Embers:
                    float up = (b * Size.Y + _now * (22 + a * 40)) % Size.Y;
                    DrawRect(new Rect2(c * Size.X + Mathf.Sin(_now * 1.3f + i) * 18, Size.Y - up, 2, 2), new Color(Style.Accent, (.2f + a * .5f) * (1 - up / Size.Y)));
                    break;
                default:
                    float drift = (b * Size.Y + _now * (5 + a * 14) * (kind == Weather.Ash ? -1.6f : 1) + Size.Y * 40) % Size.Y;
                    DrawRect(new Rect2(c * Size.X + Mathf.Sin(_now * .3f + i) * 14, Size.Y - drift, 2, 2), new Color(Palette.Paper, .05f + a * .1f));
                    break;
            }
        }
    }

    private void DrawVignette()
    {
        Color edge = new(0, 0, 0, .42f), clear = new(0, 0, 0, 0);
        float w = Size.X, h = Size.Y, m = Mathf.Min(w, h) * .22f;
        DrawPolygon([new(0, 0), new(m, 0), new(m, h), new(0, h)], [edge, clear, clear, edge]);
        DrawPolygon([new(w - m, 0), new(w, 0), new(w, h), new(w - m, h)], [clear, edge, edge, clear]);
        DrawPolygon([new(0, 0), new(w, 0), new(w, m * .6f), new(0, m * .6f)], [edge, edge, clear, clear]);
        DrawPolygon([new(0, h - m * .6f), new(w, h - m * .6f), new(w, h), new(0, h)], [clear, clear, edge, edge]);
    }

    /// <summary>One block of ground: two faces down to the floor, a top lit from the upper left, and the shadow of taller neighbours.</summary>
    private void DrawTile(Cell cell, Vector2 p)
    {
        var d = Diamond(cell);
        int level = Grid.Level(cell);
        bool street = cell.X == Grid.Width / 2;
        Color ground = (street ? Style.StreetColour : TileBase).Lightened(level * .085f).Darkened(Hash(cell) * .08f);
        if (Grid.Deployment.Contains(cell)) ground = ground.Lerp(_faction, .08f);
        if (HoverCell == cell || Cursor == cell) ground = ground.Lightened(.08f);
        var fall = new Vector2(0, (Flat ? 0 : level * Lift * _step) + _step * .16f);
        Color lit = ground.Darkened(.3f), dark = ground.Darkened(.6f);
        DrawPolygon([d[3], d[2], d[2] + fall, d[3] + fall], [lit, lit, lit.Darkened(.4f), lit.Darkened(.4f)]);
        DrawPolygon([d[2], d[1], d[1] + fall, d[2] + fall], [dark, dark, dark.Darkened(.4f), dark.Darkened(.4f)]);
        if (!Flat)
            for (int k = 1; k <= level; k++)
            {
                var seam = new Vector2(0, k * Lift * _step);
                DrawPolyline([d[3] + seam, d[2] + seam, d[1] + seam], new Color(0, 0, 0, .3f), 1);
            }
        DrawLine(d[2], d[2] + fall, new Color(0, 0, 0, .35f), 1);
        DrawPolygon(d, [ground.Lightened(.06f), ground, ground.Darkened(.12f), ground]);
        DrawSurface(cell, p, street);
        if (!Flat)
        {
            Cell west = cell with { X = cell.X - 1 }, north = cell with { Y = cell.Y - 1 };
            Color clear = new(0, 0, 0, 0);
            if (Grid.Cells.Contains(west) && Grid.Level(west) > level)
                DrawPolygon([d[3], d[0], d[0].Lerp(d[1], .6f), d[3].Lerp(d[2], .6f)], [new Color(0, 0, 0, .38f), new Color(0, 0, 0, .38f), clear, clear]);
            if (Grid.Cells.Contains(north) && Grid.Level(north) > level)
                DrawPolygon([d[0], d[1], d[1].Lerp(d[2], .3f), d[0].Lerp(d[3], .3f)], [new Color(0, 0, 0, .22f), new Color(0, 0, 0, .22f), clear, clear]);
        }
        DrawPolyline([d[3], d[0], d[1]], new Color(Palette.Paper, level > 0 && !Flat ? .26f : .08f), 1, true);
        DrawPolyline([d[3], d[2], d[1]], new Color(Palette.Paper, level > 0 && !Flat ? .14f : .05f), 1, true);
        if (level > 0)
            this.Centered($"L{level}", p.X, p.Y + _step * Slope * .74f, 9, new Color(Palette.Paper, Flat ? .9f : .5f), Palette.Mono);
    }

    /// <summary>Ramps are drawn with whichever of their two tiles is nearer the viewer, so they sit on top of both.</summary>
    private void DrawRamps(Cell cell)
    {
        foreach (var (from, to) in Grid.Ramps)
        {
            if (from != cell || Rank(to) > Rank(cell)) continue;
            Cell low = Grid.Level(from) < Grid.Level(to) ? from : to, high = low == from ? to : from;
            Vector2 span = new Vector2(low.X - high.X - (low.Y - high.Y), (low.X - high.X + low.Y - high.Y) * Slope) * _step;
            Vector2 edge = CellPoint(high) + span * .5f, foot = CellPoint(low) - span * .12f;
            Vector2 side = (low.X != high.X ? new Vector2(-1, Slope) : new Vector2(1, Slope)) * (_step * .26f);
            Color slab = TileBase.Lightened(.2f + Grid.Level(high) * .05f).Lerp(new Color("#8b866f"), .35f);
            DrawPolygon([edge - side, edge + side, foot + side, foot - side], [slab, slab, slab.Darkened(.35f), slab.Darkened(.35f)]);
            for (int i = 1; i < 5; i++)
            {
                Vector2 tread = edge.Lerp(foot, i / 5f);
                DrawLine(tread - side, tread + side, new Color(Palette.Ink, .55f), 1.5f, true);
            }
            DrawLine(edge - side, foot - side, new Color(Palette.Paper, .3f), 1, true);
            DrawLine(edge + side, foot + side, new Color(Palette.Paper, .3f), 1, true);
        }
    }

    /// <summary>Everything painted on the ground: decals, hazards, tile effects and the order overlays.</summary>
    private void DrawMarks(Cell cell, Vector2 p)
    {
        var battle = Battle;
        float rise = _step * Slope, pulse = .5f + .5f * Mathf.Sin(_now * 4 + Hash(cell) * 6);
        void Fill(float inset, Color colour) => DrawPolygon(Diamond(cell, inset), [colour]);
        void Cross(float size, Color colour, float width)
        {
            DrawLine(p + new Vector2(-_step, -rise) * size, p + new Vector2(_step, rise) * size, colour, width);
            DrawLine(p + new Vector2(-_step, rise) * size, p + new Vector2(_step, -rise) * size, colour, width);
        }

        if (_scorched.Contains(cell))
        {
            this.Ellipse(p, new Vector2(_step, rise) * .62f, new Color(0, 0, 0, .42f));
            this.Ellipse(p, new Vector2(_step, rise) * .34f, new Color(0, 0, 0, .35f));
        }
        if (Grid.Deployment.Contains(cell))
        {
            var inner = Diamond(cell, _step * .16f);
            DrawLine(inner[2], inner[2].Lerp(inner[1], .28f), _faction.Darkened(.1f), 2);
            DrawLine(inner[2], inner[2].Lerp(inner[3], .28f), _faction.Darkened(.1f), 2);
        }
        if (Grid.Hazards.ContainsKey(cell))
        {
            Fill(_step * .2f, new Color(Palette.Warning, .08f + .06f * pulse));
            this.Outline(Diamond(cell, _step * .2f), new Color(Palette.Warning, .45f + .45f * pulse), 2);
            Emblems.Draw(this, Emblem.Hazard, new Rect2(p - new Vector2(13, 17), new Vector2(26, 26)), Palette.Warning);
            var arc = new Random(HashCode.Combine(cell, (int)(_now * 14)));
            if (!Options.ReducedMotion && arc.NextDouble() < .45)
            {
                var bolt = new Vector2[4];
                for (int i = 0; i < bolt.Length; i++)
                    bolt[i] = p + new Vector2(((float)arc.NextDouble() - .5f) * _step * 1.1f, ((float)arc.NextDouble() - .5f) * rise * 1.1f);
                DrawPolyline(bolt, Palette.Warning.Lightened(.45f), 1, true);
            }
        }
        if (battle.Tiles.Any(t => t.Cell == cell && t.Kind == TileKind.Exposed))
        {
            BoardArt.Arc(this, p, new Vector2(_step, rise) * (.42f + .08f * pulse), 0, Mathf.Tau, Palette.Paper.Darkened(.2f));
            BoardArt.Arc(this, p, new Vector2(_step, rise) * .26f, 0, Mathf.Tau, Palette.Paper.Darkened(.2f));
        }
        var special = battle.Tiles.FirstOrDefault(t => t.Cell == cell && t.Kind is TileKind.Trap or TileKind.Mine or TileKind.Acid or TileKind.EnemyHazard);
        if (special is not null)
        {
            bool hostile = special.Kind == TileKind.EnemyHazard;
            Color colour = hostile ? Palette.Warning : Palette.Category(CardKind.Board);
            Fill(_step * .3f, new Color(colour, .1f + .08f * pulse));
            Emblems.Draw(this, special.Kind == TileKind.Acid ? Emblem.Corrosion : Emblem.Hazard, new Rect2(p - new Vector2(12, 12), new Vector2(24, 24)), colour);
        }
        if (battle.IsDenied(cell) && !Grid.Terrain.Contains(cell) && !Grid.Cover.ContainsKey(cell)) Cross(.3f, Palette.Muted, 2);

        if (_lanes.Contains(cell) && !_focus.Contains(cell))
        {
            Fill(_step * .1f, new Color(Palette.Warning, .15f));
            this.Outline(Diamond(cell, _step * .1f), new Color(Palette.Warning, .4f));
        }
        if (_focus.Contains(cell))
        {
            Fill(_step * .08f, new Color(Palette.Warning, .2f + .08f * pulse));
            Cross(.1f, Palette.Warning.Lightened(.2f), 2);
        }
        if (_blast.Contains(cell))
        {
            Fill(4, new Color(Palette.Warning, .14f));
            this.Outline(Diamond(cell, 4), Palette.Warning.Lightened(.3f), 2);
        }
        if (_legal.Contains(cell))
        {
            Fill(6, new Color(Palette.Paper, .06f + .06f * pulse));
            this.Outline(Diamond(cell, 6), Palette.Paper, 2);
        }
        if (_attacks.Contains(cell))
        {
            Fill(10, new Color(Palette.Paper, .05f));
            var corner = Diamond(cell, 10);
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = corner[i], next = corner[(i + 1) % 4], previous = corner[(i + 3) % 4];
                DrawPolyline([a.Lerp(previous, .22f), a, a.Lerp(next, .22f)], Palette.Paper, 2, true);
            }
        }
        if (Cursor == cell) this.Outline(Diamond(cell, 3), _faction.Lightened(.3f), 2);
        if (HoverCell == cell || Cursor == cell) this.Tag(cell.ToString(), p.X - 8, p.Y + rise * .5f, Palette.Paper);
    }

    /// <summary>A point on a tile: <paramref name="along"/> runs from the far edge (-1) to the near edge (+1), <paramref name="across"/> from its left side to its right.</summary>
    private Vector2 On(Vector2 p, float along, float across)
        => p + new Vector2(-_step, _step * Slope) * (along * .5f) + new Vector2(_step, _step * Slope) * (across * .5f);

    /// <summary>What the ground is made of. The middle column is always the street; the blocks either side take the zone's surface.</summary>
    private void DrawSurface(Cell cell, Vector2 p, bool street)
    {
        var theme = Style;
        float h = Hash(cell, 11), rise = _step * Slope;
        Color mark = new(Palette.Paper, .26f), dark = new(0, 0, 0, .28f), neon = new(theme.Accent, .55f);
        void Line(float a1, float c1, float a2, float c2, Color colour, float width = 1.5f) => DrawLine(On(p, a1, c1), On(p, a2, c2), colour, width, true);
        if (street)
        {
            switch (theme.Street)
            {
                case StreetStyle.Dirt:
                    Line(-1, -.35f, 1, -.35f, dark, 3);
                    Line(-1, .35f, 1, .35f, dark, 3);
                    if (h > .6f) this.Ellipse(On(p, h - .6f, .05f), new Vector2(_step, rise) * .2f, new Color(.55f, .65f, .75f, .13f));
                    break;
                case StreetStyle.Water:
                    DrawPolygon(Diamond(cell, 2), [new Color(.4f, .9f, .85f, .06f)]);
                    for (int i = 0; i < 3; i++)
                    {
                        float t = Options.ReducedMotion ? i * .5f - .5f : (_now * .3f + i / 3f + h) % 1 * 1.7f - .85f;
                        Line(t - .15f, -.5f + i * .5f, t + .12f, -.5f + i * .5f, new Color(.78f, .97f, .92f, .22f), 2);
                    }
                    Line(-1, -.94f, 1, -.94f, dark, 3);
                    Line(-1, .94f, 1, .94f, dark, 3);
                    break;
                case StreetStyle.Paving or StreetStyle.Tarmac:
                    Line(-.45f, 0, .45f, 0, mark, 2);
                    if (theme.Street == StreetStyle.Tarmac && cell.Y % 3 == 1) DrawPolyline([On(p, .35f, -.3f), On(p, -.05f, 0), On(p, .35f, .3f)], mark, 2, true);
                    break;
                case StreetStyle.Lane:
                    Line(-1, -.8f, 1, -.8f, neon, 2);
                    Line(-1, .8f, 1, .8f, neon, 2);
                    if (cell.Y % 2 == 0) DrawPolyline([On(p, .3f, -.3f), On(p, -.1f, 0), On(p, .3f, .3f)], neon, 2, true);
                    break;
                case StreetStyle.Rails:
                    for (int i = -2; i <= 2; i++) Line(i * .4f, -.62f, i * .4f, .62f, new Color(0, 0, 0, .42f), 3);
                    Line(-1, -.4f, 1, -.4f, new Color("#8a9296"), 2);
                    Line(-1, .4f, 1, .4f, new Color("#8a9296"), 2);
                    break;
                case StreetStyle.Cable:
                    Line(-1, -.12f, 1, -.12f, new Color("#12181c"), 5);
                    Line(-1, .16f, 1, .16f, new Color(theme.Accent, .4f), 1.5f);
                    if (h > .65f) DrawCircle(On(p, 0, .16f), 3, neon);
                    break;
                case StreetStyle.Boulevard:
                    Line(-1, -.06f, 1, -.06f, mark);
                    Line(-1, .06f, 1, .06f, mark);
                    if (cell.Y == Grid.Height - 3)
                        for (int i = -3; i <= 3; i++) Line(-.5f, i * .27f, .5f, i * .27f, mark, _step * .07f);
                    break;
                case StreetStyle.Inlay:
                    foreach (float side in new[] { -.78f, .78f })
                    {
                        Line(-1, side, 1, side, new Color(theme.Accent, .14f), 6);
                        Line(-1, side, 1, side, neon, 1.5f);
                    }
                    break;
                case StreetStyle.Conveyor:
                    for (int i = 0; i < 5; i++)
                    {
                        float t = (i / 5f + (Options.ReducedMotion ? 0 : _now * .22f)) % 1 * 2 - 1;
                        Line(t, -.7f, t, .7f, new Color(0, 0, 0, .38f), 2);
                    }
                    Line(-1, -.76f, 1, -.76f, new Color("#6a5a50"), 3);
                    Line(-1, .76f, 1, .76f, new Color("#6a5a50"), 3);
                    break;
                default:
                    Line(-1, -.7f, 1, -.7f, new Color(Palette.Paper, .35f), 2);
                    Line(-1, .7f, 1, .7f, new Color(Palette.Paper, .35f), 2);
                    this.Outline([On(p, -.3f, 0), On(p, 0, .3f), On(p, .3f, 0), On(p, 0, -.3f)], new Color(Palette.Paper, .14f));
                    break;
            }
            return;
        }
        switch (theme.Street)
        {
            case StreetStyle.Dirt:
                if (h > .5f) for (int i = -1; i <= 1; i++) Line(i * .45f, -.8f, i * .45f, .8f, new Color(0, 0, 0, .18f), 1);
                else this.Ellipse(On(p, h - .25f, .2f), new Vector2(_step, rise) * .22f, new Color(0, 0, 0, .14f));
                break;
            case StreetStyle.Water:
                if (h > .62f) for (int i = -2; i <= 2; i++) Line(-.3f, i * .14f, .3f, i * .14f, new Color(0, 0, 0, .35f), 1.5f);
                else Line(-.5f, .3f, .2f, .3f, new Color(1, 1, 1, .05f), 3);
                break;
            case StreetStyle.Paving or StreetStyle.Boulevard:
                Line(-1, 0, 1, 0, new Color(0, 0, 0, .2f), 1);
                Line(0, -1, 0, 1, new Color(0, 0, 0, .2f), 1);
                break;
            case StreetStyle.Lane:
                if (h > .55f)
                    foreach (var (a, c) in new[] { (-.7f, -.7f), (-.7f, .7f), (.7f, -.7f), (.7f, .7f) })
                        DrawPolyline([On(p, a * .6f, c), On(p, a, c), On(p, a, c * .6f)], new Color(theme.Accent, .35f), 1.5f, true);
                break;
            case StreetStyle.Rails:
                if (Math.Abs(cell.X - Grid.Width / 2) == 1)
                    for (int i = -4; i <= 4; i++) DrawCircle(On(p, i * .2f, cell.X < Grid.Width / 2 ? .82f : -.82f), 1.4f, new Color(theme.Accent, .5f));
                break;
            case StreetStyle.Cable:
                if (h > .6f) { Line(-.8f, -.5f, .6f, .4f, new Color("#12181c"), 2); DrawCircle(On(p, .6f, .4f), 2, new Color(theme.Accent, .5f)); }
                break;
            case StreetStyle.Inlay:
                Line(-.6f, -.3f, -.1f, -.6f, new Color(1, 1, 1, .07f), 4);
                break;
            case StreetStyle.Tarmac:
                if (h > .72f) this.Centered(((int)(h * 90)).ToString("00"), p.X, p.Y + 4, 10, new Color(Palette.Paper, .18f), Palette.Mono);
                break;
            case StreetStyle.Conveyor:
                foreach (var (a, c) in new[] { (-.6f, 0f), (.6f, 0f), (0f, -.6f), (0f, .6f) }) DrawCircle(On(p, a, c), 1.5f, new Color(0, 0, 0, .4f));
                break;
            default:
                this.Outline(Diamond(cell, _step * .18f), new Color(theme.Accent, .13f));
                break;
        }
    }

    private void DrawOccupants(Cell cell, Vector2 p, List<(Enemy Enemy, Vector2 At)> badges)
    {
        var battle = Battle;
        var theme = Style;
        bool command = battle.Phase == Phase.Command;
        bool cover = Grid.Cover.TryGetValue(cell, out int coverHp);
        bool lingering = _lingering.TryGetValue(cell, out var late) && _now < late.Until;
        if (Grid.Terrain.Contains(cell))
        {
            if (Flat) Label("BUILDING", p, Palette.Muted);
            else { Place(p, PropScale); BoardArt.Structure(this, theme.Structure, Hash(cell, 3), theme.Accent, _now); Unplace(); }
        }
        else if (theme.Lamps && !Flat && !cover && cell.X == Grid.Width / 2 + 1 && cell.Y % 2 == 1)
        {
            Place(On(p, 0, -.8f), PropScale);
            BoardArt.Lamp(this, theme.Accent, _now, Hash(cell, 7));
            Unplace();
        }
        if (cover || lingering)
        {
            bool fuel = cover ? Grid.Volatile.ContainsKey(cell) : late.Fuel;
            string plate = !cover ? "" : fuel ? $"FUEL {Grid.Volatile[cell]}" : $"COV {coverHp}";
            if (!Flat)
            {
                Place(p, PropScale);
                if (fuel) BoardArt.FuelCell(this, _now + Hash(cell) * 5); else BoardArt.Cover(this, theme.Cover, cover ? coverHp : 1);
                Unplace();
            }
            if (plate.Length > 0)
                this.Centered(plate, p.X, p.Y + (Flat ? 4 : _step * .38f), 10, fuel ? Palette.Warning.Lightened(.35f) : Palette.Paper, Palette.Mono);
        }
        if (Grid.Features.TryGetValue(cell, out var feature))
        {
            bool held = feature == FeatureKind.Uplink && (cell == battle.CommanderCell || battle.Troops.Any(t => t.Cell == cell));
            if (Flat) Label(feature == FeatureKind.Cache ? "CACHE" : held ? "UPLINK ON" : "UPLINK", p + new Vector2(0, -13), _faction.Lightened(.5f));
            else
            {
                Place(p, PropScale);
                if (feature == FeatureKind.Cache) BoardArt.Cache(this, _now, _faction); else BoardArt.Uplink(this, _now, held, _faction);
                Unplace();
            }
        }
        if (battle.Tiles.FirstOrDefault(t => t.Cell == cell && t.IsRelay) is { } relay)
        {
            if (Flat) Label(relay.Kind == TileKind.FireRelay ? "FIRE RELAY" : "AEGIS RELAY", p + new Vector2(0, 13), Palette.Category(CardKind.Board).Lightened(.3f));
            else { Place(p, PropScale); BoardArt.Relay(this, _now, relay.Kind == TileKind.FireRelay); Unplace(); }
        }

        if (cell == battle.CommanderCell)
        {
            Vector2 foot = DrawPiece("hq", cell, "HQ", UnitFigure.Heavy, false, true, EnemyLook.Standard, battle.OrganisationHp, _screen.MaxHp, battle.OrganisationBlock,
                _screen.CommanderSelected, command && battle.CommanderMoveReady ? 1 : 0, 0, false);
            if (Flat) return;
            this.Centered("HQ", foot.X, foot.Y - 78 * UnitScale, 13, Palette.Paper, Palette.Bold);
            if (battle.RawThreat is > 0 and var threat)
            {
                var tag = new Rect2(foot.X - 48, foot.Y - 110 * UnitScale, 96, 18);
                this.Box(tag, new Color(Palette.Ink, .9f), Palette.Warning);
                this.Centered($"INCOMING {threat}", foot.X, tag.Position.Y + 13, 11, Palette.Warning.Lightened(.25f), Palette.Mono);
            }
        }
        if (battle.Troops.FirstOrDefault(t => t.Cell == cell) is { } troop)
        {
            Vector2 foot = DrawPiece("t" + troop.Card.Id, cell, troop.Piece.Name, BoardArt.FigureOf(troop.Kind), false, false, EnemyLook.Standard, troop.Hp, troop.MaxHp, troop.Block,
                troop.Card.Id == _screen.SelectedTroop, command ? troop.MovesLeft : 0, troop.ExtraAttacks, troop.Card.Upgraded);
            if (troop.MarkTurns > 0 && !Flat) this.Tag("MARKED", foot.X - 20, foot.Y - 70 * UnitScale, Palette.Warning);
        }
        if (battle.Enemies.FirstOrDefault(e => e.Cell == cell) is { } enemy)
        {
            Vector2 foot = DrawPiece("e" + enemy.Id, cell, enemy.Definition.Name, BoardArt.FigureOf(enemy.Definition), true, false, enemy.Definition.Look, enemy.Hp,
                Math.Max(enemy.Hp, enemy.Definition.Hp), enemy.Block, enemy.Id == _screen.SelectedEnemy, 0, 0, false);
            if (!Flat) badges.Add((enemy, foot + new Vector2(0, -80 * UnitScale * Stature(enemy.Definition.Look))));
        }
    }

    /// <summary>Bosses and walkers stand taller than the rank and file.</summary>
    private static float Stature(EnemyLook look) => look is EnemyLook.Boss or EnemyLook.Walker ? 1.28f : 1;

    private Vector2 DrawPiece(string key, Cell cell, string name, UnitFigure figure, bool hostile, bool commander, EnemyLook look, int hp, int maxHp, int block,
        bool selected, int moves, int extra, bool star)
    {
        Vector2 foot = _screen.UnitPosition(key, cell);
        if (Flat)
        {
            if (selected) this.Outline(Diamond(cell, 8), Palette.Paper, 2);
            this.Centered(name, foot.X, foot.Y + (commander ? -2 : 4), commander ? 15 : 11,
                hostile ? Palette.Warning.Lightened(.2f) : commander ? Palette.Paper : _faction.Lightened(.5f), Palette.Bold);
            this.Centered($"{hp}" + (block > 0 ? $" +{block}" : ""), foot.X, foot.Y + 16, 10, Palette.Muted, Palette.Mono);
            return foot;
        }
        float alpha = 1, drop = 0;
        if (_arrivals.TryGetValue(key, out float landed))
        {
            float t = Mathf.Clamp((_now - landed) / .22f, 0, 1);
            drop = (1 - t) * (1 - t) * 54;
            alpha = .3f + .7f * t;
            if (t >= 1) _arrivals.Remove(key);
        }
        float flash = _struck.TryGetValue(cell, out float hit) ? Mathf.Clamp(1 - (_now - hit) / .24f, 0, 1) : 0;
        if (HoverCell == cell && flash < .12f) flash = .12f;
        Vector2 jolt = new(Mathf.Sin(_now * 90) * 2.5f * Mathf.Max(0, flash - .12f), -drop);
        Place(foot + jolt, UnitScale * Stature(look));
        BoardArt.Unit(this, figure, hostile, commander, hostile ? Style.Accent : _faction, _now + (key.GetHashCode() & 255) / 40f, flash, alpha, selected, look);
        Unplace();
        Place(foot + jolt, UnitScale);
        BoardArt.Status(this, hp, maxHp, block, hostile ? Palette.Muted : _faction.Lightened(.3f), moves, extra, star);
        Unplace();
        return foot;
    }

    private void DrawGhosts()
    {
        if (Flat) return;
        foreach (var ghost in _ghosts)
        {
            float age = _now - ghost.FadeAt, t = Mathf.Clamp(age / .45f, 0, 1);
            if (age >= 0 && Options.ReducedMotion) continue;
            Place(ghost.Foot + new Vector2(0, t * 8), UnitScale * Stature(ghost.Look));
            BoardArt.Unit(this, ghost.Figure, ghost.Hostile, ghost.Commander, ghost.Hostile ? Style.Accent : _faction, _now, age < 0 ? 0 : 1 - t, 1 - t, false, ghost.Look);
            Unplace();
        }
    }

    // ---- Reserves: recruits waiting beside the field --------------------------------------------------------

    private static Rect2 ReserveRect(int index) => new(16 + index / 5 * 158, 46 + index % 5 * 84, 150, 76);

    /// <summary>Where a waiting recruit stands, in this view's coordinates. Used by the smoke runner to click it.</summary>
    public Rect2 RecruitRect(int recruitId)
    {
        for (int i = 0; i < Battle.Reserve.Count; i++)
            if (Battle.Reserve[i].Id == recruitId) return ReserveRect(i);
        return default;
    }

    private int? RecruitAt(Vector2 point)
    {
        for (int i = 0; i < Battle.Reserve.Count; i++)
            if (ReserveRect(i).HasPoint(point)) return Battle.Reserve[i].Id;
        return null;
    }

    private void DrawReserves()
    {
        var battle = Battle;
        if (battle.Reserve.Count == 0) return;
        this.Tag("RESERVES", 16, 36, Palette.Muted);
        bool deploying = _screen.SelectedCard is { } order && battle.Hand.Contains(order) && battle.GetCard(order).Definition.Effect == EffectKind.Deploy;
        for (int i = 0; i < battle.Reserve.Count; i++)
        {
            var recruit = battle.Reserve[i];
            var piece = Content.Pieces[recruit.Definition.Piece!.Value];
            var rect = ReserveRect(i);
            bool selected = _screen.SelectedRecruit == recruit.Id, hover = HoverRecruit == recruit.Id;
            bool ready = battle.Phase == Phase.Command && battle.Ap >= recruit.Definition.Cost;
            float pulse = deploying && ready && !selected && !Options.ReducedMotion ? .5f + .5f * Mathf.Sin(_now * 5) : 0;
            Color edge = selected ? Palette.Paper : hover ? _faction.Lightened(.45f) : _faction.Darkened(.25f).Lerp(Palette.Paper, pulse * .7f);
            this.Box(rect, new Color(selected || hover ? Palette.Raised : Palette.Panel, .92f), edge);
            if (selected) DrawRect(rect.Grow(1), Palette.Paper, false, 2);
            DrawRect(new Rect2(rect.Position, new Vector2(3, rect.Size.Y)), ready ? _faction.Lightened(.2f) : Palette.Line);
            DrawSetTransform(rect.Position + new Vector2(30, 60), 0, new Vector2(.72f, .72f));
            BoardArt.Unit(this, BoardArt.FigureOf(recruit.Definition.Piece.Value), false, false, _faction, _now + i, 0, ready ? 1 : .45f);
            DrawSetTransform(Vector2.Zero);
            float x = rect.Position.X + 58, y = rect.Position.Y;
            this.Text(recruit.Name, x, y + 24, 13, ready ? Palette.Paper : Palette.Muted, Palette.Bold);
            this.Tag($"{piece.Hp + (recruit.Upgraded ? 2 : 0)} HP  {piece.Damage + (recruit.Upgraded ? 1 : 0)} ATK", x, y + 43, Palette.Muted);
            this.Tag($"{recruit.Definition.Cost} AP  {piece.ActionName}", x, y + 61, ready ? _faction.Lightened(.45f) : Palette.Muted.Darkened(.3f));
        }
    }

    // ---- Order previews -------------------------------------------------------------------------------------

    private void Reticle(Vector2 centre, Color colour, float size = 1)
    {
        float radius = 15 * size * UnitScale, spin = Options.ReducedMotion ? 0 : _now * 1.2f;
        for (int i = 0; i < 4; i++)
            BoardArt.Arc(this, centre, new Vector2(radius, radius), spin + i * Mathf.Pi / 2, spin + i * Mathf.Pi / 2 + .9f, colour, 2);
        DrawCircle(centre, 1.5f, colour);
    }

    /// <summary>
    /// What will happen when the turn ends: the path to the hovered tile and who the piece could fire on from there,
    /// and for the selected piece (or every piece, once the discard is being chosen) the default action it will take.
    /// </summary>
    private void DrawPreviews(Troop? selected, Cell? pointed, Enemy? inspected, Intent? plan)
    {
        var battle = Battle;
        float scale = UnitScale;
        if (pointed is { } outlined) this.Outline(Diamond(outlined, 3), Palette.Paper, 2);

        Cell? origin = _screen.CommanderSelected ? battle.CommanderCell : selected?.Cell;
        if (_unitOrders && origin is { } start && HoverCell is { } hover && _legal.Contains(hover))
        {
            Vector2 a = CellPoint(start), b = CellPoint(hover);
            DrawDashedLine(a, b, Palette.Paper, 2, 7);
            int climb = Grid.Level(hover) - Grid.Level(start);
            string note = climb > 0 ? $"CLIMB TO L{Grid.Level(hover)}" : climb < 0 ? $"DOWN TO L{Grid.Level(hover)}" :
                Grid.Features.TryGetValue(hover, out var feature) ? feature == FeatureKind.Cache ? "TAKE CACHE" : "HOLD UPLINK" : "MOVE";
            this.Centered(note, b.X, b.Y - 10, 11, Palette.Paper, Palette.Mono);
            if (selected is not null)
                foreach (var target in battle.AttackCells(selected.Kind, hover))
                    if (battle.Enemies.Any(e => e.Cell == target) || Grid.Cover.ContainsKey(target))
                        Reticle(CellPoint(target) + new Vector2(0, -20 * scale), new Color(Palette.Paper, .5f), .7f);
        }

        IEnumerable<Troop> acting = selected is not null ? [selected] : battle.Phase == Phase.Discard ? battle.Troops : [];
        foreach (var troop in acting)
        foreach (var target in battle.AttackCells(troop.Kind, troop.Cell))
        {
            Vector2 at = CellPoint(target);
            if (battle.Enemies.FirstOrDefault(e => e.Cell == target) is { } enemy)
            {
                Reticle(at + new Vector2(0, -24 * scale), Palette.Paper);
                this.Centered($"-{battle.PreviewAttack(troop, enemy).Damage}", at.X + 30 * scale, at.Y - 46 * scale, 14, Palette.Paper, Palette.Bold);
            }
            else if (Grid.Cover.ContainsKey(target) && !battle.HoldsFire(target)) Reticle(at + new Vector2(0, -16 * scale), Palette.Paper.Darkened(.2f), .8f);
            else if (Grid.Volatile.ContainsKey(target)) this.Centered("HOLDING FIRE", at.X, at.Y - 56 * PropScale, 11, Palette.Muted, Palette.Mono);
        }
        foreach (var fuel in Grid.Volatile.Where(v => v.Key == pointed || _attacks.Contains(v.Key) && !battle.HoldsFire(v.Key)))
        {
            Vector2 at = CellPoint(fuel.Key);
            this.Centered($"BLAST {fuel.Value}", at.X, at.Y - 56 * PropScale, 12, Palette.Warning.Lightened(.35f), Palette.Bold);
        }

        if (inspected is not null && plan?.MoveTo is { } destination)
        {
            Vector2 from = CellPoint(inspected.Cell), to = CellPoint(destination);
            DrawDashedLine(from, to, Palette.Warning, 2, 6);
            this.Outline(Diamond(destination, 8), Palette.Warning, 2);
            this.Centered("MOVE", to.X, to.Y - 8, 11, Palette.Warning, Palette.Mono);
        }
    }

    private void DrawIntent(Enemy enemy, Intent intent, Vector2 p)
    {
        Emblem icon = enemy.Jammed > 0 ? Emblem.Jam : enemy.Step.Kind switch
        {
            EnemyActionKind.Attack => Emblem.Battle, EnemyActionKind.Push => Emblem.Move,
            EnemyActionKind.Reinforce => Emblem.Shield, EnemyActionKind.Mark => Emblem.Mark,
            EnemyActionKind.Command => Emblem.Boss, EnemyActionKind.Summon => Emblem.Summon,
            EnemyActionKind.Repair => Emblem.Heal, EnemyActionKind.Rest => Emblem.Rest,
            EnemyActionKind.Scramble => Emblem.Jam, EnemyActionKind.Pilfer => Emblem.Deck, _ => Emblem.Hazard
        };
        bool aimed = enemy.Jammed == 0 && intent.Cells.Contains(Battle.CommanderCell) && enemy.Step.Kind is EnemyActionKind.Attack or EnemyActionKind.Push;
        this.Box(new Rect2(p - new Vector2(22, 14), new Vector2(44, 25)), Palette.Ink, aimed ? Palette.Warning : Palette.Line);
        Emblems.Draw(this, icon, new Rect2(p - new Vector2(23, 15), new Vector2(28, 28)), enemy.Jammed > 0 ? Palette.Muted : Palette.Warning.Lightened(.15f));
        if (intent.Power is { } power)
            this.Text((enemy.Step.Kind is EnemyActionKind.Reinforce or EnemyActionKind.Repair ? "+" : "") + power, p.X + 1, p.Y + 5, 12, Palette.Paper, Palette.Mono);
        else if (!intent.Observed) this.Text("?", p.X + 4, p.Y + 5, 12, Palette.Muted, Palette.Mono);
        float x = p.X - 34;
        void Status(Emblem emblem, int amount, Color colour)
        {
            if (amount <= 0) return;
            Emblems.Draw(this, emblem, new Rect2(x, p.Y - 38, 18, 18), colour);
            this.Text($"{amount}", x + 18, p.Y - 24, 12, Palette.Paper, Palette.Mono);
            x += 34;
        }
        Status(Emblem.Mark, enemy.Mark, Palette.Category(CardKind.Action));
        Status(Emblem.Corrosion, enemy.Corrosion, Palette.Category(CardKind.Troop));
        Status(Emblem.Shield, enemy.Block, Palette.Category(CardKind.Block));
    }

    /// <summary>Damage numbers, and the cyan and amber link that is reserved for combinations.</summary>
    private void DrawImpacts()
    {
        bool reduced = Options.ReducedMotion;
        float intensity = Options.ComboIntensity, scale = UnitScale;
        foreach (var effect in _screen.Effects)
        {
            float age = _screen.EffectClock - effect.Start;
            var impact = effect.Impact;
            if (age < 0 || age > 1.8f || impact.Kind is not (ImpactKind.Hit or ImpactKind.Chip or ImpactKind.Break)) continue;
            Vector2 from = CellPoint(impact.From) + new Vector2(0, -26 * scale), to = CellPoint(impact.To) + new Vector2(0, -25 * scale);
            float alpha = Mathf.Clamp(1 - (age - .6f) / 1.2f, 0, 1);
            bool combo = impact.Combos.Length > 0;
            if (combo && intensity > 0)
            {
                if (reduced) this.Outline(Diamond(impact.To, 3), new Color(Palette.Cyan, alpha * intensity), 2);
                else
                {
                    float glow = alpha * intensity;
                    DrawLine(from, to, new Color(Palette.Cyan, glow * .1f), 14, true);
                    DrawLine(from, to, new Color(Palette.Cyan, glow * .7f), 2, true);
                    DrawArc(to, 18 + age * 33, 0, Mathf.Tau, 48, new Color(Palette.Amber, glow * .65f), 2, true);
                    for (int i = 0; i < 9; i++)
                    {
                        Vector2 direction = Vector2.FromAngle(i * Mathf.Tau / 9);
                        DrawLine(to + direction * (20 + age * 34), to + direction * (25 + age * 42), new Color(i % 2 == 0 ? Palette.Cyan : Palette.Amber, glow), 2, true);
                    }
                }
            }
            bool terrain = impact.Kind is ImpactKind.Chip or ImpactKind.Break;
            float pop = reduced ? 1 : 1 + .5f * Mathf.Clamp(1 - age / .16f, 0, 1);
            int size = Mathf.RoundToInt((combo ? 27 : terrain ? 13 : 17) * pop);
            Color colour = combo ? Palette.Amber : terrain ? Palette.Muted : impact.Hostile ? Palette.Warning.Lightened(.2f) : Palette.Paper;
            float x = to.X + 14 * scale, y = to.Y - 20 * scale - (reduced ? 0 : age * 13);
            this.Text($"-{impact.Damage}", x + 1, y + 1, size, new Color(0, 0, 0, alpha * .8f), Palette.Bold);
            this.Text($"-{impact.Damage}", x, y, size, new Color(colour, alpha), Palette.Bold);
        }
    }

    // ---- Overlay text ---------------------------------------------------------------------------------------

    /// <summary>One line at the foot of the board: the current prompt, or what the tile under the pointer does.</summary>
    private void DrawHint(Cell? pointed)
    {
        string hint = _screen.Hint.Length > 0 ? _screen.Hint : pointed is { } cell && Notable(cell) ? Describe(cell) : "";
        if (hint.Length == 0) return;
        if (hint.Length > 150) hint = hint[..150] + "...";
        float width = Mathf.Min(Size.X - 40, Palette.Regular.GetStringSize(hint, fontSize: Palette.Size(14)).X + 28);
        DrawRect(new Rect2(Size.X / 2 - width / 2, Size.Y - 32, width, 24), new Color(Palette.Ink, .82f));
        this.Centered(hint, Size.X / 2, Size.Y - 15, 14, _screen.Hint.Length > 0 ? Palette.Paper : Palette.Muted);
    }

    private bool Notable(Cell cell) => Grid.Level(cell) > 0 || !Grid.Accessible(cell) || Grid.Hazards.ContainsKey(cell) || Grid.Features.ContainsKey(cell) ||
        Grid.Ramps.Any(r => r.From == cell) || Battle.Tiles.Any(t => t.Cell == cell);

    private string Describe(Cell cell)
    {
        string text = $"{cell} / level {Grid.Level(cell)}";
        if (Grid.Walls.Contains(cell)) text += " / building: blocks movement and fire, not intel";
        if (Grid.Volatile.TryGetValue(cell, out int blast))
            text += $" / fuel cell ({Grid.Cover[cell]} HP): destroy it to deal {blast} to everything within 1 cell, both sides";
        else if (Grid.Cover.TryGetValue(cell, out int hp)) text += $" / destructible cover: {hp} HP";
        if (Grid.Features.TryGetValue(cell, out var feature))
            text += feature == FeatureKind.Cache ? " / supply cache: the first friendly piece here gains 1 AP and draws a card"
                : " / uplink: every enemy plan is revealed while a friendly piece stands here";
        if (Grid.Hazards.TryGetValue(cell, out int power)) text += $" / {Style.Hazard.ToLowerInvariant()}: {power} damage on entry and at enemy-phase start";
        if (Grid.Ramps.Any(r => r.From == cell)) text += " / ramp: connects adjacent levels";
        if (Grid.Level(cell) > 0) text += $" / ranged fire +2 per level above its target; a shove off the edge is a {Combat.FallDamage}-damage fall per level";
        if (Grid.Deployment.Contains(cell)) text += " / deployment zone";
        foreach (var tile in Battle.Tiles.Where(t => t.Cell == cell)) text += tile.IsRelay
            ? $" / {tile.Kind} +{tile.Power} online until disrupted" : $" / {tile.Kind} ({tile.Duration} phases)";
        return text;
    }

    /// <summary>A plate across the board once the fight is decided, after the last effects have played.</summary>
    private void DrawOutcome()
    {
        if (Battle.Phase is not (Phase.Victory or Phase.Defeat)) { _outcomeAt = -1; return; }
        if (_outcomeAt < 0) _outcomeAt = _now + .7f;
        float t = Options.ReducedMotion ? (_now >= _outcomeAt ? 1 : 0) : Mathf.Clamp((_now - _outcomeAt) / .4f, 0, 1);
        if (t <= 0) return;
        bool won = Battle.Phase == Phase.Victory;
        Color tone = won ? _faction.Lightened(.45f) : Palette.Warning;
        float y = Size.Y * .4f, height = 88;
        DrawRect(new Rect2(0, y, Size.X, height), new Color(Palette.Ink, .86f * t));
        DrawRect(new Rect2(0, y, Size.X * t, 2), tone);
        DrawRect(new Rect2(Size.X * (1 - t), y + height - 2, Size.X * t, 2), tone);
        this.Centered(won ? "SECTOR SECURED" : "COMMAND LOST", Size.X / 2, y + 42, 30, new Color(Palette.Paper, t), Palette.Bold);
        this.Centered(won ? "Claim the sector to collect your reward." : "The organisation has fallen. Open the final report.",
            Size.X / 2, y + 68, 15, new Color(Palette.Muted, t));
    }

    /// <summary>Top-centre banner, between the reserves and the dossier: the latest combination, otherwise the turn notice.</summary>
    private void DrawBanner()
    {
        float width = Mathf.Clamp(Size.X * .3f, 300, 440);
        var box = new Rect2(Size.X / 2 - width / 2, 10, width, 58);
        var latest = _screen.Effects.LastOrDefault(e => e.Impact.Combos.Length > 0 && _screen.EffectClock >= e.Start);
        if (latest is not null)
        {
            float alpha = Mathf.Clamp(1 - (_screen.EffectClock - latest.Start - .8f), 0, 1);
            string links = string.Join(" + ", latest.Impact.Combos);
            int size = Palette.Bold.GetStringSize(links, fontSize: Palette.Size(22)).X > width - 130 ? 15 : 22;
            this.Box(box, new Color(Palette.Ink, .96f), new Color(Palette.Cyan, alpha * .65f));
            this.Tag(latest.Impact.Hostile ? "HOSTILE COMBINATION" : "LINK CONFIRMED", box.Position.X + 16, box.Position.Y + 19,
                new Color(latest.Impact.Hostile ? Palette.Amber : Palette.Cyan, alpha));
            this.Text(links, box.Position.X + 16, box.Position.Y + 45, size, new Color(Palette.Paper, alpha), Palette.Bold);
            this.Text($"{latest.Impact.Damage} DMG", box.End.X - 110, box.Position.Y + 38, 20, new Color(Palette.Amber, alpha), Palette.Mono);
        }
        else if (_screen.NoticeTime > 0 && Battle.Phase is not (Phase.Victory or Phase.Defeat))
        {
            this.Box(box, Palette.Ink, Palette.Line);
            this.Text(_screen.NoticeTitle, box.Position.X + 16, box.Position.Y + 26, 20, Palette.Paper, Palette.Bold);
            this.Text(_screen.NoticeDetail, box.Position.X + 16, box.Position.Y + 48, 14, Palette.Muted);
        }
    }
}
