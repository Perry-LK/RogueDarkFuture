using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

public sealed record VisualImpact(Impact Impact, float Start);

/// <summary>
/// One fight. Owns selection, input and animation timing; the board, hand and inspector are custom-drawn views
/// that read this state, and the HUD strips are ordinary controls rebuilt after every command.
/// Rules are never decided here: every action is a <see cref="Combat"/> command.
/// </summary>
public partial class CombatScreen : Screen
{
    private sealed record UnitMotion(Vector2 From, Vector2 To, float Start);
    private sealed record Piece(Cell Cell, UnitFigure Figure, bool Hostile, bool Commander);

    private BoardView _board = null!;
    private HandView _hand = null!;
    private Control _bar = null!, _strip = null!, _reserves = null!;
    private Button _mapMode = null!;
    private readonly Dictionary<string, UnitMotion> _motions = new();
    private string _nextNotice = "";
    private float _lock;

    public Combat Battle => Run.Battle ?? throw new InvalidOperationException("Combat screen has no battle.");
    public Game App => Game;
    public Settings Options => Game.Settings;
    public FactionId Faction => Run.Faction.Id;
    public string LeaderName => Run.Leader.Name;
    public int Act => Run.Act;
    public int MaxHp => Run.MaxHp;
    public string SiteName => Run.CurrentSite?.Name ?? "";

    public int? SelectedCard { get; private set; }
    public int? SelectedTroop { get; private set; }
    public int? SelectedRecruit { get; private set; }
    public bool CommanderSelected { get; private set; }
    public int? SelectedEnemy { get; private set; }
    public int? SelectedSupply { get; private set; }
    public bool AbilityArmed { get; private set; }
    public HashSet<int> Discards { get; } = [];
    public string Hint { get; private set; } = "";
    public string? HoverSupply { get; private set; }
    public bool HoverAbility { get; private set; }
    public int? HoverCard => _hand.HoverCard;
    public Enemy? HoverEnemy => _board.HoverEnemy;
    public BoardView Board => _board;
    public HandView Hand => _hand;
    public bool Locked => _lock > 0;

    public List<VisualImpact> Effects { get; } = [];
    public float EffectClock { get; private set; }
    public float Clock { get; private set; }
    public float Delta { get; private set; }
    public string NoticeTitle { get; private set; } = "";
    public string NoticeDetail { get; private set; } = "";
    public float NoticeTime { get; private set; }

    protected override void Build()
    {
        _board = BoardView.Create(this);
        _hand = HandView.Create(this);
        _bar = new VBoxContainer();
        _strip = Ui.HBox(10);
        _reserves = Ui.HBox(8);
        var reserveScroll = new ScrollContainer { VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true, CustomMinimumSize = new Vector2(0, 52) };
        reserveScroll.AddChild(_reserves);
        _mapMode = Ui.Button("map-mode", "TACTICAL VIEW  [V]", ToggleMap, tooltip: "Switch between the field and the unobstructed tactical map.");
        var layout = Ui.VBox(8,
            _bar,
            Ui.HBox(14, _board.Expand(true, true), InspectorView.Create(this)).Expand(false, true),
            Ui.HBox(10, Centred(Ui.Label("RESERVE", UiTheme.Tag)), reserveScroll.Expand(), _mapMode),
            _strip,
            _hand);
        AddChild(Ui.Margin(layout, 28, 14).FullRect());
        Hint = "Choose Deploy, a reserve, then a landing tile. Select HQ to relocate or shoot.";
        Notify("Commander on station", $"{LeaderName} / Your orders, round 1.");
        RefreshHud();
    }

    /// <summary>Only the HUD strips are rebuilt; the views keep their animation state for the whole fight.</summary>
    public override void Refresh() => RefreshHud();

    private void RefreshHud()
    {
        var battle = Battle;
        Ui.Clear(_reserves);
        foreach (var recruit in battle.Reserve)
        {
            var button = Ui.Button($"reserve-{recruit.Id}", $"{recruit.Name}  /  {recruit.Definition.Cost} AP", () => SelectRecruit(recruit),
                SelectedRecruit == recruit.Id ? UiTheme.Primary : UiTheme.Tab, battle.Phase == Phase.Command,
                Content.RulesText(recruit));
            button.Icon = Emblems.Texture(Emblems.Of(recruit.Definition));
            button.AddThemeConstantOverride("icon_max_width", 32);
            _reserves.AddChild(button);
        }
        if (battle.Reserve.Count == 0) _reserves.AddChild(Centred(Ui.Label("No reserves waiting", UiTheme.Muted)).Min(0, 48));
        Ui.Clear(_bar);
        _bar.AddChild(RunBar.Build(Game, Run.CurrentSite is { } site ? DistrictMapView.Kind(site.Kind) : "Operation"));

        // One strip between board and hand: what you can spend (left) and what happens next (right).
        Ui.Clear(_strip);
        if (battle.Ability is { } ability)
        {
            string state = battle.AbilityCooldown > 0 ? $"RECHARGING / {battle.AbilityCooldown} ROUND{(battle.AbilityCooldown == 1 ? "" : "S")}"
                : AbilityArmed ? "CHOOSE A TARGET" : "READY  [A]";
            var face = Ui.HBox(12, Ui.Icon(Emblems.Of(Faction), 34, Palette.Faction(Faction).Lightened(.3f)),
                Ui.VBox(0, Ui.Label(ability.Name, UiTheme.Sub), Ui.Label(state, UiTheme.Tag)));
            var button = Ui.Tile("ability", face, ArmAbility, AbilityArmed, 250, 54, battle.Phase == Phase.Command && battle.AbilityCooldown == 0);
            button.TooltipText = ability.Description;
            button.MouseEntered += () => HoverAbility = true;
            button.MouseExited += () => HoverAbility = false;
            _strip.AddChild(button);
        }
        for (int i = 0; i < battle.SupplySlots; i++)
        {
            int slot = i;
            if (i >= battle.Supplies.Count)
            {
                _strip.AddChild(Ui.IconButton("supply-" + i, Emblem.Inventory, "Empty supply slot", () => { }, enabled: false).Min(50, 54));
                continue;
            }
            var supply = Content.Supply(battle.Supplies[i]);
            var button = Ui.IconButton("supply-" + i, Emblems.Of(supply), $"{supply.Name}: {supply.Description}", () => SelectSupply(slot),
                enabled: battle.Phase == Phase.Command && battle.SupplyUses > 0).Min(50, 54);
            button.ThemeTypeVariation = SelectedSupply == i ? UiTheme.Tab : "";
            button.ToggleMode = SelectedSupply == i;
            button.ButtonPressed = SelectedSupply == i;
            button.MouseEntered += () => HoverSupply = supply.Id;
            button.MouseExited += () => HoverSupply = null;
            _strip.AddChild(button);
        }
        _strip.AddChild(Ui.Label($"{battle.SupplyUses} SUPPLY USE{(battle.SupplyUses == 1 ? "" : "S")}", UiTheme.Tag));
        _strip.AddChild(Ui.Spacer());
        _strip.AddChild(Ui.IconButton("pile-draw", Emblem.Deck, "Draw pile", () => Game.Open(DeckOverlay.Create(Zone.Draw)), $"{battle.DrawPile.Count}"));
        _strip.AddChild(Ui.IconButton("pile-discard", Emblem.Discard, "Discard pile", () => Game.Open(DeckOverlay.Create(Zone.Discard)), $"{battle.DiscardPile.Count}"));
        _strip.AddChild(Ui.IconButton("combat-log", Emblem.Guide, "After-action record", () => Game.Open(new LogOverlay())));
        _strip.AddChild(Ui.Spacer(18));
        _strip.AddChild(RunBar.Readout(Emblem.Action, $"{battle.Ap} AP", "Action points left this round. They do not carry over."));
        _strip.AddChild(RunBar.Readout(Emblem.Shield, $"{battle.OrganisationBlock}", "Organisation block. Separate from troop block; expires after the enemy phase."));
        _strip.AddChild(Ui.Spacer(10));
        Troop? troop = battle.Troops.FirstOrDefault(t => t.Card.Id == SelectedTroop);
        if (battle.Phase == Phase.Command && troop is not null)
            _strip.AddChild(Ui.Button("fire", "FIRE PATTERN", () => FireTroop(troop.Card.Id), enabled: troop.CanAttack));
        // Shots still on offer: ending the turn forfeits them, so say so on the button.
        int shots = battle.Phase != Phase.Command ? 0 : (battle.CommanderTargets().Any(c => battle.Enemies.Any(e => e.Cell == c)) ? 1 : 0) +
            battle.Troops.Count(t => t.CanAttack && battle.Enemies.Any(e => battle.AttackCells(t.Kind, t.Cell).Contains(e.Cell)));
        string label = battle.Phase switch
        {
            Phase.Command => shots > 0 ? $"END TURN  /  {shots} SHOT{(shots == 1 ? "" : "S")} READY  >" : "END TURN  >",
            Phase.Discard => $"DISCARD {Discards.Count}/{battle.RequiredDiscards}  >",
            Phase.Victory => "CLAIM SECTOR  >",
            _ => "FINAL REPORT  >"
        };
        _strip.AddChild(Ui.Button("phase", label, AdvancePhase, UiTheme.Primary,
            battle.Phase != Phase.Discard || Discards.Count == battle.RequiredDiscards, "Space").Min(280, 54));
    }

    public override void _Process(double delta)
    {
        Delta = (float)delta * (Options.FastAnimations ? 2 : 1);
        Clock += Delta;
        EffectClock += Delta;
        _lock = Math.Max(0, _lock - Delta);
        NoticeTime = Math.Max(0, NoticeTime - Delta);
        if (NoticeTime <= 0 && _nextNotice.Length > 0)
        {
            Notify(_nextNotice, "Command is yours. Move, fire and play cards in any order.");
            _nextNotice = "";
        }
        Effects.RemoveAll(e => EffectClock - e.Start > 1.8f);
        foreach (string key in _motions.Where(p => Clock - p.Value.Start > .35f).Select(p => p.Key).ToArray()) _motions.Remove(key);
    }

    private static Label Centred(Label label)
    {
        label.VerticalAlignment = VerticalAlignment.Center;
        label.SizeFlagsVertical = SizeFlags.Fill;
        return label;
    }

    private void Notify(string title, string detail, string next = "")
    {
        NoticeTitle = title;
        NoticeDetail = detail;
        _nextNotice = next;
        NoticeTime = next.Length > 0 ? .85f : 1.8f;
    }

    // ---- Animation ------------------------------------------------------------------------------------------

    private Dictionary<string, Piece> Pieces()
    {
        var pieces = new Dictionary<string, Piece> { ["hq"] = new(Battle.CommanderCell, UnitFigure.Heavy, false, true) };
        foreach (var troop in Battle.Troops) pieces["t" + troop.Card.Id] = new(troop.Cell, BoardArt.FigureOf(troop.Kind), false, false);
        foreach (var enemy in Battle.Enemies) pieces["e" + enemy.Id] = new(enemy.Cell, BoardArt.FigureOf(enemy.Definition), true, false);
        return pieces;
    }

    /// <summary>Runs a rules command and, when it succeeds, animates everything it changed on the board.</summary>
    private CommandResult Execute(Func<CommandResult> command)
    {
        var before = Pieces();
        var result = command();
        if (result.Ok) Animate(before);
        return result;
    }

    /// <summary>Arrivals drop in, moves slide, then the volley plays out; a piece that fell fades when its last hit lands.</summary>
    private void Animate(Dictionary<string, Piece> before)
    {
        var after = Pieces();
        bool moved = false;
        foreach (var (key, piece) in after)
        {
            if (!before.TryGetValue(key, out var old)) { _board.Arrive(key, piece.Cell); continue; }
            if (old.Cell == piece.Cell) continue;
            moved = true;
            if (!Options.ReducedMotion) _motions[key] = new UnitMotion(_board.CellPoint(old.Cell), _board.CellPoint(piece.Cell), Clock);
        }
        if (moved)
        {
            Game.Audio.Step();
            _lock = Math.Max(_lock, .3f);
        }
        AnimateImpacts(moved && !Options.ReducedMotion ? .32f : 0);
        foreach (var (key, piece) in before)
            if (!after.ContainsKey(key))
                _board.Fade(piece.Figure, piece.Hostile, piece.Commander, piece.Cell,
                    Effects.Where(e => e.Impact.To == piece.Cell).Select(e => e.Start + .1f).DefaultIfEmpty(0).Max());
    }

    public Vector2 UnitPosition(string id, Cell cell)
    {
        if (Options.ReducedMotion || !_motions.TryGetValue(id, out var motion)) return _board.CellPoint(cell);
        float t = Mathf.Clamp((Clock - motion.Start) / .3f, 0, 1);
        return motion.From.Lerp(motion.To, t * t * (3 - 2 * t));
    }

    private void AnimateImpacts(float delay)
    {
        var impacts = Battle.Impacts;
        if (impacts.Count == 0) { _lock = Math.Max(_lock, Options.ReducedMotion ? .06f : .14f); return; }
        Effects.Clear();
        EffectClock = 0;
        float stagger = Options.ReducedMotion ? 0 : impacts.Count > 8 ? .07f : .12f;
        for (int i = 0; i < impacts.Count; i++) Effects.Add(new VisualImpact(impacts[i], delay + i * stagger));
        _lock = Math.Max(_lock, Effects[^1].Start + (impacts.Any(i => i.Combos.Length > 0) ? 1.15f : .4f));
        _board.PlayImpacts(Effects);
    }

    // ---- Commands -------------------------------------------------------------------------------------------

    private void ClearSelection()
    {
        SelectedCard = SelectedRecruit = SelectedTroop = SelectedEnemy = SelectedSupply = null;
        CommanderSelected = false;
        AbilityArmed = false;
        Discards.Clear();
        Hint = "";
    }

    public override bool Cancel()
    {
        bool had = CommanderSelected || SelectedRecruit.HasValue || SelectedCard.HasValue || SelectedTroop.HasValue || SelectedEnemy.HasValue || SelectedSupply.HasValue || AbilityArmed || Discards.Count > 0;
        ClearSelection();
        _board.Cursor = null;
        if (had) RefreshHud();
        return had;
    }

    public void ClickCard(int id)
    {
        if (Locked) return;
        var battle = Battle;
        Game.Audio.Click();
        if (battle.Phase == Phase.Discard)
        {
            if (!Discards.Remove(id))
            {
                if (Discards.Count >= battle.RequiredDiscards) { Game.Toast("Deselect a card before choosing another discard.", true); return; }
                Discards.Add(id);
            }
            RefreshHud();
            return;
        }
        if (battle.Phase != Phase.Command) { Game.Toast("Card play is closed for this round.", true); return; }
        var card = battle.GetCard(id);
        if (card.Definition.Cost > battle.Ap) { Game.Toast($"Need {card.Definition.Cost} AP to play {card.Name}.", true); return; }
        bool deselect = SelectedCard == id;
        int? recruit = SelectedRecruit;
        ClearSelection();
        if (deselect) { RefreshHud(); return; }
        if (card.Definition.Target == TargetKind.None) { PlayCard(id, null); return; }
        SelectedCard = id;
        if (card.Definition.Effect == EffectKind.Deploy)
        {
            SelectedRecruit = recruit ?? (battle.Reserve.Count == 1 ? battle.Reserve[0].Id : null);
            Hint = SelectedRecruit.HasValue ? "Choose a highlighted landing tile." : "Choose a recruit from the reserve strip.";
        }
        else Hint = battle.CardTargets(id).Count == 0 ? "No legal targets. Cancel, or deploy a troop first."
            : $"{card.Name}: choose a highlighted {(card.Definition.Target == TargetKind.Troop ? "troop" : card.Definition.Target == TargetKind.Enemy ? "enemy" : "tile")}.";
        RefreshHud();
    }

    private void SelectRecruit(Card recruit)
    {
        if (Locked || Battle.Phase != Phase.Command) return;
        if (Battle.Ap < recruit.Definition.Cost) { Game.Toast($"{recruit.Name} needs {recruit.Definition.Cost} AP to deploy.", true); return; }
        int? order = SelectedCard is { } id && Battle.GetCard(id).Definition.Effect == EffectKind.Deploy ? id : null;
        ClearSelection();
        SelectedRecruit = recruit.Id;
        SelectedCard = order;
        Hint = order.HasValue ? $"{recruit.Name}: choose a highlighted landing tile." : $"{recruit.Name} standing by. Select a Deploy order.";
        RefreshHud();
    }

    private void ToggleMap()
    {
        _board.Flat = !_board.Flat;
        _mapMode.Text = _board.Flat ? "FIELD VIEW  [V]" : "TACTICAL VIEW  [V]";
    }

    private void PlayCard(int id, Cell? target)
    {
        var battle = Battle;
        var card = battle.GetCard(id);
        var result = Execute(() => battle.Play(id, target, SelectedRecruit));
        if (result.Ok)
        {
            Vector2 to = target.HasValue ? _board.GlobalPosition + _board.CellPoint(target.Value) : _board.GlobalPosition + _board.Size / 2;
            _hand.Fly(card, to - _hand.GlobalPosition);
            ClearSelection();
        }
        Game.Do(result);
    }

    private void ArmAbility()
    {
        if (Locked || Battle.Phase != Phase.Command || Battle.Ability is not { } ability) return;
        if (ability.Target == TargetKind.None) { UseAbility(null); return; }
        bool arm = !AbilityArmed;
        ClearSelection();
        AbilityArmed = arm;
        if (arm) Hint = $"{ability.Name}: choose a highlighted target.";
        RefreshHud();
    }

    private void UseAbility(Cell? target)
    {
        var result = Execute(() => Battle.UseAbility(target));
        if (result.Ok) ClearSelection();
        Game.Do(result);
    }

    private void SelectSupply(int slot)
    {
        var battle = Battle;
        if (Locked || Battle.Phase != Phase.Command || slot >= battle.Supplies.Count) return;
        var supply = Content.Supply(battle.Supplies[slot]);
        bool deselect = SelectedSupply == slot;
        ClearSelection();
        if (deselect) { RefreshHud(); return; }
        if (supply.Target == TargetKind.None) { UseSupply(slot, null); return; }
        SelectedSupply = slot;
        Hint = $"{supply.Name}: choose a highlighted target.";
        RefreshHud();
    }

    private void UseSupply(int slot, Cell? target)
    {
        var result = Execute(() => Battle.UseSupply(slot, target));
        if (result.Ok) ClearSelection();
        Game.Do(result);
    }

    private void FireTroop(int cardId)
    {
        if (Locked) return;
        Game.Do(Execute(() => Battle.Attack(cardId)));
    }

    public void ClickCell(Cell cell)
    {
        var battle = Battle;
        if (Locked || battle.Phase != Phase.Command) return;
        if (AbilityArmed) { UseAbility(cell); return; }
        if (SelectedSupply is { } slot) { UseSupply(slot, cell); return; }
        if (SelectedCard is { } card) { PlayCard(card, cell); return; }
        if (cell == battle.CommanderCell)
        {
            ClearSelection();
            CommanderSelected = true;
            RefreshHud();
            return;
        }
        var troop = battle.Troops.FirstOrDefault(t => t.Cell == cell);
        var enemy = battle.Enemies.FirstOrDefault(e => e.Cell == cell);
        if (troop is null && (CommanderSelected || SelectedTroop.HasValue))
        {
            bool target = enemy is not null || battle.Board.Cover.ContainsKey(cell);
            if (SelectedTroop is { } id && target && battle.Troops.FirstOrDefault(t => t.Card.Id == id) is { CanAttack: true } actor &&
                battle.AttackCells(actor.Kind, actor.Cell).Contains(cell)) { FireTroop(id); return; }
            if (!target || CommanderSelected && battle.CommanderTargets().Contains(cell))
            {
                Game.Do(Execute(() => CommanderSelected ? target ? battle.CommanderAttack(cell) : battle.MoveCommander(cell)
                    : battle.Move(SelectedTroop!.Value, cell)));
                return;
            }
        }
        ClearSelection();
        SelectedTroop = troop?.Card.Id;
        SelectedEnemy = enemy?.Id;
        RefreshHud();
    }

    public void AdvancePhase()
    {
        if (Locked) return;
        var battle = Battle;
        CommandResult result;
        switch (battle.Phase)
        {
            case Phase.Command:
                result = battle.EndTurn();
                break;
            case Phase.Discard:
                var discarded = Discards.Select(battle.GetCard).ToArray();
                result = Execute(() => battle.ConfirmDiscard(Discards));
                if (result.Ok)
                {
                    foreach (var card in discarded) _hand.Fly(card, _hand.Size - new Vector2(70, 40));
                    _lock = Math.Max(_lock, 1.05f);
                    Notify("Enemy turn", "Committed plans resolve.", battle.Phase == Phase.Command ? $"Your turn / Round {battle.Round}" : "");
                }
                break;
            default:
                result = Run.FinishBattle();
                break;
        }
        if (result.Ok) ClearSelection();
        Game.Do(result);
    }

    public override bool OnKey(InputEventKey key)
    {
        var battle = Battle;
        int digit = (int)key.Keycode - (int)Key.Key1;
        if (digit is >= 0 and < 9)
        {
            if (digit < battle.Hand.Count) ClickCard(battle.Hand[digit]);
            return true;
        }
        int supply = Array.IndexOf([Key.S, Key.D, Key.F, Key.G], key.Keycode);
        if (supply >= 0) { SelectSupply(supply); return true; }
        switch (key.Keycode)
        {
            case Key.Space: AdvancePhase(); return true;
            case Key.A: ArmAbility(); return true;
            case Key.V: ToggleMap(); return true;
            case Key.Left: MoveCursor(-1, 0); return true;
            case Key.Right: MoveCursor(1, 0); return true;
            case Key.Up: MoveCursor(0, -1); return true;
            case Key.Down: MoveCursor(0, 1); return true;
            case Key.Enter or Key.KpEnter when _board.Cursor is { } cell: ClickCell(cell); return true;
            default: return false;
        }
    }

    private void MoveCursor(int dx, int dy)
    {
        var grid = Battle.Board;
        Cell from = _board.Cursor ?? Battle.CommanderCell;
        // Skip over holes in irregular boards so the cursor never gets stuck.
        for (int step = 1; step <= Math.Max(grid.Width, grid.Height); step++)
        {
            var next = new Cell(from.X + dx * step, from.Y + dy * step);
            if (!grid.Cells.Contains(next)) continue;
            _board.Cursor = next;
            return;
        }
        _board.Cursor ??= from;
    }
}
