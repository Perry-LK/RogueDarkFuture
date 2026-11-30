namespace FutureDark.Rules;

/// <summary>
/// One encounter: card zones, phases, the board and both squads.
/// One stage per side: Command (cards, moves and deployments in any order) -> discard -> every piece carries out
/// its default action -> the enemy moves and acts the same way -> next round.
/// Partials: Effects (cards, supplies, leader ability), Enemies (plans and resolution), Terrain.
/// </summary>
public sealed partial class Combat
{
    public const int BaseAp = 3, BaseDraw = 5, HandLimit = 9, BaseIntelRange = 2, BaseSupplySlots = 3;
    /// <summary>Enemy guard never exceeds this, so a bracing unit cannot stall a fight forever.</summary>
    public const int EnemyGuardCap = 12;

    private readonly Random _random;
    private readonly StatSheet _stats;
    private readonly Dictionary<int, Card> _cards;
    private readonly Dictionary<int, Zone> _zones;
    private readonly List<int> _draw = [], _hand = [], _discard = [];
    private readonly List<Card> _reserve;
    private readonly List<Troop> _fallen = [];
    private readonly List<Troop> _troops = [];
    private readonly List<Enemy> _enemies = [];
    private readonly List<TileEffect> _tiles = [];
    private readonly List<string> _log = [];
    private readonly List<Impact> _impacts = [];
    private readonly List<string> _supplies;
    private string? _lastSupply;
    private int _supplyAmplify;

    public Board Board { get; }
    public Phase Phase { get; private set; }
    public int Round { get; private set; }
    public int Ap { get; private set; }
    public int OrganisationHp { get; private set; }
    public int OrganisationBlock { get; private set; }
    public Cell CommanderCell { get; private set; }
    public bool CommanderMoveReady { get; private set; }
    private bool _commanderRooted;
    private int _apPenalty, _drawPenalty;
    public IReadOnlyList<Card> Reserve => _reserve;
    public IEnumerable<Card> Fallen => _fallen.Select(t => t.Card);
    public int IntelRounds { get; private set; }
    public int StrikeBonus { get; private set; }
    public int ComboHits { get; private set; }
    public int EnemyComboHits { get; private set; }
    public int SupplyUses { get; private set; }
    /// <summary>Funds earned by card effects during this fight; paid out by the run on victory.</summary>
    public int Bounty { get; private set; }
    public AbilityDef? Ability { get; }
    public int AbilityCooldown { get; private set; }
    public int AbilityRecharge => Ability is null ? 0 : Math.Max(1, Ability.Cooldown - _stats[Stat.AbilityHaste]);
    public int SupplySlots => Math.Max(1, BaseSupplySlots + _stats[Stat.SupplySlots]);
    public int IntelRange => Math.Max(0, BaseIntelRange + _stats[Stat.IntelRange]);

    public IReadOnlyList<string> Supplies => _supplies;
    public IReadOnlyList<int> DrawPile => _draw;
    public IReadOnlyList<int> Hand => _hand;
    public IReadOnlyList<int> DiscardPile => _discard;
    public IReadOnlyList<Troop> Troops => _troops;
    public IReadOnlyList<Enemy> Enemies => _enemies;
    public IReadOnlyList<TileEffect> Tiles => _tiles;
    public IReadOnlyList<string> Log => _log;
    public IReadOnlyList<Impact> Impacts => _impacts;
    public IReadOnlyDictionary<int, Zone> Zones => _zones;
    public int RequiredDiscards => Math.Min(2, _hand.Count);
    public int RawThreat => _enemies.Where(e => IsAttack(e.Step.Kind) && e.Jammed == 0 && ForecastCells(e).Contains(CommanderCell))
        .Sum(e => IncomingPower(e, PlannedEnemyPower(e), ForecastPosition(e), CommanderCell));
    public bool Danger => RawThreat > 0 && RawThreat * 4 >= OrganisationHp;

    public Combat(IEnumerable<Card> deck, int hp, Board board, IEnumerable<Spawn> spawns, int seed, Loadout? loadout = null)
    {
        if (hp <= 0) throw new ArgumentOutOfRangeException(nameof(hp));
        loadout ??= Loadout.None;
        _random = new Random(seed);
        _stats = loadout.Stats;
        Ability = loadout.Ability;
        _supplies = loadout.Supplies.ToList();
        if (_supplies.Count > SupplySlots || _supplies.Any(id => !Content.HasSupply(id)))
            throw new ArgumentException("Invalid supply inventory.", nameof(loadout));
        _cards = deck.ToDictionary(c => c.Id);
        _reserve = _cards.Values.Where(c => c.Definition.Piece.HasValue).ToList();
        foreach (var recruit in _reserve)
            _cards[recruit.Id] = new Card(recruit.Id, recruit.Upgraded ? Content.ForwardOrder : Content.DeployOrder);
        if (_cards.Count == 0) throw new ArgumentException("A combat deck cannot be empty.", nameof(deck));
        _zones = _cards.Keys.ToDictionary(id => id, _ => Zone.Draw);
        Board = board;
        CommanderCell = new Cell(board.Width / 2, board.Height - 1);
        if (!board.Accessible(CommanderCell)) throw new ArgumentException("Commander starting tile is blocked.", nameof(board));
        OrganisationHp = hp;
        _draw.AddRange(_cards.Keys);
        Shuffle(_draw);
        if (_reserve.Count > 0)
        {
            int order = _draw.FindLastIndex(id => GetCard(id).Definition.Effect == EffectKind.Deploy);
            (_draw[order], _draw[^1]) = (_draw[^1], _draw[order]);
        }
        int enemyId = 1;
        foreach (var spawn in spawns)
        {
            if (!board.Accessible(spawn.Cell) || IsOccupied(spawn.Cell))
                throw new ArgumentException("Enemy spawn must be on an unoccupied accessible cell.", nameof(spawns));
            _enemies.Add(new Enemy(enemyId++, spawn));
        }
        if (_enemies.Count == 0) throw new ArgumentException("A fight requires an enemy.", nameof(spawns));
        StartRound();
    }

    public Card GetCard(int id) => _cards[id];
    private void AddLog(string entry) => _log.Add(entry);

    public static DamageResult Damage(int hp, int block, int incoming)
    {
        if (hp < 0 || block < 0 || incoming < 0) throw new ArgumentOutOfRangeException(nameof(incoming));
        int absorbed = Math.Min(block, incoming);
        int lost = Math.Min(hp, incoming - absorbed);
        return new DamageResult(hp - lost, block - absorbed, lost);
    }

    private void Shuffle(List<int> pile)
    {
        for (int i = pile.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (pile[i], pile[j]) = (pile[j], pile[i]);
        }
    }

    private void StartRound()
    {
        Round++;
        bool first = Round == 1;
        Ap = Math.Max(1, BaseAp + _stats[Stat.ApPerRound] + (first ? _stats[Stat.FirstRoundAp] : 0) - _apPenalty);
        SupplyUses = Math.Max(0, 1 + _stats[Stat.SupplyUses]) + _troops.Count(t => t.Piece.Aura == Aura.Supply);
        OrganisationBlock += Math.Max(0, _stats[Stat.RoundBlock] + (first ? _stats[Stat.StartBlock] : 0));
        if (first) IntelRounds = Math.Max(IntelRounds, _stats[Stat.OpeningIntel]);
        else AbilityCooldown = Math.Max(0, AbilityCooldown - 1);
        StrikeBonus = 0;
        CommanderMoveReady = !_commanderRooted;
        _commanderRooted = false;
        foreach (var troop in _troops)
        {
            troop.Orders.Clear();
            troop.MovesLeft = troop.RootedRounds > 0 ? 0 : troop.Piece.Moves;
            troop.RootedRounds = Math.Max(0, troop.RootedRounds - 1);
            troop.MovesMade = 0;
            troop.Marched = false;
            troop.AttackBonus = troop.HoldBonus = troop.OverclockBonus = 0;
            if (_troops.Any(t => t != troop && t.Cell.Distance(troop.Cell) <= 1)) troop.Block += Math.Max(0, _stats[Stat.FormationBlock]);
        }
        DrawCards(Math.Max(1, BaseDraw + _stats[Stat.DrawPerRound] + (first ? _stats[Stat.FirstRoundDraw] : 0) - _drawPenalty));
        _apPenalty = _drawPenalty = 0;
        Phase = Phase.Command;
        PlanEnemies();
        AddLog($"Round {Round:00} / {Ap} AP. Enemy plans committed.");
    }

    internal void DrawCards(int attempts)
    {
        for (int i = 0; i < attempts; i++)
        {
            if (_draw.Count == 0)
            {
                if (_discard.Count == 0) break;
                _draw.AddRange(_discard);
                foreach (int id in _draw) _zones[id] = Zone.Draw;
                _discard.Clear();
                Shuffle(_draw);
            }
            int cardId = _draw[^1];
            _draw.RemoveAt(_draw.Count - 1);
            if (_hand.Count < HandLimit)
            {
                _hand.Add(cardId);
                _zones[cardId] = Zone.Hand;
            }
            else
            {
                _discard.Add(cardId);
                _zones[cardId] = Zone.Discard;
                AddLog($"Hand full / {GetCard(cardId).Name} overflowed to discard.");
            }
        }
    }

    public bool IsDenied(Cell cell) => Board.Terrain.Contains(cell) || Board.Walls.Contains(cell) || Board.Cover.ContainsKey(cell) ||
        _tiles.Any(t => t.Cell == cell && t.Kind is TileKind.Barricade or TileKind.Lockdown);
    public bool IsOccupied(Cell cell) => cell == CommanderCell || _troops.Any(t => t.Cell == cell) || _enemies.Any(e => e.Cell == cell);
    public bool CanEnter(Cell cell) => Board.Cells.Contains(cell) && !IsDenied(cell) && !IsOccupied(cell);

    /// <summary>Legal targets for any effect; cards, supplies and the leader ability all use this.</summary>
    public HashSet<Cell> Targets(TargetKind target, EffectKind effect)
    {
        if (effect == EffectKind.Pulse) return _enemies.Select(e => e.Cell).Concat(Board.Cover.Keys).ToHashSet();
        if (effect == EffectKind.Repair) return _troops.Where(t => t.Hp < t.MaxHp).Select(t => t.Cell).ToHashSet();
        if (effect is EffectKind.FireRelay or EffectKind.ShieldRelay)
            return Board.Cells.Where(c => CanEnter(c) && !_tiles.Any(t => t.Cell == c && t.IsRelay)).ToHashSet();
        return target switch
        {
            TargetKind.Deployment => Board.Deployment.Where(CanEnter).ToHashSet(),
            TargetKind.Troop => _troops.Select(t => t.Cell).ToHashSet(),
            TargetKind.Enemy => _enemies.Select(e => e.Cell).ToHashSet(),
            TargetKind.EmptyCell => Board.Cells.Where(CanEnter).ToHashSet(),
            TargetKind.Cell => Board.Cells.Where(c => !Board.Terrain.Contains(c)).ToHashSet(),
            TargetKind.None => [],
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };
    }

    public HashSet<Cell> CardTargets(int id)
    {
        var def = GetCard(id).Definition;
        if (def == Content.ForwardOrder)
            return Board.Cells.Where(c => (Board.Deployment.Contains(c) || c.Y == Board.Height - 3) && CanEnter(c)).ToHashSet();
        return Targets(def.Target, def.Effect);
    }

    public CommandResult Play(int id, Cell? target = null, int? recruitId = null)
    {
        if (Phase != Phase.Command) return CommandResult.Reject("Cards can only be played on your turn.");
        if (!_hand.Contains(id)) return CommandResult.Reject("That card is not in your hand.");
        var card = GetCard(id);
        var def = card.Definition;
        Card? recruit = null;
        if (def.Effect == EffectKind.Deploy)
        {
            recruit = _reserve.FirstOrDefault(c => c.Id == recruitId);
            if (recruit is null) return CommandResult.Reject("Choose an available recruit from the reserve strip.");
        }
        int cost = recruit?.Definition.Cost ?? def.Cost;
        if (Ap < cost) return CommandResult.Reject($"Need {cost} AP. Only {Ap} AP remains.");
        if (Requirement(def.Effect) is { } unmet) return CommandResult.Reject(unmet);
        if (def.Target != TargetKind.None && (!target.HasValue || !CardTargets(id).Contains(target.Value)))
            return CommandResult.Reject("Choose a highlighted legal target. AP has not been spent.");
        _impacts.Clear();
        Ap -= cost;
        _hand.Remove(id);
        _zones[id] = def.Effect == EffectKind.Deploy ? Zone.InPlay : def.Exhaust ? Zone.Exhausted : Zone.Discard;
        if (_zones[id] == Zone.Discard) _discard.Add(id);
        if (recruit is not null)
        {
            _reserve.Remove(recruit);
            var troop = new Troop(recruit, target!.Value, _stats[Stat.TroopHp], _stats[Stat.TroopAttack], id);
            _troops.Add(troop);
            AddLog($"{recruit.Name} deployed at {troop.Cell}.");
            TriggerFriendlyTile(troop);
        }
        else Resolve(def.Effect, card.Power, target);
        AddLog($"{card.Name}{(target.HasValue ? " / " + target.Value : "")}.");
        CheckVictory();
        return CommandResult.Success();
    }

    public HashSet<Cell> LegalMoves(Troop troop)
    {
        if (Phase != Phase.Command || troop.MovesLeft == 0 || !_troops.Contains(troop)) return [];
        return Board.Cells.Where(cell => Board.CanMove(troop.Piece, troop.Cell, cell) && CanEnter(cell)).ToHashSet();
    }

    public CommandResult Move(int cardId, Cell cell)
    {
        if (Phase != Phase.Command) return CommandResult.Reject("Wait for your command turn.");
        var troop = _troops.SingleOrDefault(t => t.Card.Id == cardId);
        if (troop is null) return CommandResult.Reject("That troop is not deployed.");
        if (!LegalMoves(troop).Contains(cell)) return CommandResult.Reject("No move available to that tile.");
        _impacts.Clear();
        troop.Cell = cell;
        troop.MovesLeft--;
        troop.MovesMade++;
        TriggerFriendlyTile(troop);
        if (_troops.Contains(troop) && troop.RootedRounds > 0) troop.MovesLeft = 0;
        return CommandResult.Success();
    }

    public HashSet<Cell> CommanderMoves() => Phase == Phase.Command && CommanderMoveReady
        ? Board.Cells.Where(c => CommanderCell.Distance(c) == 1 && CanEnter(c) && Board.CanTraverse(CommanderCell, c)).ToHashSet() : [];

    public CommandResult MoveCommander(Cell cell)
    {
        if (!CommanderMoves().Contains(cell)) return CommandResult.Reject("Choose a legal commander move.");
        _impacts.Clear();
        CommanderCell = cell;
        CommanderMoveReady = false;
        Collect(cell, friendly: true);
        if (Board.Hazards.TryGetValue(cell, out int power)) HitCommander(power, cell);
        if (Phase != Phase.Defeat && _tiles.FirstOrDefault(t => t.Kind == TileKind.EnemyHazard && t.Cell == cell) is { } hazard)
        {
            HitCommander(hazard.Power, cell);
            _commanderRooted = true;
        }
        return CommandResult.Success();
    }

    private int RelayPower(TileKind kind) => _tiles.Where(t => t.Kind == kind).Sum(t => t.Power);

    public HashSet<Cell> AttackCells(PieceKind kind, Cell from)
    {
        var piece = Content.Pieces[kind];
        return Board.Cells.Where(cell => cell != from && Patterns.Covers(piece.Attack, piece.Range, from, cell) &&
            Board.ClearFire(from, cell)).ToHashSet();
    }

    public (int Damage, string[] Combos) PreviewAttack(Troop troop, Enemy enemy)
    {
        int amount = troop.Damage + StrikeBonus + RelayPower(TileKind.FireRelay) + HeightBonus(troop.Cell, enemy.Cell, troop.Piece.Ranged);
        bool formed = _troops.Any(t => t != troop && t.Cell.Distance(troop.Cell) <= 1);
        amount += formed ? _stats[Stat.FormationAttack] : _stats[Stat.LoneAttack];
        amount += troop.MovesMade > 0 ? _stats[Stat.MovedAttack] : _stats[Stat.HeldAttack];
        var combos = new List<string>();
        if (troop.AttackBonus > 0) { amount += troop.AttackBonus; combos.Add("UNITED FRONT"); }
        if (troop.HoldBonus > 0 && troop.MovesMade == 0) { amount += troop.HoldBonus; combos.Add("HOLD FAST"); }
        if (troop.OverclockBonus > 0) { amount += troop.OverclockBonus; combos.Add("OVERCLOCK"); }
        if (troop.Kind == PieceKind.Marksman && IntelRounds > 0)
        { amount += 3 + _stats[Stat.GhostSignal]; combos.Add("GHOST SIGNAL"); }
        if (troop.Kind == PieceKind.Runner && troop.Marched && troop.MovesMade >= 2)
        { amount += 3; combos.Add("MOMENTUM"); }
        var exposed = _tiles.FirstOrDefault(t => t.Cell == enemy.Cell && t.Kind == TileKind.Exposed);
        if (exposed is not null)
        {
            amount += exposed.Power;
            if (StrikeBonus > 0) { amount += 3; combos.Add("KILL CIRCUIT"); }
        }
        if (enemy.Mark > 0) { amount += MarkBonus; combos.Add("BREACH"); }
        return (Math.Max(0, amount), combos.ToArray());
    }

    public CommandResult EndTurn()
    {
        if (Phase != Phase.Command) return CommandResult.Reject("It is not your command turn.");
        _impacts.Clear();
        Phase = Phase.Discard;
        AddLog($"CLEANUP / Discard {RequiredDiscards}. Other cards stay in hand.");
        return CommandResult.Success();
    }

    public CommandResult ConfirmDiscard(IEnumerable<int> selected)
    {
        if (Phase != Phase.Discard) return CommandResult.Reject("Discard is not available in this phase.");
        var ids = selected.ToArray();
        if (ids.Distinct().Count() != ids.Length || ids.Length != RequiredDiscards || ids.Any(id => !_hand.Contains(id)))
            return CommandResult.Reject($"Select exactly {RequiredDiscards} different cards from your hand.");
        foreach (int id in ids)
        {
            _hand.Remove(id);
            _discard.Add(id);
            _zones[id] = Zone.Discard;
        }
        _impacts.Clear();
        AddLog("ACTION / Every piece carries out its default action.");
        ResolvePieces();
        CheckVictory();
        if (Phase == Phase.Discard) Phase = Phase.Enemy;
        return CommandResult.Success();
    }

    /// <summary>The enemy's stage: committed moves, then each unit's routine action. Starts the next round.</summary>
    public CommandResult EnemyTurn()
    {
        if (Phase != Phase.Enemy) return CommandResult.Reject("The enemy acts after your pieces.");
        ResolveEnemies();
        return CommandResult.Success();
    }

    /// <summary>
    /// The action phase. After the discard every deployed piece carries out its default action in deployment order
    /// (its support effect, then its attack pattern), followed by any extra attacks that cards armed it with this turn.
    /// HQ has no default action.
    /// </summary>
    private void ResolvePieces()
    {
        foreach (var troop in _troops.ToArray())
        {
            if (!_troops.Contains(troop)) continue;
            Support(troop);
            TroopAttack(troop);
            foreach (int bonus in troop.Orders.ToArray())
                if (_troops.Contains(troop) && Phase != Phase.Defeat) TroopAttack(troop, bonus);
            troop.Orders.Clear();
            if (Phase == Phase.Defeat) return;
        }
    }

    private void Support(Troop troop)
    {
        var neighbours = _troops.Where(t => t != troop && t.Cell.Distance(troop.Cell) <= 1).ToArray();
        switch (troop.Piece.Aura)
        {
            case Aura.Heal:
                foreach (var ally in neighbours.Where(t => t.Hp < t.MaxHp))
                {
                    ally.Hp++;
                    _impacts.Add(new Impact(troop.Cell, ally.Cell, 1, [], Kind: ImpactKind.Heal));
                }
                break;
            case Aura.Guard:
                foreach (var ally in neighbours)
                {
                    ally.Block += 2;
                    _impacts.Add(new Impact(troop.Cell, ally.Cell, 2, [], Kind: ImpactKind.Guard));
                }
                break;
            case Aura.Corrode:
                foreach (var enemy in _enemies.Where(e => e.Cell.Distance(troop.Cell) <= 2))
                {
                    enemy.Corrosion++;
                    _impacts.Add(new Impact(troop.Cell, enemy.Cell, 1, [], Kind: ImpactKind.Corrode));
                }
                break;
        }
    }

    private void SetTile(TileEffect tile)
    {
        _tiles.RemoveAll(t => t.Cell == tile.Cell && t.Kind == tile.Kind);
        _tiles.Add(tile);
    }

    private void CheckVictory()
    {
        if (_enemies.Count != 0 || Phase == Phase.Defeat) return;
        Phase = Phase.Victory;
        AddLog("Sector secured. Collect funds and choose a reward.");
    }

    public bool IsObserved(Enemy enemy) => IntelRounds > 0 || UplinkHeld || _troops.Any(t => t.Cell.Distance(enemy.Cell) <= IntelRange);

    public Intent GetIntent(Enemy enemy)
    {
        bool observed = IsObserved(enemy);
        string label = enemy.Step.Kind switch
        {
            EnemyActionKind.Attack => "ATTACK",
            EnemyActionKind.Reinforce => "REINFORCE",
            EnemyActionKind.Lockdown => "TILE CONTROL",
            EnemyActionKind.Rest => "REST",
            EnemyActionKind.Mark => "MARK",
            EnemyActionKind.Command => "COMMAND",
            EnemyActionKind.Summon => "SUMMON",
            EnemyActionKind.Hazard => "HAZARD",
            EnemyActionKind.Push => "PUSH",
            EnemyActionKind.Repair => "REPAIR",
            EnemyActionKind.Scramble => "SCRAMBLE",
            EnemyActionKind.Pilfer => "PILFER",
            _ => throw new InvalidOperationException("Invalid intent.")
        };
        string detail = !observed ? "SIGNAL OBSCURED" : enemy.Step.Kind switch
        {
            EnemyActionKind.Attack or EnemyActionKind.Push => $"{enemy.Step.Name} / {PlannedEnemyPower(enemy)} attack / " +
                (ForecastCells(enemy).Contains(CommanderCell) ? "commander in firing lane" : "commander clear"),
            EnemyActionKind.Reinforce => $"{enemy.Step.Name} / +{enemy.Step.Power} guard",
            EnemyActionKind.Repair => $"{enemy.Step.Name} / heal a nearby ally {enemy.Step.Power}",
            EnemyActionKind.Lockdown => $"{enemy.Step.Name} / deny marked tiles",
            EnemyActionKind.Scramble => $"{enemy.Step.Name} / you have {enemy.Step.Power} less AP next round",
            EnemyActionKind.Pilfer => $"{enemy.Step.Name} / you draw {enemy.Step.Power} fewer next round",
            _ => enemy.Step.Name
        };
        if (enemy.Jammed > 0) { label = "JAMMED"; detail = "Plan interrupted for this enemy phase."; }
        IReadOnlySet<Cell> cells = !observed || enemy.Jammed > 0 ? new HashSet<Cell>() :
            IsAttack(enemy.Step.Kind) || enemy.Step.Kind == EnemyActionKind.Lockdown
                ? ForecastCells(enemy)
                : new HashSet<Cell> { enemy.Plan.target };
        int? power = observed && enemy.Jammed == 0 ? IsAttack(enemy.Step.Kind) ? PlannedEnemyPower(enemy) :
            enemy.Step.Kind is EnemyActionKind.Reinforce or EnemyActionKind.Repair ? enemy.Step.Power : null : null;
        if (observed && enemy.Jammed == 0 && enemy.Plan.destination != enemy.Cell && ForecastPosition(enemy) == enemy.Cell)
            detail += " / move blocked";
        return new Intent(observed, label, detail, cells,
            observed && enemy.Jammed == 0 && enemy.Plan.destination != enemy.Cell ? enemy.Plan.destination : null,
            observed ? enemy.Plan.target : null, power);
    }

    public void AssertConservation()
    {
        var occurrences = _draw.Concat(_hand).Concat(_discard).Concat(_troops.Select(t => t.OrderId))
            .Concat(_zones.Where(pair => pair.Value is Zone.Unavailable or Zone.Exhausted).Select(pair => pair.Key)).ToArray();
        if (occurrences.Length != _cards.Count || occurrences.Distinct().Count() != _cards.Count ||
            _draw.Any(id => _zones[id] != Zone.Draw) || _hand.Any(id => _zones[id] != Zone.Hand) ||
            _discard.Any(id => _zones[id] != Zone.Discard) || _troops.Any(t => _zones[t.OrderId] != Zone.InPlay))
            throw new InvalidOperationException("Card zones are inconsistent.");
    }
}
