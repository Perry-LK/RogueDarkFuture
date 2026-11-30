using FutureDark.Rules;
using static Kit;

internal static class DistrictChecks
{
    public static void Generation()
    {
        var layouts = new HashSet<string>();
        for (int seed = 0; seed < 160; seed++)
        for (int act = 1; act <= RunState.MainActCount; act++)
        {
            string where = $"seed {seed}, act {act}";
            var district = District.Generate(seed, act);
            var sites = district.Sites;
            Check(sites.SequenceEqual(District.Generate(seed, act).Sites) && district.Act == act, $"Generation must be deterministic: {where}.");
            Check(sites.Count is >= 9 and <= 13, $"A district has 9 to 13 sites, not {sites.Count}: {where}.");
            var hq = district.Headquarters;
            Check(sites.Count(s => s.IsBoss) == 1 && sites[^1] == hq && hq.Kind == SiteKind.Headquarters && hq.Id == $"d{act}-hq" &&
                hq.Column == District.Columns - 1, $"Exactly one headquarters, last in the list and in the last column: {where}.");
            var blocks = sites.Where(s => !s.IsBoss).ToArray();
            Check(sites.Select(s => s.Id).Distinct().Count() == sites.Count && blocks.Select(s => (s.Column, s.Row)).Distinct().Count() == blocks.Length,
                $"Site ids and grid positions must be unique: {where}.");
            Check(blocks.All(s => s.Column is >= 0 and < District.Columns - 1 && s.Row is >= 0 and < District.Rows && s.Id == $"d{act}-{s.Column}-{s.Row}"),
                $"Sites sit on the 5x3 grid in front of the headquarters: {where}.");
            Check(sites.All(s => s.Name.Length > 0 && s.Brief.Length > 0), $"Every site needs a name and a brief: {where}.");
            foreach (var kind in new[] { SiteKind.Exchange, SiteKind.RedZone, SiteKind.Sabotage })
                Check(sites.Any(s => s.Kind == kind), $"Missing {kind}: {where}.");
            Check(sites.Count(s => s.Slot == 1) == 1 && sites.Count(s => s.Slot == 2) == 1 && sites.All(s => s.Slot is 0 or 1 or 2) &&
                sites.Where(s => s.Slot > 0).All(s => s.Kind == SiteKind.Contact), $"Exactly two story contacts, slots 1 and 2: {where}.");
            var foothold = blocks.Where(s => s.Column == 0).ToArray();
            Check(foothold.Length >= 2 && foothold.All(s => s.Kind == SiteKind.Skirmish), $"The foothold column is all skirmishes: {where}.");
            Check(sites.All(s => s.IsFight == (s.Kind is SiteKind.Skirmish or SiteKind.RedZone or SiteKind.Sabotage or SiteKind.Headquarters)),
                $"Fight sites are exactly the four combat kinds: {where}.");

            foreach (var a in sites)
            foreach (var b in sites)
            {
                Check(district.Adjacent(a, b) == district.Adjacent(b, a) && !(a == b && district.Adjacent(a, b)), $"Adjacency must be symmetric and irreflexive: {where}.");
                if (a.IsBoss && !b.IsBoss) Check(district.Adjacent(a, b) == (b.Column == District.Columns - 2), $"Only the last block column borders the headquarters: {where}.");
                if (!a.IsBoss && !b.IsBoss)
                    Check(district.Adjacent(a, b) == (Math.Abs(a.Column - b.Column) + Math.Abs(a.Row - b.Row) == 1), $"Blocks border their orthogonal neighbours only: {where}.");
            }
            var reached = foothold.ToHashSet();
            var queue = new Queue<Site>(foothold);
            while (queue.TryDequeue(out var site))
                foreach (var next in sites.Where(n => !site.IsBoss && district.Adjacent(site, n)))
                    if (reached.Add(next)) queue.Enqueue(next);
            Check(reached.Count == sites.Count, $"Every site must be reachable from the foothold: {where}.");
            Check(district.Find(hq.Id) == hq && district.Find("nowhere") is null && district.Find(null) is null, "Find resolves ids and nothing else.");
            if (act == 1) layouts.Add(string.Join("|", sites.Select(s => $"{s.Column}{s.Row}{(int)s.Kind}{s.Slot}")));
        }
        Check(layouts.Count > 40, $"Seeds must produce varied boards; only {layouts.Count} distinct layouts in 160 seeds.");

        var finale = District.Generate(3, RunState.FinaleAct);
        Check(finale.Sites.Count == 1 && finale.Headquarters.Id == "finale" && finale.Headquarters.IsBoss && finale.Headquarters.Column == 0,
            "The finale is a single headquarters site.");
        Throws<ArgumentOutOfRangeException>(() => District.Generate(3, 0), "Act 0 does not exist.");
        Throws<ArgumentOutOfRangeException>(() => District.Generate(3, RunState.FinaleAct + 1), "There is no district past the finale.");

        Check(new Site("x", "x", "x", SiteKind.Skirmish, 0, 0).AlertChange == 1 && new Site("x", "x", "x", SiteKind.Contact, 1, 0).AlertChange == 1 &&
            new Site("x", "x", "x", SiteKind.Exchange, 1, 0).AlertChange == 1 && new Site("x", "x", "x", SiteKind.RedZone, 2, 0).AlertChange == 2 &&
            new Site("x", "x", "x", SiteKind.Sabotage, 1, 0).AlertChange == -2 && new Site("x", "x", "x", SiteKind.Headquarters, 4, 1).AlertChange == 0,
            "Alert changes: +1 per operation, +2 for a red zone, -2 for sabotage, none for the headquarters.");
    }

    /// <summary>Finishes whatever the run is standing in without touching alert through a choice.</summary>
    private static void Complete(RunState run)
    {
        switch (run.Screen)
        {
            case RunScreen.Combat:
                QuickWin(run);
                Ok(run.ClaimReward(null));
                break;
            case RunScreen.Vendor:
                Ok(run.LeaveVendor());
                break;
            case RunScreen.Event:
                var choice = run.EventChoices.FirstOrDefault(c => c.Cost == 0 && !c.NeedsCard && !c.Result.Fight && !c.Result.NeedsSlot && c.Result.Alert == 0);
                if (choice is not null) Ok(run.ResolveEvent(choice.Id));
                else Ok(run.ResolveEvent(run.EventChoices.First(c => c.Result.Upgrade).Id, run.Deck.First(c => !c.Upgraded).Id));
                break;
            default:
                throw new InvalidOperationException($"Nothing to complete on {run.Screen}.");
        }
    }

    public static void Alert()
    {
        var run = new RunState(5);
        var district = run.District;
        var hq = district.Headquarters;
        Check(!run.Enter(district.Sites[0].Id).Ok && run.Screen == RunScreen.City, "Operations need an opened district.");
        Ok(run.StartAct(1));
        string[] foothold = district.Sites.Where(s => s.Column == 0).Select(s => s.Id).ToArray();
        Check(run.Screen == RunScreen.District && run.Available.SequenceEqual(foothold) && run.Alert == 0 && run.AlertTier == 0 && run.CurrentSite is null,
            "A fresh district opens exactly its foothold column, at alert 0.");
        var inner = district.Sites.First(s => s.Column == 1);
        Check(!run.Enter(inner.Id).Ok && !run.Enter(hq.Id).Ok && !run.Enter("nowhere").Ok && run.Screen == RunScreen.District,
            "Sites away from secured territory, the headquarters and unknown ids must be refused.");
        var first = district.Find("d1-0-1")!;
        Ok(run.Enter(first.Id));
        Check(run.CurrentSite == first && run.Screen == RunScreen.Combat && !run.Enter(foothold[0]).Ok, "One operation at a time.");
        Check(run.Alert == 0, "Alert rises when an operation is completed, not when it starts.");
        QuickWin(run);
        Check(run.Alert == 0 && run.Completed.Count == 0, "A won fight is not secured until its reward is settled.");
        Ok(run.ClaimReward(null));
        Check(run.Screen == RunScreen.District && run.Completed.SetEquals([first.Id]) && run.Alert == 1, "Securing a skirmish raises alert by 1.");
        string[] expected = district.Sites.Where(s => s != first && (s.Column == 0 || district.Adjacent(s, first))).Select(s => s.Id).ToArray();
        Check(run.Available.SequenceEqual(expected) && expected.Contains("d1-1-1") && !expected.Contains(hq.Id),
            "Securing a site opens its orthogonal neighbours and nothing else.");
        Check(!run.Enter(first.Id).Ok && !run.IsAvailable(first), "A secured site cannot be entered again.");
        Check(district.Sites.Where(s => s.Column >= 2).All(s => !run.IsAvailable(s)), "Deeper blocks stay closed.");

        var origin = new RunState(5).SnapshotForSave() with { Screen = RunScreen.District };
        string[] path = PathTo(district, hq);
        Equal(4, path.Length, "The shortest route to the headquarters crosses four blocks.");
        var early = RunState.Restore(origin with { Completed = path[..^1] });
        Check(!early.IsAvailable(hq) && !early.Enter(hq.Id).Ok, "The headquarters stays closed until a block in the last column is secured.");
        var ready = RunState.Restore(origin with { Completed = path });
        Check(ready.IsAvailable(hq) && ready.Available.Contains(hq.Id), "Securing the last column opens the headquarters.");
        Ok(ready.Enter(hq.Id));
        Check(ready.CurrentSite!.IsBoss && ready.Battle is not null, "The headquarters is a fight.");

        // Alert accounting per kind of site, including the floor at 0.
        foreach (var (kind, start, end) in new[]
        {
            (SiteKind.Skirmish, 0, 1), (SiteKind.Skirmish, 4, 5), (SiteKind.RedZone, 1, 3), (SiteKind.Contact, 2, 3), (SiteKind.Exchange, 2, 3),
            (SiteKind.Sabotage, 5, 3), (SiteKind.Sabotage, 1, 0), (SiteKind.Sabotage, 0, 0), (SiteKind.Headquarters, 4, 4)
        })
        {
            var op = AtSite(12, kind, alert: start);
            Equal(start, op.Alert, $"{kind} entry alert.");
            Complete(op);
            Equal(end, op.Alert, $"Alert after a {kind} entered at {start}.");
            Check(op.Completed.Contains(op.CurrentSite!.Id), $"A finished {kind} is secured.");
        }

        var sabotage = AtSite(12, SiteKind.Sabotage, funds: 0, alert: 4);
        int deck = sabotage.Deck.Count;
        QuickWin(sabotage);
        Check(sabotage.Screen == RunScreen.Reward && sabotage.Rewards.Count == 0 && sabotage.Funds == 8, "Sabotage pays 8 funds and offers no card.");
        Check(!sabotage.ClaimReward(0).Ok && sabotage.Screen == RunScreen.Reward, "There is no card to claim after sabotage.");
        Ok(sabotage.ClaimReward(null));
        Check(sabotage.Deck.Count == deck && sabotage.Alert == 2 && sabotage.Screen == RunScreen.District, "Sabotage lowers alert by 2 and adds no card.");

        // The informant is the one event that moves alert through a choice.
        var found = Locate("informant");
        RunState Informant(int alert) => AtSite(new RunState(found.Seed).SnapshotForSave(), found.Act, s => s.Id == found.Site,
            s => s with { Alert = alert, Funds = 100 });
        var bribed = Informant(5);
        Ok(bribed.ResolveEvent("bribe"));
        Check(bribed.Alert == 3 && bribed.Funds == 80, "Burying the reports: 20 funds, alert -3, then the contact's own +1.");
        var floor = Informant(1);
        Ok(floor.ResolveEvent("bribe"));
        Equal(1, floor.Alert, "The bribe cannot push alert below 0 before the contact's +1.");
        var rumour = Informant(5);
        Ok(rumour.ResolveEvent("tipoff"));
        Check(rumour.Alert == 7 && rumour.Funds == 124, "Selling a rumour: 24 funds, alert +1, then the contact's own +1.");
        var quiet = Informant(5);
        Ok(quiet.ResolveEvent("leave"));
        Check(quiet.Alert == 6 && quiet.Funds == 100, "Walking away still costs the contact's +1.");
        var broke = AtSite(new RunState(found.Seed).SnapshotForSave(), found.Act, s => s.Id == found.Site, s => s with { Funds = 19 });
        Check(!broke.ResolveEvent("bribe").Ok && broke.Screen == RunScreen.Event && broke.Alert == 0, "An unaffordable bribe changes nothing.");

        // A contact can turn into a fight: the sealed hold pays 25 funds up front, then plays out as a skirmish on that site.
        var hold = Locate("salvage");
        var salvage = AtSite(new RunState(hold.Seed).SnapshotForSave(), hold.Act, s => s.Id == hold.Site, s => s with { Funds = 0 });
        Check(!salvage.ResolveEvent("bribe").Ok && salvage.Screen == RunScreen.Event, "Only this event's own choices are accepted.");
        Ok(salvage.ResolveEvent("risk"));
        Check(salvage.Screen == RunScreen.Combat && salvage.Funds == 25 && salvage.CurrentSite!.Id == hold.Site && salvage.Alert == 0 &&
            salvage.Completed.Count == PathTo(salvage.District, salvage.CurrentSite).Length, "The risk pays at once and the contact is not secured until the fight is.");
        Check(!salvage.ResolveEvent("cash").Ok, "An event cannot be resolved twice.");
        QuickWin(salvage);
        Check(salvage.Screen == RunScreen.Reward && salvage.Rewards.Count == 3 && salvage.Funds == 25 + 14, "The fight pays an ordinary skirmish reward on top.");
        Ok(salvage.ClaimReward(null));
        Check(salvage.Screen == RunScreen.District && salvage.Alert == 1 && salvage.Completed.Contains(hold.Site), "The contact is secured once, for its usual +1 alert.");
    }

    /// <summary>The first generic contact, by seed then district, that hosts the given pool event.</summary>
    private static (int Seed, int Act, string Site) Locate(string eventId)
    {
        for (int seed = 0; seed < 200; seed++)
        for (int act = 2; act <= RunState.MainActCount; act++)
            foreach (var site in District.Generate(seed, act).Sites.Where(s => s.Kind == SiteKind.Contact && s.Slot == 0))
                if (AtSite(new RunState(seed).SnapshotForSave(), act, s => s == site).EventId == eventId) return (seed, act, site.Id);
        throw new InvalidOperationException($"No seed places the '{eventId}' event; the event pool is unreachable.");
    }

    public static void Lockdown()
    {
        var origin = new RunState(3).SnapshotForSave() with { Screen = RunScreen.District };
        var district = District.Generate(3, 1);
        var hq = district.Headquarters;
        var foothold = district.Sites.First(s => s.Column == 0);

        int[] tiers = [0, 0, 1, 1, 1, 2, 2, 2, 3];
        for (int alert = 0; alert < tiers.Length; alert++)
        {
            var at = RunState.Restore(origin with { Alert = alert });
            Check(at.AlertCap == 8 && at.AlertTier == tiers[alert] && at.Lockdown == (alert == 8), $"Alert {alert} must be tier {tiers[alert]}.");
        }
        Throws<InvalidDataException>(() => RunState.Restore(origin with { Alert = 9 }), "Alert cannot exceed its cap.");
        var silent = new RunState(3, unlockTier: 1).SnapshotForSave() with { Screen = RunScreen.District, Doctrines = ["silence"] };
        Check(RunState.Restore(silent with { Alert = 8 }) is { AlertCap: 10, AlertTier: 2, Lockdown: false } &&
            RunState.Restore(silent with { Alert = 10 }) is { AlertTier: 3, Lockdown: true }, "Radio Silence delays lockdown to alert 10.");
        var martial = new RunState(3, FactionId.Security, 1).SnapshotForSave() with { Screen = RunScreen.District, Doctrines = ["martial"] };
        Check(RunState.Restore(martial with { Alert = 6 }) is { AlertCap: 7, AlertTier: 2, Lockdown: false } &&
            RunState.Restore(martial with { Alert = 7 }) is { AlertTier: 3, Lockdown: true }, "Martial Law brings lockdown to alert 7.");

        // Lockdown closes every block and opens the headquarters, wherever the front line is.
        var locked = RunState.Restore(origin with { Alert = 8, Completed = [foothold.Id] });
        Check(locked.Lockdown && locked.Available.SequenceEqual([hq.Id]), "In lockdown only the headquarters is available.");
        Check(district.Sites.Where(s => !s.IsBoss).All(s => !locked.IsAvailable(s) && !locked.Enter(s.Id).Ok), "Every block is closed during lockdown.");
        Check(!RunState.Restore(origin with { Alert = 7, Completed = [foothold.Id] }).IsAvailable(hq), "One alert short, the headquarters is still out of reach.");
        Ok(locked.Enter(hq.Id));
        var siege = locked.Zone;
        Check(locked.Battle!.Enemies.Select(e => e.Hp).SequenceEqual([siege.Boss.Hp + 12, .. siege.Escort.Select(e => e.Hp + 4), siege.Grunt.Hp + 4]) &&
            locked.Battle.Enemies[0].Definition.Name == hq.Name,
            "A locked-down headquarters fields its boss at +12 HP, its squad at +4 and an extra patrol.");

        var tipping = AtSite(3, SiteKind.Skirmish, alert: 7);
        QuickWin(tipping);
        Ok(tipping.ClaimReward(null));
        Check(tipping.Alert == 8 && tipping.Lockdown && tipping.AlertTier == 3 && tipping.Available.SequenceEqual([hq.Id]),
            "The operation that reaches the cap triggers lockdown.");
        var capped = AtSite(3, SiteKind.RedZone, alert: 7);
        QuickWin(capped);
        Ok(capped.ClaimReward(null));
        Equal(8, capped.Alert, "Alert is clamped at its cap.");
        Ok(tipping.Enter(hq.Id));
        QuickWin(tipping);
        Ok(tipping.ClaimReward(null));
        Ok(tipping.ChooseDoctrine(null));
        Check(tipping.Screen == RunScreen.City && tipping.CompletedActs.SetEquals([1]), "A lockdown headquarters still clears the district.");
        Ok(tipping.StartAct(2));
        Check(tipping.Alert == 0 && !tipping.Lockdown && tipping.AlertTier == 0 && tipping.Completed.Count == 0 && tipping.District.Act == 2 &&
            tipping.Available.All(id => id.StartsWith("d2-0-")), "A new district starts at alert 0 with a fresh board.");

        // Alert tiers scale squads: +2 HP per tier up to two, an extra patrol from tier 2, a tougher boss in lockdown.
        var zone = Zones.For(3, 1);
        int[] Squad(int act, Site site, int tier, params string[] flags)
            => Encounters.Squad(Zones.For(3, act), act, site, new Random(9), tier, flags.ToHashSet()).Select(e => e.Hp).ToArray();
        int[] Plus(IEnumerable<int> hp, int amount) => hp.Select(h => h + amount).ToArray();
        int[] opening = zone.Opening.Select(e => e.Hp).ToArray(), command = [zone.Boss.Hp, .. zone.Escort.Select(e => e.Hp)];
        int grunt = zone.Grunt.Hp + 4;
        Check(Squad(1, foothold, 0).SequenceEqual(opening) && Squad(1, foothold, 1).SequenceEqual(Plus(opening, 2)), "Tier 1 adds 2 HP to every enemy.");
        Check(Squad(1, foothold, 2).SequenceEqual([.. Plus(opening, 4), grunt]) && Squad(1, foothold, 3).SequenceEqual([.. Plus(opening, 4), grunt]),
            "Tier 2 adds 4 HP and one of the zone's rank and file.");
        Check(Squad(1, hq, 0).SequenceEqual(command) && Squad(1, hq, 1).SequenceEqual(Plus(command, 2)) && Squad(1, hq, 2).SequenceEqual([.. Plus(command, 4), grunt]) &&
            Squad(1, hq, 3).SequenceEqual([command[0] + 12, .. Plus(command.Skip(1), 4), grunt]), "Headquarters squads scale the same way, plus 8 boss HP in lockdown.");
        Check(Squad(1, hq, 0, "sabotage").SequenceEqual([command[0] - 10, .. command.Skip(1)]) && Squad(1, foothold, 0, "sabotage").SequenceEqual(opening),
            "Command sabotage removes 10 HP from the district boss only.");
        var late = District.Generate(3, 4);
        var civic = Zones.For(3, 4);
        var prefect = Encounters.Squad(civic, 4, late.Headquarters, new Random(9), 0, new HashSet<string>());
        Check(prefect.Select(e => e.Hp).SequenceEqual([civic.Boss.Hp + 15, .. Plus(civic.Escort.Select(e => e.Hp), 6), civic.Grunt.Hp + 6]) &&
            prefect[0].Name == late.Headquarters.Name && late.Headquarters.Name == civic.Boss.Name,
            "Later districts add rank HP (5 per district for the boss, 2 for the rest) and one more of the rank and file.");
        static int[] Hits(EnemyDef enemy) => enemy.Routine.Where(s => s.Kind is EnemyActionKind.Attack or EnemyActionKind.Push).Select(s => s.Power).ToArray();
        Check(Hits(prefect[1]).SequenceEqual(Plus(Hits(civic.Escort[0]), 1)) && Hits(prefect[0]).SequenceEqual(Plus(Hits(civic.Boss), 1)),
            "From the fourth district attacks hit 1 harder.");

        foreach (var (alert, tier) in new[] { (0, 0), (1, 0), (2, 1), (4, 1), (5, 2) })
        {
            var fight = AtSite(3, SiteKind.Skirmish, alert: alert);
            Check(fight.Battle!.Enemies.Select(e => e.Hp).SequenceEqual(Squad(1, foothold, fight.AlertTier)) && fight.AlertTier == tier,
                $"A run at alert {alert} must field the tier {tier} squad.");
        }
    }
}
