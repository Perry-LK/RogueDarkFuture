using System.Text.Json;
using FutureDark.Rules;
using static Kit;

internal static class SaveChecks
{
    private static string Json(RunSnapshot snapshot) => JsonSerializer.Serialize(snapshot);

    public static void Snapshots()
    {
        string folder = Scratch("saves-v3");
        try
        {
            var store = new RunSaveStore(folder);
            var district = District.Generate(31, 2);
            string[] secured = PathTo(district, district.Headquarters)[..2];
            var fresh = new RunState(31, FactionId.Collective, 2).SnapshotForSave();
            Check(fresh.Version == RunSnapshot.CurrentVersion && RunSnapshot.CurrentVersion == 3 && fresh.Faction == FactionId.Collective, "New saves are version 3.");
            var snapshot = fresh with
            {
                Act = 2, Screen = RunScreen.District, CompletedActs = [1], Completed = secured, Alert = 4, Hp = 37, Funds = 123,
                Doctrines = ["viral", "mobilise"], Supplies = ["emp", "flare"], StoryFlags = ["couriers", "pursuit"],
                Cards = [.. fresh.Cards, new SavedCard(11, "jam", true), new SavedCard(12, "siege", false), new SavedCard(14, "operator", true)],
                Victories = 7, TotalCombos = 9, TotalEnemyCombos = 2, Removals = 2, Refits = 1
            };
            var run = RunState.Restore(snapshot);
            store.Save(run);
            var entry = store.List().Single();
            Check(entry.RunId == run.RunId && entry.Error is null && entry.Snapshot is { Version: 3, Faction: FactionId.Collective, Alert: 4 },
                "A valid save is listed with its snapshot and no error.");
            var loaded = store.Load(run.RunId);
            Equal(Json(snapshot), Json(loaded.SnapshotForSave()), "A restored run must capture the identical checkpoint.");
            Check(loaded.Faction.Id == FactionId.Collective && loaded.Leader.Name == "Wren" && loaded.UnlockTier == 2 && loaded.Act == 2 &&
                loaded.Screen == RunScreen.District, "Faction, tier, district and screen survive.");
            Check(loaded.Doctrines.SequenceEqual(["viral", "mobilise"]) && loaded.Stats[Stat.Corrosion] == 3 && loaded.Stats[Stat.ApPerRound] == 1 &&
                loaded.Stats[Stat.OpeningIntel] == 1, "Doctrines survive and their modifiers are rebuilt on top of the leader's.");
            Check(loaded.Alert == 4 && loaded.AlertTier == 1 && loaded.Completed.SetEquals(secured) && loaded.Available.SequenceEqual(run.Available) &&
                loaded.Available.Count > 0 && loaded.CompletedActs.SetEquals([1]), "Alert and secured territory survive.");
            Check(loaded.Hp == 37 && loaded.Funds == 123 && loaded.Supplies.SequenceEqual(["emp", "flare"]) && loaded.StoryFlags.SetEquals(["couriers", "pursuit"]) &&
                loaded.Victories == 7 && loaded.TotalCombos == 9 && loaded.TotalEnemyCombos == 2, "Resources and history survive.");
            Check(loaded.Deck.Count == 13 && loaded.Deck.Count(c => c.Upgraded) == 2 && loaded.Deck.Single(c => c.Id == 14) is { Upgraded: true, Definition.Id: "operator" },
                "The deck survives card for card.");
            Check(loaded.RemovalPrice == 60 + 2 * 20 && loaded.RefitPrice == 70 + 25, "Vendor price escalation survives.");

            // Entering a site saves its entrance; reloading replays the entry with the same alert tier.
            string next = loaded.Available.First(id => district.Find(id)!.IsFight);
            Ok(loaded.Enter(next));
            int[] squad = loaded.Battle!.Enemies.Select(e => e.Hp).ToArray();
            int[] hand = loaded.Battle.Hand.ToArray();
            End(loaded.Battle);
            store.Save(loaded);
            var replay = store.Load(loaded.RunId);
            Check(replay.Screen == RunScreen.Combat && replay.CurrentSite!.Id == next && replay.Alert == 4 && replay.Battle!.Round == 1 &&
                replay.Battle.Enemies.Select(e => e.Hp).SequenceEqual(squad) && replay.Battle.Hand.SequenceEqual(hand) && replay.Battle.Ap == 4,
                "A fight reloads from its entrance with the same squad, hand and doctrines.");
            Check(store.List().Count == 1, "Saving again reuses the run's slot.");

            // Content that does not belong to the run's faction, or does not exist, is rejected.
            void Rejected(RunSnapshot bad, string why) => Throws<InvalidDataException>(() => RunState.Restore(bad), why);
            Rejected(snapshot with { Cards = [.. snapshot.Cards, new SavedCard(20, "bruiser", false)] }, "Another faction's card must be rejected.");
            Rejected(snapshot with { Doctrines = ["viral", "phalanx"] }, "Another faction's doctrine must be rejected.");
            Rejected(snapshot with { Faction = FactionId.Security }, "A deck cannot change faction.");
            Rejected(snapshot with { Doctrines = ["viral", "viral"] }, "Duplicate doctrines must be rejected.");
            Rejected(snapshot with { Doctrines = ["relic"] }, "Unknown doctrines must be rejected.");
            Rejected(snapshot with { Cards = [.. snapshot.Cards, new SavedCard(21, "nonsense", false)] }, "Unknown cards must be rejected.");
            Rejected(snapshot with { Cards = [.. snapshot.Cards, new SavedCard(11, "pulse", false)] }, "Duplicate card instances must be rejected.");
            Rejected(snapshot with { Cards = snapshot.Cards[..7] }, "A deck below the minimum must be rejected.");
            Rejected(snapshot with { Supplies = ["emp", "flare", "shield", "charge"] }, "More supplies than slots must be rejected.");
            Rejected(snapshot with { Supplies = ["relic"] }, "Unknown supplies must be rejected.");
            Rejected(snapshot with { Hp = 65 }, "HP above the maximum must be rejected.");
            Rejected(snapshot with { Hp = 0 }, "A dead run cannot be restored.");
            Rejected(snapshot with { Alert = 9 }, "Alert above the cap must be rejected.");
            Rejected(snapshot with { Alert = -1 }, "Negative alert must be rejected.");
            Rejected(snapshot with { Version = 2 }, "Older versions must be rejected.");
            Rejected(snapshot with { Version = 4 }, "Newer versions must be rejected.");
            Rejected(snapshot with { Faction = (FactionId)9 }, "Unknown factions must be rejected.");
            Rejected(snapshot with { Completed = ["d1-0-1"] }, "Operations from another district must be rejected.");
            Rejected(snapshot with { ReplaySite = "d2-nowhere" }, "An unknown replay site must be rejected.");
            Rejected(snapshot with { ReplaySite = district.Headquarters.Id }, "A replay site that is not open must be rejected.");
            Rejected(snapshot with { StoryFlags = ["relic"] }, "Unknown story flags must be rejected.");
            foreach (var screen in new[] { RunScreen.Combat, RunScreen.Reward, RunScreen.Event, RunScreen.Vendor, RunScreen.Complete, RunScreen.Defeat })
                Rejected(snapshot with { Screen = screen }, $"A checkpoint cannot be taken on the {screen} screen.");
            Rejected(snapshot with { Screen = RunScreen.Doctrine }, "A doctrine decision needs its district cleared.");
            Check(RunState.Restore(snapshot with { Screen = RunScreen.City }).Screen == RunScreen.City, "City checkpoints are valid.");
            Check(RunState.Restore(snapshot with { Screen = RunScreen.Doctrine, CompletedActs = [1, 2] }).Screen == RunScreen.Doctrine, "Doctrine checkpoints are valid.");
            var doomed = RunState.Restore(snapshot with { Hp = 1 });
            Ok(doomed.Enter(next));
            while (doomed.Battle!.Phase != Phase.Defeat) End(doomed.Battle);
            Throws<InvalidOperationException>(() => doomed.SnapshotForSave(), "A lost run has no checkpoint.");
            Throws<InvalidOperationException>(() => store.Save(doomed), "A lost run cannot be saved.");
        }
        finally { Cleanup(folder); }
    }

    public static void Legacy()
    {
        string folder = Scratch("legacy");
        try
        {
            string runs = Path.Combine(folder, "runs");
            var store = new RunSaveStore(runs);
            var current = new RunState(8, FactionId.Syndicate);
            store.Save(current);

            // A version 2 file as the previous build wrote it: relics, an available list, a replay node, no faction.
            string legacyId = Guid.NewGuid().ToString("N");
            File.WriteAllText(Path.Combine(runs, legacyId + ".json"), $$"""
                {
                  "Version": 2, "UnlockTier": 1, "StoryFlags": ["couriers"], "RunId": "{{legacyId}}", "Seed": 8, "Act": 1, "Hp": 51, "Funds": 90,
                  "Screen": 1,
                  "Cards": [{"Id":1,"DefinitionId":"runner","Upgraded":false},{"Id":2,"DefinitionId":"runner","Upgraded":false},{"Id":3,"DefinitionId":"pulse","Upgraded":false},
                    {"Id":4,"DefinitionId":"pulse","Upgraded":false},{"Id":5,"DefinitionId":"pulse","Upgraded":false},{"Id":6,"DefinitionId":"network","Upgraded":false},
                    {"Id":7,"DefinitionId":"network","Upgraded":false},{"Id":8,"DefinitionId":"network","Upgraded":false},{"Id":9,"DefinitionId":"recon","Upgraded":false},
                    {"Id":10,"DefinitionId":"march","Upgraded":true}],
                  "Relics": ["capacitor", "triage"], "Supplies": ["shield"], "Completed": ["entry", "a1"], "CompletedActs": [],
                  "Available": ["b1", "b2"], "Current": "a1", "ReplayNode": null,
                  "TotalCombos": 3, "TotalEnemyCombos": 1, "Victories": 2, "Removals": 0
                }
                """);
            string garbageId = Guid.NewGuid().ToString("N");
            File.WriteAllText(Path.Combine(runs, garbageId + ".json"), "{ not json");
            File.WriteAllText(Path.Combine(runs, "notes.json"), "null");

            var entries = store.List();
            Equal(3, entries.Count, "Every run file is listed; foreign files never occupy a slot.");
            var legacy = entries.Single(e => e.RunId == legacyId);
            Check(legacy.Snapshot is null && legacy.Error is not null && legacy.Error.Contains("version"), "A version 2 save is listed as unreadable, with the reason.");
            Check(entries.Single(e => e.RunId == garbageId) is { Snapshot: null, Error: not null } &&
                entries.All(e => e.RunId != "notes"), "Corrupt run files are listed as unreadable; foreign files are ignored.");
            Check(entries.Single(e => e.RunId == current.RunId) is { Error: null, Snapshot.Faction: FactionId.Syndicate }, "Readable saves are unaffected by their neighbours.");
            Throws<InvalidDataException>(() => store.Load(legacyId), "Loading a version 2 save fails cleanly.");
            Throws<JsonException>(() => store.Load(garbageId), "Loading a corrupt save reports the parse failure.");
            Throws<InvalidDataException>(() => store.Load("notes"), "Only run identities can be loaded.");
            store.Delete(legacyId);
            store.Delete(garbageId);
            Check(store.List().Count == 1 && store.Load(current.RunId).Funds == 100, "Unreadable slots can be cleared without touching the others.");

            // A version 1 profile has no leader records and must still load.
            string profilePath = Path.Combine(folder, "progress.json");
            string awarded = Guid.NewGuid().ToString("N");
            File.WriteAllText(profilePath, $$"""{ "Version": 1, "Experience": 150, "AwardedRuns": ["{{awarded}}"], "Tier": 2 }""");
            var progress = new ProgressStore(profilePath);
            var old = progress.Load();
            Check(old.Version == ProgressProfile.CurrentVersion && ProgressProfile.CurrentVersion == 2 && old.Experience == 150 && old.Tier == 2 &&
                old.AwardedRuns.SequenceEqual([awarded]), "A version 1 profile keeps its XP and settled runs.");
            Check(old.Leaders.Count == 0 && Enum.GetValues<FactionId>().All(f => old.Record(f) == new LeaderRecord()), "It starts with empty leader records.");

            // Victory: the finale is won by a Collective run that cleared all five districts.
            var winner = AtSite(new RunState(4, FactionId.Collective).SnapshotForSave() with { Victories = 3 }, RunState.FinaleAct, site => site.IsBoss);
            Throws<InvalidOperationException>(() => progress.Award(winner), "A run still in progress settles nothing.");
            QuickWin(winner);
            Ok(winner.ClaimReward(null));
            Equal(RunScreen.Complete, winner.Screen, "The finale completes the run.");
            var won = progress.Award(winner);
            Check(won.Earned == 160 && won.Profile.Experience == 310, "Victory XP (4 wins, 5 districts, completion bonus = 162) is capped at 160.");
            Check(won.Profile.Record(FactionId.Collective) == new LeaderRecord(1, 1, 5), "The winning leader records one run, one victory, five districts.");
            var again = progress.Award(winner);
            Check(again.Earned == 0 && again.Profile.Record(FactionId.Collective) == new LeaderRecord(1, 1, 5) && again.Profile.Experience == won.Profile.Experience,
                "Settling the same run twice changes nothing.");

            // Defeats: a second Collective run and a Security run.
            RunState Lost(FactionId faction, int districts)
            {
                var run = RunState.Restore(new RunState(4, faction).SnapshotForSave() with { Hp = 1, CompletedActs = Enumerable.Range(1, districts).ToArray() });
                Ok(run.StartAct(districts + 1));
                Ok(run.Enter(run.Available[0]));
                while (run.Battle!.Phase != Phase.Defeat) End(run.Battle);
                return run;
            }
            var fallen = Lost(FactionId.Collective, 2);
            var afterFall = progress.Award(fallen);
            Check(afterFall.Earned == 36 && afterFall.Profile.Record(FactionId.Collective) == new LeaderRecord(2, 1, 5),
                "A later defeat adds a run but never lowers the best district count or the victories.");
            var officer = Lost(FactionId.Security, 3);
            Ok(officer.FinishBattle());
            Equal(RunScreen.Defeat, officer.Screen, "A lost fight ends the run.");
            var afterOfficer = progress.Award(officer);
            Check(afterOfficer.Earned == 54 && afterOfficer.Profile.Record(FactionId.Security) == new LeaderRecord(1, 0, 3) &&
                afterOfficer.Profile.Record(FactionId.Collective) == new LeaderRecord(2, 1, 5), "Each leader keeps its own record.");
            Check(progress.Award(officer).Earned == 0 && progress.Award(fallen).Earned == 0, "Neither defeat can be settled twice.");

            var stored = new ProgressStore(profilePath).Load();
            Check(stored.Version == 2 && stored.Experience == 150 + 160 + 36 + 54 && stored.AwardedRuns.Length == 4 && stored.Leaders.Count == 2 &&
                stored.Record(FactionId.Collective) == new LeaderRecord(2, 1, 5) && stored.Record(FactionId.Security) == new LeaderRecord(1, 0, 3) &&
                stored.Record(FactionId.Resistance) == new LeaderRecord() && stored.Record(FactionId.Syndicate) == new LeaderRecord(),
                "The upgraded profile is written back as version 2 with per-leader records.");
            string invalid = Path.Combine(folder, "invalid-leader.json"), newer = Path.Combine(folder, "newer.json");
            File.WriteAllText(invalid, """{ "Version": 2, "Experience": 10, "AwardedRuns": [], "Leaders": { "Pirates": { "Runs": 1, "Victories": 0, "BestDistricts": 0 } } }""");
            Throws<InvalidDataException>(() => new ProgressStore(invalid).Load(), "A record for an unknown leader is invalid.");
            File.WriteAllText(newer, """{ "Version": 3, "Experience": 10, "AwardedRuns": [] }""");
            Throws<InvalidDataException>(() => new ProgressStore(newer).Load(), "A profile from a newer build is not silently accepted.");
        }
        finally { Cleanup(folder); }
    }

    public static void AtomicWrites()
    {
        string folder = Scratch("atomic");
        try
        {
            var store = new RunSaveStore(folder);
            var run = new RunState(2);
            store.Save(run);
            string slot = Path.Combine(folder, run.RunId + ".json");

            // Something else holding the slot for a moment, as scanners and sync clients do, may only delay the save.
            var held = new FileStream(slot, FileMode.Open, FileAccess.Read, FileShare.None);
            var release = Task.Run(() => { Thread.Sleep(60); held.Dispose(); });
            store.Save(run);
            release.Wait();
            Check(store.Load(run.RunId).RunId == run.RunId && !Directory.EnumerateFiles(folder, "*.tmp").Any(),
                "A save over a briefly held slot must succeed and clean up after itself.");

            // A slot that stays locked is an error the caller sees; the old save and the folder stay intact.
            string before = File.ReadAllText(slot);
            bool refused = false;
            using (new FileStream(slot, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { store.Save(run); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { refused = true; }
            }
            Check(refused, "A save over a locked slot must fail rather than hang or pretend.");
            Check(File.ReadAllText(slot) == before && !Directory.EnumerateFiles(folder, "*.tmp").Any() && store.List().Single().Error is null,
                "A refused save leaves the previous checkpoint readable and no temporary file behind.");
        }
        finally { Cleanup(folder); }
    }
}
