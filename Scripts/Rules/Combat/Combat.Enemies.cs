namespace FutureDark.Rules;

public sealed partial class Combat
{
    private static bool IsAttack(EnemyActionKind kind) => kind is EnemyActionKind.Attack or EnemyActionKind.Push;

    internal HashSet<Cell> EnemyAttackCells(Enemy enemy) => PatternCells(enemy.Step.Pattern, enemy.Cell)
        .Intersect(PatternCells(enemy.Step.Pattern, enemy.Plan.destination)).ToHashSet();

    private HashSet<Cell> PatternCells(AttackPattern pattern, Cell origin) => Board.Cells.Where(cell =>
        Patterns.Covers(pattern, Patterns.EnemyRange, origin, cell) && Board.ClearFire(origin, cell)).ToHashSet();

    private bool EnemyCanStep(Enemy enemy, Cell from, Cell cell)
    {
        int dx = Math.Abs(cell.X - from.X), dy = Math.Abs(cell.Y - from.Y);
        // Tunnellers surface anywhere within three cells, whatever lies between.
        if (enemy.Definition.Movement == EnemyMove.Tunnel) return dx + dy is >= 1 and <= 3;
        bool valid = enemy.Definition.Movement switch
        {
            EnemyMove.Step => dx + dy == 1,
            EnemyMove.Knight => dx * dy == 2,
            EnemyMove.Diagonal => dx == 1 && dy == 1,
            _ => false
        };
        return (valid || enemy.Definition.Movement != EnemyMove.Hold && Board.Ramps.Contains((from, cell))) &&
            Board.CanTraverse(from, cell, enemy.Definition.Movement == EnemyMove.Knight);
    }

    public HashSet<Cell> EnemyLegalMoves(Enemy enemy) => Board.Cells.Where(c => CanEnter(c) && EnemyCanStep(enemy, enemy.Cell, c)).ToHashSet();

    // Work back from firing positions rather than getting stuck on the wrong side of a ledge or wall.
    private Dictionary<Cell, int> Approach(Enemy enemy, Cell target, AttackPattern pattern)
    {
        var open = Board.Cells.Where(c => c == enemy.Cell || CanEnter(c)).ToArray();
        var distance = open.Where(c => Patterns.Covers(pattern, Patterns.EnemyRange, c, target) && Board.ClearFire(c, target))
            .ToDictionary(c => c, _ => 0);
        var queue = new Queue<Cell>(distance.Keys);
        while (queue.TryDequeue(out var cell))
            foreach (var next in open)
                if (!distance.ContainsKey(next) && EnemyCanStep(enemy, next, cell))
                {
                    distance[next] = distance[cell] + 1;
                    queue.Enqueue(next);
                }
        return distance;
    }

    private void PlanEnemies()
    {
        var reserved = new HashSet<Cell>();
        foreach (var enemy in _enemies)
        {
            Cell target = _troops.Where(t => Patterns.Covers(t.Piece.Attack, t.Piece.Range, t.Cell, enemy.Cell) && Board.ClearFire(t.Cell, enemy.Cell))
                .OrderBy(t => t.Cell.Distance(enemy.Cell)).ThenByDescending(t => t.Damage).ThenBy(t => t.Card.Id)
                .FirstOrDefault()?.Cell ?? CommanderCell;
            var pattern = IsAttack(enemy.Step.Kind) ? enemy.Step.Pattern :
                enemy.Definition.Routine.FirstOrDefault(s => IsAttack(s.Kind))?.Pattern ?? enemy.Step.Pattern;
            var approach = Approach(enemy, target, pattern);
            float Score(Cell cell)
            {
                float score = -12 * approach.GetValueOrDefault(cell, Board.Cells.Count) - cell.Distance(target) * .15f;
                if (enemy.Definition.Role is EnemyRole.Shield or EnemyRole.Commander or EnemyRole.Support)
                    score += _enemies.Count(e => e != enemy && e.Cell.Distance(cell) <= 1) * 1.4f;
                score += HeightBonus(cell, target, pattern != AttackPattern.Adjacent);
                if (_tiles.Any(t => t.IsRelay && t.Cell == cell)) score += 2;
                if (Board.Hazards.ContainsKey(cell)) score -= 6;
                if (cell == enemy.Cell) score += .1f;
                return score;
            }
            Cell destination = enemy.Jammed > 0 || enemy.Rooted > 0 ? enemy.Cell :
                EnemyLegalMoves(enemy).Where(c => !reserved.Contains(c)).Append(enemy.Cell)
                    .OrderByDescending(Score).ThenBy(c => c.Y).ThenBy(c => c.X).First();
            reserved.Add(destination);
            if (enemy.Step.Kind == EnemyActionKind.Hazard)
                target = _troops.SelectMany(t => Board.Cells.Where(c => c.Distance(t.Cell) == 1))
                    .Where(CanEnter).OrderBy(c => c.Distance(destination)).ThenBy(c => c.Y).ThenBy(c => c.X)
                    .Select(c => (Cell?)c).FirstOrDefault() ?? target;
            if (enemy.Step.Kind == EnemyActionKind.Summon)
                target = Board.Cells.Where(CanEnter).Where(c => c.Distance(destination) == 1)
                    .OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => (Cell?)c).FirstOrDefault() ?? destination;
            Cell push = _tiles.Where(t => t.Kind == TileKind.EnemyHazard && t.Cell.Distance(target) == 1)
                .OrderBy(t => t.Cell.Y).ThenBy(t => t.Cell.X).Select(t => (Cell?)t.Cell).FirstOrDefault()
                ?? target with { Y = target.Y + 1 };
            enemy.Plan = new EnemyPlan(enemy.Cell, destination, target, push);
        }
    }

    private bool HasCommand(Enemy enemy) => _enemies.Any(e => e != enemy && e.Definition.Role == EnemyRole.Commander &&
        e.CommandTurns > 0 && e.Jammed == 0 && e.Cell.Distance(enemy.Cell) <= 2);
    private bool HasPrecision(Enemy enemy) => enemy.Definition.Role == EnemyRole.Sniper &&
        _enemies.Any(e => e.Definition.Role == EnemyRole.Spotter && e.Jammed == 0) &&
        _troops.Any(t => t.MarkTurns > 0 && EnemyAttackCells(enemy).Contains(t.Cell));
    private int EnemyPower(Enemy enemy) => Math.Max(0, enemy.Step.Power + (HasCommand(enemy) ? 2 : 0) + (HasPrecision(enemy) ? 3 : 0) - enemy.Suppressed);

    private Cell ForecastPosition(Enemy enemy) => enemy.Jammed == 0 && enemy.Rooted == 0 &&
        enemy.Cell == enemy.Plan.spawnCell && CanEnter(enemy.Plan.destination) ? enemy.Plan.destination : enemy.Cell;

    private HashSet<Cell> ForecastCells(Enemy enemy) => PatternCells(enemy.Step.Pattern, enemy.Plan.destination)
        .Intersect(PatternCells(enemy.Step.Pattern, ForecastPosition(enemy))).ToHashSet();

    private int PlannedEnemyPower(Enemy enemy)
    {
        int index = _enemies.IndexOf(enemy);
        bool command = _enemies.Any(source => source != enemy && source.Definition.Role == EnemyRole.Commander &&
            source.Jammed == 0 && ForecastPosition(source).Distance(ForecastPosition(enemy)) <= 2 &&
            (source.CommandTurns > 0 || source.Step.Kind == EnemyActionKind.Command && _enemies.IndexOf(source) < index));
        var cells = PatternCells(enemy.Step.Pattern, enemy.Plan.destination)
            .Intersect(PatternCells(enemy.Step.Pattern, ForecastPosition(enemy))).ToHashSet();
        bool precision = enemy.Definition.Role == EnemyRole.Sniper &&
            _enemies.Any(source => source.Definition.Role == EnemyRole.Spotter && source.Jammed == 0) &&
            _troops.Any(t => cells.Contains(t.Cell) && (t.MarkTurns > 0 ||
                _enemies.Any(source => source.Definition.Role == EnemyRole.Spotter && source.Jammed == 0 &&
                    source.Step.Kind == EnemyActionKind.Mark && source.Plan.target == t.Cell && _enemies.IndexOf(source) < index)));
        return Math.Max(0, enemy.Step.Power + (command ? 2 : 0) + (precision ? 3 : 0) - enemy.Suppressed);
    }

    private void ResolveEnemies()
    {
        _impacts.Clear();
        TickEnvironment();
        if (Phase == Phase.Defeat) return;
        foreach (var enemy in _enemies.Where(e => e.Corrosion > 0).ToArray())
        {
            int corrosion = enemy.Corrosion;
            enemy.Corrosion--;
            HitEnemy(enemy, corrosion, enemy.Cell, direct: false);
        }
        CheckVictory();
        if (Phase == Phase.Victory) return;

        var actors = _enemies.ToArray();
        foreach (var enemy in actors)
        {
            if (!_enemies.Contains(enemy) || enemy.Jammed > 0 || enemy.Rooted > 0) continue;
            if (enemy.Cell == enemy.Plan.spawnCell && enemy.Plan.destination != enemy.Cell)
            {
                if (CanEnter(enemy.Plan.destination))
                {
                    enemy.Cell = enemy.Plan.destination;
                    TriggerEnemyTile(enemy);
                }
                else AddLog($"{enemy.Definition.Name}'s committed move was blocked.");
            }
        }
        CheckVictory();
        if (Phase == Phase.Victory) return;

        foreach (var enemy in actors)
        {
            if (!_enemies.Contains(enemy)) continue;
            if (enemy.Jammed > 0)
            {
                AdvanceEnemy(enemy);
                AddLog($"{enemy.Definition.Name}'s plan was jammed.");
                continue;
            }
            switch (enemy.Step.Kind)
            {
                case EnemyActionKind.Attack:
                case EnemyActionKind.Push:
                    ResolveEnemyAttack(enemy);
                    if (Phase == Phase.Defeat) { AdvanceEnemy(enemy); return; }
                    break;
                case EnemyActionKind.Reinforce:
                    enemy.Block = Math.Min(EnemyGuardCap, enemy.Block + enemy.Step.Power);
                    AddLog($"{enemy.Definition.Name} reinforces.");
                    break;
                case EnemyActionKind.Mark:
                    var marked = _troops.FirstOrDefault(t => t.Cell == enemy.Plan.target);
                    if (marked is not null) { marked.MarkTurns = 2; AddLog($"{marked.Card.Name} is marked for precision fire."); }
                    break;
                case EnemyActionKind.Command:
                    enemy.CommandTurns = 2;
                    AddLog($"{enemy.Definition.Name} arms nearby allies' coordinated attacks.");
                    break;
                case EnemyActionKind.Summon:
                    if (_enemies.Count < Board.EnemyCapacity && CanEnter(enemy.Plan.target))
                    {
                        int id = _enemies.Max(e => e.Id) + 1;
                        var spawned = new Enemy(id, new Spawn(enemy.Definition.Spawns ?? Content.ResponseDrone, enemy.Plan.target));
                        spawned.Plan = new EnemyPlan(spawned.Cell, spawned.Cell, spawned.Cell, spawned.Cell);
                        _enemies.Add(spawned);
                        TriggerEnemyTile(spawned);
                        AddLog($"{spawned.Definition.Name} deployed. It acts starting next round.");
                    }
                    else AddLog("Reinforcement blocked: landing zone occupied or squad at capacity.");
                    break;
                case EnemyActionKind.Hazard:
                    if (Board.Cells.Contains(enemy.Plan.target) && !Board.Terrain.Contains(enemy.Plan.target))
                        SetTile(new TileEffect(TileKind.EnemyHazard, enemy.Plan.target, 3, enemy.Step.Power));
                    AddLog($"{enemy.Definition.Name} energises its committed target tile.");
                    break;
                case EnemyActionKind.Lockdown:
                    foreach (var cell in EnemyAttackCells(enemy).Where(CanEnter).ToArray())
                        SetTile(new TileEffect(TileKind.Lockdown, cell, 2));
                    break;
                case EnemyActionKind.Repair:
                    var patient = _enemies.Where(e => e != enemy && e.Cell.Distance(enemy.Cell) <= 2 && e.Hp < e.Definition.Hp)
                        .OrderBy(e => e.Hp - e.Definition.Hp).ThenBy(e => e.Id).FirstOrDefault();
                    if (patient is not null)
                    {
                        patient.Hp = Math.Min(patient.Definition.Hp, patient.Hp + enemy.Step.Power);
                        AddLog($"{enemy.Definition.Name} repairs {patient.Definition.Name}.");
                    }
                    else { enemy.Block = Math.Min(EnemyGuardCap, enemy.Block + 2); AddLog($"{enemy.Definition.Name} finds nothing to repair and braces."); }
                    break;
                case EnemyActionKind.Scramble:
                    _apPenalty += enemy.Step.Power;
                    AddLog($"{enemy.Definition.Name} scrambles your channels / {enemy.Step.Power} less AP next round.");
                    break;
                case EnemyActionKind.Pilfer:
                    _drawPenalty += enemy.Step.Power;
                    AddLog($"{enemy.Definition.Name} strips your supply line / draw {enemy.Step.Power} fewer next round.");
                    break;
                case EnemyActionKind.Rest: AddLog($"{enemy.Definition.Name} rests."); break;
                default: throw new InvalidOperationException("Unknown enemy routine.");
            }
            AdvanceEnemy(enemy);
        }
        // A volley that sets off a fuel cell can finish the squad during its own phase.
        CheckVictory();
        if (Phase == Phase.Victory) return;
        OrganisationBlock = 0;
        foreach (var troop in _troops) { troop.Block = 0; troop.MarkTurns = Math.Max(0, troop.MarkTurns - 1); }
        foreach (var enemy in _enemies)
        {
            enemy.Rooted = 0;
            enemy.Suppressed = 0;
            enemy.Jammed = Math.Max(0, enemy.Jammed - 1);
            enemy.CommandTurns = Math.Max(0, enemy.CommandTurns - 1);
        }
        foreach (var tile in _tiles.Where(t => !t.IsRelay)) tile.Duration--;
        _tiles.RemoveAll(t => !t.IsRelay && t.Duration <= 0);
        IntelRounds = Math.Max(0, IntelRounds - 1);
        StartRound();
    }

    private static void AdvanceEnemy(Enemy enemy) => enemy.RoutineIndex = (enemy.RoutineIndex + 1) % enemy.Definition.Routine.Length;

    private int IncomingPower(Enemy enemy, int power, Cell from, Cell to) =>
        Math.Max(0, power + HeightBonus(from, to, enemy.Step.Pattern != AttackPattern.Adjacent) - RelayPower(TileKind.ShieldRelay));

    private void HitCommander(int power, Cell from, string[]? links = null)
    {
        var hit = Damage(OrganisationHp, OrganisationBlock, power);
        OrganisationHp = hit.Hp;
        OrganisationBlock = hit.Block;
        string[] combos = hit.Lost > 0 ? links ?? [] : [];
        if (combos.Length > 0) EnemyComboHits++;
        _impacts.Add(new Impact(from, CommanderCell, hit.Lost, combos, true));
        AddLog($"Commander at {CommanderCell} hit / organisation loses {hit.Lost} HP.");
        if (OrganisationHp == 0) { Phase = Phase.Defeat; AddLog("Command lost. This run is over."); }
    }

    private void ResolveEnemyAttack(Enemy enemy)
    {
        int power = EnemyPower(enemy);
        var links = new List<string>();
        if (HasCommand(enemy)) links.Add("DIRECTIVE");
        if (HasPrecision(enemy)) links.Add("TARGET LOCK");
        var covered = EnemyAttackCells(enemy);
        if (covered.Contains(CommanderCell))
        {
            HitCommander(IncomingPower(enemy, power, enemy.Cell, CommanderCell), enemy.Cell, links.ToArray());
            if (Phase == Phase.Defeat) return;
        }
        foreach (var cover in Board.Cover.Keys.Where(covered.Contains).ToArray())
            HitCover(cover, power + HeightBonus(enemy.Cell, cover, enemy.Step.Pattern != AttackPattern.Adjacent), enemy.Cell);
        if (Phase == Phase.Defeat) return;
        foreach (var troop in _troops.Where(t => covered.Contains(t.Cell)).ToArray())
        {
            HitTroop(troop, IncomingPower(enemy, power, enemy.Cell, troop.Cell), enemy.Cell, links.ToArray());
            if (enemy.Step.Kind != EnemyActionKind.Push || !_troops.Contains(troop) || troop.Cell != enemy.Plan.target ||
                !CanEnter(enemy.Plan.pushTo)) continue;
            int drop = Drop(troop.Cell, enemy.Plan.pushTo);
            if (drop < 0) continue;
            troop.Cell = enemy.Plan.pushTo;
            if (drop > 0) HitTroop(troop, drop * FallDamage, troop.Cell, ["LONG DROP"]);
            if (_troops.Contains(troop)) TriggerFriendlyTile(troop);
        }
        // The whole volley lands under the relay's protection before the relay itself is lost.
        foreach (var relay in _tiles.Where(t => t.IsRelay && covered.Contains(t.Cell)).ToArray()) Disrupt(relay);
    }
}
