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

    private BoardView _board = null!;
    private HandView _hand = null!;
    private Control _bar = null!, _strip = null!;
    private readonly Dictionary<string, UnitMotion> _motions = new();
    private string _nextNotice = "";
    private float _lock;

    public Combat Battle => Run.Battle ?? throw new InvalidOperationException("Combat screen has no battle.");
    public Game App => Game;
    public Settings Options => Game.Settings;
    public FactionId Faction => Run.Faction.Id;
    public string LeaderName => Run.Leader.Name;
    public int Act => Run.Act;
    public string SiteName => Run.CurrentSite?.Name ?? "";

    public int? SelectedCard { get; private set; }
    public int? SelectedTroop { get; private set; }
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
        var layout = Ui.VBox(8,
            _bar,
            Ui.HBox(14, _board.Expand(true, true), InspectorView.Create(this)).Expand(false, true),
            _strip,
            _hand);
        AddChild(Ui.Margin(layout, 28, 14).FullRect());
        Hint = "Every enemy attack threatens organisation HP. Deploy, disrupt, then connect.";
        Notify("Your turn / Round 1", "Card play is open. Enemy plans are committed.");
        RefreshHud();
    }

    /// <summary>Only the HUD strips are rebuilt; the views keep their animation state for the whole fight.</summary>
    public override void Refresh() => RefreshHud();

    private void RefreshHud()
    {
        var battle = Battle;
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
            var button = Ui.Tile("ability", face, ArmAbility, AbilityArmed, 250, 54, battle.Phase == Phase.Cards && battle.AbilityCooldown == 0);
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
                enabled: battle.Phase == Phase.Cards && battle.SupplyUses > 0).Min(50, 54);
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
        if (battle.Phase == Phase.Movement && troop is { MovesLeft: > 0 })
        {
            int holder = troop.Card.Id;
            _strip.AddChild(Ui.Button("hold", "HOLD POSITION", () => HoldTroop(holder)).Min(170, 54));
        }
        string label = battle.Phase switch
        {
            Phase.Cards => "ISSUE ORDERS  >",
            Phase.Movement => "HOLD & ATTACK  >",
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
            Notify(_nextNotice, "Card play is open. Plan your next connection.");
            _nextNotice = "";
        }
        Effects.RemoveAll(e => EffectClock - e.Start > 1.8f);
        foreach (string key in _motions.Where(p => Clock - p.Value.Start > .35f).Select(p => p.Key).ToArray()) _motions.Remove(key);
        _board.Impulse = Vector2.Zero;
        var combo = Effects.FirstOrDefault(e => e.Impact.Combos.Length > 0);
        if (!Options.ReducedMotion && combo is not null && EffectClock - combo.Start is >= 0 and < .32f)
        {
            float age = EffectClock - combo.Start;
            _board.Impulse = new Vector2(Mathf.Sin(age * 75), Mathf.Cos(age * 63)) * (1 - age / .32f) * 3 * Options.Shake;
        }
    }

    private void Notify(string title, string detail, string next = "")
    {
        NoticeTitle = title;
        NoticeDetail = detail;
        _nextNotice = next;
        NoticeTime = next.Length > 0 ? .85f : 1.8f;
    }

    // ---- Animation ------------------------------------------------------------------------------------------

    private Dictionary<string, Cell> Positions() => Battle.Troops.Select(t => ("t" + t.Card.Id, t.Cell))
        .Concat(Battle.Enemies.Select(e => ("e" + e.Id, e.Cell))).ToDictionary(pair => pair.Item1, pair => pair.Cell);

    private void AnimateMoves(Dictionary<string, Cell> before)
    {
        if (Options.ReducedMotion) return;
        foreach (var (key, cell) in Positions())
            if (before.TryGetValue(key, out var old) && old != cell)
                _motions[key] = new UnitMotion(_board.CellPoint(old), _board.CellPoint(cell), Clock);
        if (_motions.Count > 0) _lock = Math.Max(_lock, .3f);
    }

    public Vector2 UnitPosition(string id, Cell cell)
    {
        if (Options.ReducedMotion || !_motions.TryGetValue(id, out var motion)) return _board.CellPoint(cell);
        float t = Mathf.Clamp((Clock - motion.Start) / .3f, 0, 1);
        return motion.From.Lerp(motion.To, t * t * (3 - 2 * t));
    }

    private void AnimateImpacts()
    {
        var impacts = Battle.Impacts;
        if (impacts.Count == 0) { _lock = Math.Max(_lock, Options.ReducedMotion ? .06f : .14f); return; }
        Effects.Clear();
        EffectClock = 0;
        for (int i = 0; i < impacts.Count; i++) Effects.Add(new VisualImpact(impacts[i], Options.ReducedMotion ? 0 : i * .12f));
        bool combo = impacts.Any(i => i.Combos.Length > 0);
        _lock = Math.Max(_lock, combo ? 1.15f + impacts.Count * .12f : .25f);
        if (combo) Game.Audio.Combo();
    }

    // ---- Commands -------------------------------------------------------------------------------------------

    private void ClearSelection()
    {
        SelectedCard = SelectedTroop = SelectedEnemy = SelectedSupply = null;
        AbilityArmed = false;
        Discards.Clear();
        Hint = "";
    }

    public override bool Cancel()
    {
        bool had = SelectedCard.HasValue || SelectedTroop.HasValue || SelectedEnemy.HasValue || SelectedSupply.HasValue || AbilityArmed || Discards.Count > 0;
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
        if (battle.Phase != Phase.Cards) { Game.Toast("Card play is closed for this round.", true); return; }
        var card = battle.GetCard(id);
        if (card.Definition.Cost > battle.Ap) { Game.Toast($"Need {card.Definition.Cost} AP to play {card.Name}.", true); return; }
        bool deselect = SelectedCard == id;
        ClearSelection();
        if (deselect) { RefreshHud(); return; }
        if (card.Definition.Target == TargetKind.None) { PlayCard(id, null); return; }
        SelectedCard = id;
        Hint = battle.CardTargets(id).Count == 0 ? "No legal targets. Cancel, or deploy a troop first."
            : $"{card.Name}: choose a highlighted {(card.Definition.Target == TargetKind.Troop ? "troop" : card.Definition.Target == TargetKind.Enemy ? "enemy" : "tile")}.";
        RefreshHud();
    }

    private void PlayCard(int id, Cell? target)
    {
        var battle = Battle;
        var card = battle.GetCard(id);
        var before = Positions();
        var result = battle.Play(id, target);
        if (result.Ok)
        {
            Vector2 to = target.HasValue ? _board.GlobalPosition + _board.CellPoint(target.Value) : _board.GlobalPosition + _board.Size / 2;
            _hand.Fly(card, to - _hand.GlobalPosition);
            ClearSelection();
            AnimateMoves(before);
            AnimateImpacts();
        }
        Game.Do(result);
    }

    private void ArmAbility()
    {
        if (Locked || Battle.Ability is not { } ability) return;
        if (ability.Target == TargetKind.None) { UseAbility(null); return; }
        bool arm = !AbilityArmed;
        ClearSelection();
        AbilityArmed = arm;
        if (arm) Hint = $"{ability.Name}: choose a highlighted target.";
        RefreshHud();
    }

    private void UseAbility(Cell? target)
    {
        var result = Battle.UseAbility(target);
        if (result.Ok) { ClearSelection(); AnimateImpacts(); }
        Game.Do(result);
    }

    private void SelectSupply(int slot)
    {
        var battle = Battle;
        if (Locked || slot >= battle.Supplies.Count) return;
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
        var result = Battle.UseSupply(slot, target);
        if (result.Ok) { ClearSelection(); AnimateImpacts(); }
        Game.Do(result);
    }

    private void HoldTroop(int cardId)
    {
        if (Locked) return;
        Game.Do(Battle.Hold(cardId));
    }

    public void ClickCell(Cell cell)
    {
        var battle = Battle;
        if (Locked || battle.Phase is not (Phase.Cards or Phase.Movement)) return;
        if (battle.Phase == Phase.Cards)
        {
            if (AbilityArmed) { UseAbility(cell); return; }
            if (SelectedSupply is { } slot) { UseSupply(slot, cell); return; }
            if (SelectedCard is { } card) { PlayCard(card, cell); return; }
        }
        var troop = battle.Troops.FirstOrDefault(t => t.Cell == cell);
        if (SelectedTroop is { } selected && battle.Phase == Phase.Movement)
        {
            if (troop?.Card.Id == selected) { HoldTroop(selected); return; }
            if (troop is null && !battle.Enemies.Any(e => e.Cell == cell))
            {
                var before = Positions();
                var result = battle.Move(selected, cell);
                if (result.Ok) { AnimateMoves(before); if (battle.Impacts.Count > 0) AnimateImpacts(); }
                Game.Do(result);
                return;
            }
        }
        Hint = "";
        if (troop is not null) { SelectedTroop = troop.Card.Id; SelectedEnemy = null; }
        else if (battle.Enemies.FirstOrDefault(e => e.Cell == cell) is { } enemy) { SelectedEnemy = enemy.Id; SelectedTroop = null; }
        RefreshHud();
    }

    public void AdvancePhase()
    {
        if (Locked) return;
        var battle = Battle;
        CommandResult result;
        switch (battle.Phase)
        {
            case Phase.Cards:
                result = battle.BeginMovement();
                if (result.Ok) Notify("Board orders", "Move your pieces, then commit their attacks.");
                break;
            case Phase.Movement:
                result = battle.ResolveTroops();
                if (result.Ok) AnimateImpacts();
                break;
            case Phase.Discard:
                var before = Positions();
                var discarded = Discards.Select(battle.GetCard).ToArray();
                result = battle.ConfirmDiscard(Discards);
                if (result.Ok)
                {
                    foreach (var card in discarded) _hand.Fly(card, _hand.Size - new Vector2(70, 40));
                    AnimateMoves(before);
                    AnimateImpacts();
                    _lock = Math.Max(_lock, 1.05f);
                    Notify("Enemy turn", "Committed plans resolve. Your next hand is being dealt.", $"Your turn / Round {battle.Round}");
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
        Cell from = _board.Cursor ?? Battle.Troops.FirstOrDefault()?.Cell ?? new Cell(grid.Width / 2, grid.Height - 1);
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
