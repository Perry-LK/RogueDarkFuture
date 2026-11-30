using FutureDark.Rules;
using static Kit;

internal static class NewSystemsChecks
{
    public static void CommanderOrders()
    {
        var enemy = new Cell(3, 3);
        var b = Fight(Deck("runner", "march", "volley"), [new Spawn(Attacker(5), enemy)]);
        Equal(new Cell(3, 5), b.CommanderCell);
        Equal(5, b.RawThreat);
        Check(b.Enemies[0].Plan.target == b.CommanderCell && !b.CanEnter(b.CommanderCell), "HQ is the baseline objective and occupies its tile.");
        Play(b, "runner", new Cell(2, 4));
        Ok(b.MoveCommander(new Cell(4, 5)));
        Check(!b.MoveCommander(new Cell(5, 5)).Ok && b.RawThreat == 0, "One relocation takes HQ out of the committed attack.");
        var runner = b.Troops.Single();
        Play(b, "volley", runner.Cell);
        Ok(b.Move(runner.Card.Id, new Cell(3, 4)));
        Play(b, "march", runner.Cell);
        Check(runner is { ExtraAttacks: 1, MovesLeft: 1 } && b.Enemies[0].Hp == 100,
            "Cards, moves and deployments interleave in one stage; nothing fires until the action phase.");
        Ok(b.EndTurn());
        Ok(b.ConfirmDiscard([]));
        Check(b.Phase == Phase.Enemy && b.Enemies[0].Hp == 92 && runner.ExtraAttacks == 0 && b.Impacts.Select(i => i.Damage).SequenceEqual([3, 5]),
            "After the discard the piece makes its default attack, then the extra attack its card armed. HQ does not fire.");
        Ok(b.EnemyTurn());
        Check(b.OrganisationHp == 56 && runner.Hp == 6 && b.Enemies[0].Plan.target == runner.Cell,
            "The committed attack hits only the exposed recruit, whose firing pattern now threatens the attacker.");
        Check(b.CommanderMoveReady && runner.MovesLeft == 1 && b.Phase == Phase.Command, "Orders refresh on the next command turn.");
        Ok(b.Move(runner.Card.Id, new Cell(2, 4)));
        End(b);
        Equal(b.CommanderCell, b.Enemies[0].Plan.target, "Once the threat leaves, the enemy returns its attention to HQ.");
    }

    public static void ForwardDeploymentAndRelays()
    {
        var b = Fight([new(1, Content.Card("runner"), true), new(2, Content.Card("marksman")), new(3, Content.Card("fire-relay"))],
            [new Spawn(Attacker(6), new Cell(2, 1))]);
        var landing = new Cell(2, 3);
        Check(b.Reserve.Count == 2 && b.Troops.Count == 0 && b.Hand.All(id => b.GetCard(id).Definition.Piece is null),
            "Recruits are visible in reserve, not shuffled into the hand as named placement cards.");
        Check(!b.CardTargets(2).Contains(landing) && b.CardTargets(1).Contains(landing), "Only the forward order reaches the next row.");
        Check(!b.Play(2, landing, 2).Ok && b.Ap == 3 && b.Reserve.Count == 2, "Illegal landing spends neither the order nor the recruit.");
        Ok(b.Play(1, landing, 2));
        var marksman = b.Troops.Single();
        Check(marksman.Kind == PieceKind.Marksman && marksman.OrderId == 1 && marksman.Damage == 4 && b.Reserve.Single().Upgraded,
            "The elite order can bring a different recruit forward without transferring its refit.");
        Play(b, "fire-relay", new Cell(4, 3));
        Equal(5, b.PreviewAttack(marksman, b.Enemies[0]).Damage);
        End(b);
        Check(b.Tiles.Single().IsRelay && b.PreviewAttack(marksman, b.Enemies[0]).Damage == 5, "A sheltered relay remains active across rounds.");
        var exposed = Fight(Deck("shield-relay", "runner"), [new Spawn(Attacker(4), new Cell(3, 3))]);
        Play(exposed, "runner", new Cell(3, 4));
        Play(exposed, "shield-relay", new Cell(2, 3));
        Equal(3, exposed.RawThreat);
        End(exposed);
        Check(exposed.OrganisationHp == 53 && exposed.Troops[0].Hp == 8 && exposed.Tiles.Count == 0 && exposed.RawThreat == 4,
            "The first incoming volley is reduced for HQ and squad, then destroys the exposed relay.");
        var overrun = Fight(Deck("fire-relay"), [new Spawn(Attacker(4, movement: EnemyMove.Step), new Cell(3, 2))]);
        Play(overrun, "fire-relay", overrun.Enemies[0].Plan.destination);
        End(overrun);
        Check(overrun.Tiles.Count == 0, "Walking onto a field power disrupts it.");
        var shelled = Fight(Deck("shield-relay"), [new Spawn(Attacker(4), new Cell(3, 3))]);
        Play(shelled, "shield-relay", new Cell(2, 3));
        End(shelled);
        Check(shelled.Tiles.Count == 0 && shelled.OrganisationHp == 53, "Fire on the relay's tile disrupts it even when no troop shares the volley.");
        b.AssertConservation();
    }

    public static void Terrain()
    {
        foreach (var zone in Zones.All.Values)
        for (int seed = 0; seed < 24; seed++)
        {
            var board = Board.Generate(seed, zone, 4);
            string where = $"{zone.Name}, seed {seed}";
            Check(board.Zone == zone.Id && board.Connected(), $"Disconnected terrain: {where}.");
            Check(board.Width is >= 7 and <= 9 && board.Height is >= 6 and <= 8, "Boards must fit the agreed size range.");
            Check(board.Walls.Count > 0 && board.Cover.Count > 0 && board.Hazards.Count > 0, $"Layouts must contain real terrain systems: {where}.");
            Check(board.Deployment.All(board.Accessible), "Terrain must not block deployment.");
            Check(board.Elevation.Values.Contains(2) && board.Elevation.Values.Contains(1) && board.Ramps.Count > 0,
                $"Every zone needs a second level and stairs to reach it: {where}.");
            Check(Enumerable.Range(0, board.Height).All(y => board.Accessible(new Cell(board.Width / 2, y)) && !board.Hazards.ContainsKey(new Cell(board.Width / 2, y))),
                $"The street down the middle is never built on: {where}.");
            Check(board.Volatile.Count >= 1 && board.Volatile.All(v => board.Cover[v.Key] == 2 && v.Value >= 6),
                "Every layout carries fragile fuel cells.");
            Check(board.Features.Values.Count(f => f == FeatureKind.Uplink) == 1 && board.Features.Values.Contains(FeatureKind.Cache) &&
                board.Features.Keys.All(c => board.Accessible(c) && !board.Hazards.ContainsKey(c) && !board.Deployment.Contains(c)),
                "Every layout has one uplink and a cache on open ground outside the landing zone.");
            Check(board.Volatile.Keys.All(v => !Board.InBlast(v, new Cell(board.Width / 2, board.Height - 1))), "No fuel cell starts beside HQ.");
        }
        for (int act = 1; act <= RunState.MainActCount; act++)
        {
            Board first = Board.Generate(6, Zones.Variants(act)[0], 2), second = Board.Generate(6, Zones.Variants(act)[1], 2);
            Check(!first.Elevation.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X).SequenceEqual(second.Elevation.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X)),
                $"District {act}'s two zone types must not share a layout.");
            Check(Board.Generate(6, act, 2).Zone == Zones.Variants(act)[0].Id, "The act overload builds the district's first zone type.");
        }
        var terrain = new Board();
        terrain.Terrain.Clear();
        var upper = new Cell(2, 3);
        var lower = new Cell(2, 4);
        terrain.Elevation[upper] = 1;
        Check(!terrain.CanTraverse(lower, upper), "Normal pieces cannot climb a ledge.");
        Check(terrain.CanTraverse(lower, upper, true), "Leap pieces can jump one level.");
        terrain.AddRamp(lower, upper);
        Check(terrain.CanTraverse(lower, upper) && terrain.CanTraverse(upper, lower), "Ramps work in both directions.");
        terrain.Cover[new Cell(2, 2)] = 6;
        var enemy = new EnemyDef("dummy", "Dummy", 100, [new(EnemyActionKind.Rest, 0, AttackPattern.Column, "Wait")]);
        var battle = new Combat(Deck("pulse", "marksman"), 56, terrain, [new Spawn(enemy, new Cell(2, 1))], 1);
        Ok(battle.Play(2, lower, 2));
        Check(!battle.AttackCells(PieceKind.Marksman, lower).Contains(new Cell(2, 1)), "Cover must occlude troop fire.");
        Ok(battle.Play(1, new Cell(2, 2)));
        Check(!terrain.Cover.Any() && battle.AttackCells(PieceKind.Marksman, lower).Contains(new Cell(2, 1)), "Destroying cover opens the firing lane.");
        terrain.Walls.Add(new Cell(2, 2));
        Check(!battle.AttackCells(PieceKind.Marksman, lower).Contains(new Cell(2, 1)), "Solid walls still block fire.");
        Check(battle.IsObserved(battle.Enemies[0]) == false, "Terrain does not silently grant intel.");
        var closeBoard = new Board();
        closeBoard.Walls.Add(new Cell(2, 3));
        var close = new Combat(Deck("runner"), 56, closeBoard, [new Spawn(enemy, new Cell(2, 2))], 1);
        Ok(close.Play(1, lower, 1));
        Check(close.IsObserved(close.Enemies[0]), "A wall must not hide proximity intel.");
        var coverBoard = new Board();
        coverBoard.Cover[new Cell(2, 3)] = 3;
        var shot = new Combat(Deck("marksman"), 56, coverBoard, [new Spawn(enemy, new Cell(2, 1))], 1);
        Ok(shot.Play(1, new Cell(2, 5), 1));
        End(shot);
        Check(!coverBoard.Cover.Any() && shot.Enemies[0].Hp == 100, "A shot that breaks cover cannot also pass through it.");
        End(shot);
        Check(shot.Enemies[0].Hp == 96, "The next shot must use the newly opened lane.");

        var cliffBoard = new Board();
        cliffBoard.Elevation[new Cell(2, 3)] = 1;
        var cliff = new Combat(Deck("pull", "push", "push"), 56, cliffBoard, [new Spawn(enemy, new Cell(2, 2))], 1);
        Ok(cliff.Play(1, new Cell(2, 2)));
        Check(cliff.Enemies[0].Cell == new Cell(2, 2) && cliff.Enemies[0].Hp == 96, "Displacement cannot force an enemy up an unconnected ledge.");
        cliffBoard.AddRamp(new Cell(2, 2), new Cell(2, 3));
        cliff.Enemies[0].Cell = new Cell(2, 3);
        Ok(cliff.Play(2, new Cell(2, 3)));
        Check(cliff.Enemies[0].Cell == new Cell(2, 2) && cliff.Enemies[0].Hp == 92, "Displacement down a connecting ramp is not a fall.");
    }

    public static void Environment()
    {
        // Fuel cells: destroyed like cover, then hit everything within one cell and set off their neighbours.
        var yard = new Board();
        Cell first = new(2, 2), second = new(3, 3);
        foreach (var drum in new[] { first, second }) { yard.Cover[drum] = 2; yard.Volatile[drum] = 6; }
        yard.Cover[new Cell(4, 2)] = 9;
        var b = Fight(Deck("pulse", "runner"), [new Spawn(Rest(), new Cell(2, 1)), new Spawn(Rest(), new Cell(4, 3)), new Spawn(Rest(), new Cell(5, 1))], board: yard);
        Play(b, "runner", new Cell(4, 4));
        Check(b.CardTargets(InHand(b, "pulse")).Contains(first), "A fuel cell is targeted like any other cover.");
        Play(b, "pulse", first);
        Check(b.Enemies.Select(e => e.Hp).SequenceEqual([94, 94, 100]) && b.Troops[0].Hp == 5 && b.OrganisationHp == 56,
            "The blast and its chain hit friend and foe within one cell, and nothing beyond.");
        Check(yard.Volatile.Count == 0 && yard.Cover.Single() is { Value: 3 } && b.ComboHits == 2 &&
            b.Impacts.Count(i => i.Kind == ImpactKind.Blast) == 2 && b.Impacts.Count(i => i.Combos.Contains("BLAST RADIUS")) == 2,
            "Both cells are spent, ordinary cover in the blast is damaged, and each enemy hit is a combination.");

        // An enemy volley sets fuel cells off too, and can finish its own squad.
        var trap = new Board();
        trap.Cover[new Cell(3, 2)] = 2;
        trap.Volatile[new Cell(3, 2)] = 6;
        b = Fight(Deck("network"), [new Spawn(Attacker(4, hp: 5), new Cell(3, 1))], board: trap);
        End(b);
        Check(b.Phase == Phase.Victory && b.OrganisationHp == 56, "A squad that shoots the fuel cell beside it loses the fight on its own turn.");

        // Supply cache: +1 AP and a card for whoever enters first; a hostile only denies it.
        var depot = new Board();
        depot.Features[new Cell(2, 3)] = FeatureKind.Cache;
        depot.Features[new Cell(4, 1)] = FeatureKind.Cache;
        depot.Features[new Cell(4, 3)] = FeatureKind.Uplink;
        b = Fight(Deck("runner", "runner", "push", "network", "network"),
            [new Spawn(Rest(), new Cell(4, 2)), new Spawn(Rest(), new Cell(2, 0))], board: depot);
        Play(b, "network");
        Play(b, "runner", new Cell(2, 4));
        int hand = b.Hand.Count;
        Ok(b.Move(b.Troops[0].Card.Id, new Cell(2, 3)));
        Check(b.Ap == 2 && b.Hand.Count == hand + 1 && depot.Features.Count == 2 && b.Impacts.Single().Kind == ImpactKind.Pickup,
            "Entering a cache refunds 1 AP and draws a card, once.");
        Play(b, "push", new Cell(4, 2));
        Check(b.Enemies[0].Cell == new Cell(4, 1) && !depot.Features.ContainsKey(new Cell(4, 1)) && b.Ap == 1, "A hostile on a cache seizes it for nobody.");

        // Uplink: every plan is revealed while a friendly piece stands on it, and only then.
        Check(!b.UplinkHeld && !b.GetIntent(b.Enemies[1]).Observed, "An empty uplink reveals nothing.");
        Play(b, "runner", new Cell(4, 4));
        Ok(b.Move(b.Troops[1].Card.Id, new Cell(4, 3)));
        Check(b.UplinkHeld && b.GetIntent(b.Enemies[1]).Observed && depot.Features.ContainsKey(new Cell(4, 3)), "A held uplink reveals every plan and is not consumed.");
        End(b);
        Ok(b.Move(b.Troops[1].Card.Id, new Cell(4, 4)));
        Check(!b.UplinkHeld && !b.GetIntent(b.Enemies[1]).Observed, "Stepping off the uplink ends the feed.");

        // Ledges: a shove off high ground is a fall for 3 per level that ignores guard; a shove uphill is blocked.
        var ledge = new Board();
        ledge.Elevation[new Cell(2, 3)] = 2;
        ledge.Elevation[new Cell(2, 2)] = 1;
        b = Fight(Deck("push", "push", "push"), [new Spawn(Rest(), new Cell(2, 3))], board: ledge);
        b.Enemies[0].Block = 20;
        Play(b, "push", new Cell(2, 3));
        Check(b.Enemies[0] is { Hp: 97, Block: 16 } && b.Enemies[0].Cell == new Cell(2, 2) && b.Impacts[^1].Combos.SequenceEqual(new[] { "LONG DROP" }),
            "One level: guard absorbs the push, the 3-point fall goes straight to HP.");
        var pusher = Content.Pusher with { Movement = EnemyMove.Hold };
        var roof = new Board();
        roof.Elevation[new Cell(2, 4)] = 2;
        b = Fight(Deck("runner"), [new Spawn(pusher, new Cell(2, 3))], board: roof);
        Play(b, "runner", new Cell(2, 4));
        b.Enemies[0].Plan = new EnemyPlan(new Cell(2, 3), new Cell(2, 3), new Cell(2, 4), new Cell(2, 5));
        End(b);
        Check(b.Troops.Single() is { Hp: 1 } && b.Troops[0].Cell == new Cell(2, 5) && b.EnemyComboHits == 1,
            "A riot driver shoves a troop off a two-level perch: 4 for the push and 6 for the fall.");
    }

    public static void HeightDamage()
    {
        var board = new Board();
        board.Terrain.Clear();
        board.Elevation[new Cell(2, 1)] = 1;
        var shooter = new EnemyDef("height", "Height shooter", 100, [new(EnemyActionKind.Attack, 4, AttackPattern.Column, "Fire")]);
        var b = new Combat(Deck("runner"), 56, board, [new Spawn(shooter, new Cell(2, 1))], 1);
        Ok(b.Play(1, new Cell(2, 4), 1));
        End(b);
        Check(b.OrganisationHp == 56 && b.Troops.Single().Hp == 5, "Height adds two damage to the troop in the firing lane; HQ is clear.");
        var raised = new Board();
        raised.Elevation[new Cell(2, 4)] = 1;
        var a = new Combat(Deck("marksman"), 56, raised, [new Spawn(shooter, new Cell(2, 1))], 1);
        Ok(a.Play(1, new Cell(2, 4), 1));
        Check(a.PreviewAttack(a.Troops[0], a.Enemies[0]).Damage == 6, "Friendly ranged high ground must be previewed.");
        var melee = new Combat(Deck("breacher"), 56, raised, [new Spawn(shooter, new Cell(3, 3))], 1);
        Ok(melee.Play(1, new Cell(2, 4), 1));
        Check(melee.PreviewAttack(melee.Troops[0], melee.Enemies[0]).Damage == 4, "Diagonal melee must not gain the ranged height bonus.");
        var coverBoard = new Board();
        coverBoard.Cover[new Cell(2, 2)] = 2;
        var covered = new Combat(Deck("runner"), 56, coverBoard, [new Spawn(shooter, new Cell(2, 1))], 1);
        Ok(covered.Play(1, new Cell(2, 4), 1));
        End(covered);
        Check(covered.OrganisationHp == 56 && covered.Troops[0].Hp == 11 && !coverBoard.Cover.Any(),
            "Enemy fire must break cover without extending that shot.");
        var hazardBoard = new Board();
        hazardBoard.Hazards[new Cell(2, 4)] = 2;
        var hazard = new Combat(Deck("runner"), 56, hazardBoard,
            [new Spawn(shooter with { Routine = [new(EnemyActionKind.Rest, 0, AttackPattern.Column, "Wait")] }, new Cell(2, 1))], 1);
        Ok(hazard.Play(1, new Cell(2, 4), 1));
        End(hazard);
        Check(hazard.Troops[0].Hp == 7 && hazardBoard.Hazards.Count == 1, "Environmental hazards affect deployment, tick and remain after the phase.");
    }

    public static void ProgressAndSlots()
    {
        string folder = Scratch("progress");
        try
        {
            Check(Content.Factions.All(f => Content.StartingDeck(f.Id).Select(c => c.Definition.Piece)
                    .OfType<PieceKind>().Distinct().Count() >= 2),
                "Each starting reserve offers a choice between different roles.");
            foreach (var faction in Content.Factions)
            {
                var full = Unlocks.Cards(Unlocks.MaxTier, faction.Id);
                Check(Unlocks.Cards(0, faction.Id).Count < full.Count &&
                    full.Select(c => c.Id).ToHashSet().SetEquals(Content.Cards.Where(c => c.Faction is null || c.Faction == faction.Id).Select(c => c.Id)),
                    "The final unlock tier must contain a faction's complete card pool.");
            }
            Check(Unlocks.Tier(0) == 0 && Unlocks.Tier(59) == 0 && Unlocks.Tier(60) == 1 && Unlocks.Tier(100000) == Unlocks.MaxTier,
                "Unlock tiers switch exactly on their XP thresholds.");
            var store = new RunSaveStore(Path.Combine(folder, "runs"));
            var profileStore = new ProgressStore(Path.Combine(folder, "progress.json"));
            var runs = Enumerable.Range(1, 3).Select(seed => new RunState(seed)).ToArray();
            foreach (var run in runs) store.Save(run);
            Throws<InvalidOperationException>(() => store.Save(new RunState(4)), "The fourth slot must be rejected.");
            Check(store.List().Count == 3, "A rejected fourth run must not replace an existing one.");
            store.Save(runs[0]);
            Check(store.List()[0].RunId == runs[0].RunId, "Continue must select the latest played checkpoint.");
            var runWithHistory = RunState.Restore(new RunState(42).SnapshotForSave() with { Hp = 1, Victories = 10 });
            Throws<InvalidOperationException>(() => profileStore.Award(runWithHistory), "An unfinished run cannot earn XP.");
            Ok(runWithHistory.StartAct(1));
            Ok(runWithHistory.Enter(runWithHistory.Available[0]));
            while (runWithHistory.Battle!.Phase != Phase.Defeat) End(runWithHistory.Battle);
            var award = profileStore.Award(runWithHistory);
            Check(award.Earned == 80 && award.Profile.Tier == 1, "Defeat must unlock the earned pack.");
            Check(profileStore.Award(runWithHistory).Earned == 0 && profileStore.Load().Experience == 80,
                "Reloading/retrying a finished run cannot duplicate XP.");
            Check(store.Load(runs[0].RunId).UnlockTier == 0 && new RunState(99, unlockTier: award.Profile.Tier).UnlockTier == 1,
                "Existing runs keep their reward pool; only future runs gain the new tier.");
            store.Delete(runs[0].RunId);
            Check(store.List().Count == 2 && profileStore.Load().Experience == 80, "Deleting a run preserves other slots and unlocks.");
        }
        finally { Cleanup(folder); }
    }

    /// <summary>Story contacts are found by their slot on the board, wherever the generator placed them.</summary>
    private static RunState StoryAt(RunSnapshot snapshot, int act, int slot) => AtSite(snapshot, act, site => site.Slot == slot);

    public static void Narrative()
    {
        var courier = StoryAt(new RunState(7).SnapshotForSave(), 1, 1);
        Check(courier.Screen == RunScreen.Event && courier.EventId == "courier", "Slot 1 of the first district is the courier cell.");
        int funds = courier.Funds;
        Ok(courier.ResolveEvent("shelter"));
        Check(courier.Funds == funds - 15 && courier.StoryFlags.Contains("couriers"), "Sheltering costs 15 funds and is remembered.");
        var relay = StoryAt(courier.SnapshotForSave(), 2, 1);
        Check(relay.EventId == "relay" && relay.EventChoices.Single(c => c.Id == "relay").Cost == 0,
            "Sheltered couriers must fund the next district's relay.");
        Check(StoryAt(new RunState(7).SnapshotForSave(), 2, 1).EventChoices.Single(c => c.Id == "relay").Cost == 25,
            "Without the couriers the relay needs funding.");
        Ok(relay.ResolveEvent("relay"));
        var aftermath = StoryAt(relay.SnapshotForSave(), 3, 1);
        Check(aftermath.EventId == "aftermath" && aftermath.EventChoices.Single(c => c.Id == "sabotage").Cost == 0,
            "A restored relay must unlock the later consequence.");
        Ok(aftermath.ResolveEvent("sabotage"));
        Check(aftermath.StoryFlags.Contains("sabotage"), "Sabotage must persist beyond the event.");
        var saved = aftermath.SnapshotForSave();
        var weakened = AtSite(saved, 3, site => site.IsBoss);
        var ordinary = AtSite(saved with { StoryFlags = [] }, 3, site => site.IsBoss);
        Check(ordinary.Battle!.Enemies[0].Hp - weakened.Battle!.Enemies[0].Hp == 10, "The story decision must affect the later boss.");
        Check(ordinary.Battle.Enemies.Skip(1).Select(e => e.Hp).SequenceEqual(weakened.Battle.Enemies.Skip(1).Select(e => e.Hp)),
            "Sabotage weakens only the district boss.");

        var broker = StoryAt(new RunState(7).SnapshotForSave(), 1, 2);
        Check(broker.EventId == "broker", "Slot 2 of the first district is the broker.");
        Ok(broker.ResolveEvent("invest"));
        var invested = broker.SnapshotForSave();
        var cheap = AtSite(invested, 2, site => site.Kind == SiteKind.Exchange);
        var full = AtSite(invested with { StoryFlags = [] }, 2, site => site.Kind == SiteKind.Exchange);
        Check(full.Shop.Zip(cheap.Shop).All(pair => pair.First.Price - pair.Second.Price == (pair.First.Kind == "card" ? 8 : 0)),
            "The funded supply route makes vendor cards, and only cards, 8 cheaper.");
        var dividend = StoryAt(invested, 3, 2);
        Check(dividend.EventId == "dividend" && StoryAt(new RunState(7).SnapshotForSave(), 3, 2).EventId != "dividend",
            "Only an investor meets the broker again.");
        funds = dividend.Funds;
        Ok(dividend.ResolveEvent("dividend"));
        Check(dividend.Funds == funds + 60 && StoryAt(dividend.SnapshotForSave(), 4, 2).EventId != "dividend",
            "The dividend pays 60 funds exactly once per run.");

        var thief = StoryAt(new RunState(7).SnapshotForSave(), 1, 2);
        Ok(thief.ResolveEvent("steal"));
        var hunted = AtSite(thief.SnapshotForSave(), 2, site => site.Kind == SiteKind.RedZone);
        var calm = AtSite(thief.SnapshotForSave() with { StoryFlags = [] }, 2, site => site.Kind == SiteKind.RedZone);
        Check(hunted.Battle!.Enemies.Zip(calm.Battle!.Enemies).All(pair => pair.First.Hp - pair.Second.Hp == 3),
            "A stolen ledger sends pursuers: red-zone enemies gain 3 HP.");
    }
}
