using FutureDark.Rules;
using static Kit;

internal static class FactionChecks
{
    public static void Starters()
    {
        Check(Content.Factions.Select(f => f.Id).SequenceEqual(Enum.GetValues<FactionId>()), "Every faction id needs exactly one definition.");
        Check(new RunState(1).Faction.Id == FactionId.Resistance, "The Resistance is the default faction.");
        foreach (var faction in Content.Factions)
        {
            bool syndicate = faction.Id == FactionId.Syndicate, resistance = faction.Id == FactionId.Resistance;
            var run = new RunState(11, faction.Id);
            Check(Content.Faction(faction.Id) == faction && run.Faction == faction && run.Leader == faction.Leader, "A run carries its faction and leader.");
            Check(run.Deck.Count == 10 && run.Deck.Select(c => c.Definition.Id).SequenceEqual(faction.StarterDeck) &&
                run.Deck.All(c => !c.Upgraded) && run.Deck.Select(c => c.Id).Distinct().Count() == 10,
                $"{faction.Name} must start with its own ten-card deck.");
            Check(run.Deck.All(c => c.Definition.Faction is null || c.Definition.Faction == faction.Id) &&
                run.Deck.Any(c => c.Definition.Faction == faction.Id), $"{faction.Name}'s starter mixes shared cards with its own only.");
            Check(run.Supplies.SequenceEqual(faction.StarterSupplies), $"{faction.Name} must start with its own supplies.");
            Equal(syndicate ? 2 : 1, run.Supplies.Count, $"{faction.Name} starting supplies.");
            Equal(syndicate ? 100 : 65, run.Funds, $"{faction.Name} starting funds.");
            Equal(syndicate ? 4 : 3, run.SupplySlots, $"{faction.Name} supply slots.");
            Check(run.MaxHp == RunState.BaseMaxHp && run.Hp == 64 && run.AlertCap == 8 && run.Doctrines.Count == 0, "No leader changes HP or the alert cap.");

            Ok(run.StartAct(1));
            Ok(run.Enter(run.Available[0]));
            var battle = run.Battle!;
            Check(battle.Ability == faction.Leader.Ability && battle.AbilityReady, "The leader's ability enters every fight ready.");
            Check(battle.Supplies.SequenceEqual(faction.StarterSupplies) && battle.SupplySlots == run.SupplySlots, "The belt enters the fight intact.");
            Equal(resistance ? 3 : 2, battle.IntelRange, $"{faction.Name} intel range.");
            Equal(resistance ? 6 : 5, battle.Hand.Count, $"{faction.Name} opening hand.");
            Equal(faction.Id == FactionId.Collective ? 1 : 0, battle.IntelRounds, $"{faction.Name} opening intel.");
            Equal(3, battle.Ap, "No leader changes AP.");
        }

        // The Courier: intel reaches 3 cells, one extra card in round 1 only.
        foreach (bool mara in new[] { false, true })
        {
            var stats = mara ? Passive(FactionId.Resistance) : StatSheet.Empty;
            var scout = Fight(Deck("runner"), [new Spawn(Rest(), new Cell(2, 1)), new Spawn(Rest(), new Cell(5, 0))], stats: stats);
            Play(scout, "runner", new Cell(2, 4));
            Check(scout.GetIntent(scout.Enemies[0]).Observed == mara, "Only the Courier observes an enemy three cells away.");
            Check(!scout.GetIntent(scout.Enemies[1]).Observed, "Nobody observes an enemy far beyond intel range.");
            var draws = Fight(Copies("network", 14), stats: stats);
            Equal(mara ? 6 : 5, draws.Hand.Count, "Round 1 draw.");
            Play(draws, "network");
            Play(draws, "network");
            End(draws);
            Equal(mara ? 7 : 6, draws.Hand.Count, "The extra card is drawn in the first round only.");
        }

        // The Inspector: +2 troop HP, +1 damage beside an ally.
        var rook = Passive(FactionId.Security);
        var line = Fight(Deck("trooper", "trooper"), [new Spawn(Rest(), new Cell(2, 2))], stats: rook);
        Play(line, "trooper", new Cell(2, 4));
        Check(line.Troops[0].MaxHp == 15 && line.Troops[0].Hp == 15 && line.Troops[0].Damage == 3, "Drilled Ranks adds 2 HP and no flat damage.");
        Equal(3, line.PreviewAttack(line.Troops[0], line.Enemies[0]).Damage, "A lone trooper gets no formation bonus.");
        Play(line, "trooper", new Cell(3, 4));
        Equal(4, line.PreviewAttack(line.Troops[0], line.Enemies[0]).Damage, "A trooper beside an ally deals +1.");
        End(line);
        Equal(96, line.Enemies[0].Hp, "Formation damage must match its preview.");
        var plain = Fight(Deck("trooper", "sentinel"));
        Play(plain, "trooper", new Cell(2, 4));
        Play(plain, "sentinel", new Cell(3, 4));
        Check(plain.Troops[0].MaxHp == 13 && plain.Troops[1].MaxHp == 17, "Without the Inspector troops keep their printed HP.");

        // The Operator: +1 corrosion from cards and tiles, never from supplies; opening intel in round 1.
        var wren = Passive(FactionId.Collective);
        var rot = Fight(Deck("corrode", "acid", "network"), supplies: ["acid-vial"], stats: wren);
        var victim = rot.Enemies[0];
        Check(rot.IntelRounds == 1 && rot.GetIntent(victim).Observed, "Ghost in the Grid reveals every plan in round 1.");
        Play(rot, "corrode", victim.Cell);
        Equal(4, victim.Corrosion, "Corrosive Payload applies 3 + 1.");
        Ok(rot.UseSupply(0, victim.Cell));
        Equal(8, victim.Corrosion, "The Corrosive Vial is a supply and applies exactly 4.");
        Play(rot, "acid", victim.Cell);
        Check(victim.Corrosion == 12 && rot.Tiles.Single().Power == 4, "Acid Spill applies 3 + 1 now and to later arrivals.");
        End(rot);
        Check(victim.Hp == 88 && victim.Corrosion == 11, "Corrosion deals its stack count, then loses one stack.");
        Check(rot.IntelRounds == 0 && !rot.GetIntent(victim).Observed, "Opening intel lasts for the first round only.");
        var clean = Fight(Deck("corrode"));
        Play(clean, "corrode", clean.Enemies[0].Cell);
        Check(clean.Enemies[0].Corrosion == 3 && clean.IntelRounds == 0, "Without the Operator the card applies its printed 3.");

        // The Broker: 35 extra funds, 4 more per battle, a fourth belt slot.
        foreach (var id in new[] { FactionId.Resistance, FactionId.Syndicate })
        {
            var run = new RunState(6, id);
            int funds = run.Funds;
            Ok(run.StartAct(1));
            Ok(run.Enter(run.Available[0]));
            var battle = QuickWin(run);
            Equal(funds + 14 + (id == FactionId.Syndicate ? 4 : 0) + battle.Bounty, run.Funds, $"{id} skirmish payout.");
        }
        var belt = Fight(Deck("network"), supplies: ["shield", "charge", "medkit", "emp"], stats: Passive(FactionId.Syndicate));
        Check(belt.SupplySlots == 4 && belt.Supplies.Count == 4 && belt.SupplyUses == 1, "Deep Pockets carries a fourth supply but uses one per round.");
        Throws<ArgumentException>(() => Fight(Deck("network"), supplies: ["shield", "charge", "medkit", "emp"]),
            "Other leaders cannot bring four supplies into a fight.");
    }

    /// <summary>Round-by-round recharge, rejections and re-use, shared by all four abilities.</summary>
    private static void Recharge(Combat battle, Cell? target, int rounds)
    {
        Equal(rounds, battle.AbilityRecharge, "Recharge length.");
        for (int left = rounds; left > 0; left--)
        {
            Equal(left, battle.AbilityCooldown, "Cooldown must fall by exactly one each round.");
            Check(!battle.AbilityReady && !battle.UseAbility(target).Ok, "A recharging ability must be rejected.");
            End(battle);
        }
        Check(battle.AbilityReady && battle.AbilityCooldown == 0, $"The ability must be ready again after {rounds} rounds.");
        Ok(battle.BeginMovement());
        Check(!battle.UseAbility(target).Ok, "Abilities are only usable during card play, not during orders.");
        Ok(battle.ResolveTroops());
        Check(!battle.UseAbility(target).Ok && battle.AbilityReady, "A use rejected outside the card phase must not start the cooldown.");
        End(battle);
        Ok(battle.UseAbility(target));
        Equal(rounds, battle.AbilityCooldown, "Every use starts the full cooldown.");
    }

    public static void Abilities()
    {
        var none = Fight(Deck("network"));
        Check(none.Ability is null && !none.AbilityReady && !none.UseAbility().Ok && none.AbilityTargets().Count == 0 && none.AbilityRecharge == 0,
            "A fight without a leader has no ability.");

        // Signal Flare: 2 marks on an enemy and every plan revealed this round.
        var flare = Fight(Copies("network", 10), [new Spawn(Rest(), new Cell(2, 1)), new Spawn(Rest(), new Cell(4, 0))],
            ability: Ability(FactionId.Resistance));
        var marked = flare.Enemies[0];
        Check(flare.AbilityReady && flare.AbilityTargets().SetEquals(flare.Enemies.Select(e => e.Cell)), "Signal Flare targets any enemy.");
        Check(!flare.UseAbility().Ok && !flare.UseAbility(new Cell(3, 3)).Ok && flare.AbilityReady && marked.Mark == 0,
            "A missing or illegal target must be rejected without spending the ability.");
        Check(!flare.GetIntent(flare.Enemies[1]).Observed, "Nothing is revealed before the flare.");
        Ok(flare.UseAbility(marked.Cell));
        Check(marked.Mark == 2 && flare.Enemies[1].Mark == 0, "Signal Flare applies 2 marks to its target only.");
        Check(flare.IntelRounds == 1 && flare.Enemies.All(e => flare.GetIntent(e).Observed), "Signal Flare reveals every plan this round.");
        Equal(3, flare.Ap, "Leader abilities cost no AP.");
        Equal(5, flare.Hand.Count, "Leader abilities are not cards.");
        Check(!flare.UseAbility(marked.Cell).Ok && marked.Mark == 2, "A second use in the same round must be rejected.");
        Recharge(flare, marked.Cell, 3);
        Check(marked.Mark == 4 && flare.Ap == 3, "The second flare stacks two more marks, again for free.");
        Check(flare.GetIntent(flare.Enemies[1]).Observed && flare.IntelRounds == 1, "Each flare reveals for its own round.");

        // Hold the Line: every troop +4 block, +2 attack this round if it does not move.
        var hold = Fight(Deck("trooper", "trooper", "network", "network", "network"),
            [new Spawn(Rest(), new Cell(2, 2)), new Spawn(Rest(), new Cell(4, 2))], ability: Ability(FactionId.Security));
        Play(hold, "trooper", new Cell(2, 4));
        Play(hold, "trooper", new Cell(4, 4));
        Check(hold.AbilityTargets().Count == 0, "Hold the Line needs no target.");
        Ok(hold.UseAbility());
        Check(hold.Troops.All(t => t.Block == 4) && hold.OrganisationBlock == 0 && hold.Ap == 1, "Hold the Line shields troops only, for free.");
        Ok(hold.BeginMovement());
        Ok(hold.Move(hold.Troops[1].Card.Id, new Cell(4, 3)));
        var held = hold.PreviewAttack(hold.Troops[0], hold.Enemies[0]);
        Check(held.Damage == 5 && held.Combos.SequenceEqual(new[] { "HOLD FAST" }), "A troop that holds gains +2 attack.");
        Equal(3, hold.PreviewAttack(hold.Troops[1], hold.Enemies[1]).Damage, "A troop that moved keeps only its block.");
        Ok(hold.ResolveTroops());
        Check(hold.Enemies[0].Hp == 95 && hold.Enemies[1].Hp == 97, "Hold the Line damage must match its preview.");
        End(hold);
        Check(hold.Troops.All(t => t.Block == 0 && t.HoldBonus == 0), "The bonus and the block last one round.");
        Equal(3, hold.PreviewAttack(hold.Troops[0], hold.Enemies[0]).Damage, "Next round the trooper is back to its printed attack.");
        Equal(2, hold.AbilityCooldown, "Cooldown after one round.");
        End(hold);
        End(hold);
        Check(hold.AbilityReady, "Hold the Line recharges in three rounds.");
        Ok(hold.UseAbility());
        Check(hold.Troops.All(t => t.Block == 4 && t.HoldBonus == 2), "The second use applies in full.");

        // System Crash: jam for one enemy phase and 2 corrosion.
        var crash = Fight(Copies("network", 10), [new Spawn(Attacker(6), new Cell(2, 1)), new Spawn(Attacker(1), new Cell(4, 1))],
            ability: Ability(FactionId.Collective));
        var jammed = crash.Enemies[0];
        Check(!crash.UseAbility().Ok && !crash.UseAbility(new Cell(0, 2)).Ok && crash.AbilityReady, "System Crash needs an enemy target.");
        Ok(crash.UseAbility(jammed.Cell));
        Check(jammed.Jammed == 1 && jammed.Corrosion == 2 && crash.Enemies[1].Jammed == 0 && crash.Enemies[1].Corrosion == 0,
            "System Crash jams and corrodes its target only.");
        Check(crash.GetIntent(jammed).Label == "JAMMED" && crash.RawThreat == 1 && crash.Ap == 3, "The jam is forecast immediately and costs no AP.");
        End(crash);
        Check(crash.OrganisationHp == 55 && jammed.Hp == 98 && jammed.Corrosion == 1 && jammed.Jammed == 0,
            "The jammed enemy skips one attack while corrosion ticks through.");
        Equal(3, crash.AbilityCooldown, "System Crash cooldown after one round.");
        End(crash);
        Equal(48, crash.OrganisationHp, "The jam lasts exactly one enemy phase.");
        Equal(4, crash.AbilityRecharge, "System Crash recharge.");
        End(crash);
        End(crash);
        Check(crash.AbilityReady && crash.Round == 5, "System Crash is ready again in round 5.");

        // Call in a Favour: +1 AP, +1 supply use this round, draw a card.
        var favour = Fight(Copies("network", 12), supplies: ["shield", "shield", "charge"], ability: Ability(FactionId.Syndicate));
        Ok(favour.UseAbility());
        Check(favour.Ap == 4 && favour.SupplyUses == 2 && favour.Hand.Count == 6, "Call in a Favour grants 1 AP, 1 supply use and a card.");
        Ok(favour.UseSupply(0));
        Ok(favour.UseSupply(0));
        Check(!favour.UseSupply(0, new Cell(2, 1)).Ok && favour.Supplies.Count == 1, "The favour buys exactly one extra supply use.");
        End(favour);
        Check(favour.Ap == 3 && favour.SupplyUses == 1, "The favour lasts one round.");
        Check(!favour.UseAbility().Ok && favour.Ap == 3 && favour.AbilityCooldown == 2, "A recharging favour grants nothing.");
        End(favour);
        End(favour);
        int hand = favour.Hand.Count;
        Ok(favour.UseAbility());
        Check(favour.Ap == 4 && favour.Hand.Count == Math.Min(Combat.HandLimit, hand + 1), "The favour returns in three rounds.");
    }
}
