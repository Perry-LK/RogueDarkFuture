using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>
/// Native smoke scenarios: <c>godot --path . -- --smoke-test --smoke-screen=NAME [--screenshot=PATH]</c>.
/// Each scenario drives the real UI with injected mouse and key events, asserts what it can, optionally saves a
/// screenshot and exits (0 = pass). All persistence is redirected to a temporary folder that is removed afterwards.
/// Add a scenario by adding a case to <see cref="Script"/>.
/// </summary>
public partial class SmokeRunner : Node
{
    private Game _game = null!;
    private string _scenario = "title";
    private string? _screenshot;
    private readonly Queue<(Action Run, float Delay, bool DuringLock)> _steps = new();
    private float _time, _next = .6f;
    private int _closing = -1;

    public static SmokeRunner Create(Game game, string[] args)
    {
        string? Arg(string name) => args.FirstOrDefault(a => a.StartsWith(name, StringComparison.Ordinal))?[name.Length..];
        return new SmokeRunner { _game = game, _scenario = Arg("--smoke-screen=") ?? "title", _screenshot = Arg("--screenshot=") };
    }

    public override void _Ready() => Script();

    public override void _Process(double delta)
    {
        if (_closing >= 0)
        {
            if (_closing-- > 0) return;
            if (_screenshot is not null) GetViewport().GetTexture().GetImage().SavePng(_screenshot);
            Quit(0);
            return;
        }
        _time += (float)delta;
        if (_time > 40) { Fail("Scenario timed out."); return; }
        if (_steps.Count == 0 || _time < _next) return;
        if (_game.Current is CombatScreen { Locked: true } && !_steps.Peek().DuringLock) return;
        var step = _steps.Dequeue();
        step.Run();
        _next = _time + step.Delay;
    }

    // ---- Step helpers ---------------------------------------------------------------------------------------

    private void Step(Action action, float delay = .35f, bool duringLock = false) => _steps.Enqueue((action, delay, duringLock));
    private void Finish(bool duringLock = false) => Step(() => _closing = 3, 0, duringLock);

    private bool Check(bool condition, string message)
    {
        if (!condition) Fail(message);
        return condition;
    }

    private void Fail(string message)
    {
        GD.PushError("SMOKE FAILED: " + message);
        GD.PrintErr("SMOKE FAILED: " + message);
        Quit(1);
    }

    private void Quit(int code)
    {
        SetProcess(false);
        string root = _game.DataRoot;
        if (Path.GetFileName(root).StartsWith("FutureDark-native-", StringComparison.Ordinal) && Directory.Exists(root)) Directory.Delete(root, true);
        GetTree().Quit(code);
    }

    private void ClickAt(Vector2 canvasPoint)
    {
        // Injected events use window coordinates; the viewport maps them back through the stretch transform.
        Vector2 point = GetViewport().GetScreenTransform() * canvasPoint;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = point, GlobalPosition = point });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = point, GlobalPosition = point });
    }

    private void Press(string name, float delay = .35f) => Step(() =>
    {
        var control = _game.FindChild(name, true, false) as Control;
        if (!Check(control is { Visible: true } && control is not BaseButton { Disabled: true }, $"Missing or disabled control '{name}'.")) return;
        ClickAt(control!.GetGlobalTransformWithCanvas() * (control.Size / 2));
    }, delay);

    private void PressFirst(string prefix, float delay = .35f) => Step(() =>
    {
        var control = _game.FindChildren(prefix + "*", "", true, false).OfType<Control>().FirstOrDefault(c => c.IsVisibleInTree());
        if (Check(control is not null, $"No control named '{prefix}...'.")) ClickAt(control!.GetGlobalTransformWithCanvas() * (control.Size / 2));
    }, delay);

    private static void Tap(Key key, bool shift = false)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true, ShiftPressed = shift });
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false, ShiftPressed = shift });
    }

    private CombatScreen Fight => _game.Current as CombatScreen ?? throw new InvalidOperationException("Not in combat.");
    private Combat Battle => _game.Run!.Battle!;
    private void ClickCell(Func<Cell> cell, float delay = .35f) => Step(() =>
        ClickAt(Fight.Board.GetGlobalTransformWithCanvas() * Fight.Board.CellPoint(cell())), delay);
    private void ClickCard(string definition, float delay = .35f) => Step(() =>
    {
        int id = Battle.Hand.FirstOrDefault(card => Battle.GetCard(card).Definition.Id == definition, -1);
        if (Check(id >= 0, $"No '{definition}' in hand.")) ClickAt(Fight.Hand.GetGlobalTransformWithCanvas() * Fight.Hand.Grip(id));
    }, delay);
    /// <summary>Clicks something else in the card row: the leader ability, a supply, a pile.</summary>
    private void ClickRow(Func<Rect2> rect, float delay = .35f) => Step(() => ClickAt(Fight.Hand.GetGlobalTransformWithCanvas() * rect().GetCenter()), delay);
    private void ClickRecruit(int id) => Step(() =>
    {
        var pad = Fight.Board.RecruitRect(id);
        if (Check(pad.HasArea(), $"Recruit {id} is not waiting in reserve.")) ClickAt(Fight.Board.GetGlobalTransformWithCanvas() * pad.GetCenter());
    });
    private void EndTurn()
    {
        Press("phase");
        Step(() => Check(Battle.Phase == Phase.Discard && Battle.RequiredDiscards == 2, "Ending the turn must ask for the discard."));
        Step(() => ClickAt(Fight.Hand.GetGlobalTransformWithCanvas() * Fight.Hand.Grip(Battle.Hand[0])));
        Step(() => ClickAt(Fight.Hand.GetGlobalTransformWithCanvas() * Fight.Hand.Grip(Battle.Hand[1])));
        Press("phase", .3f);
    }

    // ---- Fixtures -------------------------------------------------------------------------------------------

    private static RunSnapshot Fresh(FactionId faction, int seed = 7)
    {
        var run = new RunState(seed, faction, Unlocks.MaxTier);
        run.StartAct(1);
        return run.SnapshotForSave();
    }

    private static RunSnapshot WithDeck(RunSnapshot snapshot, params string[] cards)
        => snapshot with { Cards = cards.Select((id, index) => new SavedCard(index + 1, id, false)).ToArray() };

    /// <summary>Secures the middle row far enough that the first site of a kind is open, then enters it.</summary>
    private static RunSnapshot At(RunSnapshot snapshot, SiteKind kind, int act = 1, bool enter = true)
    {
        var district = District.Generate(snapshot.Seed, act);
        var site = district.Sites.First(s => s.Kind == kind);
        int through = site.IsBoss ? District.Columns - 2 : site.Row == 1 ? site.Column - 1 : site.Column;
        return snapshot with
        {
            Act = act, Screen = RunScreen.District, Current = null, ReplaySite = enter ? site.Id : null, Alert = 0,
            Completed = district.Sites.Where(s => s.Row == 1 && s.Column <= through && !s.IsBoss).Select(s => s.Id).ToArray(),
            CompletedActs = Enumerable.Range(1, act - 1).ToArray()
        };
    }

    private void Start(RunSnapshot snapshot) => Step(() => _game.StartRun(RunState.Restore(snapshot)), .6f);

    /// <summary>Ends the current fight through the rules (not the UI) so later screens can be reached quickly.</summary>
    private void WinFight()
    {
        var battle = Battle;
        for (int guard = 0; guard < 200 && battle.Phase != Phase.Victory; guard++)
        {
            foreach (var enemy in battle.Enemies) { enemy.Hp = 1; enemy.Block = 0; }
            int pulse = battle.Hand.FirstOrDefault(id => battle.GetCard(id).Definition.Id == "pulse", -1);
            if (battle.Phase == Phase.Command && pulse >= 0 && battle.Ap > 0) battle.Play(pulse, battle.Enemies[0].Cell);
            else if (battle.Phase == Phase.Command) battle.EndTurn();
            else if (battle.Phase == Phase.Discard) battle.ConfirmDiscard(battle.Hand.Take(battle.RequiredDiscards).ToArray());
            else if (battle.Phase == Phase.Enemy) battle.EnemyTurn();
            else break;
        }
        Check(battle.Phase == Phase.Victory, "Fixture fight could not be won.");
        _game.Do(_game.Run!.FinishBattle());
    }

    private static readonly string[] Pulses = Enumerable.Repeat("pulse", 10).ToArray();

    // ---- Scenarios ------------------------------------------------------------------------------------------

    private void Script()
    {
        string name = _scenario;
        FactionId faction = FactionId.Resistance;
        foreach (FactionId candidate in Enum.GetValues<FactionId>())
            if (name.EndsWith("-" + candidate.ToString().ToLowerInvariant(), StringComparison.Ordinal))
            {
                faction = candidate;
                name = name[..name.LastIndexOf('-')];
            }

        // zone-NAME opens a skirmish in that zone type, boss-NAME its headquarters: one scenario per kind of place.
        if (name.StartsWith("zone-", StringComparison.Ordinal) || name.StartsWith("boss-", StringComparison.Ordinal))
        {
            if (!Enum.TryParse(name[5..], true, out ZoneId id)) { Fail($"Unknown zone in '{_scenario}'."); return; }
            var zone = Zones.Of(id);
            bool boss = name[0] == 'b' || id == ZoneId.Command;
            int seed = Enumerable.Range(1, 400).First(s => Zones.For(s, zone.Tier).Id == id);
            string commander = id == ZoneId.Command ? Zones.Nemesis(faction).Boss.Name : zone.Boss.Name;
            Start(WithDeck(At(Fresh(faction, seed), boss ? SiteKind.Headquarters : SiteKind.Skirmish, zone.Tier), Content.Faction(faction).StarterDeck));
            Step(() => Check(_game.Current is CombatScreen && Battle.Board.Zone == id && Battle.Enemies.Any(e => e.Definition.Name == commander) == boss,
                $"{zone.Name} must open as its own kind of fight{(boss ? $", held by {commander}" : "")}."), 1.2f);
            Finish();
            return;
        }

        switch (name)
        {
            case "title": break;
            case "leaders":
                Press("title-new");
                Press("leader-" + faction);
                Step(() => Check(_game.Current is LeaderSelectScreen, "New run must open the leader select screen."));
                break;
            case "keyboard":
                Step(() => Tap(Key.Tab));
                Step(() => Check(GetViewport().GuiGetFocusOwner() is Button, "Tab must focus a menu button."));
                for (int i = 0; i < 12; i++)
                    Step(() => { if (GetViewport().GuiGetFocusOwner()?.Name != "title-new") Tap(Key.Tab); }, .08f);
                Step(() => Tap(Key.Enter));
                Step(() => Check(_game.Current is LeaderSelectScreen, "Enter on NEW RUN must open the leader select screen."));
                Step(() => Tap(Key.Escape));
                Step(() => Check(_game.Current is TitleScreen, "Escape must return to the title."));
                break;
            case "options":
                Press("title-options");
                Press("options-tab-1");
                Press("option-text-next");
                Step(() => Check(_game.Settings.TextScale > 1.05f && new Settings(Path.Combine(_game.DataRoot, "settings.cfg")) is var saved &&
                    saved.Load() is null && saved.TextScale > 1.05f, "Text size must apply and persist."));
                Press("option-text-prev");
                Press("options-tab-0");
                break;
            case "guide": Press("title-guide"); Press("guide-tab-3"); break;
            case "collection": Press("title-collection"); Press("collection-tab-" + ((int)faction + 1)); break;
            case "city":
                Press("title-new");
                Press("leader-" + faction);
                Press("leader-begin", .6f);
                Step(() => Check(_game.Run?.Faction.Id == faction && _game.Current is CityScreen, "Beginning a run must open the city as the chosen leader."));
                break;
            case "liberated":
                Start(Fresh(faction) with { Screen = RunScreen.City, Act = 4, CompletedActs = [1, 2, 3, 4], Doctrines = [Content.Faction(faction).Doctrines[0].Id, "mobilise"] });
                break;
            case "district":
                Start(At(Fresh(faction), SiteKind.Exchange, enter: false));
                Step(() => ClickAt(DistrictMap.GetGlobalTransformWithCanvas() * DistrictMap.Centre(_game.Run!.District.Headquarters)));
                Step(() => Check(_game.FindChild("site-begin", true, false) is Button { Disabled: true }, "A distant headquarters must not be enterable."));
                Step(() => Tap(Key.Left));
                break;
            case "lockdown":
                Start(At(Fresh(faction), SiteKind.Exchange, enter: false) with { Alert = 8 });
                Step(() => Check(_game.Run!.Lockdown && _game.Run.Available.Single() == _game.Run.District.Headquarters.Id, "Lockdown must leave only the headquarters."));
                break;
            case "combat":
                Press("title-new");
                Press("leader-" + faction);
                Press("leader-begin", .6f);
                Press("district-1", .6f);
                Press("site-begin", .8f);
                Step(() => Check(_game.Current is CombatScreen && Battle.Round == 1 && _game.ListSaves().Count == 1, "Entering an operation must start a fight and autosave one slot."));
                break;
            case "act3":
                Start(WithDeck(At(Fresh(faction), SiteKind.Skirmish, 3), Content.Faction(faction).StarterDeck));
                break;
            case "combo":
            case "preview":
            case "enemyturn":
                Step(() =>
                {
                    for (int seed = 1; seed <= 400; seed++)
                    {
                        var run = RunState.Restore(WithDeck(At(Fresh(FactionId.Resistance, seed), SiteKind.Skirmish),
                            "runner", "marksman", "marksman", "recon", "recon", "network", "network", "pulse", "march", "strike"));
                        var battle = run.Battle!;
                        bool lane = battle.Board.Deployment.Any(cell => battle.CanEnter(cell) && battle.Enemies.Any(e => battle.AttackCells(PieceKind.Marksman, cell).Contains(e.Cell)));
                        if (!lane || !new[] { "deploy", "recon" }.All(id => battle.Hand.Any(card => battle.GetCard(card).Definition.Id == id))) continue;
                        _game.StartRun(run);
                        return;
                    }
                    Fail("No seed offered a Ghost Signal opening.");
                }, .8f);
                // Clicking a recruit picks up the Deploy order in hand: no card click needed.
                ClickRecruit(2);
                Step(() => Check(Fight.SelectedRecruit == 2 && Fight.SelectedCard is { } order && Battle.GetCard(order).Definition.Effect == EffectKind.Deploy,
                    "Clicking a waiting recruit must also take up a Deploy order."));
                ClickCell(() => Battle.Board.Deployment.First(cell => Battle.CanEnter(cell) && Battle.Enemies.Any(e => Battle.AttackCells(PieceKind.Marksman, cell).Contains(e.Cell))));
                Step(() => Check(Battle.Troops.Count == 1 && Fight.SelectedTroop == Battle.Troops[0].Card.Id,
                    "Clicking a deployment tile must deploy the recruit and leave it selected."));
                ClickCard("recon");
                if (name == "preview")
                {
                    ClickCell(() => Battle.Troops[0].Cell);
                    Step(() => Check(Fight.SelectedTroop == Battle.Troops[0].Card.Id && Battle.Phase == Phase.Command && Battle.ComboHits == 0,
                        "Selecting a piece previews its default action; nothing fires during orders."));
                    break;
                }
                EndTurn();
                Step(() => Check(Battle.ComboHits > 0 && Fight.Effects.Any(e => e.Impact.Combos.Contains("GHOST SIGNAL")),
                    "After the discard the Marksman must fire by itself and connect Ghost Signal."), .5f, true);
                if (name == "enemyturn")
                    Step(() => Check(Battle.Round == 2 && Battle.Phase == Phase.Command && Battle.Hand.Count > 0,
                        "The enemy turn must follow the action phase by itself and deal the next hand."));
                Finish(name == "combo");
                return;
            case "blast":
                Start(WithDeck(At(Fresh(faction), SiteKind.Skirmish), Pulses));
                int fuel = 0;
                Step(() => fuel = Battle.Board.Volatile.Count);
                ClickCard("pulse");
                ClickCell(() => Battle.Board.Volatile.Keys.OrderBy(c => c.Y).ThenBy(c => c.X).First());
                Step(() => Check(Battle.Board.Volatile.Count < fuel && Fight.Effects.Any(e => e.Impact.Kind == ImpactKind.Blast),
                    "A Signal Spike on a fuel cell must detonate it."), .3f, true);
                Finish(true);
                return;
            case "ability":
                Start(WithDeck(At(Fresh(faction), SiteKind.Skirmish), Content.Faction(faction).StarterDeck));
                ClickRow(() => Fight.Hand.AbilityRect);
                if (Content.Faction(faction).Leader.Ability.Target != TargetKind.None) ClickCell(() => Battle.Enemies[0].Cell);
                Step(() => Check(Battle.AbilityCooldown > 0 && Battle.Ap >= Combat.BaseAp, "A leader ability must go on cooldown and cost no AP."));
                break;
            case "vendor":
                Start(At(Fresh(faction) with { Funds = 260 }, SiteKind.Exchange));
                Press("buy-0");
                Step(() => Check(_game.Run!.Deck.Count == 11 && _game.Run.Funds < 260 && _game.Run.Purchased.Contains(0), "Buying a card must add it and charge once."));
                Press("vendor-refit");
                PressFirst("pick-");
                Step(() => Check(_game.Run!.Deck.Count(c => c.Upgraded) == 1 && _game.TopOverlay is null, "A refit must upgrade exactly the chosen card."));
                break;
            case "orders":
                Start(At(Fresh(FactionId.Resistance), SiteKind.Skirmish));
                Step(() => Check(Battle.Board.Cells.All(c => Fight.Board.CellAt(Fight.Board.CellPoint(c)) == c),
                    "Raised field picking must prefer the tile center over foreground sprites."));
                Press("map-mode");
                Step(() => Check(Fight.Board.Flat && Battle.Board.Cells.All(c => Fight.Board.CellAt(Fight.Board.CellPoint(c)) == c),
                    "Every tile must be pickable in tactical view, including tiles behind HQ, units and walls."));
                ClickCard("deploy");
                ClickRecruit(2);
                ClickCell(() => Battle.Board.Deployment.First(Battle.CanEnter));
                Step(() => Check(Battle.Troops.Single().Card.Id == 2 && Battle.Phase == Phase.Command, "Deploy must land the chosen recruit without closing card play."));
                ClickCell(() => Battle.Troops[0].Cell);
                Step(() => Check(Fight.SelectedTroop == Battle.Troops[0].Card.Id, "Clicking a piece must select it."));
                Cell origin = default;
                ClickCell(() => { origin = Battle.Troops[0].Cell; return Battle.LegalMoves(Battle.Troops[0]).First(); });
                Step(() => Check(Battle.Troops[0].Cell != origin && Battle.Troops[0].MovesMade == 1, "Clicking a marked tile must move the selected troop."));
                Step(() => Tap(Key.Escape));
                Step(() => Check(Fight.SelectedTroop is null && _game.TopOverlay is null, "Escape must clear a selection before it pauses."));
                ClickCell(() => Battle.CommanderCell);
                Cell hq = default;
                ClickCell(() => { hq = Battle.CommanderCell; return Battle.CommanderMoves().First(); });
                Step(() => Check(Battle.CommanderCell != hq && Battle.Phase == Phase.Command && !Battle.CommanderMoveReady,
                    "HQ can relocate once in the same turn as a recruit deploys and moves."));
                break;
            case "event": Start(At(Fresh(faction), SiteKind.Contact)); break;
            case "reward":
                Start(WithDeck(At(Fresh(faction), SiteKind.RedZone), Pulses));
                Step(WinFight, .6f);
                Step(() => Check(_game.Current is RewardScreen && _game.Run!.Rewards.All(r => r.Upgraded), "Red zones must pay veteran cards."));
                break;
            case "doctrine":
                Start(WithDeck(At(Fresh(faction), SiteKind.Headquarters), Pulses));
                Step(WinFight, .6f);
                Press("reward-skip", .6f);
                Step(() => Check(_game.Current is DoctrineScreen && _game.Run!.DoctrineOffers.Count == 3, "A liberated district must offer three doctrines."));
                break;
            case "doctrine-adopt":
                Start(WithDeck(At(Fresh(faction), SiteKind.Headquarters), Pulses));
                Step(WinFight, .6f);
                Press("reward-skip", .6f);
                Step(() => ClickAt(DoctrineButton().GetGlobalTransformWithCanvas() * (DoctrineButton().Size / 2)), .6f);
                Step(() => Check(_game.Current is CityScreen && _game.Run!.Doctrines.Count == 1 && _game.Run.CompletedActs.Contains(1), "Adopting a doctrine must return to the city."));
                Press("bar-sheet");
                break;
            case "united":
                Start(WithDeck(At(Fresh(faction), SiteKind.Headquarters, 5), Pulses));
                Step(WinFight, .6f);
                Press("reward-skip", .6f);
                Step(() => Check(_game.Current is DoctrineScreen && _game.Run!.DoctrinePicks == 2 && _game.Run.MaxHp == RunState.BaseMaxHp + 8,
                    "The fifth district must unite the city: +8 maximum HP and two doctrine picks."));
                Step(() => ClickAt(DoctrineButton().GetGlobalTransformWithCanvas() * (DoctrineButton().Size / 2)), .6f);
                Step(() => Check(_game.Current is DoctrineScreen && _game.Run!.DoctrinePicks == 1 && _game.Run.Doctrines.Count == 1, "The second pick must follow the first."));
                break;
            case "end":
                Start(At(Fresh(faction) with { Hp = 1, Victories = 9 }, SiteKind.Skirmish));
                Step(() =>
                {
                    var battle = Battle;
                    for (int i = 0; i < 80 && battle.Phase != Phase.Defeat; i++)
                    {
                        battle.EndTurn();
                        if (battle.Phase == Phase.Discard) battle.ConfirmDiscard(battle.Hand.Take(battle.RequiredDiscards).ToArray());
                        if (battle.Phase == Phase.Enemy) battle.EnemyTurn();
                    }
                    _game.Do(_game.Run!.FinishBattle());
                }, .6f);
                Step(() => Check(_game.Current is EndScreen && _game.EarnedXp > 0 && _game.ListSaves().Count == 0, "Defeat must award XP once and clear the slot."));
                break;
            case "saves":
                Press("title-new");
                Press("leader-" + faction);
                Press("leader-begin", .6f);
                Press("district-1", .6f);
                Press("site-begin", .8f);
                ClickRow(() => Fight.Hand.SupplyRect(0));
                Step(() => Check(_game.Run!.Supplies.Count == Content.Faction(faction).StarterSupplies.Length - 1, "Using a supply must consume it."));
                Step(() => Tap(Key.Escape));
                Press("pause-menu", .6f);
                Step(() => Check(_game.Current is TitleScreen && _game.Run is null, "Save & main menu must return to the title."));
                Press("title-continue", .8f);
                Step(() => Check(_game.Current is CombatScreen && Battle.Round == 1 && _game.Run!.Supplies.Count == Content.Faction(faction).StarterSupplies.Length &&
                    _game.ListSaves().Count == 1, "Continue must restore the operation's entrance in a single slot."));
                Step(() => Tap(Key.Escape));
                Press("pause-menu", .6f);
                Press("title-slots");
                break;
            case "pause":
                Start(At(Fresh(faction), SiteKind.Skirmish));
                Step(() => Tap(Key.Escape));
                Step(() => Check(_game.TopOverlay is PauseMenu, "Escape with nothing selected must pause."));
                break;
            case "deck": Start(Fresh(faction)); Press("bar-deck"); break;
            case "sheet": Start(Fresh(faction) with { Doctrines = [Content.Faction(faction).Doctrines[0].Id] }); Press("bar-sheet"); break;
            default: Fail($"Unknown smoke scenario '{_scenario}'."); return;
        }
        Finish();
    }

    private DistrictMapView DistrictMap => (DistrictMapView)_game.FindChild("district-map", true, false);
    private Button DoctrineButton() => (Button)_game.FindChild("doctrine-" + _game.Run!.DoctrineOffers[0].Id, true, false);
}
