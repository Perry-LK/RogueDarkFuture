using FutureDark.Rules;
using static Kit;

internal static class DoctrineChecks
{
    private static int Preview(Combat battle, int troop = 0, int enemy = 0)
        => battle.PreviewAttack(battle.Troops[troop], battle.Enemies[enemy]).Damage;

    public static void Stats()
    {
        // Total Mobilisation: +1 AP every round, 1 fewer card every round.
        var b = Fight(Copies("network", 14), stats: Doctrine("mobilise"));
        Check(b.Ap == 4 && b.Hand.Count == 4, "Mobilise gives 4 AP and 4 cards in round 1.");
        End(b);
        Check(b.Ap == 4 && b.Hand.Count == 4 - 2 + 4, "Mobilise gives 4 AP and 4 draws in every later round.");

        // Deep Cover: 8 block at the start of the fight, 2 more every round (the first included).
        b = Fight(Copies("network", 8), [new Spawn(Attacker(6), new Cell(2, 1))], stats: Doctrine("bunker"));
        Equal(10, b.OrganisationBlock, "Deep Cover opening block.");
        End(b);
        Check(b.OrganisationHp == 56 && b.OrganisationBlock == 2, "Opening block absorbs the first attack; later rounds start with 2.");
        End(b);
        Equal(52, b.OrganisationHp, "Round block absorbs 2 of 6.");

        // Phalanx: +1 beside an ally and 2 block each round; isolated troops deal 1 less.
        b = Fight(Deck("runner", "runner"), [new Spawn(Rest(), new Cell(2, 3))], stats: Doctrine("phalanx"));
        Play(b, "runner", new Cell(2, 4));
        Equal(2, Preview(b), "An isolated Runner deals 3 - 1.");
        Play(b, "runner", new Cell(3, 4));
        Equal(4, Preview(b), "A Runner in formation deals 3 + 1.");
        End(b);
        Check(b.Enemies[0].Hp == 96 && b.Troops.All(t => t.Block == 2), "Formation damage matches its preview and the line gains 2 block.");
        var lone = Fight(Deck("runner"), [new Spawn(Rest(), new Cell(2, 3))], stats: Doctrine("phalanx"));
        Play(lone, "runner", new Cell(2, 4));
        End(lone);
        Check(lone.Enemies[0].Hp == 98 && lone.Troops[0].Block == 0, "An isolated troop hits for 2 and gains no formation block.");

        // Skirmish Doctrine: +2 after moving, -1 after holding.
        b = Fight(Deck("runner"), [new Spawn(Rest(), new Cell(3, 3))], stats: Doctrine("skirmishers"));
        Play(b, "runner", new Cell(2, 4));
        Ok(b.BeginMovement());
        Ok(b.Move(1, new Cell(3, 4)));
        Equal(5, Preview(b), "A Runner that moved deals 3 + 2.");
        End(b);
        Equal(95, b.Enemies[0].Hp, "Moved damage.");
        Ok(b.BeginMovement());
        Equal(2, Preview(b), "A Runner that held deals 3 - 1.");
        End(b);
        Equal(93, b.Enemies[0].Hp, "Held damage.");

        // Viral Load: cards apply +2 corrosion and deal 1 less; supplies are unaffected either way.
        b = Fight(Deck("corrode", "pulse"), supplies: ["acid-vial", "charge"], stats: Doctrine("viral"));
        var enemy = b.Enemies[0];
        Play(b, "corrode", enemy.Cell);
        Equal(5, enemy.Corrosion, "Viral corrode.");
        Play(b, "pulse", enemy.Cell);
        Equal(95, enemy.Hp, "Viral pulse deals 6 - 1.");
        Ok(b.UseSupply(0, enemy.Cell));
        Equal(9, enemy.Corrosion, "The vial ignores Viral Load.");
        End(b);
        Check(enemy.Hp == 86 && enemy.Corrosion == 8, "Nine stacks deal nine.");
        Ok(b.UseSupply(0, enemy.Cell));
        Equal(78, enemy.Hp, "The grenade ignores the card damage penalty.");

        // Black Budget: one more supply use per round and one more belt slot.
        b = Fight(Copies("network", 8), supplies: ["shield", "shield", "shield", "stim"], stats: Doctrine("blackbudget"));
        Check(b.SupplySlots == 4 && b.SupplyUses == 2, "Black Budget carries 4 and uses 2.");
        Ok(b.UseSupply(0));
        Ok(b.UseSupply(0));
        Check(!b.UseSupply(0).Ok && b.Supplies.Count == 2 && b.OrganisationBlock == 20, "The third use in a round is refused.");
        End(b);
        Equal(2, b.SupplyUses, "Uses refresh every round.");
        Throws<ArgumentException>(() => Fight(Copies("network", 8), supplies: ["shield", "shield", "shield", "stim", "emp"], stats: Doctrine("blackbudget")),
            "Black Budget adds one slot, not two.");

        // Standing Orders: the ability recharges a round sooner; one fewer card in round 1 only.
        b = Fight(Copies("network", 12), stats: Doctrine("standing"), ability: Ability(FactionId.Security));
        Check(b.AbilityRecharge == 2 && b.Hand.Count == 4, "Standing Orders: 2-round recharge, 4-card opening hand.");
        Ok(b.UseAbility());
        Equal(2, b.AbilityCooldown, "Hasted cooldown.");
        End(b);
        Check(b.AbilityCooldown == 1 && b.Hand.Count == 4 - 2 + 5, "The draw penalty applies to the first round only.");
        End(b);
        Check(b.AbilityReady && b.Round == 3, "The hasted ability is ready in round 3.");

        // Ghost Protocol: Ghost Signal and consumed marks +2 each; 1 less AP in round 1.
        b = Fight(Deck("marksman", "recon", "mark", "pulse"), stats: Doctrine("ghost"));
        Equal(2, b.Ap, "Ghost Protocol first-round AP.");
        Play(b, "marksman", new Cell(2, 4));
        Play(b, "recon");
        Play(b, "mark", new Cell(2, 1));
        Equal(4 + 5 + 5, Preview(b), "Ghost Signal and Breach both gain 2.");
        End(b);
        Check(b.Enemies[0].Hp == 86 && b.Enemies[0].Mark == 1 && b.Ap == 3, "The hit consumes one mark; AP returns to 3 from round 2.");
        Play(b, "pulse", new Cell(2, 1));
        Equal(75, b.Enemies[0].Hp, "A marked Signal Spike deals 6 + 3 + 2.");

        // Veteran Cadre: +1 attack and +3 HP.
        b = Fight(Deck("runner"), stats: Doctrine("veterans"));
        Play(b, "runner", new Cell(2, 4));
        Check(b.Troops[0].MaxHp == 14 && b.Troops[0].Hp == 14 && b.Troops[0].Damage == 4, "Veterans are 14 HP / 4 ATK Runners.");

        // Dark Net: jams last one phase longer, opening intel.
        foreach (bool darknet in new[] { false, true })
        {
            b = Fight(Deck("jam", "network", "network"), [new Spawn(Attacker(6), new Cell(2, 1))], stats: darknet ? Doctrine("darknet") : null);
            Equal(darknet ? 1 : 0, b.IntelRounds, "Dark Net opening intel.");
            Play(b, "jam", new Cell(2, 1));
            Equal(darknet ? 2 : 1, b.Enemies[0].Jammed, "Jam duration.");
            End(b);
            Equal(56, b.OrganisationHp, "A jammed enemy does not attack.");
            End(b);
            Equal(darknet ? 56 : 50, b.OrganisationHp, "Dark Net silences a second phase.");
            End(b);
            Equal(darknet ? 50 : 44, b.OrganisationHp, "The jam ends on schedule.");
        }

        // Sabotage Cells: traps and mines +3, card damage +1.
        b = Fight(Deck("trap", "pulse"), stats: Doctrine("saboteurs"));
        Play(b, "trap", new Cell(3, 3));
        Play(b, "pulse", new Cell(2, 1));
        Check(b.Tiles.Single().Power == 10 && b.Enemies[0].Hp == 93, "Sabotage Cells: a 10-damage snare and a 7-damage spike.");
    }

    public static void Offers()
    {
        string folder = Scratch("doctrines");
        try
        {
            // The real flow: beat the headquarters, claim its reward, then decide on a doctrine.
            var origin = new RunState(21, FactionId.Security).SnapshotForSave();
            var run = AtSite(origin, 1, site => site.IsBoss);
            Check(!run.ChooseDoctrine(null).Ok, "No doctrine decision exists during a fight.");
            QuickWin(run);
            Check(run.Screen == RunScreen.Reward && run.Rewards.Count == 3 && run.Rewards.All(r => r.Upgraded), "Headquarters rewards arrive upgraded.");
            Ok(run.ClaimReward(0));
            Check(run.Screen == RunScreen.Doctrine && run.CompletedActs.SetEquals([1]), "Clearing a headquarters opens the doctrine decision.");
            string[] offers = run.DoctrineOffers.Select(d => d.Id).ToArray();
            Check(offers.Length == 3 && offers.Distinct().Count() == 3, "Three different doctrines are offered.");
            Check(offers[0] == "phalanx" && offers.Skip(1).All(id => Content.Doctrine(id).Faction is null),
                "The offer leads with the faction's own doctrine; the rest are shared.");
            Check(offers.All(id => Unlocks.Doctrines(0, FactionId.Security).Any(d => d.Id == id)), "Offers come from the run's unlocked pool.");

            var twin = AtSite(origin, 1, site => site.IsBoss);
            QuickWin(twin);
            Ok(twin.ClaimReward(null));
            Check(twin.DoctrineOffers.Select(d => d.Id).SequenceEqual(offers), "Doctrine offers are deterministic for a seed.");
            var battered = RunState.Restore(origin with { Screen = RunScreen.Doctrine, CompletedActs = [1], Hp = 9, Funds = 999, Victories = 30 });
            Check(battered.DoctrineOffers.Select(d => d.Id).SequenceEqual(offers), "Offers depend on the seed and the district, never on how the run is going.");
            var elsewhere = Enumerable.Range(22, 12).Select(seed => RunState.Restore(new RunState(seed, FactionId.Security).SnapshotForSave() with
                { Screen = RunScreen.Doctrine, CompletedActs = [1] }).DoctrineOffers.Select(d => d.Id).ToArray()).ToArray();
            Check(elsewhere.All(o => o.Length == 3 && o[0] == "phalanx") && elsewhere.Any(o => !o.SequenceEqual(offers)),
                "Other seeds still lead with the faction doctrine but shuffle the shared ones.");

            var store = new RunSaveStore(folder);
            store.Save(run);
            var loaded = store.Load(run.RunId);
            Check(loaded.Screen == RunScreen.Doctrine && loaded.DoctrineOffers.Select(d => d.Id).SequenceEqual(offers),
                "A save at the doctrine decision reproduces the same offers.");

            Check(!run.ChooseDoctrine("ghost").Ok && !run.ChooseDoctrine("nonsense").Ok && run.Screen == RunScreen.Doctrine && run.Doctrines.Count == 0,
                "Only an offered doctrine can be adopted.");
            Check(!run.StartAct(2).Ok && !run.Enter(run.District.Sites[0].Id).Ok, "The decision must be made before moving on.");
            Ok(loaded.ChooseDoctrine(null));
            Check(loaded.Screen == RunScreen.City && loaded.Doctrines.Count == 0 && loaded.DoctrineOffers.Count == 0, "Declining adopts nothing.");
            Check(!loaded.ChooseDoctrine(null).Ok && !loaded.ChooseDoctrine("phalanx").Ok, "The decision cannot be revisited.");
            Ok(loaded.StartAct(2));

            Ok(run.ChooseDoctrine("phalanx"));
            Check(run.Screen == RunScreen.City && run.Doctrines.SequenceEqual(["phalanx"]) && run.DoctrineOffers.Count == 0, "Adopting returns to the city.");
            Check(run.Stats[Stat.FormationAttack] == 2 && run.Stats[Stat.FormationBlock] == 2 && run.Stats[Stat.LoneAttack] == -1 && run.Stats[Stat.TroopHp] == 2,
                "The doctrine's modifiers stack on top of the leader's passive.");
            var adopted = run.SnapshotForSave();
            Ok(run.StartAct(2));
            Ok(run.Enter(run.Available[0]));
            var fight = run.Battle!;
            foreach (int id in fight.Hand.Where(id => fight.GetCard(id).Definition.Kind == CardKind.Troop).Take(1).ToArray())
            {
                Ok(fight.Play(id, fight.CardTargets(id).OrderBy(c => c.Y).ThenBy(c => c.X).First()));
                Equal(Content.Pieces[fight.Troops[0].Kind].Hp + 2 + (fight.GetCard(id).Upgraded ? 2 : 0), fight.Troops[0].MaxHp,
                    "Run stats reach the encounter.");
            }

            // Owned doctrines never return; a faction doctrine leads whenever one remains.
            var owned = RunState.Restore(adopted with { Screen = RunScreen.Doctrine });
            Check(owned.DoctrineOffers.Select(d => d.Id).ToHashSet().SetEquals(["mobilise", "bunker", "warchest"]),
                "With the only unlocked faction doctrine owned, the three shared ones remain.");
            var deep = RunState.Restore(new RunState(21, FactionId.Security, Unlocks.MaxTier).SnapshotForSave() with
                { Screen = RunScreen.Doctrine, CompletedActs = [1], Doctrines = ["phalanx"] });
            Check(deep.DoctrineOffers.Count == 3 && deep.DoctrineOffers[0].Faction == FactionId.Security && deep.DoctrineOffers.All(d => d.Id != "phalanx") &&
                deep.DoctrineOffers.All(d => d.Faction is null or FactionId.Security), "Higher tiers keep offering unowned faction doctrines first.");
            var exhausted = RunState.Restore(origin with
                { Screen = RunScreen.Doctrine, CompletedActs = [1], Doctrines = ["phalanx", "mobilise", "bunker", "warchest"], Hp = 56 });
            Check(exhausted.Screen == RunScreen.City && exhausted.DoctrineOffers.Count == 0, "With nothing left to offer the run returns to the city.");

            // Adopting a doctrine that lowers maximum HP clamps current HP; others leave it alone.
            var healthy = RunState.Restore(origin with { Screen = RunScreen.Doctrine, CompletedActs = [1], Doctrines = ["phalanx", "mobilise"], Hp = 64 });
            Check(healthy.DoctrineOffers.Select(d => d.Id).ToHashSet().SetEquals(["bunker", "warchest"]), "Two doctrines remain to offer.");
            Ok(healthy.ChooseDoctrine("bunker"));
            Check(healthy.MaxHp == 56 && healthy.Hp == 56, "Deep Cover lowers maximum HP by 8 and clamps current HP to it.");
            var wounded = RunState.Restore(origin with { Screen = RunScreen.Doctrine, CompletedActs = [1], Doctrines = ["phalanx", "mobilise"], Hp = 40 });
            Ok(wounded.ChooseDoctrine("bunker"));
            Check(wounded.MaxHp == 56 && wounded.Hp == 40, "HP below the new maximum is untouched.");
            var paid = RunState.Restore(origin with { Screen = RunScreen.Doctrine, CompletedActs = [1], Doctrines = ["phalanx", "mobilise"], Hp = 64 });
            Ok(paid.ChooseDoctrine("warchest"));
            Check(paid.MaxHp == 64 && paid.Hp == 64 && paid.Stats[Stat.VictoryFunds] == 8 && paid.Stats[Stat.VictoryHeal] == -3, "War Economy leaves HP alone.");

            // A doctrine that removes a belt slot drops the last supply.
            var broker = new RunState(5, FactionId.Syndicate, 3).SnapshotForSave() with
            {
                Screen = RunScreen.Doctrine, CompletedActs = [1], Hp = 50,
                Doctrines = ["blackbudget", "hired", "takeover", "mobilise", "bunker", "warchest", "silence", "veterans"],
                Supplies = ["shield", "charge", "medkit", "emp", "stim"]
            };
            var belt = RunState.Restore(broker);
            Check(belt.SupplySlots == 5 && belt.DoctrineOffers.Select(d => d.Id).SequenceEqual(["saboteurs"]), "Only Sabotage Cells is left to offer.");
            Ok(belt.ChooseDoctrine("saboteurs"));
            Check(belt.SupplySlots == 4 && belt.Supplies.SequenceEqual(["shield", "charge", "medkit", "emp"]), "Losing a slot drops the last supply.");

            // Run-level doctrine effects reach encounters and rewards.
            var mobilised = AtSite(origin with { Doctrines = ["mobilise"] }, 1, site => site.Kind == SiteKind.Skirmish);
            Check(mobilised.Battle!.Ap == 4 && mobilised.Battle.Hand.Count == 4, "A run's doctrines are part of every encounter's loadout.");
            var dug = AtSite(origin with { Doctrines = ["bunker"], Hp = 56 }, 1, site => site.Kind == SiteKind.Skirmish);
            Check(dug.MaxHp == 56 && dug.Battle!.OrganisationBlock == 10 && dug.Battle.OrganisationHp == 56, "Deep Cover enters the fight with its block.");
            Throws<InvalidDataException>(() => RunState.Restore(origin with { Doctrines = ["bunker"], Hp = 57 }), "HP above a lowered maximum is not a valid run.");
            var choices = AtSite(new RunState(9, FactionId.Syndicate).SnapshotForSave() with { Doctrines = ["blackbudget"], Funds = 0 }, 1,
                site => site.Kind == SiteKind.Skirmish);
            var won = QuickWin(choices);
            Check(choices.Rewards.Count == 2, "Black Budget offers one fewer card.");
            Equal(14 + 4 + won.Bounty, choices.Funds, "Black Budget does not touch payouts.");
            var economy = AtSite(new RunState(9).SnapshotForSave() with { Doctrines = ["warchest"], Funds = 0, Hp = 30 }, 1,
                site => site.Kind == SiteKind.Skirmish);
            var battle = QuickWin(economy);
            Check(economy.Funds == 22 && economy.Hp == battle.OrganisationHp, "War Economy: +8 funds and 3 less recovery after a skirmish.");

            // Liberating the fifth district unites the city: a standing bonus and two doctrine picks instead of one.
            var last = AtSite(new RunState(21, FactionId.Security).SnapshotForSave() with { CompletedActs = [1, 2, 3, 4], Hp = 40 }, 5,
                site => site.Kind == SiteKind.Headquarters);
            Check(last.MaxHp == 64 && last.Stats[Stat.FirstRoundAp] == 0, "Four districts grant no standing bonus.");
            int afterFight = QuickWin(last).OrganisationHp;
            Ok(last.ClaimReward(null));
            Check(last.Screen == RunScreen.Doctrine && last.DoctrinePicks == 2 && last.DoctrineOffers.Count == 3, "The fifth district offers two picks.");
            Check(last.MaxHp == 72 && last.Stats[Stat.FirstRoundAp] == 1 && last.Hp == Math.Min(72, afterFight + 18 + 8),
                "A united city has +8 maximum HP (gained at once, on top of the boss recovery) and +1 opening AP.");
            var midway = new RunSaveStore(folder + "-united");
            Ok(last.ChooseDoctrine(last.DoctrineOffers[0].Id));
            Check(last.Screen == RunScreen.Doctrine && last.DoctrinePicks == 1 && last.Doctrines.Count == 1 &&
                last.DoctrineOffers.All(d => d.Id != last.Doctrines[0]), "The second pick is offered at once, without the doctrine just taken.");
            midway.Save(last);
            var resumed = midway.Load(last.RunId);
            Check(resumed.Screen == RunScreen.Doctrine && resumed.DoctrinePicks == 1 && resumed.MaxHp == last.MaxHp && resumed.Hp == last.Hp &&
                resumed.DoctrineOffers.Select(d => d.Id).SequenceEqual(last.DoctrineOffers.Select(d => d.Id)), "A save between the two picks resumes at the second.");
            Directory.Delete(folder + "-united", true);
            Ok(last.ChooseDoctrine(last.DoctrineOffers[0].Id));
            Check(last.Screen == RunScreen.City && last.Doctrines.Count == 2 && last.DoctrinePicks == 0, "After the second pick the run returns to the city.");
            Ok(resumed.ChooseDoctrine(null));
            Check(resumed.Screen == RunScreen.City && resumed.Doctrines.Count == 1, "Declining ends the milestone and keeps what was already adopted.");
            Ok(last.StartAct(RunState.FinaleAct));
            Ok(last.Enter("finale"));
            Check(last.Battle!.Ap >= Combat.BaseAp + 1, "The united city's opening AP reaches the finale.");
        }
        finally { Cleanup(folder); }
    }
}
