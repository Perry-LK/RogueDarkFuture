int failures = 0, passed = 0;
var tests = new (string Name, Action Test)[]
{
    ("out-of-range attacks do not damage the organisation", CoreChecks.OrganisationDamage),
    ("commander and troops interleave cards, moves and attacks against committed threats", NewSystemsChecks.CommanderOrders),
    ("forward deployment and field relays persist until disrupted", NewSystemsChecks.ForwardDeploymentAndRelays),
    ("fuel cells chain, caches and uplinks reward position, and ledges turn shoves into falls", NewSystemsChecks.Environment),
    ("every district has two zone types with their own enemies, and each leader has their own final boss", ZoneChecks.Catalogue),
    ("zone signature abilities scramble AP, pilfer draws, tunnel, pulse and summon as described", ZoneChecks.Abilities),
    ("each recipient independently consumes block and receives full attack", CoreChecks.IndependentBlock),
    ("non-attacks do not damage and enemy guard persists through routines", CoreChecks.Routines),
    ("defeated cards stay unavailable; next combat resets troops and upgrades", CoreChecks.TroopLifecycle),
    ("overflow, reshuffles and exhausted piles conserve unique instances", CoreChecks.DrawLifecycle),
    ("mandatory discard uses min(2, hand), preserves retained cards and rejects duplicates", CoreChecks.Discards),
    ("invalid commands cannot spend AP, deploy twice or replay resolution", CoreChecks.InvalidCommands),
    ("knight movement jumps obstacles but rejects holes and denied destinations", CoreChecks.Movement),
    ("ordered attacks hit all covered enemies and skip killed targets", CoreChecks.MultiTarget),
    ("intel appears and expires without leaking hidden upcoming details", CoreChecks.Intel),
    ("raw danger warning switches exactly at 25 percent regardless of block", CoreChecks.DangerBoundary),
    ("ordinary and fully guarded attacks never emit a combo effect", CoreChecks.NoFalseCombos),
    ("recon + marksman produces Ghost Signal on positive damage", CoreChecks.GhostSignal),
    ("Forced March requires two actual Runner moves to produce Momentum", CoreChecks.Momentum),
    ("exposure and coordinated strike combine into Kill Circuit", CoreChecks.KillCircuit),
    ("distinct combos stack; temporary strike and intel expire on schedule", CoreChecks.StackedCombos),
    ("temporary board effects last exactly their stated enemy phases", CoreChecks.TileExpiry),
    ("organisation defeat stops later enemies immediately", CoreChecks.ImmediateDefeat),
    ("district operations, rewards, healing and upgrades are applied once", ExpansionChecks.RunProgression),
    ("long campaigns for every faction reach a terminal outcome without getting stuck", ExpansionChecks.Campaign),
    ("enemy movement is committed and denying its destination can save the commander", ExpansionChecks.CommittedMovement),
    ("commander forecasts and hazard displacement match their committed resolution", ExpansionChecks.CommandAndHazard),
    ("shield formation breaks on jam and precision depends on its spotter", ExpansionChecks.EnemyCombos),
    ("reinforcements wait until next round and obey blocked landing zones", ExpansionChecks.Reinforcements),
    ("marks, corrosion, detonation and displacement produce correct action combinations", ExpansionChecks.ActionCombos),
    ("supply limits, amplification, recovery and exhaustion conserve resources", ExpansionChecks.Supplies),
    ("the whole card pool, every supply and every leader ability resolve with real numbers", ExpansionChecks.CardPool),
    ("seeded districts, vendor purchases, refits and removal obey economic invariants", ExpansionChecks.Economy),
    ("district terrain remains connected and cover blocks then opens troop fire", NewSystemsChecks.Terrain),
    ("height and persistent hazards damage board units independently of organisation HP", NewSystemsChecks.HeightDamage),
    ("XP unlocks are idempotent and three autosave slots preserve frozen reward pools", NewSystemsChecks.ProgressAndSlots),
    ("linked narrative choices persist and change later district encounters", NewSystemsChecks.Narrative),
    ("manual saves use unique run identities and restore deterministic room-entry state", ExpansionChecks.Saves),
    ("content lint passes and every faction pool, tier pack and event reference resolves", ContentChecks.Lint),
    ("factions start with their own deck, supplies and leader passives", FactionChecks.Starters),
    ("leader abilities resolve, validate targets, recharge on schedule and cost no AP", FactionChecks.Abilities),
    ("doctrine modifiers apply in combat exactly as their boon and cost state", DoctrineChecks.Stats),
    ("doctrine offers are deterministic, exclude owned doctrines, clamp HP and survive a reload", DoctrineChecks.Offers),
    ("operations boards are deterministic, connected and carry every required site", DistrictChecks.Generation),
    ("sites open beside secured territory and alert tracks every kind of operation", DistrictChecks.Alert),
    ("lockdown leaves only the headquarters, alert tiers scale squads and reset per district", DistrictChecks.Lockdown),
    ("new pieces move, fire and project auras as their definitions say", CardChecks.Pieces),
    ("new faction cards resolve exactly as their text states", CardChecks.Cards),
    ("bounties are held by the fight and paid into run funds on victory only", CardChecks.Bounty),
    ("field engineers repair within limits and the new supplies resolve", CardChecks.EngineerAndSupplies),
    ("version 3 saves round-trip faction, doctrines and alert and reject foreign content", SaveChecks.Snapshots),
    ("legacy saves and profiles load safely and leader records settle exactly once", SaveChecks.Legacy),
    ("atomic saves ride out a briefly held slot, fail on a locked one and leave no temporary files", SaveChecks.AtomicWrites)
};

// Any argument is a case-insensitive name filter. Helpers live in Kit: a function declared here would shadow it in every file.
foreach (var (name, test) in tests)
{
    if (args.Length > 0 && !args.Any(arg => name.Contains(arg, StringComparison.OrdinalIgnoreCase))) continue;
    try { test(); Console.WriteLine($"PASS {name}"); passed++; }
    catch (Exception error) { Console.Error.WriteLine($"FAIL {name}\n{error}"); failures++; }
}
Console.WriteLine($"{passed} passed; {failures} failed.");
return failures == 0 && passed > 0 ? 0 : 1;
