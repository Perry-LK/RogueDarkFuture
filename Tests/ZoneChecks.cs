using FutureDark.Rules;
using static Kit;

/// <summary>Zone types: two per district, their rosters and signature abilities, and each leader's own master of Central Command.</summary>
internal static class ZoneChecks
{
    public static void Catalogue()
    {
        Equal(11, Zones.All.Count, "Ten zone types and Central Command.");
        for (int act = 1; act <= RunState.MainActCount; act++)
        {
            var options = Zones.Variants(act);
            Check(options.Count == 2 && options.All(z => z.Tier == act) && options[0].Layout != options[1].Layout,
                $"District {act} needs two zone types with different ground.");
            var picks = Enumerable.Range(0, 40).Select(seed => Zones.For(seed, act).Id).ToArray();
            Check(picks.Distinct().Count() == 2 && Zones.For(7, act) == Zones.For(7, act), $"A seed fixes district {act}'s zone type, and both types occur.");
        }
        Check(Zones.Variants(RunState.FinaleAct).Single().Id == ZoneId.Command && Enumerable.Range(0, 20).All(seed => Zones.For(seed, RunState.FinaleAct).Id == ZoneId.Command),
            "The last zone is always Central Command.");
        Throws<ArgumentOutOfRangeException>(() => Zones.Variants(0), "There is no district 0.");

        var owner = new Dictionary<string, ZoneId>();
        foreach (var zone in Zones.All.Values.Where(z => z.Id != ZoneId.Command))
        {
            Check(zone.Places.Distinct().Count() >= 8 && zone.Name.Length > 0 && zone.Tagline.Length > 0 && zone.Terrain.Length > 0, $"{zone.Name} needs places and a description.");
            Check(zone.Squads.Length >= 3 && zone.Squads.All(s => s.Length == (zone.Tier == 1 ? 2 : 3)) && zone.Elites.All(s => s.Length == 3) &&
                zone.Escort.Length == 2 && zone.Opening.Length == 2, $"{zone.Name} fields the standard squad sizes for its tier.");
            Check(zone.Boss.Hp >= 48 && zone.Boss.Look is EnemyLook.Boss or EnemyLook.Walker && zone.Boss.Routine.Count(s => s.Kind is EnemyActionKind.Attack or EnemyActionKind.Push) >= 2,
                $"{zone.Name} needs a real boss.");
            foreach (var enemy in zone.Roster)
            {
                Check(!owner.TryGetValue(enemy.Name, out var other) || other == zone.Id, $"{enemy.Name} appears in two zones; every zone has its own enemies.");
                owner[enemy.Name] = zone.Id;
                Check(enemy.Hp > 0 && enemy.Routine.Length > 0 && enemy.Routine.All(step => step.Name.Length > 0), $"{enemy.Name} needs a routine.");
            }
        }
        var abilities = Zones.All.Values.Where(z => z.Id != ZoneId.Command).ToDictionary(z => z.Id, z => z.Roster.ToArray());
        Check(abilities[ZoneId.Shanty].Any(e => e.Routine.Any(s => s.Kind == EnemyActionKind.Pilfer)) &&
            abilities[ZoneId.Sewers].Any(e => e.Movement == EnemyMove.Tunnel) &&
            abilities[ZoneId.Tenements].Any(e => e.Hp < 40 && e.Routine.Any(s => s.Kind == EnemyActionKind.Lockdown)) &&
            abilities[ZoneId.Warehouse].Any(e => e.Spawns is { Name: "Forklift Drone" }) &&
            abilities[ZoneId.Transit].Any(e => e.Routine.Any(s => s.Pattern == AttackPattern.Diagonals)) &&
            abilities[ZoneId.Relay].Any(e => e.Hp < 40 && e.Routine.Any(s => s.Kind == EnemyActionKind.Scramble)) &&
            abilities[ZoneId.Checkpoint].Any(e => e.Movement == EnemyMove.Hold && e.Routine.Any(s => s is { Kind: EnemyActionKind.Attack, Power: 7, Pattern: AttackPattern.Column })) &&
            abilities[ZoneId.Arcology].Any(e => e.Hp < 40 && e.Routine.Any(s => s.Kind == EnemyActionKind.Pilfer) && e.Routine.Any(s => s.Kind == EnemyActionKind.Scramble)) &&
            abilities[ZoneId.Garrison].Any(e => e.Hp < 40 && e.Routine.Any(s => s is { Kind: EnemyActionKind.Attack, Pattern: AttackPattern.Row })) &&
            abilities[ZoneId.Foundry].Any(e => e.Hp < 40 && e.Routine.Any(s => s.Pattern == AttackPattern.Burst)),
            "Every zone type has its own signature ability.");

        // A run's districts take their names, bosses and squads from their zone.
        var run = new RunState(5);
        Ok(run.StartAct(1));
        Check(run.Zone == Zones.For(5, 1) && run.District.Headquarters.Name == run.Zone.Boss.Name &&
            run.District.Sites.Where(s => s.Kind == SiteKind.Skirmish).All(s => run.Zone.Places.Contains(s.Name)), "A district is named after its zone.");
        Ok(run.Enter(run.Available[0]));
        Check(run.Battle!.Board.Zone == run.Zone.Id && run.Battle.Enemies.Select(e => e.Definition.Id).SequenceEqual(run.Zone.Opening.Select(e => e.Id)),
            "The first fight is on the zone's ground against the zone's opening squad.");

        // Central Command: each leader meets a different master.
        var masters = Enum.GetValues<FactionId>().Select(faction => Zones.Nemesis(faction).Boss).ToArray();
        Check(masters.Select(m => m.Id).Distinct().Count() == 4 && masters.All(m => m.Hp >= 60), "Four leaders, four final bosses.");
        foreach (var faction in Enum.GetValues<FactionId>())
        {
            var origin = new RunState(9, faction);
            Ok(origin.StartAct(1));
            var last = RunState.Restore(origin.SnapshotForSave() with { Screen = RunScreen.City, CompletedActs = [1, 2, 3, 4] });
            Ok(last.StartAct(RunState.FinaleAct));
            Ok(last.Enter("finale"));
            var (master, guard) = Zones.Nemesis(faction);
            var first = last.Battle!.Enemies[0].Definition;
            Check(last.Zone.Id == ZoneId.Command && last.Battle.Board.Zone == ZoneId.Command && first.Id == master.Id && first.Name == master.Name &&
                last.Battle.Enemies.Count == 1 + guard.Length, $"{faction} must face {master.Name} at Central Command.");
        }
    }

    public static void Abilities()
    {
        // Scramble: one less AP next round, for one round, and only if the Jammer gets to act.
        var jammer = Zones.Of(ZoneId.Relay).Roster.Single(e => e.Id == "jammer") with { Movement = EnemyMove.Hold };
        var b = Fight(Copies("network", 12), [new Spawn(jammer, new Cell(2, 1))]);
        Check(b.GetIntent(b.Enemies[0]).Label == "SCRAMBLE" && b.RawThreat == 0, "A scramble is forecast and is not damage.");
        End(b);
        Equal(2, b.Ap, "Dead air costs 1 AP next round.");
        End(b);
        Equal(3, b.Ap, "The penalty lasts one round.");
        var quiet = Fight(Deck("jam", "network", "network"), [new Spawn(jammer, new Cell(2, 1))]);
        Play(quiet, "jam", new Cell(2, 1));
        End(quiet);
        Equal(3, quiet.Ap, "A jammed Jammer scrambles nothing.");

        // Pilfer: one fewer card in the next draw.
        var scavenger = Zones.Of(ZoneId.Shanty).Roster.Single(e => e.Id == "scavenger") with { Movement = EnemyMove.Hold };
        b = Fight(Copies("network", 14), [new Spawn(scavenger, new Cell(2, 1))]);
        Check(b.GetIntent(b.Enemies[0]).Label == "PILFER", "A theft is forecast.");
        End(b);
        Equal(5 - 2 + 4, b.Hand.Count, "Strip the wire costs one card of the next draw.");
        b.AssertConservation();

        // Tunnel: a Lurker surfaces anywhere within three cells, through walls and up ledges, and strikes beside HQ.
        var lurker = Zones.Of(ZoneId.Sewers).Roster.Single(e => e.Id == "lurker");
        var maze = new Board();
        foreach (var wall in new[] { new Cell(3, 2), new Cell(2, 2), new Cell(4, 2) }) { maze.Walls.Add(wall); maze.Terrain.Add(wall); }
        maze.Elevation[new Cell(3, 4)] = 2;
        b = Fight(Deck("network"), [new Spawn(lurker, new Cell(3, 1))], board: maze);
        var moves = b.EnemyLegalMoves(b.Enemies[0]);
        Check(moves.Contains(new Cell(3, 4)) && moves.Contains(new Cell(3, 3)) && !moves.Contains(new Cell(3, 2)) && moves.All(c => c.Distance(new Cell(3, 1)) <= 3),
            "A tunneller ignores what lies between, but still needs an open tile within three cells.");
        End(b);
        Check(Board.InBlast(b.CommanderCell, b.Enemies[0].Cell) && b.OrganisationHp == 52, "The Lurker surfaces beside HQ in one move and ambushes it.");

        // New firing patterns: a Walker's pulse and a Rail Runner's diagonals.
        var from = new Cell(3, 3);
        Check(Patterns.Covers(AttackPattern.Burst, 1, from, new Cell(5, 5)) && Patterns.Covers(AttackPattern.Burst, 1, from, new Cell(1, 4)) &&
            !Patterns.Covers(AttackPattern.Burst, 1, from, new Cell(6, 3)), "A burst covers everything within two cells.");
        Check(Patterns.Covers(AttackPattern.Diagonals, 2, from, new Cell(5, 5)) && Patterns.Covers(AttackPattern.Diagonals, 2, from, new Cell(2, 4)) &&
            !Patterns.Covers(AttackPattern.Diagonals, 2, from, new Cell(4, 3)) && !Patterns.Covers(AttackPattern.Diagonals, 2, from, new Cell(6, 6)),
            "Diagonals reach two cells along each diagonal and nowhere else.");

        // A zone's rigs call in the zone's own drones.
        var rig = Zones.Of(ZoneId.Warehouse).Roster.Single(e => e.Id == "dispatch-rig") with
            { Movement = EnemyMove.Hold, Routine = [new(EnemyActionKind.Summon, 1, AttackPattern.Cross, "Roll out")] };
        b = Fight(Deck("network"), [new Spawn(rig, new Cell(3, 1))]);
        End(b);
        Check(b.Enemies.Count == 2 && b.Enemies[1].Definition.Name == "Forklift Drone", "A Dispatch Rig rolls out a Forklift Drone, not a generic one.");
    }
}
