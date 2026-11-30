namespace FutureDark.Rules;

public sealed partial class Combat
{
    /// <summary>Resolved context handed to an effect handler.</summary>
    private readonly record struct Cast(int Power, Cell? Target, Enemy? Enemy, Troop? Troop, Cell Origin, bool Supply, bool Hotwired)
    {
        public Cell Cell => Target ?? throw new InvalidOperationException("Effect requires a target.");
        public Enemy Foe => Enemy ?? throw new InvalidOperationException("Effect requires an enemy target.");
        public Troop Ally => Troop ?? throw new InvalidOperationException("Effect requires a troop target.");
    }

    private int MarkBonus => 3 + _stats[Stat.MarkDamage];
    public int FormationArmour(Enemy enemy) => _enemies.Any(e => e != enemy &&
        e.Definition.Role == EnemyRole.Shield && e.Jammed == 0 && e.Cell.Distance(enemy.Cell) <= 1) ? 2 : 0;

    /// <summary>
    /// Card, supply and leader effects. Deployment is a separate two-target command.
    /// </summary>
    private static readonly Dictionary<EffectKind, Action<Combat, Cast>> Handlers = new()
    {
        [EffectKind.FireRelay] = (c, a) => c.SetTile(new TileEffect(TileKind.FireRelay, a.Cell, 0, a.Power)),
        [EffectKind.ShieldRelay] = (c, a) => c.SetTile(new TileEffect(TileKind.ShieldRelay, a.Cell, 0, a.Power)),
        [EffectKind.Network] = (c, a) => c.OrganisationBlock += a.Power,
        [EffectKind.Armour] = (c, a) => a.Ally.Block += a.Power,
        [EffectKind.Intercept] = (c, a) => { c.OrganisationBlock += a.Power; a.Ally.Block += a.Power; },
        [EffectKind.Recon] = (c, a) => c.IntelRounds = Math.Max(c.IntelRounds, a.Power),
        [EffectKind.March] = (c, a) => { a.Ally.MovesLeft += a.Power; a.Ally.Marched = true; },
        [EffectKind.Strike] = (c, a) => c.StrikeBonus += a.Power,
        [EffectKind.Barricade] = (c, a) => c.SetTile(new TileEffect(TileKind.Barricade, a.Cell, a.Power)),
        [EffectKind.Exposed] = (c, a) => c.SetTile(new TileEffect(TileKind.Exposed, a.Cell, 2, a.Power)),
        [EffectKind.Pulse] = (c, a) =>
        {
            if (c.Board.Cover.ContainsKey(a.Cell)) c.HitCover(a.Cell, a.Power, a.Origin);
            else c.CardHit(a, a.Foe, a.Power);
        },
        [EffectKind.Mark] = (c, a) => a.Foe.Mark += a.Power,
        [EffectKind.Jam] = (c, a) => c.JamEnemy(a.Foe, a.Power),
        [EffectKind.Corrode] = (c, a) => a.Foe.Corrosion += a.Power + (a.Supply ? 0 : c._stats[Stat.Corrosion]),
        [EffectKind.Detonate] = (c, a) =>
        {
            int corrosion = a.Foe.Corrosion;
            a.Foe.Corrosion = 0;
            c.CardHit(a, a.Foe, a.Power + corrosion * 2, corrosion > 0 ? "MELTDOWN" : null);
        },
        [EffectKind.Push] = (c, a) => c.Displace(a, -1),
        [EffectKind.Pull] = (c, a) => c.Displace(a, 1),
        [EffectKind.Volley] = (c, a) => a.Ally.Orders.Add(a.Power),
        [EffectKind.Execute] = (c, a) =>
        {
            bool execute = a.Foe.Hp <= 10;
            c.CardHit(a, a.Foe, execute ? a.Power * 2 : a.Power, execute ? "EXECUTION" : null);
        },
        [EffectKind.Arc] = (c, a) =>
        {
            foreach (var victim in c._enemies.Where(e => e.Cell.Distance(a.Cell) <= 1).ToArray()) c.CardHit(a, victim, a.Power);
        },
        [EffectKind.Draw] = (c, a) => c.DrawCards(a.Power),
        [EffectKind.Battery] = (c, a) => c.Ap += a.Power,
        [EffectKind.Rally] = (c, a) =>
        {
            foreach (var ally in c._troops.Where(t => c._troops.Any(other => other != t && other.Cell.Distance(t.Cell) <= 1)))
                ally.AttackBonus += a.Power;
        },
        [EffectKind.Repair] = (c, a) => a.Ally.Hp = Math.Min(a.Ally.MaxHp, a.Ally.Hp + a.Power),
        [EffectKind.Fortify] = (c, a) => { c.OrganisationBlock += a.Power; foreach (var ally in c._troops) ally.Block += 3; },
        [EffectKind.Smoke] = (c, a) => { c.OrganisationBlock += a.Power; foreach (var ally in c._troops) ally.MarkTurns = 0; },
        [EffectKind.Trap] = (c, a) => c.SetTile(new TileEffect(TileKind.Trap, a.Cell, 3, a.Power + c._stats[Stat.TrapDamage])),
        [EffectKind.Mine] = (c, a) => c.SetTile(new TileEffect(TileKind.Mine, a.Cell, 3, a.Power + c._stats[Stat.TrapDamage])),
        [EffectKind.Acid] = (c, a) =>
        {
            int power = a.Power + c._stats[Stat.Corrosion];
            c.SetTile(new TileEffect(TileKind.Acid, a.Cell, 3, power));
            if (a.Enemy is not null) a.Enemy.Corrosion += power;
        },
        [EffectKind.Advance] = (c, a) => { foreach (var ally in c._troops) { ally.MovesLeft += a.Power; ally.Marched = true; } },
        [EffectKind.Overwatch] = (c, a) => a.Ally.HoldBonus += a.Power,
        [EffectKind.RecoverSupply] = (c, a) =>
        {
            c._supplies.Add(c._lastSupply!);
            c._lastSupply = null;
            c.OrganisationBlock += a.Power;
        },
        [EffectKind.Amplify] = (c, a) => c._supplyAmplify += a.Power,
        [EffectKind.SupplyUse] = (c, a) => c.SupplyUses += a.Power,
        [EffectKind.Purge] = (c, a) => { a.Foe.Block = 0; c.CardHit(a, a.Foe, a.Power); },
        [EffectKind.Siege] = (c, a) =>
        {
            bool supported = c._troops.Any(t => t.Cell.Distance(a.Foe.Cell) <= 2);
            c.CardHit(a, a.Foe, a.Power + (supported ? 5 : 0), supported ? "FIRE SUPPORT" : null);
        },
        [EffectKind.HitRun] = (c, a) => { a.Ally.Orders.Add(a.Power); a.Ally.MovesLeft++; },
        [EffectKind.ShieldWall] = (c, a) => { foreach (var ally in c._troops) ally.Block += a.Power; },
        [EffectKind.Suppress] = (c, a) => { a.Foe.Suppressed += a.Power; c.CardHit(a, a.Foe, 3); },
        [EffectKind.Recall] = (c, a) =>
        {
            var troop = c._fallen[^1];
            c._fallen.RemoveAt(c._fallen.Count - 1);
            c._reserve.Add(troop.Card);
            c._hand.Add(troop.OrderId);
            c._zones[troop.OrderId] = Zone.Hand;
            c.OrganisationBlock += a.Power;
        },
        [EffectKind.Kettle] = (c, a) =>
        {
            foreach (var victim in c._enemies.Where(e => e.Cell.Distance(a.Cell) <= 1).ToArray())
            {
                victim.Rooted = 1;
                c.CardHit(a, victim, a.Power);
            }
        },
        [EffectKind.Barrage] = (c, a) => { foreach (var ally in c._troops) ally.Orders.Add(a.Power); },
        [EffectKind.Overclock] = (c, a) => { a.Ally.OverclockBonus += a.Power; a.Ally.Hp = Math.Max(1, a.Ally.Hp - 2); },
        [EffectKind.Spread] = (c, a) =>
        {
            foreach (var other in c._enemies.Where(e => e != a.Foe && e.Cell.Distance(a.Foe.Cell) <= a.Power))
                other.Corrosion += a.Foe.Corrosion;
        },
        [EffectKind.Blackout] = (c, a) =>
        {
            foreach (var enemy in c._enemies) { c.JamEnemy(enemy, 1); enemy.Corrosion += a.Power + c._stats[Stat.Corrosion]; }
        },
        [EffectKind.Shakedown] = (c, a) =>
        {
            int needed = a.Foe.Hp + a.Foe.Block + c.FormationArmour(a.Foe) - (a.Foe.Mark > 0 ? c.MarkBonus : 0);
            bool lethal = a.Power + c._stats[Stat.CardDamage] >= needed;
            if (lethal) c.Bounty += 5;
            c.CardHit(a, a.Foe, a.Power, lethal ? "PAYDAY" : null);
        },
        [EffectKind.Hush] = (c, a) => { c.OrganisationBlock += a.Power; c.DrawCards(1); },
        [EffectKind.Smuggle] = (c, a) =>
        {
            c.OrganisationBlock += a.Power;
            if (c._supplies.Count < c.SupplySlots) c._supplies.Add(Content.Supplies[c._random.Next(Content.Supplies.Length)].Id);
        },
        [EffectKind.Contract] = (c, a) => { a.Foe.Mark += a.Power; a.Foe.Bounty += 7; },
        [EffectKind.Liquidate] = (c, a) => { c._supplies.RemoveAt(0); c.Ap += a.Power; c.DrawCards(a.Power); },
        [EffectKind.Flare] = (c, a) => { a.Foe.Mark += a.Power; c.IntelRounds = Math.Max(c.IntelRounds, 1); },
        [EffectKind.HoldLine] = (c, a) => { foreach (var ally in c._troops) { ally.Block += a.Power; ally.HoldBonus += 2; } },
        // Leader abilities are not cards, so "your cards apply +N corrosion" does not add to this.
        [EffectKind.Crash] = (c, a) => { c.JamEnemy(a.Foe, 1); a.Foe.Corrosion += a.Power; },
        [EffectKind.Favour] = (c, a) => { c.Ap += a.Power; c.SupplyUses++; c.DrawCards(1); }
    };

    /// <summary>Conditions checked before any cost is paid. Returns the rejection message, or null when playable.</summary>
    private string? Requirement(EffectKind effect) => effect switch
    {
        EffectKind.RecoverSupply when _lastSupply is null || _supplies.Count >= SupplySlots => "Use a supply first and leave a belt slot free.",
        EffectKind.Recall when _fallen.Count == 0 => "No defeated troop to call back.",
        EffectKind.Liquidate when _supplies.Count == 0 => "No supply on the belt to liquidate.",
        _ => null
    };

    private void Resolve(EffectKind effect, int power, Cell? target, bool supply = false, bool hotwired = false)
    {
        if (!Handlers.TryGetValue(effect, out var handler)) throw new InvalidOperationException($"Unhandled effect {effect}.");
        handler(this, new Cast(power, target,
            target.HasValue ? _enemies.FirstOrDefault(e => e.Cell == target.Value) : null,
            target.HasValue ? _troops.FirstOrDefault(t => t.Cell == target.Value) : null, CommanderCell, supply, hotwired));
    }

    /// <summary>Direct damage from a card, ability or supply. Card damage modifiers never apply to supplies.</summary>
    private void CardHit(Cast cast, Enemy enemy, int amount, string? combo = null)
    {
        var combos = new List<string>();
        if (combo is not null) combos.Add(combo);
        if (cast.Hotwired) combos.Add("HOTWIRED");
        HitEnemy(enemy, Math.Max(0, amount + (cast.Supply ? 0 : _stats[Stat.CardDamage])), cast.Origin, combos);
    }

    private void JamEnemy(Enemy enemy, int phases) => enemy.Jammed = Math.Max(enemy.Jammed, phases + _stats[Stat.JamDuration]);

    private void Displace(Cast cast, int direction)
    {
        var enemy = cast.Foe;
        CardHit(cast, enemy, cast.Power);
        var to = enemy.Cell with { Y = enemy.Cell.Y + direction };
        int drop = _enemies.Contains(enemy) && CanEnter(to) ? Drop(enemy.Cell, to) : -1;
        if (drop < 0) { AddLog("Displacement blocked; damage still resolved."); return; }
        enemy.Cell = to;
        if (drop > 0) HitEnemy(enemy, drop * FallDamage, to, ["LONG DROP"], direct: false);
        if (_enemies.Contains(enemy)) TriggerEnemyTile(enemy);
    }

    private void HitEnemy(Enemy enemy, int amount, Cell from, IEnumerable<string>? combos = null, bool direct = true, bool markIncluded = false)
    {
        if (!_enemies.Contains(enemy)) return;
        var links = (combos ?? []).ToList();
        if (direct && enemy.Mark > 0)
        {
            if (!markIncluded) amount += MarkBonus;
            enemy.Mark--;
            links.Add("BREACH");
        }
        var result = direct ? Damage(enemy.Hp, enemy.Block, Math.Max(0, amount - FormationArmour(enemy))) :
            new DamageResult(Math.Max(0, enemy.Hp - amount), enemy.Block, Math.Min(enemy.Hp, amount));
        enemy.Hp = result.Hp;
        enemy.Block = result.Block;
        string[] actual = result.Lost > 0 ? links.Distinct().ToArray() : [];
        if (actual.Length > 0) ComboHits++;
        _impacts.Add(new Impact(from, enemy.Cell, result.Lost, actual));
        AddLog($"{enemy.Definition.Name} loses {result.Lost} HP" + (actual.Length > 0 ? " / " + string.Join(" + ", actual) : "") + ".");
        if (enemy.Hp > 0) return;
        _enemies.Remove(enemy);
        if (enemy.Bounty > 0) { Bounty += enemy.Bounty; AddLog($"Contract paid: {enemy.Bounty} funds."); }
    }

    /// <summary>Pieces act on their own, so they never shoot a fuel cell whose blast would catch their own side.</summary>
    public bool HoldsFire(Cell cover) => Board.Volatile.ContainsKey(cover) &&
        (Board.InBlast(cover, CommanderCell) || _troops.Any(t => Board.InBlast(cover, t.Cell)));

    private void TroopAttack(Troop troop, int bonus = 0)
    {
        var cells = AttackCells(troop.Kind, troop.Cell);
        foreach (var cover in Board.Cover.Keys.Where(cells.Contains).Where(c => !HoldsFire(c)).ToArray())
            HitCover(cover, troop.Damage + StrikeBonus + bonus + RelayPower(TileKind.FireRelay) + HeightBonus(troop.Cell, cover, troop.Piece.Ranged), troop.Cell);
        if (!_troops.Contains(troop)) return;
        foreach (var enemy in _enemies.Where(e => cells.Contains(e.Cell)).ToArray())
        {
            var hit = PreviewAttack(troop, enemy);
            HitEnemy(enemy, hit.Damage + bonus, troop.Cell, hit.Combos, markIncluded: true);
            if (troop.Piece.HitCorrosion > 0 && _enemies.Contains(enemy)) enemy.Corrosion += troop.Piece.HitCorrosion;
        }
    }

    public bool AbilityReady => Ability is not null && AbilityCooldown == 0;
    public HashSet<Cell> AbilityTargets() => Ability is null ? [] : Targets(Ability.Target, Ability.Effect);

    public CommandResult UseAbility(Cell? target = null)
    {
        if (Ability is null) return CommandResult.Reject("This leader has no ability.");
        if (Phase != Phase.Command) return CommandResult.Reject("Use leader abilities on your turn.");
        if (AbilityCooldown > 0) return CommandResult.Reject($"{Ability.Name} recharges in {AbilityCooldown} round(s).");
        if (Requirement(Ability.Effect) is { } unmet) return CommandResult.Reject(unmet);
        if (Ability.Target != TargetKind.None && (!target.HasValue || !AbilityTargets().Contains(target.Value)))
            return CommandResult.Reject("Choose a highlighted legal target for the ability.");
        _impacts.Clear();
        AbilityCooldown = AbilityRecharge;
        Resolve(Ability.Effect, Ability.Power, target);
        AddLog($"LEADER / {Ability.Name}{(target.HasValue ? " / " + target.Value : "")}.");
        CheckVictory();
        return CommandResult.Success();
    }

    public HashSet<Cell> SupplyTargets(int slot)
    {
        if (slot < 0 || slot >= _supplies.Count) return [];
        var supply = Content.Supply(_supplies[slot]);
        return Targets(supply.Target, supply.Effect);
    }

    public CommandResult UseSupply(int slot, Cell? target = null)
    {
        if (Phase != Phase.Command) return CommandResult.Reject("Use supplies on your turn.");
        if (SupplyUses <= 0) return CommandResult.Reject("No supply uses left this round.");
        if (slot < 0 || slot >= _supplies.Count) return CommandResult.Reject("That supply slot is empty.");
        var supply = Content.Supply(_supplies[slot]);
        if (supply.Target != TargetKind.None && (!target.HasValue || !SupplyTargets(slot).Contains(target.Value)))
            return CommandResult.Reject("Choose a highlighted legal supply target.");
        _impacts.Clear();
        int boost = _supplyAmplify;
        _supplyAmplify = 0;
        _lastSupply = supply.Id;
        _supplies.RemoveAt(slot);
        SupplyUses--;
        Resolve(supply.Effect, supply.Power + boost / supply.AmplifyDivisor, target, supply: true, hotwired: boost > 0);
        AddLog($"Used {supply.Name}" + (boost > 0 ? " / amplified." : "."));
        CheckVictory();
        return CommandResult.Success();
    }

    private void TriggerEnemyTile(Enemy enemy)
    {
        Collect(enemy.Cell, friendly: false);
        if (Board.Hazards.TryGetValue(enemy.Cell, out int power)) HitEnemy(enemy, power, enemy.Cell, direct: false);
        foreach (var tile in _tiles.Where(t => t.Cell == enemy.Cell).ToArray())
        {
            if (!_enemies.Contains(enemy)) break;
            if (tile.IsRelay) { Disrupt(tile); continue; }
            if (tile.Kind == TileKind.Acid) enemy.Corrosion += tile.Power;
            if (tile.Kind is not (TileKind.Trap or TileKind.Mine)) continue;
            _tiles.Remove(tile);
            var victims = tile.Kind == TileKind.Mine ? _enemies.Where(e => e.Cell.Distance(tile.Cell) <= 1).ToArray() : [enemy];
            if (tile.Kind == TileKind.Trap) enemy.Rooted = 1;
            foreach (var victim in victims)
                HitEnemy(victim, victim == enemy ? tile.Power : tile.Power / 2, tile.Cell, ["DEAD END"]);
        }
    }

    private void HitTroop(Troop troop, int power, Cell from, string[]? combos = null)
    {
        if (!_troops.Contains(troop)) return;
        var damage = Damage(troop.Hp, troop.Block, power);
        troop.Hp = damage.Hp;
        troop.Block = damage.Block;
        string[] links = damage.Lost > 0 ? combos ?? [] : [];
        if (links.Length > 0) EnemyComboHits++;
        _impacts.Add(new Impact(from, troop.Cell, damage.Lost, links, true));
        AddLog($"{troop.Card.Name} loses {damage.Lost} HP.");
        if (troop.Hp > 0) return;
        _troops.Remove(troop);
        _zones[troop.OrderId] = Zone.Unavailable;
        _fallen.Add(troop);
        AddLog($"{troop.Card.Name} unavailable until next fight.");
    }

    private void TriggerFriendlyTile(Troop troop)
    {
        Collect(troop.Cell, friendly: true);
        if (Board.Hazards.TryGetValue(troop.Cell, out int power)) HitTroop(troop, power, troop.Cell);
        if (!_troops.Contains(troop)) return;
        var hazard = _tiles.FirstOrDefault(t => t.Cell == troop.Cell && t.Kind == TileKind.EnemyHazard);
        if (hazard is null) return;
        troop.RootedRounds = 1;
        HitTroop(troop, hazard.Power, hazard.Cell, ["CONTAINMENT"]);
    }
}
