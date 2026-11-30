using FutureDark.Rules;

/// <summary>
/// A deterministic tactical policy used by the campaign regression. It plays through the public command API and
/// reads where enemy plans land through <see cref="Combat.GetIntent"/>, so unobserved plans stay unknown to it;
/// for an unobserved attacker it assumes the routine's printed power, as a player who knows the enemy would.
/// Movement and fire are derived from <see cref="Troop.Piece"/> and <see cref="Patterns"/>; every effect is
/// valued in one table (<see cref="Value"/>) shared by cards, supplies and the leader ability.
/// </summary>
internal static class AutoPlayer
{
    // ---- Campaign policy. These are the knobs to turn when the campaign regression needs retuning. ----

    /// <summary>Operations secured in a district before the policy turns on its headquarters.</summary>
    public const int TargetOperations = 5;
    /// <summary>At or above this alert an open Sabotage site is taken before anything else.</summary>
    public const int HighAlert = 3;
    /// <summary>Red zones are only attempted above this share of maximum HP.</summary>
    public const float RedZoneHealth = .75f;
    public const int DeckLimit = 18, TroopLimit = 5;
    /// <summary>An upper bound on screen transitions for a whole campaign; exceeding it means the run is stuck.</summary>
    public const int MaxTransitions = 320;

    /// <summary>
    /// The two ways the regression plays a campaign. EveryDistrict clears all five districts instead of going for the
    /// centre as soon as it opens; TakeCard is the least card worth (see CardWorth) accepted from rewards and vendors.
    /// </summary>
    public sealed record Style(bool EveryDistrict, int TakeCard)
    {
        /// <summary>The strongest line the policy knows: a tight deck and the shortest route to the centre.</summary>
        public static readonly Style Focused = new(false, 6);
        /// <summary>Plays more of the game: every district and nearly every card on offer.</summary>
        public static readonly Style Thorough = new(true, 3);
    }

    private const int FieldLimit = 5, SupplyThreshold = 14;

    private static readonly Dictionary<string, int> CardWorth = new()
    {
        ["network"] = 6, ["armour"] = 2, ["intercept"] = 4, ["pulse"] = 6, ["barricade"] = 0, ["strike"] = 5, ["exposed"] = 3,
        ["repair"] = 3, ["push"] = 5, ["purge"] = 5, ["execute"] = 7, ["smoke"] = 4, ["fortify"] = 7, ["siege"] = 8,
        ["draw"] = 8, ["battery"] = 8,
        ["runner"] = 5, ["marksman"] = 7, ["recon"] = 3, ["march"] = 2, ["breacher"] = 6, ["mark"] = 7, ["trap"] = 2,
        ["sapper"] = 6, ["pull"] = 5, ["mine"] = 2, ["advance"] = 3, ["volley"] = 6, ["hitrun"] = 6,
        ["trooper"] = 6, ["sentinel"] = 5, ["shieldwall"] = 3, ["rally"] = 5, ["overwatch"] = 5, ["medic"] = 4,
        ["suppress"] = 6, ["recall"] = 2, ["kettle"] = 5, ["barrage"] = 7,
        ["drone"] = 5, ["corrode"] = 6, ["detonate"] = 6, ["jam"] = 5, ["operator"] = 6, ["acid"] = 4, ["overclock"] = 5,
        ["arc"] = 7, ["spread"] = 4, ["blackout"] = 4,
        ["bruiser"] = 7, ["shakedown"] = 6, ["hush"] = 6, ["smuggle"] = 3, ["fixer"] = 4, ["amplify"] = 3, ["supply-use"] = 2,
        ["recover-supply"] = 3, ["contract"] = 5, ["liquidate"] = 4
    };

    private static readonly Dictionary<string, int> SupplyWorth = new()
    {
        ["shield"] = 9, ["charge"] = 7, ["emp"] = 7, ["medkit"] = 5, ["stim"] = 5, ["acid-vial"] = 4, ["canister"] = 4, ["flare"] = 1
    };

    /// <summary>Doctrines the policy knows how to use, best first. Anything unlisted is declined.</summary>
    private static readonly string[] DoctrineOrder =
    [
        "mobilise", "hired", "veterans", "martial", "cells", "phalanx", "viral", "bunker", "darknet", "standing", "blackbudget"
    ];

    public static int Worth(CardDef card) => CardWorth.GetValueOrDefault(card.Id, 1);

    /// <summary>Plays a campaign to a terminal screen. Returns the number of screen transitions it took.</summary>
    public static int PlayCampaign(RunState run, Style? style = null, Action<string>? trace = null)
    {
        int transitions = 0;
        while (run.Screen is not (RunScreen.Complete or RunScreen.Defeat))
        {
            if (++transitions > MaxTransitions)
                throw new InvalidOperationException($"Campaign stuck on {run.Screen} in act {run.Act} after {MaxTransitions} transitions.");
            Advance(run, style, trace);
        }
        return transitions;
    }

    /// <summary>Resolves exactly one screen of a run. <paramref name="trace"/> receives one line per decision.</summary>
    public static void Advance(RunState run, Style? style = null, Action<string>? trace = null)
    {
        style ??= Style.Focused;
        switch (run.Screen)
        {
            case RunScreen.City:
                bool finale = run.CompletedActs.Count == RunState.MainActCount || (run.CentreUnlocked && !style.EveryDistrict);
                Require(run.StartAct(finale ? RunState.FinaleAct : run.CompletedActs.Count + 1));
                break;
            case RunScreen.District:
                Require(run.Enter(PickSite(run).Id));
                break;
            case RunScreen.Combat:
                var battle = run.Battle!;
                var site = run.CurrentSite!;
                int hp = battle.OrganisationHp, tier = run.AlertTier;
                string squad = string.Join("+", battle.Enemies.Select(enemy => $"{enemy.Definition.Id}{enemy.Hp}"));
                WinBattle(battle);
                trace?.Invoke($"    act {run.Act} {site.Kind,-12} alert {run.Alert} (tier {tier}) vs {squad}: {battle.Phase} in {battle.Round} rounds, " +
                    $"HP {hp}->{battle.OrganisationHp}, troops left {battle.Troops.Count}, bounty {battle.Bounty}");
                Require(run.FinishBattle());
                break;
            case RunScreen.Reward:
                int? pick = PickReward(run, style.TakeCard);
                if (Tally is not null && pick is { } taken) Tally["reward:" + run.Rewards[taken].Card.Id] = Tally.GetValueOrDefault("reward:" + run.Rewards[taken].Card.Id) + 1;
                trace?.Invoke($"    reward [{string.Join(", ", run.Rewards.Select(r => r.Card.Id))}] -> {(pick is { } i ? run.Rewards[i].Card.Id : "none")}");
                Require(run.ClaimReward(pick));
                break;
            case RunScreen.Event:
                string before = run.EventId;
                int funds = run.Funds, health = run.Hp;
                ResolveEvent(run);
                trace?.Invoke($"    act {run.Act} event {before}: funds {funds}->{run.Funds}, HP {health}->{run.Hp}, alert {run.Alert}");
                break;
            case RunScreen.Vendor:
                int purse = run.Funds;
                Shop(run, style.TakeCard);
                trace?.Invoke($"    act {run.Act} exchange: funds {purse}->{run.Funds}, deck {run.Deck.Count}, belt [{string.Join(", ", run.Supplies)}]");
                Require(run.LeaveVendor());
                break;
            case RunScreen.Doctrine:
                string? doctrine = PickDoctrine(run);
                trace?.Invoke($"    doctrine [{string.Join(", ", run.DoctrineOffers.Select(d => d.Id))}] -> {doctrine ?? "none"}");
                Require(run.ChooseDoctrine(doctrine));
                break;
            default:
                throw new InvalidOperationException($"Nothing to do on {run.Screen}.");
        }
    }

    /// <summary>
    /// Site selection, in order: the headquarters once enough operations are secured (or nothing else is open);
    /// Sabotage while alert is high; then the cheapest kind of site, pushing toward the headquarters column.
    /// </summary>
    public static Site PickSite(RunState run)
    {
        var open = run.District.Sites.Where(run.IsAvailable).ToList();
        if (open.Count == 0) throw new InvalidOperationException("No operation is open.");
        var headquarters = open.FirstOrDefault(site => site.IsBoss);
        if (headquarters is not null && (open.Count == 1 || run.Completed.Count >= TargetOperations)) return headquarters;
        open.Remove(headquarters!);
        if (run.Alert >= HighAlert && open.FirstOrDefault(site => site.Kind == SiteKind.Sabotage) is { } sabotage) return sabotage;
        bool healthy = run.Hp >= run.MaxHp * RedZoneHealth, pressing = run.Completed.Count >= TargetOperations;
        int Rank(Site site) => site.Kind switch
        {
            SiteKind.Contact => 0,
            SiteKind.Exchange => run.Funds >= 60 ? 1 : 3,
            SiteKind.Skirmish => 2,
            SiteKind.Sabotage => 4,
            _ => healthy ? 5 : 6
        };
        return (pressing ? open.OrderByDescending(site => site.Column).ThenBy(Rank) : open.OrderBy(Rank).ThenByDescending(site => site.Column))
            .ThenBy(site => Math.Abs(site.Row - 1)).ThenBy(site => site.Id).First();
    }

    private static int DeckWorth(RunState run, CardDef card)
    {
        if (card.Kind == CardKind.Troop && run.Deck.Count(c => c.Definition.Kind == CardKind.Troop) >= TroopLimit) return 0;
        if (card.Id == "recon" && run.Deck.Any(c => c.Definition.Piece == PieceKind.Marksman)) return 7;
        return Worth(card);
    }

    private static int? PickReward(RunState run, int takeCard)
    {
        if (run.Rewards.Count == 0 || run.Deck.Count >= DeckLimit) return null;
        int best = Enumerable.Range(0, run.Rewards.Count).OrderByDescending(i => DeckWorth(run, run.Rewards[i].Card)).First();
        return DeckWorth(run, run.Rewards[best].Card) >= takeCard ? best : null;
    }

    private static string? PickDoctrine(RunState run)
        => DoctrineOrder.FirstOrDefault(id => run.DoctrineOffers.Any(offer => offer.Id == id));

    private static Card? BestUpgrade(RunState run)
        => run.Deck.Where(card => !card.Upgraded).OrderByDescending(card => Worth(card.Definition)).ThenBy(card => card.Id).FirstOrDefault();

    /// <summary>The card a removal would take: the weakest in the deck, or nothing once the deck is at its minimum.</summary>
    private static Card? WorstCard(RunState run)
        => run.Deck.Count <= RunState.MinDeck ? null
            : run.Deck.OrderBy(card => Worth(card.Definition)).ThenBy(card => card.Id).First();

    private static void ResolveEvent(RunState run)
    {
        int missing = run.MaxHp - run.Hp;
        bool slot = run.Supplies.Count < run.SupplySlots;
        float Appeal(EventChoice choice)
        {
            var outcome = choice.Result;
            if (choice.Cost > run.Funds || (outcome.NeedsSlot && !slot) || (outcome.Upgrade && BestUpgrade(run) is null) ||
                (outcome.Remove && WorstCard(run) is null)) return float.NegativeInfinity;
            float appeal = Math.Min(outcome.Heal, missing) * 2f + (outcome.Funds - choice.Cost) * .5f;
            if (outcome.Flag is not null) appeal += outcome.Flag == "pursuit" ? -6 : 10;
            if (outcome.Upgrade) appeal += 22;
            if (outcome.Remove) appeal += Worth(WorstCard(run)!.Definition) <= 2 ? 8 : -8;
            if (outcome.Supply && slot) appeal += 10;
            if (outcome.Fight) appeal -= 30;
            appeal += outcome.Alert < 0 ? Math.Min(run.Alert, -outcome.Alert) * 6 : -outcome.Alert * 6;
            return appeal;
        }
        var choice = run.EventChoices.OrderByDescending(Appeal).First();
        if (float.IsNegativeInfinity(Appeal(choice))) throw new InvalidOperationException($"Event '{run.EventId}' offers no choice this run can take.");
        int? card = choice.Result.Upgrade ? BestUpgrade(run)!.Id : choice.Result.Remove ? WorstCard(run)!.Id : null;
        Require(run.ResolveEvent(choice.Id, card));
        if (run.Screen == RunScreen.Event) throw new InvalidOperationException("The event did not resolve.");
    }

    /// <summary>Vendor: a shelter first, then the best card, a refit, lesser cards, spare supplies and a removal.</summary>
    private static void Shop(RunState run, int takeCard)
    {
        void Buy(Func<ShopOffer, bool> wanted, int reserve)
        {
            var picks = Enumerable.Range(0, run.Shop.Count).Where(i => !run.Purchased.Contains(i) && wanted(run.Shop[i]))
                .OrderByDescending(i => run.Shop[i].Kind == "card" ? DeckWorth(run, Content.Card(run.Shop[i].DefinitionId))
                    : SupplyWorth.GetValueOrDefault(run.Shop[i].DefinitionId)).ToArray();
            foreach (int index in picks)
            {
                var offer = run.Shop[index];
                if (run.Funds < offer.Price + reserve) continue;
                if (offer.Kind == "supply" && run.Supplies.Count >= run.SupplySlots) continue;
                if (offer.Kind == "card" && (run.Deck.Count >= DeckLimit || DeckWorth(run, Content.Card(offer.DefinitionId)) < takeCard)) continue;
                Require(run.Purchase(index));
            }
        }
        Buy(offer => offer.Kind == "supply" && SupplyWorth.GetValueOrDefault(offer.DefinitionId) >= 7, 0);
        Buy(offer => offer.Kind == "card" && Worth(Content.Card(offer.DefinitionId)) >= 7, 0);
        if (BestUpgrade(run) is { } refit && run.Funds >= run.RefitPrice) Require(run.RefitCard(refit.Id));
        Buy(offer => offer.Kind == "card", 30);
        Buy(offer => offer.Kind == "supply" && SupplyWorth.GetValueOrDefault(offer.DefinitionId) >= 4, 30);
        if (WorstCard(run) is { } dead && Worth(dead.Definition) <= 2 && run.Funds >= run.RemovalPrice + 40) Require(run.RemoveCard(dead.Id));
    }

    // ---- Combat policy ----

    private sealed record Option(float Score, string Label, bool Recovers, Func<CommandResult> Run);

    /// <summary>When set, counts every card, supply and ability the policy plays ("card:pulse", "supply:shield", ...).</summary>
    public static Dictionary<string, int>? Tally { get; set; }

    /// <summary>Plays the encounter to victory or defeat.</summary>
    public static void WinBattle(Combat battle)
    {
        bool supplySpent = false;
        while (battle.Phase is not (Phase.Victory or Phase.Defeat))
        {
            if (battle.Round > 60) throw new InvalidOperationException("Policy exceeded 60 combat rounds. " + Describe(battle));
            if (battle.Phase == Phase.Command)
            {
                for (int guard = 0; guard < 60 && battle.Phase == Phase.Command; guard++)
                {
                    var best = Options(new Read(battle), supplySpent).OrderByDescending(option => option.Score).FirstOrDefault();
                    if (best is null) break;
                    int uses = battle.SupplyUses;
                    Require(best.Run());
                    if (Tally is not null) Tally[best.Label] = Tally.GetValueOrDefault(best.Label) + 1;
                    if (battle.SupplyUses < uses) supplySpent = true;
                    else if (best.Recovers) supplySpent = false;
                    battle.AssertConservation();
                }
            }
            if (battle.Phase == Phase.Command)
            {
                foreach (var troop in battle.Troops.ToArray())
                {
                    foreach (var cell in BestPath(new Read(battle), troop))
                    {
                        if (!battle.Troops.Contains(troop) || troop.MovesLeft == 0) break;
                        Require(battle.Move(troop.Card.Id, cell));
                    }
                }
                Fire(battle);
                if (battle.Phase == Phase.Command) Require(battle.EndTurn());
            }
            if (battle.Phase == Phase.Discard)
            {
                int[] discards = battle.Hand.OrderBy(id => KeepValue(battle, battle.GetCard(id))).Take(battle.RequiredDiscards).ToArray();
                Require(battle.ConfirmDiscard(discards));
            }
            battle.AssertConservation();
        }
    }

    /// <summary>Fires every troop and HQ, but never into a fuel cell whose blast would catch its own side.</summary>
    private static void Fire(Combat battle)
    {
        bool Backfires(IEnumerable<Cell> cells) => cells.Any(c => battle.Board.Volatile.ContainsKey(c) &&
            (Board.InBlast(c, battle.CommanderCell) || battle.Troops.Any(t => Board.InBlast(c, t.Cell))));
        foreach (var troop in battle.Troops.ToArray())
        {
            if (battle.Phase != Phase.Command || !battle.Troops.Contains(troop) || !troop.CanAttack) continue;
            var cells = battle.AttackCells(troop.Kind, troop.Cell);
            if (Backfires(cells) || !battle.Enemies.Any(e => cells.Contains(e.Cell)) && !battle.Board.Cover.Keys.Any(cells.Contains)) continue;
            Require(battle.Attack(troop.Card.Id));
        }
        if (battle.Phase != Phase.Command) return;
        var shot = battle.CommanderTargets().Where(c => !Backfires([c]))
            .OrderBy(c => battle.Enemies.Any(e => e.Cell == c) ? 0 : 1).ThenBy(c => c.Y).ThenBy(c => c.X).Select(c => (Cell?)c).FirstOrDefault();
        if (shot.HasValue) Require(battle.CommanderAttack(shot.Value));
    }

    private static void Require(CommandResult result)
    {
        if (!result.Ok) throw new InvalidOperationException(result.Message);
    }

    /// <summary>The state of a stalled fight, for the exception that reports it.</summary>
    private static string Describe(Combat battle)
        => $"HP {battle.OrganisationHp}, block {battle.OrganisationBlock}, AP {battle.Ap}, threat {battle.RawThreat}; enemies " +
            string.Join(", ", battle.Enemies.Select(e => $"{e.Definition.Id}@{e.Cell} {e.Hp}hp/{e.Block}guard {e.Step.Kind}")) + "; troops " +
            string.Join(", ", battle.Troops.Select(t => $"{t.Kind}@{t.Cell} {t.Hp}hp")) + "; hand " +
            string.Join(", ", battle.Hand.Select(id => battle.GetCard(id).Definition.Id)) + "; zones " +
            string.Join(", ", battle.Zones.GroupBy(z => z.Value).Select(g => $"{g.Key} {g.Count()}")) + "; belt " + string.Join(", ", battle.Supplies);

    private static bool CanHit(Combat battle, PieceDef piece, Cell from, Cell target)
        => from != target && Patterns.Covers(piece.Attack, piece.Range, from, target) && battle.Board.ClearFire(from, target);

    private static IEnumerable<Cell> Steps(Combat battle, PieceDef piece, Cell from) => battle.Board.Cells.Where(cell =>
        battle.Board.CanMove(piece, from, cell) && battle.CanEnter(cell));

    private static bool Attacks(Enemy enemy) => enemy.Jammed == 0 && enemy.Step.Kind is EnemyActionKind.Attack or EnemyActionKind.Push;

    /// <summary>Everything the policy reads off the board for one decision.</summary>
    private sealed class Read
    {
        private readonly Dictionary<Enemy, Intent> _intents;
        private readonly Dictionary<Cell, int> _fire = [];
        private readonly Dictionary<PieceKind, Dictionary<Cell, int>> _approach = [];
        private readonly Dictionary<Troop, List<Enemy>> _reach = [];
        private float? _bestSupply;

        public Combat Battle { get; }
        /// <summary>Organisation damage committed for this enemy phase that no block covers yet.</summary>
        public int Uncovered { get; }

        public Read(Combat battle)
        {
            Battle = battle;
            Uncovered = Math.Max(0, battle.RawThreat - battle.OrganisationBlock);
            _intents = battle.Enemies.ToDictionary(enemy => enemy, battle.GetIntent);
            foreach (var (enemy, intent) in _intents)
                if (Attacks(enemy) && intent.Observed)
                    foreach (var cell in intent.Cells) _fire[cell] = _fire.GetValueOrDefault(cell) + (intent.Power ?? 0);
        }

        public Intent Intent(Enemy enemy) => _intents[enemy];
        public int Planned(Enemy enemy) => Attacks(enemy) ? _intents[enemy].Power ?? enemy.Step.Power : 0;
        /// <summary>Known enemy fire landing on a cell this phase. Unobserved plans count for nothing.</summary>
        public int Incoming(Cell cell) => _fire.GetValueOrDefault(cell);
        public float Shield(int block) => Math.Min(block, Uncovered) * 3f;

        public float Guard(Troop troop, int block)
        {
            int fire = Incoming(troop.Cell) - troop.Block;
            if (fire <= 0) return 0;
            return Math.Min(block, fire) * 1.2f + (fire >= troop.Hp && fire - block < troop.Hp ? 25 : 0);
        }

        public List<Enemy> InPattern(Troop troop)
            => Battle.Enemies.Where(enemy => CanHit(Battle, troop.Piece, troop.Cell, enemy.Cell)).ToList();

        /// <summary>Enemies a troop can fire on this round using the given number of moves.</summary>
        public List<Enemy> Within(Troop troop, int moves)
        {
            var seen = new HashSet<Cell> { troop.Cell };
            var frontier = new List<Cell> { troop.Cell };
            for (int step = 0; step < Math.Min(moves, 3); step++)
                frontier = frontier.SelectMany(cell => Steps(Battle, troop.Piece, cell)).Where(seen.Add).ToList();
            return Battle.Enemies.Where(enemy => seen.Any(cell => CanHit(Battle, troop.Piece, cell, enemy.Cell))).ToList();
        }

        public List<Enemy> Reach(Troop troop)
        {
            if (!_reach.TryGetValue(troop, out var enemies)) _reach[troop] = enemies = Within(troop, troop.MovesLeft);
            return enemies;
        }

        /// <summary>Moves needed from each cell to the nearest firing position for this piece.</summary>
        public Dictionary<Cell, int> Approach(PieceKind kind)
        {
            if (_approach.TryGetValue(kind, out var map)) return map;
            var piece = Content.Pieces[kind];
            bool Open(Cell cell) => !Battle.IsDenied(cell) && Battle.Enemies.All(enemy => enemy.Cell != cell);
            map = [];
            var queue = new Queue<Cell>();
            foreach (var cell in Battle.Board.Cells.Where(Open).Where(cell => Battle.Enemies.Any(enemy => CanHit(Battle, piece, cell, enemy.Cell))))
            { map[cell] = 0; queue.Enqueue(cell); }
            while (queue.TryDequeue(out var cell))
                foreach (var from in Battle.Board.Cells.Where(from => !map.ContainsKey(from) && Open(from) &&
                    Battle.Board.CanMove(piece, from, cell)).ToArray())
                { map[from] = map[cell] + 1; queue.Enqueue(from); }
            return _approach[kind] = map;
        }

        public float BestSupply()
        {
            if (_bestSupply is { } known) return known;
            float best = 0;
            for (int slot = 0; slot < Battle.Supplies.Count; slot++)
            {
                var supply = Content.Supply(Battle.Supplies[slot]);
                foreach (var target in TargetList(supply.Target, Battle.SupplyTargets(slot)))
                    best = Math.Max(best, Value(this, supply.Effect, supply.Power, target, true));
            }
            _bestSupply = best;
            return best;
        }
    }

    private static IEnumerable<Cell?> TargetList(TargetKind kind, HashSet<Cell> cells)
        => kind == TargetKind.None ? [null] : cells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).Select(cell => (Cell?)cell);

    private static IEnumerable<Option> Options(Read read, bool supplySpent)
    {
        var battle = read.Battle;
        var seen = new HashSet<(CardDef, bool)>();
        foreach (int id in battle.Hand)
        {
            var card = battle.GetCard(id);
            var def = card.Definition;
            if (def.Cost > battle.Ap || !seen.Add((def, card.Upgraded))) continue;
            if (def.Effect == EffectKind.RecoverSupply && (!supplySpent || battle.Supplies.Count >= battle.SupplySlots)) continue;
            if (def.Effect == EffectKind.Recall && !battle.Zones.Values.Contains(Zone.Unavailable)) continue;
            if (def.Effect == EffectKind.Liquidate && battle.Supplies.Count == 0) continue;
            foreach (var target in TargetList(def.Target, battle.CardTargets(id)))
            {
                if (def.Effect == EffectKind.Deploy)
                {
                    foreach (var recruit in battle.Reserve.Where(c => c.Definition.Cost <= battle.Ap))
                    {
                        float score = DeployValue(read, recruit, target!.Value);
                        if (score > 0) yield return new Option(score, "deploy:" + recruit.Definition.Id, false, () => battle.Play(id, target, recruit.Id));
                    }
                    continue;
                }
                float value = Value(read, def.Effect, card.Power, target, false);
                if (value > 0) yield return new Option(Rank(def.Effect, value, def.Cost), "card:" + def.Id, def.Effect == EffectKind.RecoverSupply, () => battle.Play(id, target));
            }
        }
        if (battle.SupplyUses > 0)
            for (int slot = 0; slot < battle.Supplies.Count; slot++)
            {
                var supply = Content.Supply(battle.Supplies[slot]);
                int index = slot;
                foreach (var target in TargetList(supply.Target, battle.SupplyTargets(slot)))
                {
                    float value = Value(read, supply.Effect, supply.Power, target, true);
                    if (value >= SupplyThreshold) yield return new Option(value, "supply:" + supply.Id, false, () => battle.UseSupply(index, target));
                }
            }
        if (battle.AbilityReady && battle.Ability is { } ability)
            foreach (var target in TargetList(ability.Target, battle.AbilityTargets()))
            {
                float value = Value(read, ability.Effect, ability.Power, target, false);
                if (value > 0) yield return new Option(Rank(ability.Effect, value, 0), "ability:" + ability.Name, false, () => battle.UseAbility(target));
            }
    }

    /// <summary>Set-up plays go first; everything else competes on value per AP.</summary>
    private static float Rank(EffectKind effect, float value, int cost) => effect switch
    {
        EffectKind.Draw or EffectKind.Battery or EffectKind.Liquidate or EffectKind.Favour or EffectKind.Amplify or
            EffectKind.SupplyUse or EffectKind.Mark or EffectKind.Flare or EffectKind.Recon => 1000 + value,
        EffectKind.Deploy => value,
        _ => value / Math.Max(1, cost)
    };

    /// <summary>Value of a direct hit. Stripping guard counts for something, or a bracing enemy could stall a fight forever.</summary>
    private static float Strike(Read read, Enemy enemy, int amount, bool pierce = false) => Strike(read, enemy, amount, pierce, out _);

    private static float Strike(Read read, Enemy enemy, int amount, bool pierce, out bool kill)
    {
        var battle = read.Battle;
        int landed = Math.Max(0, amount + (enemy.Mark > 0 ? 3 : 0) - battle.FormationArmour(enemy));
        int stripped = pierce ? 0 : Math.Min(enemy.Block, landed);
        int lost = Math.Min(landed - stripped, enemy.Hp);
        kill = lost >= enemy.Hp;
        if (landed == 0) return 0;
        return lost * 2f + stripped + (kill ? 22 + Math.Min(read.Planned(enemy), read.Uncovered) * 3 : 0);
    }

    private static float Rot(Enemy enemy, int stacks)
    {
        int after = enemy.Corrosion + stacks;
        int future = after * (after + 1) / 2 - enemy.Corrosion * (enemy.Corrosion + 1) / 2;
        return Math.Min(future, enemy.Hp) * 1.4f;
    }

    private static float Silence(Read read, Enemy enemy)
    {
        if (enemy.Jammed > 0 || enemy.Step.Kind == EnemyActionKind.Rest) return 0;
        if (!Attacks(enemy)) return 5;
        return Math.Min(read.Planned(enemy), read.Uncovered) * 3f +
            read.Battle.Troops.Count(troop => read.Intent(enemy).Cells.Contains(troop.Cell)) * 5;
    }

    private static float Mobility(Read read, Troop troop, int extra)
    {
        if (troop.RootedRounds > 0 || read.Within(troop, troop.MovesLeft + extra).Count == 0) return 0;
        if (read.Reach(troop).Count == 0) return 18;
        return troop.Kind == PieceKind.Runner && !troop.Marched ? 10 : 0;
    }

    private static float Salvo(Read read, Troop troop, int bonus)
        => read.InPattern(troop).Sum(enemy => Strike(read, enemy, read.Battle.PreviewAttack(troop, enemy).Damage + bonus));

    /// <summary>What one effect is worth right now. Zero or less means "do not play it".</summary>
    private static float Value(Read read, EffectKind effect, int power, Cell? target, bool supply)
    {
        var battle = read.Battle;
        var enemy = target is { } enemyCell ? battle.Enemies.FirstOrDefault(e => e.Cell == enemyCell) : null;
        var troop = target is { } troopCell ? battle.Troops.FirstOrDefault(t => t.Cell == troopCell) : null;
        bool beltFree = battle.Supplies.Count < battle.SupplySlots;
        switch (effect)
        {
            case EffectKind.Network: return read.Shield(power);
            case EffectKind.FireRelay or EffectKind.ShieldRelay:
                return target.HasValue && read.Incoming(target.Value) == 0 ? 9 + target.Value.Y : 0;
            // A drawn card is worth less than any hit: with every card already in hand, Hush Money only redraws itself.
            case EffectKind.Hush: return read.Shield(power) + (battle.DrawPile.Count + battle.DiscardPile.Count > 0 ? 2 : 0);
            case EffectKind.Smoke: return read.Shield(power) + (battle.Troops.Any(t => t.MarkTurns > 0) ? 6 : 0);
            case EffectKind.Fortify: return read.Shield(power) + battle.Troops.Sum(t => read.Guard(t, 3));
            case EffectKind.Smuggle: return read.Shield(power) + (beltFree ? 14 : 0);
            case EffectKind.Recall: return read.Shield(power) + 40;
            case EffectKind.RecoverSupply: return read.Shield(power) + 16;
            case EffectKind.Armour: return read.Guard(troop!, power);
            case EffectKind.Intercept: return read.Shield(power) + read.Guard(troop!, power);
            case EffectKind.ShieldWall: return battle.Troops.Sum(t => read.Guard(t, power));
            case EffectKind.HoldLine:
                return battle.Troops.Sum(t => read.Guard(t, power)) + battle.Troops.Count(t => read.InPattern(t).Count > 0) * 5;
            case EffectKind.Repair:
                int missing = troop!.MaxHp - troop.Hp;
                return missing < 4 ? 0 : Math.Min(power, missing) * 1.5f + (read.Incoming(troop.Cell) >= troop.Hp + troop.Block ? 10 : 0);

            case EffectKind.Recon:
                if (battle.IntelRounds > 0) return 0;
                if (battle.Troops.Any(t => t.Kind == PieceKind.Marksman && read.Reach(t).Count > 0)) return 30;
                return battle.Enemies.Any(e => !read.Intent(e).Observed && Attacks(e)) ? 6 : 0;
            case EffectKind.March: return troop!.Marched ? 0 : Mobility(read, troop, power);
            case EffectKind.Advance: return battle.Troops.Sum(t => Mobility(read, t, power));
            case EffectKind.Strike: return battle.Troops.Sum(t => read.Reach(t).Count) * power * 2.5f;
            case EffectKind.Exposed:
                if (enemy is null || battle.Tiles.Any(t => t.Cell == target && t.Kind == TileKind.Exposed)) return 0;
                return battle.Troops.Count(t => read.Reach(t).Contains(enemy)) * (power + (battle.StrikeBonus > 0 ? 3 : 0)) * 2.5f;
            case EffectKind.Rally:
                return battle.Troops.Count(t => read.InPattern(t).Count > 0 &&
                    battle.Troops.Any(other => other != t && other.Cell.Distance(t.Cell) <= 1)) * power * 2.5f;
            case EffectKind.Overwatch: return troop!.HoldBonus > 0 ? 0 : read.InPattern(troop).Count * power * 2.5f;
            case EffectKind.Overclock:
                return troop!.OverclockBonus > 0 || troop.Hp <= 4 ? 0 : read.Reach(troop).Count * power * 2f;
            case EffectKind.Volley: return Salvo(read, troop!, power);
            case EffectKind.HitRun: return Salvo(read, troop!, power) + (read.InPattern(troop!).Count > 0 ? 2 : 0);
            case EffectKind.Barrage: return battle.Troops.Sum(t => Salvo(read, t, power));

            case EffectKind.Pulse: return enemy is null ? 0 : Strike(read, enemy, power);
            case EffectKind.Push or EffectKind.Pull: return Strike(read, enemy!, power) + 1;
            case EffectKind.Execute: return Strike(read, enemy!, enemy!.Hp <= 10 ? power * 2 : power);
            case EffectKind.Siege: return Strike(read, enemy!, power + (battle.Troops.Any(t => t.Cell.Distance(enemy!.Cell) <= 2) ? 5 : 0));
            case EffectKind.Purge: return Strike(read, enemy!, power, pierce: true);
            case EffectKind.Shakedown:
                float hit = Strike(read, enemy!, power, false, out bool paid);
                return hit + (paid ? 12 : 0);
            case EffectKind.Suppress:
                return Strike(read, enemy!, 3) + Math.Min(power, Math.Min(read.Planned(enemy!), read.Uncovered)) * 3f;
            case EffectKind.Detonate:
                // Detonating spends the stacks: only worth it for a kill or when the burst beats letting them tick.
                float burst = Strike(read, enemy!, power + enemy!.Corrosion * 2, false, out bool finished);
                return finished ? burst : burst - Math.Min(enemy.Corrosion * (enemy.Corrosion + 1) / 2, enemy.Hp) * 1.4f;
            case EffectKind.Arc:
                return battle.Enemies.Where(e => e.Cell.Distance(target!.Value) <= 1).Sum(e => Strike(read, e, power));
            case EffectKind.Kettle:
                return battle.Enemies.Where(e => e.Cell.Distance(target!.Value) <= 1)
                    .Sum(e => Strike(read, e, power) + (read.Intent(e).MoveTo is not null ? 2 : 0));
            case EffectKind.Trap or EffectKind.Mine:
                var walker = battle.Enemies.FirstOrDefault(e => read.Intent(e).MoveTo == target);
                return walker is null ? 0 : Strike(read, walker, power) + 3;

            case EffectKind.Mark or EffectKind.Flare:
                if (enemy!.Mark > 0) return 0;
                return 8 + battle.Troops.Count(t => read.Reach(t).Contains(enemy)) * 6 + Math.Min(enemy.Hp, 30) * .2f +
                    (effect == EffectKind.Flare && battle.IntelRounds == 0 ? 4 : 0);
            case EffectKind.Contract:
                return enemy!.Bounty > 0 ? 0 : 12 + (enemy.Mark == 0 ? 4 : 0) + battle.Troops.Count(t => read.Reach(t).Contains(enemy)) * 3 -
                    Math.Min(enemy.Hp, 40) * .1f;
            case EffectKind.Corrode: return Rot(enemy!, power);
            case EffectKind.Acid:
                var soaked = enemy ?? battle.Enemies.FirstOrDefault(e => read.Intent(e).MoveTo == target);
                return soaked is null ? 0 : Rot(soaked, power) + (enemy is null ? 0 : 2);
            case EffectKind.Spread:
                return enemy!.Corrosion == 0 ? 0 : battle.Enemies.Where(e => e != enemy && e.Cell.Distance(enemy.Cell) <= power)
                    .Sum(e => Rot(e, enemy.Corrosion));
            case EffectKind.Jam:
                float jam = Silence(read, enemy!);
                return supply || jam >= 12 ? jam : 0;
            case EffectKind.Crash:
                float crash = Silence(read, enemy!);
                return crash <= 0 ? 0 : crash + Rot(enemy!, power);
            case EffectKind.Blackout:
                float quiet = battle.Enemies.Sum(e => Silence(read, e));
                return quiet < 30 ? 0 : quiet + battle.Enemies.Sum(e => Rot(e, power));

            case EffectKind.Draw: return 60;
            case EffectKind.Favour: return 80;
            case EffectKind.Battery:
                return !supply ? 60 : battle.Hand.Any(id => battle.GetCard(id).Definition.Cost > battle.Ap &&
                    battle.GetCard(id).Definition.Cost <= battle.Ap + power) ? 16 : 0;
            case EffectKind.Liquidate: return 28;
            case EffectKind.Amplify: return battle.SupplyUses > 0 && read.BestSupply() >= SupplyThreshold ? 50 : 0;
            case EffectKind.SupplyUse: return battle.SupplyUses == 0 && read.BestSupply() >= SupplyThreshold ? 45 : 0;
            default: return 0;
        }
    }

    private static float DeployValue(Read read, Card card, Cell cell)
    {
        var battle = read.Battle;
        if (battle.Troops.Count >= FieldLimit) return 0;
        var probe = new Troop(card, cell);
        float value = battle.Troops.Count switch { 0 => 100, 1 => 48, 2 => 30, _ => 18 };
        value -= read.Approach(probe.Kind).GetValueOrDefault(cell, 20) * 4;
        if (battle.Board.Hazards.ContainsKey(cell) || battle.Tiles.Any(t => t.Cell == cell && t.Kind == TileKind.EnemyHazard)) value -= 40;
        int fire = read.Incoming(cell);
        value -= fire >= probe.Hp ? 25 : fire;
        if (battle.Troops.Any(t => t.Cell.Distance(cell) <= 1)) value += 2;
        return value;
    }

    private static List<Cell> BestPath(Read read, Troop troop)
    {
        var battle = read.Battle;
        var best = new List<Cell>();
        float bestScore = PositionScore(read, troop, troop.Cell, 0);
        void Visit(Cell position, List<Cell> path, int remaining)
        {
            if (path.Count > 0)
            {
                float score = PositionScore(read, troop, position, path.Count) - path.Count * .015f;
                if (score > bestScore) { bestScore = score; best = path.ToList(); }
            }
            if (remaining == 0) return;
            foreach (var next in Steps(battle, troop.Piece, position).OrderBy(c => c.Y).ThenBy(c => c.X).ToArray())
            {
                if (path.Contains(next)) continue;
                path.Add(next);
                Visit(next, path, remaining - 1);
                path.RemoveAt(path.Count - 1);
            }
        }
        Visit(troop.Cell, [], Math.Min(3, troop.MovesLeft));
        return best;
    }

    private static float PositionScore(Read read, Troop troop, Cell cell, int moves)
    {
        var battle = read.Battle;
        float score = 0;
        foreach (var enemy in battle.Enemies.Where(e => CanHit(battle, troop.Piece, cell, e.Cell)))
        {
            int damage = battle.PreviewAttack(troop, enemy).Damage;
            if (moves > 0 && troop.MovesMade == 0) damage -= troop.HoldBonus;
            if (troop.Kind == PieceKind.Runner && troop.Marched && troop.MovesMade < 2 && troop.MovesMade + moves >= 2) damage += 3;
            score += Math.Min(enemy.Hp + enemy.Block, damage) * 3 + 4;
            if (damage >= enemy.Hp + enemy.Block) score += 18;
        }
        score -= read.Approach(troop.Kind).GetValueOrDefault(cell, 20) * 5;
        if (battle.Tiles.Any(t => t.Cell == cell && t.Kind == TileKind.EnemyHazard)) score -= 25;
        if (battle.Board.Hazards.ContainsKey(cell)) score -= 16;
        int fire = read.Incoming(cell);
        score -= fire >= troop.Hp + troop.Block ? 12 + fire : fire * .5f;
        if (battle.Troops.Any(t => t != troop && t.Cell.Distance(cell) <= 1)) score += 1.5f;
        if (battle.Board.Features.TryGetValue(cell, out var feature)) score += feature == FeatureKind.Cache ? 8 : 3;
        if (battle.Board.Volatile.Keys.Any(v => Board.InBlast(v, cell))) score -= 4;
        return score;
    }

    private static int KeepValue(Combat battle, Card card) => card.Definition.Effect switch
    {
        EffectKind.Deploy => battle.Troops.Count < 3 ? 90 : battle.Troops.Count < FieldLimit ? 35 : 0,
        EffectKind.Draw or EffectKind.Battery => 80,
        EffectKind.Network or EffectKind.Hush or EffectKind.Fortify or EffectKind.Smoke or EffectKind.Intercept => 60,
        EffectKind.Pulse or EffectKind.Execute or EffectKind.Siege or EffectKind.Purge or EffectKind.Push or EffectKind.Pull or
            EffectKind.Shakedown or EffectKind.Suppress or EffectKind.Arc or EffectKind.Detonate or EffectKind.Corrode => 50,
        EffectKind.Mark or EffectKind.Strike or EffectKind.Rally or EffectKind.Volley or EffectKind.HitRun or EffectKind.Barrage => 45,
        EffectKind.Recon => battle.Troops.Any(t => t.Kind == PieceKind.Marksman) ? 55 : 15,
        EffectKind.Barricade => 0,
        _ => 25
    } + card.Power;
}
