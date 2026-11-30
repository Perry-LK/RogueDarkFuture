using FutureDark.Rules;
using static Kit;

/// <summary>The original single-encounter rules: damage, zones, phases, intel and combos.</summary>
internal static class CoreChecks
{
    private static EnemyDef Dummy(int power = 0, int hp = 100, AttackPattern pattern = AttackPattern.Cross)
        => new("test", "Test unit", hp, [new(power == 0 ? EnemyActionKind.Rest : EnemyActionKind.Attack, power, pattern, "Test routine")]);
    private static Combat Fight(Card[] cards, EnemyDef? enemy = null, Cell? enemyCell = null, int hp = 56, Board? board = null)
        => new(cards, hp, board ?? new Board(), [new Spawn(enemy ?? Dummy(), enemyCell ?? new Cell(2, 1))], 42);
    private static int Id(Combat battle, string definition) => InHand(battle, definition);
    private static void EndRound(Combat battle) => End(battle);

    public static void OrganisationDamage()
    {
        var battle = Fight(Deck("network"), Dummy(6), new Cell(6, 3), hp: 20, board: new Board(2));
        EndRound(battle);
        Equal(20, battle.OrganisationHp, "A distant attack cannot hit HQ.");
        Equal(0, battle.Troops.Count);
    }

    public static void IndependentBlock()
    {
        var battle = Fight(Deck("runner", "runner", "intercept"), Dummy(6), new Cell(3, 4), hp: 20);
        Play(battle, "runner", new Cell(2, 4));
        Play(battle, "runner", new Cell(4, 4));
        Play(battle, "intercept", new Cell(2, 4));
        Equal(4, battle.OrganisationBlock);
        EndRound(battle);
        Equal(18, battle.OrganisationHp, "Only organisation's block protects organisation.");
        Equal(9, battle.Troops[0].Hp);
        Equal(5, battle.Troops[1].Hp, "Second troop receives full six, not split damage.");
        Equal(0, battle.OrganisationBlock);
        Check(battle.Troops.All(t => t.Block == 0), "Temporary troop block must expire.");

        var separate = Fight(Deck("runner", "armour", "network"), Dummy(6), new Cell(3, 4));
        Play(separate, "runner", new Cell(2, 4));
        Play(separate, "armour", new Cell(2, 4));
        Play(separate, "network");
        EndRound(separate);
        Equal(56, separate.OrganisationHp);
        Equal(11, separate.Troops.Single().Hp);
        Equal(0, separate.Troops.Single().Block, "Leftover troop block expires after enemies.");
        Equal(0, separate.OrganisationBlock, "Leftover organisation block expires after enemies.");
    }

    public static void Routines()
    {
        var enemy = new EnemyDef("routine", "Routine", 100,
        [
            new(EnemyActionKind.Reinforce, 3, AttackPattern.Cross, "Brace"),
            new(EnemyActionKind.Attack, 4, AttackPattern.Cross, "Fire"),
            new(EnemyActionKind.Rest, 0, AttackPattern.Cross, "Rest")
        ]);
        var battle = Fight(Deck("network"), enemy, new Cell(3, 3));
        EndRound(battle);
        Equal(56, battle.OrganisationHp);
        Equal(3, battle.Enemies[0].Block);
        Equal(1, battle.Enemies[0].RoutineIndex);
        EndRound(battle);
        Equal(52, battle.OrganisationHp);
        Equal(3, battle.Enemies[0].Block);
        EndRound(battle);
        Equal(52, battle.OrganisationHp);
        Equal(0, battle.Enemies[0].RoutineIndex);
        EndRound(battle);
        Equal(6, battle.Enemies[0].Block, "Unconsumed enemy guard stacks.");

        var bracer = new EnemyDef("bracer", "Bracer", 100, [new(EnemyActionKind.Reinforce, 5, AttackPattern.Cross, "Brace")]);
        var stall = Fight(Deck("network"), bracer);
        for (int round = 0; round < 4; round++) EndRound(stall);
        Equal(Combat.EnemyGuardCap, stall.Enemies[0].Block, "Enemy guard stops at its cap so a bracing unit cannot stall a fight.");
        Equal(12, Combat.EnemyGuardCap, "Guard cap.");
    }

    public static void TroopLifecycle()
    {
        Card[] deck = [new Card(1, Content.Card("runner"), true)];
        var battle = Fight(deck, Dummy(20), new Cell(3, 4));
        Play(battle, "runner", new Cell(2, 4));
        Equal(13, battle.Troops[0].Hp);
        EndRound(battle);
        Equal(Zone.Unavailable, battle.Zones[1]);
        Equal(0, battle.Hand.Count);
        battle.DrawCards(20);
        Equal(0, battle.Hand.Count);
        battle.AssertConservation();
        var next = Fight(deck, hp: battle.OrganisationHp);
        Play(next, "runner", new Cell(2, 4));
        Equal(13, next.Troops[0].Hp);
        Equal(4, next.Troops[0].Damage, "Upgrade applied exactly once.");
        Equal(36, next.OrganisationHp);
    }

    public static void DrawLifecycle()
    {
        var deck = Enumerable.Range(1, 12).Select(id => new Card(id, Content.Card("network"))).ToArray();
        var battle = Fight(deck);
        Equal(5, battle.Hand.Count);
        battle.DrawCards(40);
        Equal(9, battle.Hand.Count);
        Equal(3, battle.DiscardPile.Count);
        battle.AssertConservation();
        var tiny = Fight(Deck("marksman"));
        Play(tiny, "marksman", new Cell(2, 4));
        tiny.DrawCards(100);
        Equal(0, tiny.Hand.Count);
        Equal(Zone.InPlay, tiny.Zones[1]);
        tiny.AssertConservation();
        var sameSeed = Fight(deck);
        var sameSeedAgain = Fight(deck);
        Check(sameSeed.Hand.SequenceEqual(sameSeedAgain.Hand), "Equal seeds must reproduce draws.");
    }

    public static void Discards()
    {
        for (int count = 0; count <= 3; count++)
        {
            var battle = Fight(Enumerable.Range(1, Math.Max(1, count)).Select(id => new Card(id, Content.Card("network"))).ToArray());
            if (count == 0) Play(battle, "network");

            Ok(battle.EndTurn());
            Equal(Math.Min(count, 2), battle.RequiredDiscards);
            int[] selection = battle.Hand.Take(battle.RequiredDiscards).ToArray();
            int[] retained = battle.Hand.Except(selection).ToArray();
            if (count >= 2)
            {
                Check(!battle.ConfirmDiscard([selection[0], selection[0]]).Ok, "Duplicate discard must reject.");
                Equal(count, battle.Hand.Count);
            }
            Ok(battle.ConfirmDiscard(selection));
            Check(retained.All(id => battle.Hand.Contains(id)), "Unselected cards must be retained.");
            battle.AssertConservation();
        }
    }

    public static void InvalidCommands()
    {
        var battle = Fight(Deck("marksman", "runner", "network"));
        int marksman = battle.Reserve.Single(c => c.Definition.Id == "marksman").Id;
        int order = battle.Hand.Single(i => i != marksman && battle.GetCard(i).Definition.Effect == EffectKind.Deploy);
        Check(!battle.Play(order, new Cell(2, 1), marksman).Ok, "Outside deployment must reject.");
        Equal(3, battle.Ap);
        Equal(Zone.Hand, battle.Zones[marksman]);
        Check(!battle.Play(order, new Cell(2, 4)).Ok, "An order needs an explicit reserve.");
        Ok(battle.Play(order, new Cell(2, 4), marksman));
        Check(!battle.Play(order, new Cell(3, 4), marksman).Ok, "Cannot deploy order twice.");
        Equal(1, battle.Ap);
        Ok(battle.Move(marksman, new Cell(2, 3)));
        Ok(battle.Play(Id(battle, "network")));
        Check(!battle.Move(marksman, new Cell(0, 0)).Ok, "Illegal move must reject.");
        Equal(new Cell(2, 3), battle.Troops[0].Cell);
        Equal(100, battle.Enemies[0].Hp, "Nothing fires during the command stage.");
        Ok(battle.EndTurn());
        Check(!battle.Move(marksman, new Cell(2, 2)).Ok && !battle.Play(battle.Hand[0]).Ok && !battle.EnemyTurn().Ok,
            "Orders close with the turn, and the enemy waits for the discard.");
        Ok(battle.ConfirmDiscard(battle.Hand.Take(battle.RequiredDiscards).ToArray()));
        Check(battle.Phase == Phase.Enemy && battle.Enemies[0].Hp == 96, "After the discard the Marksman makes its default attack.");
        Check(!battle.EndTurn().Ok && !battle.ConfirmDiscard([]).Ok, "The action phase resolves once.");
        Equal(96, battle.Enemies[0].Hp);
        Ok(battle.EnemyTurn());
        Check(battle.Phase == Phase.Command && battle.Round == 2 && !battle.EnemyTurn().Ok, "The enemy stage runs once and hands the turn back.");
        battle.AssertConservation();
    }

    public static void Movement()
    {
        var battle = Fight(Deck("breacher", "barricade"), board: new Board(1));
        Play(battle, "breacher", new Cell(2, 4));
        Play(battle, "barricade", new Cell(4, 3));

        var troop = battle.Troops[0];
        Check(!battle.LegalMoves(troop).Contains(new Cell(3, 2)), "Missing cell must reject.");
        Check(!battle.LegalMoves(troop).Contains(new Cell(1, 2)), "Terrain destination must reject.");
        Check(!battle.LegalMoves(troop).Contains(new Cell(4, 3)), "Denied destination must reject.");
        Check(battle.LegalMoves(troop).Contains(new Cell(0, 3)), "Knight must leap over intervening terrain.");
        Ok(battle.Move(troop.Card.Id, new Cell(0, 3)));
        Equal(0, troop.MovesLeft);
        Check(!battle.Move(troop.Card.Id, new Cell(2, 4)).Ok, "Move allowance must be enforced.");
    }

    public static void MultiTarget()
    {
        var battle = new Combat(Deck("marksman"), 56, new Board(),
            [new Spawn(Dummy(hp: 4), new Cell(2, 1)), new Spawn(Dummy(hp: 4), new Cell(2, 2))], 1);
        Play(battle, "marksman", new Cell(2, 4));
        EndRound(battle);
        Equal(Phase.Victory, battle.Phase);
        Equal(2, battle.Impacts.Count);
        var skipped = Fight(Deck("runner", "runner"), Dummy(hp: 3), new Cell(3, 4));
        Play(skipped, "runner", new Cell(2, 4));
        Play(skipped, "runner", new Cell(4, 4));
        EndRound(skipped);
        Equal(1, skipped.Impacts.Count, "Dead targets must be skipped in deployment order.");
    }

    public static void Intel()
    {
        var battle = Fight(Deck("runner", "recon"), Dummy(1));
        Play(battle, "runner", new Cell(2, 4));
        var enemy = battle.Enemies[0];
        var hidden = battle.GetIntent(enemy);
        Check(!hidden.Observed && hidden.Cells.Count == 0, "Hidden intent must not expose target cells.");
        Check(hidden.Power is null && hidden.MoveTo is null && hidden.Target is null, "Hidden intent must not expose power, movement or target.");
        Equal("SIGNAL OBSCURED", hidden.Detail);
        Play(battle, "recon");
        Check(battle.GetIntent(enemy).Observed, "Recon must reveal exact intent.");
        EndRound(battle);
        Check(!battle.GetIntent(enemy).Observed, "Expired recon must hide distant enemy again.");

        Ok(battle.Move(battle.Troops[0].Card.Id, new Cell(2, 3)));
        Check(battle.GetIntent(enemy).Observed, "Two-cell proximity must reveal.");
        EndRound(battle);

        Ok(battle.Move(battle.Troops[0].Card.Id, new Cell(2, 4)));
        Check(!battle.GetIntent(enemy).Observed, "Leaving proximity must hide again.");
    }

    public static void DangerBoundary()
    {
        var below = Fight(Deck("network"), Dummy(6), new Cell(3, 3), hp: 25);
        Check(!below.Danger, "6 must be below 25 percent of 25.");
        var boundary = Fight(Deck("network"), Dummy(6), new Cell(3, 3), hp: 24);
        Check(boundary.Danger, "6 must meet 25 percent of 24.");
        Play(boundary, "network");
        Check(boundary.Danger, "Raw threat must ignore block.");
    }

    public static void NoFalseCombos()
    {
        var ordinary = Fight(Deck("marksman"));
        Play(ordinary, "marksman", new Cell(2, 4));

        FireTeam(ordinary);
        Equal(4, ordinary.Impacts[0].Damage);
        Equal(0, ordinary.Impacts[0].Combos.Length);
        var blocked = Fight(Deck("marksman", "recon"));
        blocked.Enemies[0].Block = 100;
        Play(blocked, "marksman", new Cell(2, 4));
        Play(blocked, "recon");

        FireTeam(blocked);
        Equal(0, blocked.Impacts[0].Damage);
        Equal(0, blocked.ComboHits);
        Equal(0, blocked.Impacts[0].Combos.Length, "Fully guarded attacks must not ignite.");
    }

    public static void GhostSignal()
    {
        var battle = Fight(Deck("marksman", "recon"));
        Play(battle, "marksman", new Cell(2, 4));
        Play(battle, "recon");

        FireTeam(battle);
        Equal(7, battle.Impacts[0].Damage);
        Equal("GHOST SIGNAL", battle.Impacts[0].Combos.Single());
        Equal(1, battle.ComboHits);
    }

    public static void Momentum()
    {
        foreach (bool twice in new[] { false, true })
        {
            var battle = Fight(Deck("runner", "march"), enemyCell: new Cell(3, 2));
            Play(battle, "runner", new Cell(2, 4));
            Play(battle, "march", new Cell(2, 4));

            var troop = battle.Troops[0];
            if (twice)
            {
                Ok(battle.Move(troop.Card.Id, new Cell(2, 3)));
                Ok(battle.Move(troop.Card.Id, new Cell(3, 3)));
            }
            else
            {
                Ok(battle.Move(troop.Card.Id, new Cell(3, 4)));
            }
            var preview = battle.PreviewAttack(troop, battle.Enemies[0]);
            Equal(twice ? 6 : 3, preview.Damage);
            Equal(twice ? 1 : 0, preview.Combos.Length, "Hold must not count as moving.");
            FireTeam(battle);
            Equal(twice ? 1 : 0, battle.ComboHits);
        }
    }

    public static void KillCircuit()
    {
        var battle = Fight(Deck("runner", "strike", "exposed"), enemyCell: new Cell(2, 3));
        Play(battle, "runner", new Cell(2, 4));
        Play(battle, "strike");
        Play(battle, "exposed", new Cell(2, 3));

        FireTeam(battle);
        Equal(10, battle.Impacts[0].Damage);
        Equal("KILL CIRCUIT", battle.Impacts[0].Combos.Single());
    }

    public static void StackedCombos()
    {
        var battle = Fight(Deck("marksman", "recon", "strike", "exposed", "network"));
        Play(battle, "marksman", new Cell(2, 4));
        Play(battle, "recon");
        Play(battle, "strike");
        EndRound(battle);
        Equal(0, battle.StrikeBonus);
        Equal(0, battle.IntelRounds);
        Play(battle, "recon");
        Play(battle, "strike");
        Play(battle, "exposed", new Cell(2, 1));

        FireTeam(battle);
        Equal(14, battle.Impacts[0].Damage);
        Check(battle.Impacts[0].Combos.SequenceEqual(new[] { "GHOST SIGNAL", "KILL CIRCUIT" }), "Distinct synergies must stack.");
        Card[] upgraded = [new Card(1, Content.Card("recon"), true)];
        var longer = Fight(upgraded);
        Play(longer, "recon");
        EndRound(longer);
        Equal(1, longer.IntelRounds);
        EndRound(longer);
        Equal(0, longer.IntelRounds);
    }

    public static void TileExpiry()
    {
        var battle = Fight(Deck("barricade", "exposed"));
        Play(battle, "barricade", new Cell(3, 3));
        Play(battle, "exposed", new Cell(2, 1));
        EndRound(battle);
        Check(battle.IsDenied(new Cell(3, 3)), "Barricade must survive first enemy phase.");
        Equal(2, battle.Tiles.Count);
        EndRound(battle);
        Check(!battle.IsDenied(new Cell(3, 3)), "Barricade must expire after second phase.");
        Equal(0, battle.Tiles.Count);
    }

    public static void ImmediateDefeat()
    {
        var battle = new Combat(Deck("network"), 4, new Board(),
            [new Spawn(Dummy(6), new Cell(3, 3)), new Spawn(Content.Enforcer, new Cell(4, 1))], 4);
        EndRound(battle);
        Equal(Phase.Defeat, battle.Phase);
        Equal(0, battle.OrganisationHp);
        Equal(0, battle.Enemies[1].RoutineIndex);
        Equal(0, battle.Enemies[1].Block, "Later enemy reinforcement must not resolve after defeat.");
        Check(!battle.EndTurn().Ok, "Defeated battle must stay terminal.");
    }
}
