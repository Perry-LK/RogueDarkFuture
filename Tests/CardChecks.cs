using FutureDark.Rules;
using static Kit;

/// <summary>The pieces, cards, enemy and supplies added with the faction rewrite.</summary>
internal static class CardChecks
{
    private static (int Damage, string[] Combos) Preview(Combat battle, int troop = 0, int enemy = 0)
        => battle.PreviewAttack(battle.Troops[troop], battle.Enemies[enemy]);

    public static void Pieces()
    {
        Check(Content.Pieces[PieceKind.Trooper] is { Hp: 13, Damage: 3, Move: MoveRule.Step, Attack: AttackPattern.Forward, Range: 2, Ranged: true, Leap: false, Moves: 1, Aura: Aura.None, HitCorrosion: 0 },
            "Trooper definition.");
        Check(Content.Pieces[PieceKind.Drone] is { Hp: 6, Damage: 2, Move: MoveRule.King, Attack: AttackPattern.Cross, Range: 1, Ranged: false, Leap: true, Moves: 1, Aura: Aura.None, HitCorrosion: 1 },
            "Strike Drone definition.");
        Check(Content.Pieces[PieceKind.Operator] is { Hp: 9, Damage: 2, Move: MoveRule.Step, Attack: AttackPattern.Cross, Range: 2, Ranged: true, Leap: false, Moves: 1, Aura: Aura.Corrode },
            "Operator definition.");
        Check(Content.Pieces[PieceKind.Bruiser] is { Hp: 15, Damage: 5, Move: MoveRule.Step, Attack: AttackPattern.Cross, Range: 1, Ranged: false, Leap: false, Moves: 1, Aura: Aura.None },
            "Bruiser definition.");
        Check(Content.Pieces[PieceKind.Fixer] is { Hp: 9, Damage: 2, Move: MoveRule.King, Attack: AttackPattern.Cross, Range: 1, Moves: 1, Aura: Aura.Supply },
            "Fixer definition.");
        var from = new Cell(3, 3);
        Check(Patterns.Moves(MoveRule.King, from, new Cell(4, 4)) && !Patterns.Moves(MoveRule.Step, from, new Cell(4, 4)) &&
            Patterns.Moves(MoveRule.Knight, from, new Cell(4, 5)) && !Patterns.Moves(MoveRule.Diagonal, from, new Cell(3, 4)) &&
            !Patterns.Moves(MoveRule.King, from, from), "Move rules.");
        Check(Patterns.Covers(AttackPattern.Forward, 2, from, new Cell(3, 1)) && !Patterns.Covers(AttackPattern.Forward, 2, from, new Cell(3, 0)) &&
            !Patterns.Covers(AttackPattern.Forward, 2, from, new Cell(3, 4)) && !Patterns.Covers(AttackPattern.Forward, 2, from, new Cell(4, 2)) &&
            Patterns.Covers(AttackPattern.Cross, 2, from, new Cell(5, 3)) && !Patterns.Covers(AttackPattern.Cross, 2, from, new Cell(4, 4)) &&
            Patterns.Covers(AttackPattern.Adjacent, 1, from, new Cell(4, 4)), "Attack patterns.");

        // Trooper: fires two cells forward, never sideways or behind.
        var b = Fight(Deck("trooper"), [new Spawn(Rest(), new Cell(2, 2)), new Spawn(Rest(), new Cell(2, 1)), new Spawn(Rest(), new Cell(2, 5)), new Spawn(Rest(), new Cell(3, 4))]);
        Play(b, "trooper", new Cell(2, 4));
        var trooper = b.Troops[0];
        Check(trooper.Piece == Content.Pieces[PieceKind.Trooper] && trooper.MaxHp == 13 && trooper.Damage == 3 && trooper.MovesLeft == 1, "A deployed Trooper carries its piece definition.");
        Check(b.AttackCells(PieceKind.Trooper, trooper.Cell).SetEquals([new Cell(2, 3), new Cell(2, 2)]), "A Trooper covers exactly two cells forward.");
        End(b);
        Check(b.Enemies.Select(e => e.Hp).SequenceEqual([97, 100, 100, 100]), "Only the enemy within two cells forward is hit.");

        // Strike Drone: one king move over ledges, and its hits corrode.
        var ledge = new Board();
        ledge.Elevation[new Cell(3, 3)] = 1;
        b = Fight(Deck("drone", "runner"), [new Spawn(Rest(), new Cell(4, 3))], board: ledge);
        Play(b, "drone", new Cell(2, 4));
        Play(b, "runner", new Cell(3, 4));
        var drone = b.Troops[0];
        Check(drone.MaxHp == 6 && drone.Damage == 2 && drone.MovesLeft == 1, "A Strike Drone is 6 HP / 2 ATK with one move.");

        Check(!b.LegalMoves(b.Troops[1]).Contains(new Cell(3, 3)) && b.LegalMoves(drone).Contains(new Cell(3, 3)), "Only the drone ignores the ledge.");
        Ok(b.Move(drone.Card.Id, new Cell(3, 3)));
        Check(drone.MovesLeft == 0 && !b.Move(drone.Card.Id, new Cell(2, 4)).Ok, "A drone cannot move twice without a card.");
        FireTeam(b);
        Check(b.Enemies[0].Hp == 98 && b.Enemies[0].Corrosion == 1, "A drone hit deals 2 and applies 1 corrosion.");
        End(b);
        Check(b.Enemies[0].Hp == 97 && b.Enemies[0].Corrosion == 0 && drone.MovesLeft == 1, "The corrosion ticks once; the drone's move refreshes.");
        var kill = Fight(Deck("drone"), [new Spawn(Rest(2), new Cell(2, 3)), new Spawn(Rest(), new Cell(5, 0))]);
        Play(kill, "drone", new Cell(2, 4));
        End(kill);
        Check(kill.Enemies.Count == 1 && kill.Enemies[0].Corrosion == 0, "A killing hit leaves no corrosion behind.");

        // Operator: its default action corrodes enemies within 2 cells, then it attacks.
        b = Fight(Deck("operator"), [new Spawn(Rest(), new Cell(2, 2)), new Spawn(Rest(), new Cell(5, 0))]);
        Play(b, "operator", new Cell(2, 4));
        Check(b.Ap == 1 && b.Enemies.All(e => e.Corrosion == 0), "Disrupt does nothing on deployment.");
        FireTeam(b);
        Check(b.Enemies[0].Hp == 98 && b.Enemies[0].Corrosion == 1 && b.Enemies[1].Corrosion == 0 &&
            b.Impacts.Select(i => i.Kind).SequenceEqual([ImpactKind.Corrode, ImpactKind.Hit]), "In the action phase it corrodes enemies within 2 cells, then fires.");
        End(b);
        Check(b.Enemies[0].Hp == 97 && b.Enemies[0].Corrosion == 0, "The stack ticks in the enemy stage that follows.");
        End(b);
        Check(b.Enemies[0].Hp == 94 && b.Enemies[1].Hp == 100, "Each round: a fresh stack, a 2-damage shot and 1 corrosion damage.");

        // Sentinel and Field Medic: their default actions shield and treat adjacent troops before attacking.
        b = Fight(Deck("sentinel", "medic", "runner"), [new Spawn(Attacker(3), new Cell(3, 3))], stats: Sheet(new StatMod(Stat.FirstRoundAp, 1)));
        Play(b, "runner", new Cell(3, 4));
        Play(b, "sentinel", new Cell(2, 4));
        Play(b, "medic", new Cell(4, 4));
        b.Troops[0].Hp = 5;
        FireTeam(b);
        Check(b.Troops[0] is { Hp: 6, Block: 2 } && b.Troops[1].Block == 0 && b.Troops[2].Block == 0, "The Runner between them is shielded for 2 and treated for 1.");
        End(b);
        Check(b.Troops[0] is { Hp: 5, Block: 0 }, "The block soaks 2 of the 3-damage volley and then expires.");

        // Fixer: +1 supply use each round while deployed.
        b = Fight(Deck("fixer", "network", "network", "network", "network"), supplies: ["shield", "shield", "shield"]);
        Play(b, "fixer", new Cell(2, 4));
        Equal(1, b.SupplyUses, "The Fixer's aura starts next round.");
        End(b);
        Equal(2, b.SupplyUses, "A deployed Fixer adds a supply use.");
        Ok(b.UseSupply(0));
        Ok(b.UseSupply(0));
        Check(!b.UseSupply(0).Ok && b.OrganisationBlock == 20, "Exactly one extra use.");
        b.Troops[0].Hp = 1;
        b.Board.Hazards[b.Troops[0].Cell] = 5;
        End(b);
        Check(b.Troops.Count == 0 && b.SupplyUses == 1, "The extra use ends with the Fixer.");

        // Bruiser: 15 HP / 5 ATK, adjacent orthogonal cells, 2 AP.
        b = Fight([new Card(1, Content.Card("bruiser")), new Card(2, Content.Card("bruiser"), true)],
            [new Spawn(Rest(), new Cell(2, 3)), new Spawn(Rest(), new Cell(3, 3))], stats: Sheet(new StatMod(Stat.FirstRoundAp, 1)));
        Ok(b.Play(1, new Cell(2, 4), 1));
        Ok(b.Play(2, new Cell(4, 4), 2));
        Check(b.Ap == 0 && b.Troops[0] is { MaxHp: 15, Damage: 5 } && b.Troops[1] is { MaxHp: 17, Damage: 6 }, "Bruisers cost 2 AP; an upgrade adds 2 HP and 1 ATK.");
        End(b);
        Check(b.Enemies[0].Hp == 95 && b.Enemies[1].Hp == 100, "A Bruiser reaches adjacent orthogonal cells only.");

        foreach (var (id, parts) in new (string, string[])[]
        {
            ("trooper", ["Deploy 13 HP / 3 ATK", "1 orthogonal cell", "2 cells forward"]),
            ("drone", ["Deploy 6 HP / 2 ATK", "1 cell in any direction, ignoring ledges", "Hits apply 1 corrosion."]),
            ("operator", ["Deploy 9 HP / 2 ATK", "2 cells in each orthogonal direction", "Default action DISRUPT: enemies within 2 cells gain 1 corrosion, then attacks."]),
            ("bruiser", ["Deploy 15 HP / 5 ATK", "Adjacent orthogonal cells"]),
            ("fixer", ["Deploy 9 HP / 2 ATK", "+1 supply use each round while deployed."])
        })
        {
            string rules = Content.RulesText(new Card(1, Content.Card(id)));
            Check(parts.All(part => rules.Contains(part)), $"{id} rules text must be generated from its piece definition.");
        }
    }

    public static void Cards()
    {
        // Suppressing Fire: 3 damage; the target's attacks deal 3 less for exactly one enemy phase, forecast included.
        var b = Fight([new Card(1, Content.Card("suppress")), new Card(2, Content.Card("recon"), true)], [new Spawn(Attacker(6), new Cell(3, 3))]);
        var enemy = b.Enemies[0];
        Play(b, "recon");
        Equal(6, b.GetIntent(enemy).Power ?? -1, "Forecast before suppression.");
        Play(b, "suppress", enemy.Cell);
        Check(enemy.Hp == 97 && b.GetIntent(enemy).Power == 3 && b.RawThreat == 3 && b.GetIntent(enemy).Detail.Contains("commander in firing lane"),
            "Suppression deals 3 and lowers the forecast by 3.");
        End(b);
        Check(b.OrganisationHp == 53 && enemy.Suppressed == 0, "The suppressed attack deals 6 - 3.");
        Equal(6, b.GetIntent(enemy).Power ?? -1, "The forecast recovers next round.");
        End(b);
        Equal(47, b.OrganisationHp, "Suppression lasts exactly one enemy phase.");
        b = Fight(Deck("suppress"), [new Spawn(Attacker(2), new Cell(3, 3))]);
        Play(b, "suppress", b.Enemies[0].Cell);
        End(b);
        Equal(56, b.OrganisationHp, "A suppressed attack cannot go below zero.");

        // Second Wave: the last defeated troop card returns to hand; card zones stay conserved.
        b = Fight(Deck("runner", "runner", "recall", "recall"), [new Spawn(Attacker(20), new Cell(3, 4))]);
        Check(!b.Play(InHand(b, "recall")).Ok && b.Ap == 3 && b.Hand.Count == 4, "With no defeated troop the card is refused and nothing is spent.");
        Play(b, "runner", new Cell(2, 4));
        Play(b, "runner", new Cell(4, 4));
        int first = b.Troops[0].Card.Id, last = b.Troops[1].Card.Id;
        End(b);
        Check(b.Troops.Count == 0 && b.Zones[first] == Zone.Unavailable && b.Zones[last] == Zone.Unavailable && b.OrganisationHp == 36, "Both Runners fall.");
        Play(b, "recall");
        Check(b.Hand.Contains(last) && b.Zones[last] == Zone.Hand && b.Zones[first] == Zone.Unavailable && b.OrganisationBlock == 4,
            "Second Wave returns the last defeated troop and gives 4 block.");
        b.AssertConservation();
        Play(b, "recall");
        Check(b.Hand.Contains(first) && b.Zones[first] == Zone.Hand && b.OrganisationBlock == 8 && b.Zones.Values.Count(z => z == Zone.Exhausted) == 2,
            "A second copy returns the troop before it; both copies exhaust.");
        b.AssertConservation();
        Ok(b.Play(last, new Cell(2, 4), last));
        Check(b.Troops.Single().Hp == 11 && b.Ap == 0, "The returned troop redeploys at full strength for its normal cost.");
        b.AssertConservation();

        // Kettle: 2 damage within 1 cell and the victims do not make their committed move.
        var walker = Attacker(4, movement: EnemyMove.Step);
        b = Fight(Deck("kettle", "recon"), [new Spawn(walker, new Cell(3, 1)), new Spawn(Rest(), new Cell(4, 1)), new Spawn(Rest(), new Cell(5, 1))]);
        var mover = b.Enemies[0];
        var plan = mover.Plan;
        Check(plan.destination != mover.Cell, "The walker must have committed to a move.");
        Play(b, "recon");
        Play(b, "kettle", mover.Cell);
        Check(b.Enemies.Select(e => e.Hp).SequenceEqual([98, 98, 100]) && b.Enemies.Select(e => e.Rooted).SequenceEqual([1, 1, 0]),
            "Kettle hits and roots enemies within 1 cell only.");
        Check(b.GetIntent(mover).Detail.EndsWith("move blocked") && b.GetIntent(mover).Power == 4, "The forecast shows the blocked move, not a blocked attack.");
        End(b);
        Check(mover.Cell == plan.spawnCell && b.OrganisationHp == 56 && mover.Rooted == 0, "A kettled enemy stays put and cannot reach HQ.");
        var next = mover.Plan.destination;
        End(b);
        Check(mover.Cell == next && next != plan.spawnCell, "The root lasts one enemy phase.");

        // Overclock: +4 attack this round for 2 HP, and it can never defeat the troop.
        b = Fight(Deck("runner", "overclock", "overclock"), [new Spawn(Rest(), new Cell(2, 3))]);
        Play(b, "runner", new Cell(2, 4));
        Play(b, "overclock", new Cell(2, 4));
        Check(b.Troops[0].Hp == 9 && b.Ap == 2 && Preview(b).Damage == 7 && Preview(b).Combos.SequenceEqual(new[] { "OVERCLOCK" }), "Overclock: +4 attack, -2 HP, free.");
        b.Troops[0].Hp = 2;
        Play(b, "overclock", new Cell(2, 4));
        Check(b.Troops.Count == 1 && b.Troops[0].Hp == 1 && Preview(b).Damage == 11, "Overclock leaves a troop on 1 HP rather than defeating it.");
        End(b);
        Check(b.Enemies[0].Hp == 89 && b.Troops[0].Hp == 1 && Preview(b).Damage == 3, "The bonus lands once and is gone next round.");

        // Contagion: copies the target's corrosion to other enemies within 2 cells.
        b = Fight(Deck("corrode", "spread"), [new Spawn(Rest(), new Cell(2, 1)), new Spawn(Rest(), new Cell(4, 1)), new Spawn(Rest(), new Cell(5, 1))]);
        Play(b, "corrode", new Cell(2, 1));
        Play(b, "spread", new Cell(2, 1));
        Check(b.Enemies.Select(e => e.Corrosion).SequenceEqual([3, 3, 0]), "Contagion copies 3 stacks two cells away, not three, and keeps the source.");
        b = Fight([new Card(1, Content.Card("corrode")), new Card(2, Content.Card("spread"), true)],
            [new Spawn(Rest(), new Cell(2, 1)), new Spawn(Rest(), new Cell(4, 1)), new Spawn(Rest(), new Cell(5, 1))]);
        Ok(b.Play(1, new Cell(2, 1)));
        Ok(b.Play(2, new Cell(2, 1)));
        Check(b.Enemies.Select(e => e.Corrosion).SequenceEqual([3, 3, 3]), "Upgraded Contagion reaches three cells.");

        // Blackout: every enemy is jammed for one phase and gains 1 corrosion.
        b = Fight(Deck("blackout", "network", "network"), [new Spawn(Attacker(6), new Cell(3, 3)), new Spawn(Attacker(5), new Cell(4, 5))]);
        Play(b, "blackout");
        Check(b.Ap == 0 && b.Enemies.All(e => e.Jammed == 1 && e.Corrosion == 1) && b.RawThreat == 0 && b.Zones.Values.Count(z => z == Zone.Exhausted) == 1,
            "Blackout costs 3 AP, jams and corrodes every enemy, and exhausts.");
        End(b);
        Check(b.OrganisationHp == 56 && b.Enemies.All(e => e.Hp == 99 && e.Jammed == 0), "One silent enemy phase.");
        End(b);
        Equal(45, b.OrganisationHp, "Both enemies attack again the next phase.");

        // Shakedown: 5 damage, 8 funds only for a kill. Guard and marks count exactly as they do for the hit.
        b = Fight(Copies("shakedown", 3), [new Spawn(Rest(), new Cell(2, 1)), new Spawn(Rest(5), new Cell(4, 1)), new Spawn(Rest(8), new Cell(3, 3))]);
        b.Enemies[1].Block = 1;
        b.Enemies[2].Mark = 1;
        var guarded = b.Enemies[1];
        Ok(b.Play(b.Hand[0], new Cell(2, 1)));
        Check(b.Enemies[0].Hp == 95 && b.Bounty == 0 && b.Impacts.Single().Combos.Length == 0, "A non-lethal Shakedown pays nothing.");
        Ok(b.Play(b.Hand[0], guarded.Cell));
        Check(guarded.Hp == 1 && b.Bounty == 0, "Guard that saves the target also denies the payout.");
        Ok(b.Play(b.Hand[0], new Cell(3, 3)));
        Check(b.Enemies.Count == 2 && b.Bounty == 5 && b.Impacts.Single().Combos.Contains("PAYDAY"), "A mark that makes the hit lethal earns the 5 funds.");

        // Open Contract: 1 mark, and 7 funds whenever that enemy is defeated in this fight.
        b = Fight(Deck("contract", "pulse", "contract"), [new Spawn(Rest(9), new Cell(2, 1)), new Spawn(Rest(), new Cell(4, 1))]);
        Play(b, "contract", new Cell(2, 1));
        Check(b.Enemies[0].Mark == 1 && b.Enemies[0].Bounty == 7 && b.Bounty == 0, "A contract is not paid until the body drops.");
        Play(b, "pulse", new Cell(2, 1));
        Check(b.Enemies.Count == 1 && b.Bounty == 7, "The marked Signal Spike deals 9 and the contract pays 7.");
        Play(b, "contract", new Cell(4, 1));
        Check(b.Bounty == 7 && b.Enemies[0].Bounty == 7, "An open contract on a living enemy pays nothing.");
        b = Fight(Deck("contract", "corrode"), [new Spawn(Rest(3), new Cell(2, 1)), new Spawn(Rest(), new Cell(5, 0))]);
        Play(b, "contract", new Cell(2, 1));
        Play(b, "corrode", new Cell(2, 1));
        End(b);
        Check(b.Enemies.Count == 1 && b.Bounty == 7, "A contract pays however the enemy is defeated, corrosion included.");

        // Smuggled Crate: a supply only while a belt slot is free.
        b = Fight(Deck("smuggle", "smuggle"), supplies: ["shield", "shield"]);
        Play(b, "smuggle");
        Check(b.Supplies.Count == 3 && Content.HasSupply(b.Supplies[2]) && b.OrganisationBlock == 3, "A free slot receives a real supply.");
        Play(b, "smuggle");
        Check(b.Supplies.Count == 3 && b.OrganisationBlock == 6 && b.Zones.Values.All(z => z == Zone.Exhausted), "A full belt receives nothing; the block still applies.");
        b = Fight(Deck("smuggle"), supplies: ["shield", "shield", "shield"], stats: Passive(FactionId.Syndicate));
        Play(b, "smuggle");
        Equal(4, b.Supplies.Count, "The Broker's fourth slot can be filled mid-fight.");

        // Hush Money: 5 block and a card.
        b = Fight(Copies("hush", 8));
        Play(b, "hush");
        Check(b.OrganisationBlock == 5 && b.Hand.Count == 5 && b.DrawPile.Count == 2 && b.DiscardPile.Count == 1 && b.Ap == 2, "Hush Money replaces itself.");
        b = Fight([new Card(1, Content.Card("hush"), true)]);
        Play(b, "hush");
        Equal(8, b.OrganisationBlock, "Upgraded Hush Money gives 8 block.");

        // Liquidate Assets: destroy the first belt slot for 2 AP and 2 cards.
        b = Fight(Copies("liquidate", 8), supplies: ["charge", "shield"]);
        Play(b, "liquidate");
        Check(b.Supplies.SequenceEqual(["shield"]) && b.Ap == 5 && b.Hand.Count == 6 && b.SupplyUses == 1, "The first slot is destroyed, not used.");
        Play(b, "liquidate");
        Check(b.Supplies.Count == 0 && b.Ap == 7 && b.Hand.Count == 6 && b.DrawPile.Count == 0, "Draws stop when the deck runs dry.");
        Check(!b.Play(b.Hand[0]).Ok && b.Ap == 7 && b.Hand.Count == 6, "With an empty belt the card is refused.");
        b.AssertConservation();

        // Hit and Run: one extra move now, and an extra attack at +2 in the action phase on top of the default one.
        b = Fight(Deck("runner", "hitrun"), [new Spawn(Rest(), new Cell(2, 3))]);
        Play(b, "runner", new Cell(2, 4));
        Play(b, "hitrun", new Cell(2, 4));
        Check(b.Enemies[0].Hp == 100 && b.Troops[0] is { MovesLeft: 2, ExtraAttacks: 1, Marched: false }, "Hit and Run arms an extra attack and grants a move.");

        Ok(b.Move(1, new Cell(3, 4)));
        Ok(b.Move(1, new Cell(3, 3)));
        Check(!b.Move(1, new Cell(3, 2)).Ok && Preview(b).Damage == 3, "Exactly one extra move, and no Momentum without a march.");
        FireTeam(b);
        Equal(92, b.Enemies[0].Hp, "The default attack lands for 3, the armed one for 3 + 2.");

        // Decisive Push: every troop makes an extra attack at +1 in the action phase.
        b = Fight(Deck("trooper", "trooper", "barrage"), [new Spawn(Rest(), new Cell(2, 2)), new Spawn(Rest(), new Cell(4, 3))],
            stats: Sheet(new StatMod(Stat.FirstRoundAp, 1)));
        Play(b, "trooper", new Cell(2, 4));
        Play(b, "trooper", new Cell(4, 4));
        Play(b, "barrage");
        Check(b.Ap == 0 && b.Enemies.All(e => e.Hp == 100) && b.Troops.All(t => t.ExtraAttacks == 1), "Decisive Push arms both Troopers; nothing fires yet.");
        FireTeam(b);
        Check(b.Enemies.All(e => e.Hp == 93) && b.Impacts.Select(i => i.Damage).SequenceEqual([3, 4, 3, 4]) && b.Troops.All(t => t.ExtraAttacks == 0),
            "Each Trooper makes its default attack, then the armed one for 3 + 1.");
    }

    public static void Bounty()
    {
        var run = new RunState(6, FactionId.Syndicate);
        Ok(run.StartAct(1));
        Ok(run.Enter(run.Available[0]));
        var battle = run.Battle!;
        foreach (var enemy in battle.Enemies) { enemy.Hp = 1; enemy.Block = 0; }
        for (int round = 0; round < 6 && battle.Hand.All(id => battle.GetCard(id).Definition.Id != "shakedown"); round++) End(battle);
        int funds = run.Funds;
        Play(battle, "shakedown", battle.Enemies.First(e => e.Block == 0).Cell);
        Check(battle.Bounty == 5 && run.Funds == funds, "A bounty is held by the fight, not paid on the spot.");
        Check(!run.FinishBattle().Ok && run.Funds == funds, "An unfinished fight pays nothing.");
        AutoPlayer.WinBattle(battle);
        Equal(Phase.Victory, battle.Phase, "The weakened squad must fall.");
        int bounty = battle.Bounty;
        Ok(run.FinishBattle());
        Check(bounty >= 5 && run.Funds == funds + 14 + 4 + bounty, $"Victory pays the skirmish, the Broker's cut and the {bounty} bounty exactly once.");
        Check(run.RewardNote.Contains($"+{14 + 4 + bounty} funds"), "The reward note reports the full payout.");

        var lost = RunState.Restore(new RunState(6, FactionId.Syndicate).SnapshotForSave() with { Hp = 1 });
        Ok(lost.StartAct(1));
        Ok(lost.Enter(lost.Available[0]));
        var doomed = lost.Battle!;
        foreach (var enemy in doomed.Enemies) enemy.Hp = 100;
        doomed.Enemies[0].Hp = 1;
        for (int round = 0; round < 6 && doomed.Phase == Phase.Command && doomed.Hand.All(id => doomed.GetCard(id).Definition.Id != "shakedown"); round++) End(doomed);
        if (doomed.Phase == Phase.Command) Play(doomed, "shakedown", doomed.Enemies[0].Cell);
        while (doomed.Phase != Phase.Defeat) End(doomed);
        funds = lost.Funds;
        Ok(lost.FinishBattle());
        Check(lost.Screen == RunScreen.Defeat && lost.Funds == funds, "A lost fight never pays its bounty.");
    }

    public static void EngineerAndSupplies()
    {
        var engineer = Content.Engineer with { Movement = EnemyMove.Hold };
        Check(Content.Engineer is { Role: EnemyRole.Support, Hp: 16 } && Content.Engineer.Routine[0] is { Kind: EnemyActionKind.Repair, Power: 5 },
            "The Field Engineer opens with a 5-point repair.");
        Combat Workshop() => Fight(Deck("recon"),
            [new Spawn(engineer, new Cell(3, 1)), new Spawn(Rest(20), new Cell(4, 1)), new Spawn(Rest(20), new Cell(3, 3)), new Spawn(Rest(20), new Cell(0, 4))]);

        var b = Workshop();
        b.Enemies[1].Hp = 18;
        Play(b, "recon");
        var intent = b.GetIntent(b.Enemies[0]);
        Check(intent.Label == "REPAIR" && intent.Power == 5 && intent.Detail.Contains("heal a nearby ally 5") && b.RawThreat == 0, "A repair is forecast and is not a threat.");
        End(b);
        Check(b.Enemies[1].Hp == 20 && b.Enemies[0].Block == 0 && b.Enemies[0].RoutineIndex == 1 && b.OrganisationHp == 56,
            "A repair never lifts an ally above its maximum, and does no damage.");

        b = Workshop();
        b.Enemies[1].Hp = 10;
        b.Enemies[2].Hp = 15;
        End(b);
        Check(b.Enemies[1].Hp == 15 && b.Enemies[2].Hp == 15, "The engineer repairs the most damaged ally in reach, by 5, and only that one.");

        b = Workshop();
        b.Enemies[3].Hp = 5;
        b.Enemies[0].Hp = 4;
        End(b);
        Check(b.Enemies[3].Hp == 5 && b.Enemies[0].Hp == 4 && b.Enemies[0].Block == 2, "Out of reach or itself: nothing to repair, so it braces for 2.");

        b = Workshop();
        b.Enemies[1].Hp = 10;
        b.Enemies[0].Jammed = 1;
        End(b);
        Check(b.Enemies[1].Hp == 10 && b.Enemies[0].Block == 0 && b.Enemies[0].RoutineIndex == 1, "A jammed engineer repairs nothing and loses the step.");

        Check(Content.Supplies.Length == 8 && Content.Supply("flare") is { Effect: EffectKind.Recon, Power: 2, Target: TargetKind.None } &&
            Content.Supply("canister") is { Effect: EffectKind.ShieldWall, Power: 5, Target: TargetKind.None }, "Two new supplies join the six originals.");
        var flare = Fight(Copies("network", 6), supplies: ["flare"]);
        Check(!flare.GetIntent(flare.Enemies[0]).Observed, "Nothing is observed before the flare.");
        Ok(flare.UseSupply(0));
        Check(flare.IntelRounds == 2 && flare.GetIntent(flare.Enemies[0]).Observed, "A Signal Flare reveals every plan.");
        End(flare);
        Check(flare.IntelRounds == 1 && flare.GetIntent(flare.Enemies[0]).Observed, "The flare lasts a second round.");
        End(flare);
        Check(flare.IntelRounds == 0 && !flare.GetIntent(flare.Enemies[0]).Observed, "And no longer.");

        var smoke = Fight(Deck("runner", "runner"), supplies: ["canister"]);
        Play(smoke, "runner", new Cell(2, 4));
        Play(smoke, "runner", new Cell(4, 4));
        Ok(smoke.UseSupply(0));
        Check(smoke.Troops.All(t => t.Block == 5) && smoke.OrganisationBlock == 0, "A Smoke Canister gives every troop 5 block and the organisation none.");

        var cover = new Board();
        cover.Cover[new Cell(3, 3)] = 10;
        var grenade = Fight(Deck("network"), supplies: ["charge", "charge"], stats: Sheet(new StatMod(Stat.SupplyUses, 1)), board: cover);
        Check(grenade.SupplyTargets(0).SetEquals([new Cell(2, 1), new Cell(3, 3)]), "The grenade can target an enemy or a piece of cover.");
        Ok(grenade.UseSupply(0, new Cell(3, 3)));
        Equal(2, cover.Cover[new Cell(3, 3)], "The grenade deals 8 to cover.");
        Ok(grenade.UseSupply(0, new Cell(3, 3)));
        Check(cover.Cover.Count == 0 && grenade.Enemies[0].Hp == 100 && grenade.Supplies.Count == 0, "Destroyed cover opens the lane; the enemy is untouched.");
        Check(!Fight(Deck("network"), supplies: ["medkit"], board: new Board()).SupplyTargets(0).Any(), "A dressing has no target without a wounded troop.");
    }
}
