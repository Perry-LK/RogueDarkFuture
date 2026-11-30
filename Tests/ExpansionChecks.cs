using FutureDark.Rules;
using static Kit;

internal static class ExpansionChecks
{
    public static void CommittedMovement()
    {
        var walker = new EnemyDef("walk", "Walker", 100, [new(EnemyActionKind.Attack, 4, AttackPattern.Cross, "Fire")],
            Movement: EnemyMove.Step);
        var battle = Fight(Deck("runner", "barricade", "recon"), [new Spawn(walker, new Cell(3, 2))]);
        var enemy = battle.Enemies.Single();
        var plan = enemy.Plan;
        Check(plan.destination.Distance(enemy.Cell) == 1, "Enemy must make a piece-legal move.");
        Play(battle, "runner", new Cell(2, 4));
        Check(enemy.Plan == plan, "Deployment must not silently change committed enemy plans.");
        Equal(4, battle.RawThreat, "The committed advance puts HQ within range.");
        Play(battle, "barricade", plan.destination);
        Equal(0, battle.RawThreat, "Denying the firing position takes HQ out of range.");
        Play(battle, "recon");
        Check(battle.GetIntent(enemy).MoveTo == plan.destination, "Recon must reveal the committed destination.");
        End(battle);
        Check(enemy.Cell == plan.spawnCell, "A denied destination must hold, not retarget.");
        Equal(56, battle.OrganisationHp, "No firing lane means no commander damage.");
    }

    public static void EnemyCombos()
    {
        var battle = Fight(Deck("pulse", "pulse", "jam"),
            [new Spawn(Content.Enforcer, new Cell(3, 1)), new Spawn(Rest(), new Cell(4, 1))]);
        var target = battle.Enemies[1];
        Play(battle, "pulse", target.Cell);
        Check(target.Hp == 96, "Formation must reduce a six-damage hit to four.");
        Play(battle, "jam", battle.Enemies[0].Cell);
        Play(battle, "pulse", target.Cell);
        Check(target.Hp == 90, "Jamming the shield must immediately remove formation protection.");
        foreach (bool jam in new[] { false, true })
        {
            var sniper = Content.Sniper with { Movement = EnemyMove.Hold, Routine = [new(EnemyActionKind.Attack, 5, AttackPattern.Column, "Precision")] };
            var b = Fight(Deck("runner", "jam"), [new Spawn(Content.Spotter, new Cell(4, 1)), new Spawn(sniper, new Cell(2, 1))]);
            Play(b, "runner", new Cell(2, 4));
            b.Troops[0].MarkTurns = 2;
            if (jam) Play(b, "jam", b.Enemies[0].Cell);
            End(b);
            Check(b.Troops[0].Hp == (jam ? 6 : 3) && b.OrganisationHp == 56, "Precision hits the marked troop, not a commander outside the column.");
            Check(b.EnemyComboHits == (jam ? 0 : 1), "Enemy combo must produce positive-damage events for its actual recipients.");
        }
    }

    public static void Reinforcements()
    {
        var caller = Content.Reinforcer with { Movement = EnemyMove.Hold, Routine = [new(EnemyActionKind.Summon, 1, AttackPattern.Cross, "Call")] };
        foreach (bool blocked in new[] { false, true })
        {
            var battle = Fight(Deck("barricade"), [new Spawn(caller, new Cell(3, 1))]);
            if (blocked) Play(battle, "barricade", battle.Enemies[0].Plan.target);
            End(battle);
            Check(battle.Enemies.Count == (blocked ? 1 : 2), "Summoning must honour its fixed landing zone.");
            Check(battle.OrganisationHp == 56, "A new drone cannot act in its spawning phase.");
            if (!blocked)
                Check(battle.Enemies[1].RoutineIndex == 0 && battle.Enemies[1].Definition == Content.ResponseDrone,
                    "The summoned response drone's routine must not advance until it acts.");
        }
    }

    public static void CommandAndHazard()
    {
        var officer = Content.Commander with { Movement = EnemyMove.Hold };
        var shooter = new EnemyDef("shooter", "Shooter", 100, [new(EnemyActionKind.Attack, 4, AttackPattern.Column, "Fire")]);
        var battle = Fight(Deck("recon"), [new Spawn(officer, new Cell(2, 1)), new Spawn(shooter, new Cell(3, 1))]);
        Play(battle, "recon");
        Check(battle.GetIntent(battle.Enemies[1]).Power == 6,
            "Recon must forecast a command that will resolve before this attack.");
        End(battle);
        Check(battle.OrganisationHp == 50 && battle.EnemyComboHits == 1, "Commander combo must match its forecast.");

        var hazard = Content.Controller with { Movement = EnemyMove.Hold, Routine = [new(EnemyActionKind.Hazard, 3, AttackPattern.Column, "Hazard")] };
        var pusher = Content.Pusher with { Movement = EnemyMove.Hold };
        var b = Fight(Deck("runner"), [new Spawn(hazard, new Cell(4, 1)), new Spawn(pusher, new Cell(2, 3))]);
        Play(b, "runner", new Cell(2, 4));
        b.Enemies[0].Plan = new EnemyPlan(new Cell(4, 1), new Cell(4, 1), new Cell(2, 5), new Cell(2, 5));
        b.Enemies[1].Plan = new EnemyPlan(new Cell(2, 3), new Cell(2, 3), new Cell(2, 4), new Cell(2, 5));
        End(b);
        Check(b.OrganisationHp == 56, "Neither the off-target push nor hazard placement hits HQ.");
        Check(b.Troops.Single().Cell == new Cell(2, 5) && b.Troops[0].Hp == 4,
            "Pushing onto a live hazard applies independent attack and hazard damage once.");
        Check(b.Troops[0].MovesLeft == 0 && b.EnemyComboHits == 1, "Hazard must root for the next troop turn and emit containment.");
    }

    public static void ActionCombos()
    {
        var battle = Fight(Deck("mark", "corrode", "detonate"));
        var enemy = battle.Enemies.Single();
        Play(battle, "mark", enemy.Cell);
        Play(battle, "corrode", enemy.Cell);
        Play(battle, "detonate", enemy.Cell);
        Check(enemy.Hp == 87 && enemy.Corrosion == 0 && enemy.Mark == 1, "Detonate should deal 4+6+3 and consume corrosion plus one mark.");
        Check(battle.Impacts.Single().Combos.SequenceEqual(new[] { "MELTDOWN", "BREACH" }), "Different action combos must stack.");

        var trap = Fight(Deck("trap", "pull"), [new Spawn(Rest(), new Cell(2, 2))]);
        Play(trap, "trap", new Cell(2, 3));
        Play(trap, "pull", new Cell(2, 2));
        Check(trap.Enemies[0].Cell == new Cell(2, 3) && trap.Enemies[0].Hp == 89, "Pull must trigger the trap exactly once.");
        Check(trap.ComboHits == 1 && trap.Tiles.Count == 0, "Trap must be consumed and emit Dead End.");

        var mine = Fight(Deck("mine", "pull"),
            [new Spawn(Rest(), new Cell(2, 2)), new Spawn(Rest(), new Cell(3, 3))]);
        Play(mine, "mine", new Cell(2, 3));
        Play(mine, "pull", new Cell(2, 2));
        Check(mine.Enemies[0].Hp == 87 && mine.Enemies[1].Hp == 96,
            "A mine deals its full hit plus half splash, once per recipient.");
        Check(mine.Enemies.All(e => e.Rooted == 0), "Only a snare roots; mines must follow their damage-only card text.");

        var preview = Fight(Deck("marksman", "mark", "recon"));
        Play(preview, "marksman", new Cell(2, 4));
        Play(preview, "mark", new Cell(2, 1));
        Play(preview, "recon");
        int damage = preview.PreviewAttack(preview.Troops[0], preview.Enemies[0]).Damage;

        FireTeam(preview);
        Check(preview.Impacts.Single().Damage == damage && damage == 10, "Marked troop preview and actual damage must agree without doubling the mark.");
    }

    public static void Supplies()
    {
        var b = Fight(Deck("amplify", "recover-supply", "supply-use"), supplies: ["charge", "shield", "stim"]);
        Check(!b.Play(InHand(b, "recover-supply")).Ok, "Cannot recover a supply without using it.");
        Play(b, "amplify");
        Ok(b.UseSupply(0, new Cell(2, 1)));
        Check(b.Enemies[0].Hp == 88 && b.Impacts[0].Combos.Contains("HOTWIRED"), "Amplified supply should connect for 12.");
        Check(!b.UseSupply(0).Ok, "Normal supply limit must be enforced.");
        Play(b, "recover-supply");
        Check(b.Supplies.Count == 3 && b.Supplies[2] == "charge", "Recovery returns one consumed supply.");
        Play(b, "supply-use");
        Ok(b.UseSupply(0));
        Check(b.OrganisationBlock == 13, "Shield plus recovery block must remain independent.");
        b.AssertConservation();
        Check(b.Zones.Values.All(z => z is Zone.Exhausted), "Logistics effects must exhaust rather than redraw into an infinite loop.");

        foreach (var (supply, card, expected) in new[] { ("stim", "battery", 2), ("emp", "jam", 1), ("flare", "recon", 1) })
        {
            var scaled = Fight(Deck("amplify"), [new Spawn(Attacker(1), new Cell(2, 1))], [supply]);
            Play(scaled, "amplify");
            Ok(scaled.UseSupply(0, Content.Supply(supply).Target == TargetKind.None ? null : new Cell(2, 1)));
            int gained = card switch { "battery" => scaled.Ap - 4, "jam" => scaled.Enemies[0].Jammed - 1, _ => scaled.IntelRounds - 2 };
            Check(gained == expected, $"A +4 amplifier must add exactly {expected} to {supply}, as the amplifier's text states.");
        }
    }

    /// <summary>Every card, supply and leader ability resolves through the one effect table and prints real numbers.</summary>
    public static void CardPool()
    {
        Equal(61, Content.Cards.Length, "The card pool changed size; update this check and the content lint.");
        var resolved = new HashSet<EffectKind>();
        foreach (var definition in Content.Cards)
        foreach (bool upgrade in new[] { false, true })
        {
            var board = new Board();
            // Second Wave needs a defeated troop: its Runner is deployed onto a lethal hazard.
            if (definition.Effect == EffectKind.Recall) board.Hazards[new Cell(2, 4)] = 99;
            Card[] cards = [new(1, Content.Card("runner")), new(2, definition, upgrade)];
            var battle = Fight(cards, supplies: ["charge"], stats: Sheet(new StatMod(Stat.FirstRoundAp, 1)), board: board);
            Ok(battle.Play(1, new Cell(2, 4), 1));
            if (definition.Effect == EffectKind.Recall) Check(battle.Troops.Count == 0, "The hazard must defeat the Runner.");
            else battle.Troops[0].Hp = 5;
            if (definition.Effect == EffectKind.RecoverSupply) Ok(battle.UseSupply(0, new Cell(2, 1)));
            Cell? target = definition.Target == TargetKind.None ? null
                : battle.CardTargets(2).OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => (Cell?)c).First();
            var result = battle.Play(2, target, definition.Piece.HasValue ? 2 : null);
            Check(result.Ok, $"{definition.Id}{(upgrade ? " +" : "")} must have a legal resolution: {result.Message}");
            battle.AssertConservation();
            resolved.Add(definition.Effect);

            var card = new Card(2, definition, upgrade);
            string rules = Content.RulesText(card), face = Content.FaceText(card);
            Check(!rules.Contains("{p}") && !face.Contains("{p}") && face.Length > 0,
                $"{definition.Id} must print its actual numeric value on the card and in the inspector.");
            if (definition.Piece is { } kind)
            {
                var piece = Content.Pieces[kind];
                Check(rules.Contains($"{piece.Hp + (upgrade ? 2 : 0)} HP / {piece.Damage + (upgrade ? 1 : 0)} ATK"),
                    $"{definition.Id} must print its generated troop statistics.");
            }
            else
            {
                Equal(definition.Power + (upgrade ? definition.UpgradePower : 0), card.Power, $"{definition.Id} power.");
                Check(rules.Contains(card.Power.ToString()), $"{definition.Id} must show its resolved power {card.Power}.");
            }
            if (upgrade)
                Check(rules != Content.RulesText(new Card(2, definition)), $"Upgrading {definition.Id} must visibly change its rules.");
        }

        foreach (var supply in Content.Supplies)
        foreach (bool amplified in new[] { false, true })
        {
            var battle = Fight(Deck("runner", "amplify"), supplies: [supply.Id]);
            Ok(battle.Play(1, new Cell(2, 4), 1));
            battle.Troops[0].Hp = 5;
            if (amplified) Ok(battle.Play(2));
            Cell? target = supply.Target == TargetKind.None ? null
                : battle.SupplyTargets(0).OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => (Cell?)c).First();
            var result = battle.UseSupply(0, target);
            Check(result.Ok && battle.Supplies.Count == 0, $"Supply {supply.Id} must resolve and leave the belt: {result.Message}");
            battle.AssertConservation();
            resolved.Add(supply.Effect);
        }

        foreach (var faction in Content.Factions)
        {
            var ability = faction.Leader.Ability;
            var battle = Fight(Deck("runner", "network", "network"), supplies: ["charge"], ability: ability);
            Ok(battle.Play(1, new Cell(2, 4), 1));
            Cell? target = ability.Target == TargetKind.None ? null
                : battle.AbilityTargets().OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => (Cell?)c).First();
            var result = battle.UseAbility(target);
            Check(result.Ok, $"{ability.Name} must have a legal resolution: {result.Message}");
            Check(ability.Cooldown > 0 && ability.Description.Length > 0 && !ability.Description.Contains("{p}"),
                $"{ability.Name} needs a cooldown and plain rules text.");
            battle.AssertConservation();
            resolved.Add(ability.Effect);
        }

        var unused = Enum.GetValues<EffectKind>().Except(resolved).ToArray();
        Check(unused.Length == 0, "Effects with no card, supply or ability using them: " + string.Join(", ", unused));
    }

    public static void Economy()
    {
        var run = AtSite(8, SiteKind.Exchange);
        Check(run.Screen == RunScreen.Vendor && run.CurrentSite!.Kind == SiteKind.Exchange, "An Exchange opens the vendor.");
        Check(run.Shop.Count(o => o.Kind == "card") == 6 && run.Shop.Count(o => o.Kind == "supply") == 3 && run.Shop.Count == 9,
            "Vendors sell six cards and three supplies, and nothing else.");
        Check(run.Shop.Where(o => o.Kind == "card").All(o => Content.Card(o.DefinitionId).Faction is null or FactionId.Resistance),
            "Vendor cards come from the shared pool or the run's own faction.");
        int funds = run.Funds, count = run.Deck.Count;
        Ok(run.Purchase(0));
        Check(run.Funds == funds - run.Shop[0].Price && run.Deck.Count == count + 1, "Purchasing must charge once and add a unique instance.");
        Check(!run.Purchase(0).Ok, "A bought offer cannot be repurchased.");
        int firstId = run.Deck[0].Id;
        int price = run.RemovalPrice;
        Ok(run.RemoveCard(firstId));
        Check(run.Deck.All(c => c.Id != firstId) && run.RemovalPrice == price + 20, "Paid removal must remove only its instance and increase its price.");

        funds = run.Funds;
        int refitted = run.Deck[0].Id;
        Equal(70, run.RefitPrice, "First refit price.");
        Ok(run.RefitCard(refitted));
        Check(run.Deck.Single(c => c.Id == refitted).Upgraded && run.Deck.Count(c => c.Upgraded) == 1,
            "A refit must upgrade exactly the chosen card.");
        Check(run.Funds == funds - 70 && run.RefitPrice == 95, "A refit charges once and raises the next price by 25.");
        Check(!run.RefitCard(refitted).Ok && !run.RefitCard(-1).Ok && run.Funds == funds - 70 && run.RefitPrice == 95,
            "Refitting an upgraded or unknown card must be refused without charging.");

        int supplyIndex = run.Shop.ToList().FindIndex(o => o.Kind == "supply");
        Ok(run.Purchase(supplyIndex));
        Ok(run.Purchase(supplyIndex + 1));
        int before = run.Funds;
        Check(run.Supplies.Count == run.SupplySlots && !run.Purchase(supplyIndex + 2).Ok && run.Funds == before,
            "Full inventory must reject before spending funds.");
        Ok(run.SellSupply(0));
        Check(run.Supplies.Count == 2 && run.Funds > before, "Only the sold supply should disappear.");
        Ok(run.LeaveVendor());
        Check(!run.Purchase(1).Ok && !run.RefitCard(run.Deck[1].Id).Ok && !run.RemoveCard(run.Deck[1].Id).Ok,
            "Cannot trade after leaving the vendor.");
        Check(run.Screen == RunScreen.District && run.Completed.Contains(run.CurrentSite!.Id), "Leaving secures the Exchange.");

        var poor = AtSite(8, SiteKind.Exchange, funds: 69);
        Check(!poor.RefitCard(poor.Deck[0].Id).Ok && !poor.Deck[0].Upgraded && poor.Funds == 69, "A refit needs its full price.");

        var broker = new RunState(8, FactionId.Syndicate, 2).SnapshotForSave();
        var list = AtSite(broker, 1, site => site.Kind == SiteKind.Exchange).Shop;
        var sale = AtSite(broker with { Doctrines = ["takeover"], Hp = 58 }, 1, site => site.Kind == SiteKind.Exchange).Shop;
        Check(list.Zip(sale).All(pair => pair.First.DefinitionId == pair.Second.DefinitionId && pair.Second.Price == pair.First.Price * 75 / 100),
            "Hostile Takeover takes 25% off every vendor price, rounded down, without changing the stock.");

        var a = District.Generate(8, 1);
        var b = District.Generate(8, 1);
        Check(a.Sites.SequenceEqual(b.Sites), "District generation must be deterministic.");
        Check(a.Sites.Select(s => s.Column).Distinct().Count() == District.Columns && a.Sites.Any(s => s.Kind == SiteKind.Exchange),
            "Each district spans five columns and has an Exchange.");
        Check(a.Sites.All(site => PathTo(a, site).All(id => a.Find(id) is not null)), "Every operation must be reachable through real sites.");
    }

    public static void RunProgression()
    {
        var run = new RunState(4);
        Check(!run.StartAct(RunState.FinaleAct).Ok && !run.StartAct(2).Ok, "Centre and later act must start locked.");
        Ok(run.StartAct(1));
        Check(!run.Enter(run.District.Headquarters.Id).Ok, "Cannot skip straight to a boss.");
        Ok(run.Enter(run.Available[0]));
        AutoPlayer.WinBattle(run.Battle!);
        Check(run.Battle!.Phase == Phase.Victory, "Opening fight should be completable with normal commands.");
        int fought = run.Battle.OrganisationHp;
        Ok(run.FinishBattle());
        int funds = run.Funds;
        Check(funds == RunState.BaseFunds + 14 && run.Hp == Math.Min(run.MaxHp, fought + 3), "A skirmish pays 14 funds and recovers 3 HP.");
        Check(!run.FinishBattle().Ok && run.Funds == funds, "Cannot duplicate battle funds.");
        Check(run.Rewards.Count == 3 && run.Rewards.All(r => !r.Upgraded), "A skirmish offers three ordinary cards.");
        Check(!run.ClaimReward(3).Ok && !run.ClaimReward(-1).Ok && run.Screen == RunScreen.Reward, "Only offered cards can be claimed.");
        var chosen = run.Rewards[0].Card;
        int size = run.Deck.Count;
        Ok(run.ClaimReward(0));
        Check(run.Deck.Count == size + 1 && run.Deck[^1].Definition == chosen && run.Deck.Select(c => c.Id).Distinct().Count() == size + 1,
            "The claimed card joins the deck as one new instance.");
        Check(!run.ClaimReward(null).Ok, "Cannot claim a reward twice.");

        var zone = AtSite(4, SiteKind.RedZone, funds: 0);
        int belt = zone.Supplies.Count;
        QuickWin(zone);
        Check(zone.Funds == 28 && zone.Supplies.Count == belt + 1, "A red zone pays 28 funds and always yields a supply while a slot is free.");
        Check(zone.Rewards.Count == 3 && zone.Rewards.All(r => r.Upgraded), "Red zone rewards arrive already upgraded.");
        var veteran = zone.Rewards[1].Card;
        Ok(zone.ClaimReward(1));
        Check(zone.Deck[^1].Upgraded && zone.Deck[^1].Definition == veteran && zone.Deck.Count(c => c.Upgraded) == 1,
            "The veteran card is upgraded exactly once; the rest of the deck is untouched.");

        var boundary = new RunState(9);
        Ok(boundary.StartAct(1));
        var snapshot = boundary.SnapshotForSave();
        var one = RunState.Restore(snapshot with { Screen = RunScreen.City, CompletedActs = [1] });
        Check(!one.CentreUnlocked && !one.StartAct(RunState.FinaleAct).Ok, "One district does not reach two-thirds.");
        var three = RunState.Restore(snapshot with { Screen = RunScreen.City, CompletedActs = [1, 2, 3] });
        Check(!three.CentreUnlocked, "Three of five is below two-thirds.");
        Check(!three.StartAct(3).Ok && !three.StartAct(5).Ok, "Districts cannot be replayed or skipped.");
        var two = RunState.Restore(snapshot with { Screen = RunScreen.City, CompletedActs = [1, 2, 3, 4] });
        Check(two.CentreUnlocked, "Four districts must unlock the centre.");
        Ok(two.StartAct(RunState.FinaleAct));
        Check(two.District.Sites.Count == 1 && two.Available.SequenceEqual(["finale"]), "The finale is a one-site district.");
        Ok(two.Enter("finale"));
        Check(two.Battle!.Enemies[0].Definition.Id == Zones.Nemesis(FactionId.Resistance).Boss.Id, "Central finale must have its own boss encounter.");
        QuickWin(two);
        Ok(two.ClaimReward(null));
        Check(two.Screen == RunScreen.Complete && two.Available.Count == 0, "Beating the finale completes the run.");
    }

    public static void Saves()
    {
        string directory = Scratch("saves");
        try
        {
            var store = new RunSaveStore(directory);
            var run = AtSite(8, SiteKind.Exchange);
            var other = new RunState(8);
            store.Save(run);
            store.Save(other);
            Ok(run.Purchase(0));
            store.Save(run);
            Check(store.List().Count == 2, "Saving the same run must overwrite its slot, not create duplicates.");
            var loaded = store.Load(run.RunId);
            Check(loaded.RunId == run.RunId && loaded.Funds == 350 && loaded.Purchased.Count == 0,
                "Loading must restore the room entrance, including funds and stock.");
            Check(loaded.Shop.SequenceEqual(run.Shop), "Reload cannot reroll vendor stock.");
            Check(loaded.Deck.Count == run.Deck.Count - 1, "Mid-room purchases must be rolled back together with their costs.");
            store.Delete(run.RunId);
            Check(store.List().Count == 1 && store.Load(other.RunId).RunId == other.RunId, "Defeat deletion must affect only that run's slot.");

            var fight = new RunState(4);
            Ok(fight.StartAct(1));
            Ok(fight.Enter(fight.Available[0]));
            int[] initialHand = fight.Battle!.Hand.ToArray();
            End(fight.Battle);
            store.Save(fight);
            var restarted = store.Load(fight.RunId);
            Check(restarted.Battle!.Round == 1 && restarted.Hp == restarted.MaxHp &&
                restarted.Battle.Hand.SequenceEqual(initialHand), "Combat saves must restore the exact seeded opening, not current turn state.");
        }
        finally { Cleanup(directory); }
    }

    /// <summary>
    /// Full seeded campaigns for every faction with the fixed tactical policy: five seeds each by default, so every
    /// unlock tier is played once per faction. Odd seeds play the policy's strongest line; even seeds clear every
    /// district and take nearly every card offered. When rebalancing, set FUTUREDARK_CAMPAIGN_SEEDS to widen the sweep,
    /// FUTUREDARK_CAMPAIGN_TRACE=1 to print every decision and FUTUREDARK_CAMPAIGN_TALLY=1 to print what was played.
    /// </summary>
    public static void Campaign()
    {
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("FUTUREDARK_CAMPAIGN_SEEDS"), out int requested) ? Math.Max(3, requested) : 5;
        Action<string>? trace = Environment.GetEnvironmentVariable("FUTUREDARK_CAMPAIGN_TRACE") == "1" ? Console.WriteLine : null;
        bool tally = Environment.GetEnvironmentVariable("FUTUREDARK_CAMPAIGN_TALLY") == "1";
        int wins = 0;
        try
        {
            foreach (var faction in Content.Factions)
            {
                AutoPlayer.Tally = tally ? [] : null;
                int completed = 0, districts = 0;
                for (int seed = 1; seed <= seeds; seed++)
                {
                    var run = new RunState(seed, faction.Id, (seed - 1) % (Unlocks.MaxTier + 1));
                    var style = seed % 2 == 0 ? AutoPlayer.Style.Thorough : AutoPlayer.Style.Focused;
                    int transitions = AutoPlayer.PlayCampaign(run, style, trace);
                    Check(run.Screen is RunScreen.Complete or RunScreen.Defeat, "A campaign must end in victory or defeat.");
                    Check(run.Hp >= 0 && run.Hp <= run.MaxHp && run.Deck.Count >= RunState.MinDeck && run.Supplies.Count <= run.SupplySlots &&
                        run.Deck.All(c => c.Definition.Faction is null || c.Definition.Faction == faction.Id) &&
                        run.Doctrines.All(id => Content.Doctrine(id).Faction is null || Content.Doctrine(id).Faction == faction.Id),
                        "A finished run must still respect its limits and its faction's pools.");
                    Console.WriteLine($"  {faction.Id,-10} seed {seed} tier {run.UnlockTier} {(style == AutoPlayer.Style.Thorough ? "thorough" : "focused"),-8}: " +
                        $"{run.Screen,-8} act {run.Act}, districts {run.CompletedActs.Count}, " +
                        $"HP {run.Hp}/{run.MaxHp}, wins {run.Victories}, deck {run.Deck.Count}, funds {run.Funds}, steps {transitions}, " +
                        $"combos {run.TotalCombos}/{run.TotalEnemyCombos}, doctrines [{string.Join(", ", run.Doctrines)}]");
                    districts += run.CompletedActs.Count;
                    if (run.Screen != RunScreen.Complete) continue;
                    completed++;
                    Check(run.CompletedActs.Count >= 4 && run.Act == RunState.FinaleAct, "Completion requires at least four districts and the central boss.");
                }
                Console.WriteLine($"  {faction.Id,-10} completed {completed}/{seeds}, districts cleared {districts}");
                if (AutoPlayer.Tally is { } played)
                    Console.WriteLine("    played: " + string.Join(", ", played.OrderByDescending(p => p.Value).ThenBy(p => p.Key).Select(p => $"{p.Key} {p.Value}")));
                wins += completed;
            }
        }
        finally { AutoPlayer.Tally = null; }
        Check(wins > 0, "At least one seeded full campaign must be completable by the fixed tactical policy.");
    }
}
