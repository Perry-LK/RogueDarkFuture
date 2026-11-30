using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

public sealed record VisualImpact(Impact Impact, float Start);

/// <summary>
/// One fight, seen from the commander's chair. Three things fill the screen: a slim bar of gauges and icons whose
/// tooltips hold everything else, the field, and the row of cards. Owns selection, input and animation timing; the
/// board, hand and dossier are custom-drawn views that read this state.
/// Rules are never decided here: every action is a <see cref="Combat"/> command.
/// <para>
/// A turn is one stage. Cards, moves and deployments mix freely; ending it asks for the discard, then every piece
/// carries out its default action, then the enemy moves and acts, then the next hand is dealt.
/// </para>
/// </summary>
public partial class CombatScreen : Screen
{
    private sealed record UnitMotion(Vector2 From, Vector2 To, float Start);
    private sealed record Piece(Cell Cell, UnitFigure Figure, bool Hostile, bool Commander, EnemyLook Look);

    private BoardView _board = null!;
    private HandView _hand = null!;
    private Button _phase = null!, _mapMode = null!;
    private readonly List<Action> _gauges = [];
    private readonly Dictionary<string, UnitMotion> _motions = new();
    private string _nextNotice = "";
    private float _lock;
    private bool _enemyActing;

    public Combat Battle => Run.Battle ?? throw new InvalidOperationException("Combat screen has no battle.");
    public Game App => Game;
    public Settings Options => Game.Settings;
    public FactionId Faction => Run.Faction.Id;
    public string LeaderName => Run.Leader.Name;
    public int MaxHp => Run.MaxHp;

    public int? SelectedCard { get; private set; }
    public int? SelectedTroop { get; private set; }
    public int? SelectedRecruit { get; private set; }
    public bool CommanderSelected { get; private set; }
    public int? SelectedEnemy { get; private set; }
    public int? SelectedSupply { get; private set; }
    public bool AbilityArmed { get; private set; }
    public HashSet<int> Discards { get; } = [];
    public string Hint { get; private set; } = "";
    public BoardView Board => _board;
    public HandView Hand => _hand;

    /// <summary>True while something is playing out: effects on the board, or the enemy's turn still to come.</summary>
    public bool Locked => _lock > 0 || Run.Battle?.Phase == Phase.Enemy;
    public float LockLeft => _lock;
    /// <summary>Where the turn is: 0 orders, 1 discard, 2 your pieces acting, 3 the enemy acting. -1 once the fight is decided.</summary>
    public int Stage => Battle.Phase switch
    {
        Phase.Discard => 1,
        Phase.Enemy => 2,
        Phase.Victory or Phase.Defeat => -1,
        _ => _enemyActing ? 3 : 0
    };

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
        var field = new Control { MouseFilter = MouseFilterEnum.Ignore }.Expand(true, true);
        field.AddChild(_board.FullRect());
        field.AddChild(InspectorView.Create(this));

        _phase = Ui.Button("phase", "", AdvancePhase, UiTheme.Primary, tooltip: "Space");
        _phase.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _phase.OffsetLeft = -(HandView.Pad + HandView.Side);
        _phase.OffsetRight = -HandView.Pad;
        _phase.OffsetTop = 10;
        _phase.OffsetBottom = 56;
        _hand.AddChild(_phase);

        AddChild(Ui.VBox(0, BuildBar(), field, _hand).FullRect());
        Hint = Battle.Reserve.Count > 0 ? "Click a recruit on the left, then a marked tile to deploy. Pieces act on their own when you end the turn." : "";
        Notify("Commander on station", $"{LeaderName} / {Run.Zone.Name}, round 1.");
        RefreshHud();
    }

    /// <summary>
    /// The only chrome: who and where on the left, six gauges in the middle, six icons on the right.
    /// Everything they stand for is in their tooltips.
    /// </summary>
    private Control BuildBar()
    {
        var zone = Run.Zone;
        Color tone = Palette.Faction(Faction).Lightened(.25f);
        var place = Ui.Label("", UiTheme.Tag);
        _gauges.Add(() => place.Text = $"{(Run.CurrentSite is { } site ? $"{DistrictMapView.Kind(site.Kind)} / {site.Name}" : "Operation")} / Round {Battle.Round}".ToUpperInvariant());

        var row = Ui.HBox(20,
            Ui.Icon(Emblems.Of(Faction), 38, tone),
            Ui.VBox(0, Ui.Label(zone.Name, UiTheme.Sub), place),
            Ui.Spacer(),
            Gauge(Emblem.Health, () => $"{Battle.OrganisationHp}/{MaxHp}" + (Battle.OrganisationBlock > 0 ? $"  +{Battle.OrganisationBlock}" : ""),
                () => "Organisation HP: your commander is your organisation. Only hits on HQ cost HP; it carries over between operations and at zero the run ends." +
                    $"\nBlock {Battle.OrganisationBlock}: absorbs hits on HQ, and expires after the enemy turn.", () => Battle.Danger),
            Gauge(Emblem.Hazard, () => Battle.RawThreat.ToString(),
                () => "Incoming: damage aimed at HQ this enemy turn, before block.\nStep HQ out of the firing lane, block it, or put a piece where the attacker has to deal with it first.",
                () => Battle.RawThreat > 0),
            Gauge(Emblem.Battle, () => Battle.Enemies.Count.ToString(), () => "Hostiles left on the field. Clear them all to take the sector."));
        if (Run.Act != RunState.FinaleAct)
            row.AddChild(Gauge(Emblem.Recon, () => $"{Run.Alert}/{Run.AlertCap}", () => RunBar.AlertText(Run), () => Run.AlertTier >= 2));
        row.AddChild(Gauge(Emblem.Funds, () => Run.Funds.ToString(), () => "Funds. Spent at the Night Exchange."));
        row.AddChild(Gauge(Emblem.Route, () => $"T{zone.Tier}",
            () => $"{zone.Name}: tier {zone.Tier} of 6.\n{zone.Tagline}\n{zone.Terrain}\nGround hazard: {ZoneTheme.Of(zone.Id).Hazard.ToLowerInvariant()}."));
        row.AddChild(Ui.Spacer());
        row.AddChild(Ui.IconButton("bar-deck", Emblem.Deck, "Your deck", () => Game.Open(new DeckOverlay()), Run.Deck.Count.ToString()));
        row.AddChild(Ui.IconButton("combat-log", Emblem.Event, "After-action record: everything that has happened this fight", () => Game.Open(new LogOverlay())));
        row.AddChild(Ui.IconButton("bar-sheet", Emblem.Relic, "Run sheet: leader, doctrines and supplies", () => Game.Open(new RunSheet())));
        row.AddChild(Ui.IconButton("bar-guide", Emblem.Guide, "Field guide (H)", () => Game.Open(new GuideOverlay())));
        _mapMode = Ui.IconButton("map-mode", Emblem.Board, "Tactical view (V): a flat map with nothing in the way of any tile", ToggleMap);
        _mapMode.ToggleMode = true;
        row.AddChild(_mapMode);
        row.AddChild(Ui.IconButton("bar-menu", Emblem.Menu, "Pause (Esc)", () => Game.Open(new PauseMenu())));

        var plate = UiTheme.Flat(new Color("#0b1013"), Palette.Line, 0, 0);
        plate.BorderWidthBottom = 1;
        plate.ContentMarginLeft = plate.ContentMarginRight = 18;
        plate.ContentMarginTop = plate.ContentMarginBottom = 6;
        var bar = Ui.Panel(row);
        bar.AddThemeStyleboxOverride("panel", plate);
        return bar;
    }

    /// <summary>An icon and a number that explain themselves on hover. Kept alive for the whole fight and re-read after every command.</summary>
    private Control Gauge(Emblem emblem, Func<string> value, Func<string> tooltip, Func<bool>? alarm = null)
    {
        var label = Ui.Label("", UiTheme.Value);
        var icon = Ui.Icon(emblem, 28);
        var row = Ui.HBox(7, icon, label);
        row.MouseFilter = MouseFilterEnum.Stop;
        _gauges.Add(() =>
        {
            label.Text = value();
            row.TooltipText = tooltip();
            bool raised = alarm?.Invoke() == true;
            icon.Modulate = raised ? Palette.Warning.Lightened(.2f) : Colors.White;
            if (raised) label.AddThemeColorOverride("font_color", Palette.Warning.Lightened(.2f)); else label.RemoveThemeColorOverride("font_color");
        });
        return row;
    }

    /// <summary>Nothing is rebuilt: the gauges re-read the fight and the views keep their animation state.</summary>
    public override void Refresh() => RefreshHud();

    private void RefreshHud()
    {
        var battle = Battle;
        foreach (var gauge in _gauges) gauge();
        _phase.Text = battle.Phase switch
        {
            Phase.Command => "END TURN  >",
            Phase.Discard => $"DISCARD {Discards.Count}/{battle.RequiredDiscards}  >",
            Phase.Enemy => "RESOLVING",
            Phase.Victory => "CLAIM SECTOR  >",
            _ => "FINAL REPORT  >"
        };
        _phase.Disabled = battle.Phase == Phase.Enemy || battle.Phase == Phase.Discard && Discards.Count != battle.RequiredDiscards;
        _phase.TooltipText = battle.Phase switch
        {
            Phase.Command => "Space. Ends your orders: you discard, your pieces carry out their default actions, then the enemy moves and acts.",
            Phase.Discard => "Space. Confirm the discard. Your pieces act at once.",
            _ => "Space"
        };
    }

    public override void _Process(double delta)
    {
        Delta = (float)delta * (Options.FastAnimations ? 2 : 1);
        Clock += Delta;
        EffectClock += Delta;
        _lock = Math.Max(0, _lock - Delta);
        NoticeTime = Math.Max(0, NoticeTime - Delta);
        Effects.RemoveAll(e => EffectClock - e.Start > 1.8f);
        foreach (string key in _motions.Where(p => Clock - p.Value.Start > .35f).Select(p => p.Key).ToArray()) _motions.Remove(key);
        if (_lock > 0) return;
        _enemyActing = false;
        if (Battle.Phase == Phase.Enemy) { EnemyTurn(); return; }
        if (NoticeTime > 0 || _nextNotice.Length == 0) return;
        Notify(_nextNotice, "Move, deploy and play cards in any order.");
        _nextNotice = "";
    }

    private void Notify(string title, string detail, string next = "")
    {
        NoticeTitle = title;
        NoticeDetail = detail;
        _nextNotice = next;
        NoticeTime = next.Length > 0 ? Math.Max(.85f, _lock) : 1.8f;
    }

    // ---- Animation ------------------------------------------------------------------------------------------

    private Dictionary<string, Piece> Pieces()
    {
        var pieces = new Dictionary<string, Piece> { ["hq"] = new(Battle.CommanderCell, UnitFigure.Heavy, false, true, EnemyLook.Standard) };
        foreach (var troop in Battle.Troops) pieces["t" + troop.Card.Id] = new(troop.Cell, BoardArt.FigureOf(troop.Kind), false, false, EnemyLook.Standard);
        foreach (var enemy in Battle.Enemies) pieces["e" + enemy.Id] = new(enemy.Cell, BoardArt.FigureOf(enemy.Definition), true, false, enemy.Definition.Look);
        return pieces;
    }

    /// <summary>Runs a rules command and, when it succeeds, animates everything it changed on the board.</summary>
    private CommandResult Execute(Func<CommandResult> command, float delay = 0)
    {
        var before = Pieces();
        var result = command();
        if (result.Ok) Animate(before, delay);
        return result;
    }

    /// <summary>Arrivals drop in, moves slide, then the volley plays out; a piece that fell fades when its last hit lands.</summary>
    private void Animate(Dictionary<string, Piece> before, float delay)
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
        AnimateImpacts(Options.ReducedMotion ? 0 : Math.Max(delay, moved ? .32f : 0));
        foreach (var (key, piece) in before)
            if (!after.ContainsKey(key))
                _board.Fade(piece.Figure, piece.Hostile, piece.Commander, piece.Look, piece.Cell,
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
        float stagger = Options.ReducedMotion ? 0 : impacts.Count > 8 ? .09f : .15f;
        for (int i = 0; i < impacts.Count; i++) Effects.Add(new VisualImpact(impacts[i], delay + i * stagger));
        _lock = Math.Max(_lock, Effects[^1].Start + (impacts.Any(i => i.Combos.Length > 0) ? 1.15f : .45f));
        _board.PlayImpacts(Effects);
    }

    // ---- Selection ------------------------------------------------------------------------------------------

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
        if (Battle.Phase == Phase.Discard) Hint = DiscardPrompt;
        if (had) RefreshHud();
        return had;
    }

    private string DiscardPrompt => $"Choose {Battle.RequiredDiscards} card{(Battle.RequiredDiscards == 1 ? "" : "s")} to discard. Your pieces act as soon as you confirm.";
    private bool IsDeploy(int cardId) => Battle.GetCard(cardId).Definition.Effect == EffectKind.Deploy;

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
            Hint = Discards.Count == battle.RequiredDiscards ? "Confirm the discard. Your pieces act, then the enemy." : DiscardPrompt;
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
            Hint = SelectedRecruit.HasValue ? "Choose a marked landing tile." : battle.Reserve.Count == 0 ? "No recruits are waiting in reserve." : "Choose a recruit from the reserves on the left.";
        }
        else Hint = battle.CardTargets(id).Count == 0 ? "No legal targets. Cancel, or deploy a troop first."
            : $"{card.Name}: choose a marked {(card.Definition.Target == TargetKind.Troop ? "troop" : card.Definition.Target == TargetKind.Enemy ? "enemy" : "tile")}.";
        RefreshHud();
    }

    /// <summary>A recruit waiting beside the field. Picking one also picks up a Deploy order if the hand holds one.</summary>
    public void ClickRecruit(int id)
    {
        var battle = Battle;
        if (Locked || battle.Phase != Phase.Command || battle.Reserve.FirstOrDefault(c => c.Id == id) is not { } recruit) return;
        Game.Audio.Click();
        bool deselect = SelectedRecruit == id;
        int held = SelectedCard is { } card && IsDeploy(card) ? card : battle.Hand.FirstOrDefault(IsDeploy, -1);
        ClearSelection();
        if (!deselect)
        {
            SelectedRecruit = id;
            if (held < 0) Hint = $"{recruit.Name} needs a Deploy order, and none is in your hand this round.";
            else if (battle.Ap < recruit.Definition.Cost) Hint = $"{recruit.Name} needs {recruit.Definition.Cost} AP to deploy.";
            else
            {
                SelectedCard = held;
                Hint = $"{recruit.Name}: choose a marked landing tile.";
            }
        }
        RefreshHud();
    }

    private void ToggleMap()
    {
        _board.Flat = !_board.Flat;
        _mapMode.SetPressedNoSignal(_board.Flat);
    }

    public void OpenPile(Zone pile)
    {
        Game.Audio.Click();
        Game.Open(DeckOverlay.Create(pile));
    }

    // ---- Commands -------------------------------------------------------------------------------------------

    private void PlayCard(int id, Cell? target)
    {
        var battle = Battle;
        var card = battle.GetCard(id);
        int? recruit = SelectedRecruit;
        var result = Execute(() => battle.Play(id, target, recruit));
        if (result.Ok)
        {
            Vector2 to = _board.GlobalPosition + (target.HasValue ? _board.CellPoint(target.Value) + new Vector2(0, -30) : _board.Size / 2) - _hand.GlobalPosition;
            _hand.Play(card, to, battle.Zones[id]);
            Game.Audio.Card();
            ClearSelection();
            // A recruit that has just landed stays selected, so its reach and its move are on screen at once.
            if (card.Definition.Effect == EffectKind.Deploy && battle.Troops.Any(t => t.Card.Id == recruit)) SelectedTroop = recruit;
        }
        Game.Do(result);
    }

    public void ArmAbility()
    {
        if (Locked || Battle.Phase != Phase.Command || Battle.Ability is not { } ability) return;
        if (Battle.AbilityCooldown > 0) { Game.Toast($"{ability.Name} is recharging: {Battle.AbilityCooldown} round{(Battle.AbilityCooldown == 1 ? "" : "s")}.", true); return; }
        if (ability.Target == TargetKind.None) { UseAbility(null); return; }
        bool arm = !AbilityArmed;
        ClearSelection();
        AbilityArmed = arm;
        if (arm) Hint = $"{ability.Name}: choose a marked target.";
        RefreshHud();
    }

    private void UseAbility(Cell? target)
    {
        var result = Execute(() => Battle.UseAbility(target));
        if (result.Ok) ClearSelection();
        Game.Do(result);
    }

    public void SelectSupply(int slot)
    {
        var battle = Battle;
        if (Locked || battle.Phase != Phase.Command || slot >= battle.Supplies.Count) return;
        var supply = Content.Supply(battle.Supplies[slot]);
        if (battle.SupplyUses <= 0) { Game.Toast("No supply uses left this round.", true); return; }
        bool deselect = SelectedSupply == slot;
        ClearSelection();
        if (deselect) { RefreshHud(); return; }
        if (supply.Target == TargetKind.None) { UseSupply(slot, null); return; }
        SelectedSupply = slot;
        Hint = $"{supply.Name}: choose a marked target.";
        RefreshHud();
    }

    private void UseSupply(int slot, Cell? target)
    {
        var result = Execute(() => Battle.UseSupply(slot, target));
        if (result.Ok) ClearSelection();
        Game.Do(result);
    }

    public void ClickCell(Cell cell)
    {
        var battle = Battle;
        if (Locked || battle.Phase != Phase.Command) return;
        if (AbilityArmed) { UseAbility(cell); return; }
        if (SelectedSupply is { } slot) { UseSupply(slot, cell); return; }
        if (SelectedCard is { } card)
        {
            if (IsDeploy(card) && SelectedRecruit is null) { Game.Toast("Choose a recruit from the reserves first.", true); return; }
            PlayCard(card, cell);
            return;
        }
        var troop = battle.Troops.FirstOrDefault(t => t.Cell == cell);
        var enemy = battle.Enemies.FirstOrDefault(e => e.Cell == cell);
        if (cell == battle.CommanderCell)
        {
            ClearSelection();
            CommanderSelected = true;
            Hint = battle.CommanderMoveReady ? "HQ: choose a marked tile to relocate." : "HQ has already relocated this turn.";
            RefreshHud();
            return;
        }
        if (troop is null && enemy is null)
        {
            if (CommanderSelected && battle.CommanderMoves().Contains(cell)) { Game.Do(Execute(() => battle.MoveCommander(cell))); return; }
            if (SelectedTroop is { } id && battle.Troops.FirstOrDefault(t => t.Card.Id == id) is { } actor && battle.LegalMoves(actor).Contains(cell))
            {
                Game.Do(Execute(() => battle.Move(id, cell)));
                return;
            }
        }
        ClearSelection();
        SelectedTroop = troop?.Card.Id;
        SelectedEnemy = enemy?.Id;
        RefreshHud();
    }

    // ---- The turn -------------------------------------------------------------------------------------------

    public void AdvancePhase()
    {
        if (Locked) return;
        var battle = Battle;
        switch (battle.Phase)
        {
            case Phase.Command:
                var ended = battle.EndTurn();
                if (!ended.Ok) { Game.Do(ended); return; }
                ClearSelection();
                Game.Audio.Click();
                // A hand of two or fewer has nothing to choose between.
                if (battle.RequiredDiscards == battle.Hand.Count)
                {
                    foreach (int id in battle.Hand) Discards.Add(id);
                    ConfirmDiscard();
                    return;
                }
                Hint = DiscardPrompt;
                Game.Do(ended);
                break;
            case Phase.Discard:
                ConfirmDiscard();
                break;
            case Phase.Victory or Phase.Defeat:
                Game.Do(Run.FinishBattle());
                break;
        }
    }

    /// <summary>The cards go to the pile, then every deployed piece carries out its default action.</summary>
    private void ConfirmDiscard()
    {
        var battle = Battle;
        var thrown = Discards.Select(battle.GetCard).ToArray();
        var result = Execute(() => battle.ConfirmDiscard(thrown.Select(c => c.Id)), thrown.Length * .13f + (thrown.Length > 0 ? .4f : 0));
        if (result.Ok)
        {
            for (int i = 0; i < thrown.Length; i++) _hand.Discard(thrown[i], i);
            ClearSelection();
            _lock = Math.Max(_lock, .5f + thrown.Length * .13f);
            if (battle.Phase == Phase.Enemy)
                Notify("Action phase", battle.Troops.Count == 0 ? "No pieces on the field. Nothing fires." : "Every piece carries out its default action.");
        }
        Game.Do(result);
    }

    /// <summary>Runs by itself once your pieces have finished: committed moves, then each enemy's action, then the next hand.</summary>
    private void EnemyTurn()
    {
        var battle = Battle;
        int hp = battle.OrganisationHp;
        var result = Execute(battle.EnemyTurn);
        _enemyActing = true;
        _lock = Math.Max(_lock, .75f);
        int lost = hp - battle.OrganisationHp;
        Notify("Enemy turn", lost > 0 ? $"HQ took {lost} damage." : "HQ was not hit.", battle.Phase == Phase.Command ? $"Your orders / Round {battle.Round}" : "");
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
