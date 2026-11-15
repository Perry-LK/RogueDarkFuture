using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>
/// The dimetric battlefield: tiles, terrain, pieces, intents and combo feedback. Custom-drawn every frame.
/// It owns no game state; it reads the fight and the current selection from <see cref="CombatScreen"/>
/// and reports clicks back to it.
/// </summary>
public partial class BoardView : Control
{
    private const float Slope = 31f / 63f;
    private enum Figure { Light, Rifle, Heavy, Drone }

    private CombatScreen _screen = null!;
    private Vector2 _mouse = new(-9999, -9999);

    public Cell? HoverCell { get; private set; }
    public Enemy? HoverEnemy { get; private set; }
    public Cell? Cursor { get; set; }
    public Vector2 Impulse { get; set; }

    public static BoardView Create(CombatScreen screen)
    {
        var view = new BoardView { Name = "board", _screen = screen, ClipContents = true };
        view.MouseExited += () => view._mouse = new Vector2(-9999, -9999);
        return view;
    }

    private Combat Battle => _screen.Battle;
    private Board Grid => Battle.Board;
    private Settings Options => _screen.Options;
    private float Step => Mathf.Min(70, Mathf.Min((Size.X - 60) / (Grid.Width + Grid.Height), (Size.Y - 150) / ((Grid.Width + Grid.Height) * Slope)));

    public Vector2 CellPoint(Cell cell)
    {
        float step = Step, rise = step * Slope;
        var origin = new Vector2(Size.X / 2 + (Grid.Height - Grid.Width) * step / 2,
            (Size.Y - ((Grid.Width + Grid.Height) * rise + 110)) / 2 + rise + 80);
        return origin + new Vector2((cell.X - cell.Y) * step, (cell.X + cell.Y) * rise - Grid.Level(cell) * 18) + Impulse;
    }

    private Vector2[] Diamond(Cell cell, float inset = 0)
    {
        Vector2 p = CellPoint(cell);
        float step = Step, rise = step * Slope;
        return [p + new Vector2(0, -rise + inset / 2), p + new Vector2(step - inset, 0), p + new Vector2(0, rise - inset / 2), p + new Vector2(-step + inset, 0)];
    }

    private static Rect2 Sprite(Vector2 foot) => new(foot - new Vector2(24, 92), new Vector2(48, 108));

    /// <summary>The cell under a point: standing pieces and cover first, then the tile diamonds, front to back.</summary>
    public Cell? CellAt(Vector2 point)
    {
        var ordered = Grid.Cells.OrderByDescending(c => c.X + c.Y).ThenByDescending(c => c.X).ToArray();
        foreach (var cell in ordered)
            if ((Battle.IsOccupied(cell) || Grid.Cover.ContainsKey(cell)) && Sprite(CellPoint(cell)).HasPoint(point)) return cell;
        foreach (var cell in ordered)
            if (Geometry2D.IsPointInPolygon(point, Diamond(cell))) return cell;
        return null;
    }

    public override void _Process(double delta)
    {
        HoverCell = CellAt(_mouse);
        HoverEnemy = Battle.Enemies.LastOrDefault(e => Sprite(CellPoint(e.Cell)).HasPoint(_mouse));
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
            else if (click.ButtonIndex == MouseButton.Left && CellAt(click.Position) is { } cell) { Cursor = null; _screen.ClickCell(cell); }
        }
    }

    public override void _Draw()
    {
        var battle = Battle;
        HashSet<Cell> legal = [], attacks = [];
        Troop? selected = battle.Troops.FirstOrDefault(t => t.Card.Id == _screen.SelectedTroop);
        if (battle.Phase == Phase.Cards && _screen.AbilityArmed) legal = battle.AbilityTargets();
        else if (battle.Phase == Phase.Cards && _screen.SelectedSupply is { } slot) legal = battle.SupplyTargets(slot);
        else if (battle.Phase == Phase.Cards && _screen.SelectedCard is { } cardId) legal = battle.CardTargets(cardId);
        else if (selected is not null)
        {
            legal = battle.LegalMoves(selected);
            attacks = battle.AttackCells(selected.Kind, selected.Cell);
        }
        Enemy? inspected = HoverEnemy ?? battle.Enemies.FirstOrDefault(e => e.Id == _screen.SelectedEnemy);
        var threats = inspected is not null ? battle.GetIntent(inspected).Cells : new HashSet<Cell>();
        var ordered = Grid.Cells.OrderBy(c => c.X + c.Y).ThenBy(c => c.X).ToArray();
        Color faction = Palette.Faction(_screen.Faction);

        foreach (var cell in ordered)
        {
            var p = CellPoint(cell);
            var diamond = Diamond(cell);
            var skirt = diamond.Select(v => v + new Vector2(0, 12)).ToArray();
            DrawPolygon(skirt, [new Color("#090d0f")]);
            this.Outline(skirt, Palette.Line.Darkened(.55f));
            bool hover = HoverCell == cell || Cursor == cell;
            Color tile = new Color(_screen.Act switch { 1 => "#222c31", 2 => "#292b29", 3 => "#202c35", 4 => "#292d33", _ => "#1c2c30" })
                .Darkened((cell.X + cell.Y) % 2 == 0 ? 0 : .08f);
            if (Grid.Deployment.Contains(cell)) tile = tile.Lightened(.035f);
            if (hover) tile = tile.Lightened(.055f);
            DrawPolygon(diamond, [tile]);
            this.Outline(diamond, Palette.Line);
            DrawTerrainDetail(cell, p);
            if (Grid.Deployment.Contains(cell))
            {
                var inner = Diamond(cell, 9);
                DrawLine(inner[2], inner[2].Lerp(inner[1], .3f), faction.Darkened(.25f), 2);
                DrawLine(inner[2], inner[2].Lerp(inner[3], .3f), faction.Darkened(.25f), 2);
            }
            if (threats.Contains(cell))
            {
                DrawLine(p + new Vector2(-6, -3), p + new Vector2(6, 3), Palette.Warning, 2);
                DrawLine(p + new Vector2(-6, 3), p + new Vector2(6, -3), Palette.Warning, 2);
            }
            if (battle.Tiles.Any(t => t.Cell == cell && t.Kind == TileKind.Exposed))
            {
                DrawArc(p, 17, 0, Mathf.Tau, 24, Palette.Paper.Darkened(.25f), 1, true);
                DrawArc(p, 11, 0, Mathf.Tau, 24, Palette.Paper.Darkened(.25f), 1, true);
            }
            var special = battle.Tiles.FirstOrDefault(t => t.Cell == cell && t.Kind is TileKind.Trap or TileKind.Mine or TileKind.Acid or TileKind.EnemyHazard);
            if (special is not null)
            {
                bool hostile = special.Kind == TileKind.EnemyHazard;
                Emblems.Draw(this, special.Kind == TileKind.Acid ? Emblem.Corrosion : Emblem.Hazard,
                    new Rect2(p - new Vector2(12, 12), new Vector2(24, 24)), hostile ? Palette.Warning : Palette.Category(CardKind.Board));
            }
            if (battle.IsDenied(cell) && !Grid.Terrain.Contains(cell) && !Grid.Cover.ContainsKey(cell))
            {
                DrawLine(p + new Vector2(-20, -10), p + new Vector2(20, 10), Palette.Muted, 2);
                DrawLine(p + new Vector2(-20, 10), p + new Vector2(20, -10), Palette.Muted, 2);
            }
            if (legal.Contains(cell)) this.Outline(Diamond(cell, 6), Palette.Paper, 2);
            if (attacks.Contains(cell))
            {
                DrawLine(p + new Vector2(-12, -6), p + new Vector2(-12, 0), Palette.Paper, 2);
                DrawLine(p + new Vector2(12, 0), p + new Vector2(12, 6), Palette.Paper, 2);
            }
            if (Cursor == cell) this.Outline(Diamond(cell, 3), faction.Lightened(.3f), 2);
            if (hover) this.Tag(cell.ToString(), p.X - 8, p.Y + 18, Palette.Paper);
        }

        foreach (var cell in ordered)
        {
            var p = CellPoint(cell);
            if (Grid.Terrain.Contains(cell)) DrawObstacle(p);
            if (Grid.Cover.TryGetValue(cell, out int coverHp))
            {
                DrawObstacle(p);
                this.Centered($"{coverHp}", p.X, p.Y - 26, 12, faction.Lightened(.2f), Palette.Mono);
            }
            if (battle.Troops.FirstOrDefault(t => t.Cell == cell) is { } troop)
            {
                Vector2 foot = _screen.UnitPosition("t" + troop.Card.Id, cell);
                DrawUnit(foot, FigureOf(troop.Kind), false, faction, troop.Hp, troop.MaxHp, troop.Block,
                    troop.Card.Id == _screen.SelectedTroop, battle.Phase == Phase.Movement ? troop.MovesLeft : 0, troop.Card.Upgraded);
                if (troop.MarkTurns > 0) this.Tag("MARKED", foot.X - 20, foot.Y - 63, Palette.Warning);
            }
            if (battle.Enemies.FirstOrDefault(e => e.Cell == cell) is { } enemy)
            {
                Vector2 foot = _screen.UnitPosition("e" + enemy.Id, cell);
                DrawUnit(foot, FigureOf(enemy.Definition), true, Palette.Muted, enemy.Hp, Math.Max(enemy.Hp, enemy.Definition.Hp), enemy.Block,
                    enemy.Id == _screen.SelectedEnemy, 0, enemy.Definition.Hp >= 40);
                DrawIntent(enemy, foot + new Vector2(0, -77));
            }
        }

        if (inspected is not null && battle.GetIntent(inspected).MoveTo is { } destination)
        {
            Vector2 from = CellPoint(inspected.Cell), to = CellPoint(destination);
            DrawLine(from, to, Palette.Warning, 2, true);
            this.Outline(Diamond(destination, 8), Palette.Warning, 2);
            this.Centered("MOVE", to.X, to.Y - 8, 11, Palette.Warning, Palette.Mono);
        }
        if (battle.Danger && Options.ThreatOverlay)
            DrawRect(new Rect2(Vector2.Zero, Size).Grow(-2), new Color(.5f, .16f, .13f, .3f), false, 2);

        DrawHeader();
        DrawImpacts();
        DrawBanner();
    }

    private void DrawHeader()
    {
        var battle = Battle;
        this.Text(_screen.SiteName, 14, 30, 22, Palette.Paper, Palette.Bold);
        this.Text($"Round {battle.Round}  /  {battle.Enemies.Count} hostiles", 14, 54, 15, Palette.Muted);
        if (battle.Danger) this.Text("! High incoming organisation threat", 14, 78, 15, Palette.Warning);
        string hint = _screen.Hint.Length > 0 ? _screen.Hint : HoverCell is { } cell ? Describe(cell) : "";
        if (hint.Length > 0) this.Paragraph(hint, 14, Size.Y - 14, Size.X - 28, 14, _screen.Hint.Length > 0 ? Palette.Paper : Palette.Muted, 1);
    }

    private string Describe(Cell cell)
    {
        string text = $"{cell} / level {Grid.Level(cell)}";
        if (Grid.Walls.Contains(cell)) text += " / solid wall: blocks movement and troop fire, not intel";
        if (Grid.Cover.TryGetValue(cell, out int hp)) text += $" / destructible cover: {hp} HP";
        if (Grid.Hazards.TryGetValue(cell, out int power)) text += $" / hazard: {power} damage on entry and at enemy-phase start";
        if (Grid.Ramps.Any(r => r.From == cell)) text += " / ramp: connects adjacent levels";
        if (Grid.Level(cell) > 0) text += " / ranged attacks gain +1 against lower targets";
        if (Grid.Deployment.Contains(cell)) text += " / deployment zone";
        foreach (var tile in Battle.Tiles.Where(t => t.Cell == cell)) text += $" / {tile.Kind} ({tile.Duration} phases)";
        return text;
    }

    private void DrawTerrainDetail(Cell cell, Vector2 p)
    {
        int level = Grid.Level(cell);
        if (level > 0)
        {
            var top = Diamond(cell);
            DrawPolygon([top[1], top[2], top[3], top[3] + new Vector2(0, 18 * level), top[2] + new Vector2(0, 18 * level), top[1] + new Vector2(0, 18 * level)],
                [new Color("#273138")]);
            DrawPolygon(top, [new Color("#303b3e")]);
            this.Outline(top, Palette.Muted.Darkened(.5f));
        }
        foreach (var ramp in Grid.Ramps.Where(r => r.From == cell && Grid.Level(r.To) > level))
        {
            Vector2 toward = CellPoint(ramp.To);
            for (int step = 1; step <= 4; step++)
            {
                Vector2 mid = p.Lerp(toward, step / 5f);
                DrawLine(mid + new Vector2(-8, 0), mid + new Vector2(8, 0), Palette.Paper.Darkened(.45f), 2);
            }
        }
        if (Grid.Hazards.ContainsKey(cell))
        {
            this.Outline(Diamond(cell, 15), Palette.Warning.Darkened(.2f), 2);
            Emblems.Draw(this, Emblem.Hazard, new Rect2(p - new Vector2(13, 17), new Vector2(26, 26)), Palette.Warning);
        }
    }

    private void DrawObstacle(Vector2 p)
    {
        Vector2[] top = [p + new Vector2(0, -47), p + new Vector2(32, -30), p + new Vector2(0, -13), p + new Vector2(-32, -30)];
        DrawPolygon([top[3], top[2], p + new Vector2(0, 18), p + new Vector2(-32, 1)], [new Color("#293237")]);
        DrawPolygon([top[2], top[1], p + new Vector2(32, 1), p + new Vector2(0, 18)], [new Color("#151c20")]);
        DrawPolygon(top, [new Color("#3a4346")]);
        this.Outline(top, Palette.Muted.Darkened(.42f));
        DrawLine(top[3] + new Vector2(9, 13), top[2] + new Vector2(-6, 7), Palette.Muted.Darkened(.55f), 3);
    }

    private static Figure FigureOf(PieceKind kind) => kind switch
    {
        PieceKind.Marksman or PieceKind.Trooper or PieceKind.Operator => Figure.Rifle,
        PieceKind.Breacher or PieceKind.Sentinel or PieceKind.Bruiser => Figure.Heavy,
        PieceKind.Drone => Figure.Drone,
        _ => Figure.Light
    };

    private static Figure FigureOf(EnemyDef enemy) => enemy.Id == "drone" ? Figure.Drone : enemy.Role switch
    {
        EnemyRole.Sniper or EnemyRole.Spotter => Figure.Rifle,
        EnemyRole.Shield or EnemyRole.Commander or EnemyRole.Pusher => Figure.Heavy,
        _ => Figure.Light
    };

    private void DrawUnit(Vector2 p, Figure figure, bool hostile, Color accent, int hp, int maxHp, int block, bool selected, int moves, bool star)
    {
        this.Ellipse(p + new Vector2(0, 1), new Vector2(20, 9), new Color(0, 0, 0, .48f));
        this.Ellipse(p + new Vector2(0, -2), new Vector2(18, 7), hostile ? new Color("#373536") : accent.Darkened(.35f));
        if (selected) this.Outline([p + new Vector2(0, -13), p + new Vector2(24, -1), p + new Vector2(0, 11), p + new Vector2(-24, -1)], Palette.Paper, 2);
        Color cloth = hostile ? new Color("#292e32") : new Color("#7f8988").Lerp(accent, .35f);
        Color light = hostile ? new Color("#687273") : Palette.Paper;
        if (figure == Figure.Drone)
        {
            Vector2 c = p + new Vector2(0, -30);
            DrawPolygon([c + new Vector2(0, -9), c + new Vector2(15, 0), c + new Vector2(0, 9), c + new Vector2(-15, 0)], [cloth]);
            DrawLine(c + new Vector2(-20, -9), c + new Vector2(20, -9), light.Darkened(.2f), 2);
            DrawCircle(c, 3.5f, hostile ? Palette.Warning : light);
            DrawLine(p + new Vector2(0, -20), p + new Vector2(0, -6), new Color(cloth, .35f), 1);
        }
        else
        {
            if (figure == Figure.Rifle)
            {
                DrawPolygon([p + new Vector2(-9, -32), p + new Vector2(6, -34), p + new Vector2(15, -6), p + new Vector2(-14, -5)], [cloth]);
                DrawLine(p + new Vector2(5, -25), p + new Vector2(22, -46), light.Darkened(.15f), 4, true);
                DrawLine(p + new Vector2(-6, -28), p + new Vector2(-11, -9), light.Darkened(.3f), 2);
            }
            else if (figure == Figure.Heavy)
            {
                DrawPolygon([p + new Vector2(-14, -31), p + new Vector2(14, -31), p + new Vector2(13, -9), p + new Vector2(-14, -9)], [cloth]);
                DrawPolygon([p + new Vector2(3, -31), p + new Vector2(21, -25), p + new Vector2(19, -7), p + new Vector2(3, -12)], [light.Darkened(.15f)]);
                DrawLine(p + new Vector2(8, -26), p + new Vector2(15, -23), cloth, 2);
            }
            else
            {
                DrawPolygon([p + new Vector2(-9, -30), p + new Vector2(7, -31), p + new Vector2(10, -10), p + new Vector2(-8, -10)], [cloth]);
                DrawLine(p + new Vector2(-3, -28), p + new Vector2(9, -22), light, 4);
                DrawLine(p + new Vector2(8, -21), p + new Vector2(18, -27), light.Darkened(.3f), 3);
            }
            DrawLine(p + new Vector2(-5, -11), p + new Vector2(-7, -3), cloth.Darkened(.3f), 5);
            DrawLine(p + new Vector2(5, -11), p + new Vector2(7, -3), cloth.Darkened(.3f), 5);
            DrawCircle(p + new Vector2(0, -37), 8, cloth.Darkened(.15f));
            if (hostile)
            {
                DrawRect(new Rect2(p + new Vector2(-8, -43), new Vector2(16, 7)), light);
                DrawLine(p + new Vector2(-4, -35), p + new Vector2(5, -35), Palette.Paper.Darkened(.35f), 2);
            }
            else
            {
                DrawPolygon([p + new Vector2(-8, -39), p + new Vector2(-1, -48), p + new Vector2(7, -39)], [light.Darkened(.2f)]);
                DrawLine(p + new Vector2(-3, -37), p + new Vector2(4, -37), Palette.Ink, 3);
            }
        }
        DrawRect(new Rect2(p + new Vector2(-19, 12), new Vector2(38, 3)), Palette.Ink);
        DrawRect(new Rect2(p + new Vector2(-19, 12), new Vector2(38f * hp / Math.Max(1, maxHp), 3)), hostile ? Palette.Muted : accent.Lightened(.3f));
        this.Centered($"{hp}" + (block > 0 ? $" +{block}" : ""), p.X, p.Y + 28, 11, Palette.Paper, Palette.Mono);
        for (int i = 0; i < Math.Min(moves, 4); i++) DrawCircle(p + new Vector2(-16 + i * 6, -55), 1.8f, Palette.Paper);
        if (star) this.Tag("+", p.X + 13, p.Y - 43, Palette.Paper);
    }

    private void DrawIntent(Enemy enemy, Vector2 p)
    {
        var intent = Battle.GetIntent(enemy);
        Emblem icon = enemy.Jammed > 0 ? Emblem.Jam : enemy.Step.Kind switch
        {
            EnemyActionKind.Attack => Emblem.Battle, EnemyActionKind.Push => Emblem.Move,
            EnemyActionKind.Reinforce => Emblem.Shield, EnemyActionKind.Mark => Emblem.Mark,
            EnemyActionKind.Command => Emblem.Boss, EnemyActionKind.Summon => Emblem.Summon,
            EnemyActionKind.Repair => Emblem.Heal, EnemyActionKind.Rest => Emblem.Rest, _ => Emblem.Hazard
        };
        this.Box(new Rect2(p - new Vector2(22, 14), new Vector2(44, 25)), Palette.Ink, Palette.Line);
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

    private void DrawImpacts()
    {
        bool reduced = Options.ReducedMotion;
        float intensity = Options.ComboIntensity;
        foreach (var effect in _screen.Effects)
        {
            float age = _screen.EffectClock - effect.Start;
            if (age < 0 || age > 1.8f) continue;
            var impact = effect.Impact;
            Vector2 from = CellPoint(impact.From) + new Vector2(0, -26), to = CellPoint(impact.To) + new Vector2(0, -25);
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
            this.Text($"-{impact.Damage}", to.X + 14, to.Y - 20 - (reduced ? 0 : age * 13), combo ? 27 : 17,
                new Color(combo ? Palette.Amber : impact.Hostile ? Palette.Warning : Palette.Paper, alpha), Palette.Bold);
        }
    }

    /// <summary>Top-centre banner: the latest combination, otherwise the turn notice.</summary>
    private void DrawBanner()
    {
        var box = new Rect2(Size.X / 2 - 290, 10, 580, 58);
        var latest = _screen.Effects.LastOrDefault(e => e.Impact.Combos.Length > 0 && _screen.EffectClock >= e.Start);
        if (latest is not null)
        {
            float alpha = Mathf.Clamp(1 - (_screen.EffectClock - latest.Start - .8f), 0, 1);
            this.Box(box, new Color(Palette.Ink, .96f), new Color(Palette.Cyan, alpha * .65f));
            this.Tag(latest.Impact.Hostile ? "HOSTILE COMBINATION" : "LINK CONFIRMED", box.Position.X + 16, box.Position.Y + 19,
                new Color(latest.Impact.Hostile ? Palette.Amber : Palette.Cyan, alpha));
            this.Text(string.Join(" + ", latest.Impact.Combos), box.Position.X + 16, box.Position.Y + 45, 22, new Color(Palette.Paper, alpha), Palette.Bold);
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
