namespace FutureDark.Rules;

public enum ZoneId { Shanty, Sewers, Tenements, Warehouse, Transit, Relay, Checkpoint, Arcology, Garrison, Foundry, Command }

/// <summary>How a zone's ground rises. Every layout has a second level to climb to.</summary>
public enum Layout { Terraces, Channel, Courtyard, Docks, Platforms, Mound, Steps, Mezzanine, Trenches, Gantry, Citadel }

/// <summary>
/// One kind of place a district can be. Each tier of the city has two; a run's seed picks one, so the same district
/// plays as a shanty town in one campaign and a sewer network in the next. Tiers grow more militarised toward the centre.
/// </summary>
public sealed record ZoneDef(ZoneId Id, int Tier, string Name, string Tagline, string Terrain, Layout Layout,
    int Walls, int Cover, int Fuel, int Hazards, string[] Places, EnemyDef Boss, EnemyDef Grunt,
    EnemyDef[] Opening, EnemyDef[][] Squads, EnemyDef[][] Elites, EnemyDef[] Escort)
{
    /// <summary>Every distinct enemy that can appear here, boss included.</summary>
    public IEnumerable<EnemyDef> Roster => Squads.Concat(Elites).SelectMany(s => s).Concat(Opening).Concat(Escort).Append(Grunt).Append(Boss)
        .Concat(new[] { Boss.Spawns }.OfType<EnemyDef>()).Concat(Squads.Concat(Elites).SelectMany(s => s).Select(e => e.Spawns).OfType<EnemyDef>())
        .DistinctBy(e => e.Id);
}

public static class Zones
{
    private static EnemyStep S(EnemyActionKind kind, int power, AttackPattern pattern, string name) => new(kind, power, pattern, name);
    private const EnemyActionKind Attack = EnemyActionKind.Attack, Guard = EnemyActionKind.Reinforce, Rest = EnemyActionKind.Rest;
    private const AttackPattern Cross = AttackPattern.Cross, Near = AttackPattern.Adjacent, Column = AttackPattern.Column, Row = AttackPattern.Row;

    /// <summary>A themed unit built on a shared archetype: same routine shape, its own name, look and step names.</summary>
    private static EnemyDef Like(EnemyDef archetype, string id, string name, EnemyLook look, params string[] steps) => archetype with
    {
        Id = id, Name = name, Look = look,
        Routine = archetype.Routine.Select((step, i) => i < steps.Length ? step with { Name = steps[i] } : step).ToArray()
    };

    private static EnemyDef Swarm(string id, string name, EnemyLook look, int hp = 7)
        => Like(Content.ResponseDrone, id, name, look) with { Hp = hp };

    // ---- Tier 1: the outer blocks. Gangs and scavengers; nobody here has a uniform. ----

    private static ZoneDef Shanty()
    {
        var tough = Like(Content.Patrol, "tough", "Gang Tough", EnemyLook.Thug, "Pipe swing", "Scrap shield", "Pipe swing", "Catch breath");
        var lookout = Like(Content.Spotter, "lookout", "Rooftop Lookout", EnemyLook.Scout, "Whistle", "Zip gun", "Duck down");
        var shooter = Like(Content.Sniper, "shooter", "Tin-Roof Shooter", EnemyLook.Marksman, "Line it up", "Long shot", "Reload");
        var bruiser = Like(Content.Enforcer, "scrap-bruiser", "Scrap Bruiser", EnemyLook.Brute, "Door for a shield", "Sledge", "Wheeze");
        var firebug = Like(Content.Controller, "firebug", "Firebug", EnemyLook.Bomber, "Molotov", "Burning rag", "Soak a new one");
        var boss = Like(Content.Commander, "gang-boss", "Block Boss", EnemyLook.Officer, "Shout orders", "Sawn-off", "Hide behind the crew");
        // Signature: the Scavenger does no real damage. It takes your next card instead.
        var scavenger = new EnemyDef("scavenger", "Scavenger", 12,
        [
            S(EnemyActionKind.Pilfer, 1, Cross, "Strip the wire"), S(Attack, 3, Cross, "Shiv"), S(Rest, 0, Cross, "Count the take")
        ], Movement: EnemyMove.Diagonal) { Look = EnemyLook.Scavenger };
        var queen = new EnemyDef("mother-rust", "Mother Rust", 48,
        [
            S(EnemyActionKind.Command, 2, Row, "Rally the alleys"), S(Attack, 8, Column, "Scrap cannon"), S(EnemyActionKind.Pilfer, 1, Cross, "Take her tithe"),
            S(Attack, 9, Cross, "Make an example"), S(Rest, 0, Cross, "Count heads")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss };
        return new(ZoneId.Shanty, 1, "Shanty Town", "Tarps, tin and stolen power. The gangs run it by the alley.",
            "Stilted shacks climb one flank. Scrap cover everywhere; Scavengers cut your next draw.", Layout.Terraces, 1, 3, 2, 1,
            ["Rust market", "Tarp row", "Stilt street", "Wire alley", "Burnt lot", "Water queue", "Scrap yard", "Dog track"],
            queen, tough, [tough, lookout], [[lookout, shooter], [bruiser, tough], [firebug, scavenger]], [[boss, bruiser, scavenger]], [bruiser, lookout]);
    }

    private static ZoneDef Sewers()
    {
        var smuggler = Like(Content.Patrol, "smuggler", "Sump Smuggler", EnemyLook.Thug, "Boat hook", "Crate lid", "Boat hook", "Bail water");
        var watcher = Like(Content.Spotter, "drain-watcher", "Drain Watcher", EnemyLook.Scout, "Lamp signal", "Flare pistol", "Wade back");
        var piper = Like(Content.Sniper, "pipe-sniper", "Pipe Sniper", EnemyLook.Marksman, "Sight down the pipe", "Bolt gun", "Crank");
        var thrower = Like(Content.Controller, "sludge", "Sludge Thrower", EnemyLook.Bomber, "Toxic spill", "Sludge hose", "Refill the tank");
        var brute = Like(Content.Pusher, "sluice-brute", "Sluice Brute", EnemyLook.Brute, "Wash them back", "Valve wrench", "Drip");
        // Signature: Lurkers tunnel. Walls and ledges do not slow them, so HQ is never out of reach.
        var lurker = new EnemyDef("lurker", "Tunnel Lurker", 11,
        [
            S(Attack, 4, Near, "Ambush"), S(Rest, 0, Near, "Go under")
        ], Movement: EnemyMove.Tunnel) { Look = EnemyLook.Lurker };
        var king = new EnemyDef("sump-king", "The Sump King", 48,
        [
            S(EnemyActionKind.Hazard, 4, Cross, "Open the sluice"), S(Attack, 8, Cross, "Drowning hook"), S(EnemyActionKind.Summon, 1, Cross, "Call the swarm"),
            S(Attack, 9, Near, "Crush"), S(Rest, 0, Cross, "Sink back")
        ], EnemyRole.Controller, EnemyMove.Step) { Look = EnemyLook.Boss, Spawns = Swarm("rat-swarm", "Rat Swarm", EnemyLook.Lurker, 6) };
        return new(ZoneId.Sewers, 1, "Sewer Network", "Under the blocks the water never stops, and things have learned to live in it.",
            "Raised walkways flank a flooded channel thick with toxic runoff. Lurkers surface anywhere within three cells.", Layout.Channel, 1, 1, 1, 3,
            ["Overflow nine", "Pump hall", "Dry canal", "Grate junction", "Storm drain", "Settling tank", "Service culvert", "Sluice gate"],
            king, smuggler, [smuggler, watcher], [[watcher, piper], [smuggler, lurker], [thrower, brute]], [[brute, lurker, lurker]], [thrower, lurker]);
    }

    // ---- Tier 2: the foundry belt. Organised, dug in, still civilian. ----

    private static ZoneDef Tenements()
    {
        var militia = Like(Content.Patrol, "militia", "Block Militia", EnemyLook.Thug, "Shotgun", "Mattress barricade", "Shotgun", "Reload");
        var warden = Like(Content.Enforcer, "door-warden", "Door Warden", EnemyLook.Shield, "Brace the door", "Battering ram", "Lean on it");
        var marksman = Like(Content.Sniper, "balcony", "Balcony Marksman", EnemyLook.Marksman, "Pick a window", "Hunting rifle", "Work the bolt");
        var spotter = Like(Content.Spotter, "stairwell", "Stairwell Spotter", EnemyLook.Scout, "Call the floor", "Pistol", "Next landing");
        var captain = Like(Content.Commander, "block-captain", "Block Captain", EnemyLook.Officer, "All floors", "Revolver", "Fall back inside");
        // Signature: Barricaders seal the ground around them, turning streets into dead ends.
        var barricader = new EnemyDef("barricader", "Barricader", 18,
        [
            S(EnemyActionKind.Lockdown, 0, Cross, "Seal the stairwell"), S(Attack, 4, Cross, "Nail gun"), S(Guard, 3, Cross, "Brace")
        ], Movement: EnemyMove.Step) { Look = EnemyLook.Tech };
        var super = new EnemyDef("superintendent", "The Superintendent", 48,
        [
            S(EnemyActionKind.Lockdown, 0, Cross, "Seal the block"), S(Attack, 8, Column, "Stairwell fire"), S(EnemyActionKind.Command, 2, Near, "Every floor"),
            S(Attack, 9, Cross, "Eviction"), S(Rest, 0, Cross, "Check the locks")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss };
        return new(ZoneId.Tenements, 2, "Fortified Housing Block", "Forty floors that stopped trusting the street. Every door is a gate.",
            "Balconies and rooftops line both sides of the courtyard. Shield walls hold the doors while Barricaders seal the ground.", Layout.Courtyard, 3, 2, 1, 1,
            ["Stairwell C", "Laundry court", "Block nine lobby", "Rooftop garden", "Bin store", "Generator yard", "Playground", "Lift lobby"],
            super, militia, [militia, spotter], [[spotter, marksman, warden], [captain, militia, marksman], [barricader, warden, militia], [barricader, spotter, militia]],
            [[captain, marksman, barricader], [warden, warden, marksman]], [warden, marksman]);
    }

    private static ZoneDef Warehouse()
    {
        var hand = Like(Content.Patrol, "yard-hand", "Yard Hand", EnemyLook.Thug, "Crowbar", "Pallet cover", "Crowbar", "Smoke break");
        var loader = Like(Content.Pusher, "loader", "Exo Loader", EnemyLook.Loader, "Shove the stack", "Hydraulic fist", "Recharge");
        var forklift = Swarm("forklift", "Forklift Drone", EnemyLook.Drone, 8);
        var rig = Like(Content.Reinforcer, "dispatch-rig", "Dispatch Rig", EnemyLook.Rig, "Boot the line", "Queue the order", "Roll out a drone", "Bolt thrower") with { Spawns = forklift };
        var torch = Like(Content.Controller, "torch", "Torch Cutter", EnemyLook.Bomber, "Cut the fuel line", "Cutting arc", "Swap the tank");
        var foreman = Like(Content.Commander, "foreman", "Shift Foreman", EnemyLook.Officer, "Double time", "Rivet gun", "Behind the crates");
        var quarter = new EnemyDef("quartermaster", "The Quartermaster", 48,
        [
            S(EnemyActionKind.Summon, 1, Cross, "Night shift"), S(Attack, 7, Column, "Rivet storm"), S(EnemyActionKind.Hazard, 4, Cross, "Cut the lines"),
            S(EnemyActionKind.Push, 6, Near, "Crane swing"), S(Rest, 0, Cross, "Check the manifest")
        ], EnemyRole.Reinforcer, EnemyMove.Step) { Look = EnemyLook.Boss, Spawns = forklift };
        return new(ZoneId.Warehouse, 2, "Abandoned Warehouse", "The freight still moves. Nobody will say who is paying for it.",
            "Container stacks, a raised loading dock and far too much stored fuel. Loaders shove; rigs keep rolling out drones.", Layout.Docks, 3, 2, 4, 1,
            ["Bay fourteen", "Cold store", "Freight gantry", "Pallet maze", "Loading apron", "Bonded cage", "Rail spur", "Sorting floor"],
            quarter, hand, [hand, hand], [[torch, loader, hand], [rig, hand, hand], [foreman, loader, hand], [rig, torch, hand]],
            [[torch, loader, rig], [foreman, loader, loader]], [loader, torch]);
    }

    // ---- Tier 3: the signal ward. Police and technicians. ----

    private static ZoneDef Transit()
    {
        var officer = Like(Content.Patrol, "transit-officer", "Transit Officer", EnemyLook.Standard, "Baton charge", "Riot visor", "Baton charge", "Radio in");
        var spotter = Like(Content.Spotter, "platform-spotter", "Platform Spotter", EnemyLook.Scout, "Tag the passenger", "Service pistol", "Check the board");
        var marksman = Like(Content.Sniper, "overpass", "Overpass Marksman", EnemyLook.Marksman, "Track the target", "Carbine", "Fresh magazine");
        var dispatcher = Like(Content.Commander, "dispatcher", "Dispatcher", EnemyLook.Officer, "All units", "Sidearm", "Lock the booth");
        // Signatures: Rail Runners vault like knights and cut along diagonals; turrets rake an entire row.
        var runner = new EnemyDef("rail-runner", "Rail Runner", 15,
        [
            S(Attack, 5, AttackPattern.Diagonals, "Platform sweep"), S(Rest, 0, Cross, "Catch breath"),
            S(Attack, 5, AttackPattern.Diagonals, "Platform sweep"), S(Guard, 3, Cross, "Vault the barrier")
        ], Movement: EnemyMove.Knight) { Look = EnemyLook.Runner };
        var turret = new EnemyDef("platform-turret", "Platform Turret", 18,
        [
            S(Attack, 5, Row, "Lane fire"), S(Rest, 0, Row, "Cooling")
        ]) { Look = EnemyLook.Turret };
        var master = new EnemyDef("stationmaster", "The Stationmaster", 52,
        [
            S(EnemyActionKind.Command, 2, Row, "All lines"), S(Attack, 8, Row, "Express service"), S(Guard, 4, Cross, "Signal stop"),
            S(Attack, 9, AttackPattern.Diagonals, "Level crossing"), S(Rest, 0, Cross, "Check the timetable")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss };
        return new(ZoneId.Transit, 3, "Transit Hub", "The trains stopped. The transit police did not.",
            "Two platforms face each other across live track. Turrets rake whole rows; Rail Runners vault and strike along diagonals.", Layout.Platforms, 2, 2, 2, 3,
            ["Platform four", "Ticket hall", "Signal box", "Depot shed", "Underpass", "Turnstile row", "Freight siding", "Concourse"],
            master, officer, [officer, spotter], [[spotter, marksman, officer], [dispatcher, officer, runner], [turret, runner, officer], [turret, spotter, marksman]],
            [[dispatcher, runner, runner], [turret, turret, marksman]], [runner, turret]);
    }

    private static ZoneDef Relay()
    {
        var guard = Like(Content.Patrol, "signal-guard", "Signal Guard", EnemyLook.Standard, "Carbine burst", "Ballistic panel", "Carbine burst", "Report in");
        var spotter = Like(Content.Spotter, "dish-spotter", "Dish Spotter", EnemyLook.Scout, "Paint target", "Tagged burst", "Retune");
        var sniper = Like(Content.Sniper, "mast-sniper", "Mast Sniper", EnemyLook.Marksman, "Acquire", "Rail shot", "Recharge coil");
        var tech = Like(Content.Engineer, "relay-tech", "Relay Technician", EnemyLook.Tech, "Patch them up", "Arc tool", "Reroute power");
        var hunter = Swarm("hunter", "Hunter Drone", EnemyLook.Drone, 8);
        var rack = Like(Content.Reinforcer, "drone-rack", "Drone Rack", EnemyLook.Rig, "Spin up", "Calibrate", "Launch hunter", "Point defence") with { Spawns = hunter };
        // Signature: Jammers attack your turn, not your pieces.
        var jammer = new EnemyDef("jammer", "Signal Jammer", 15,
        [
            S(EnemyActionKind.Scramble, 1, Cross, "Dead air"), S(Attack, 3, Cross, "Sidearm"), S(Guard, 3, Cross, "Retune")
        ], Movement: EnemyMove.Diagonal) { Look = EnemyLook.Jammer };
        var listener = new EnemyDef("listener", "The Listener", 52,
        [
            S(EnemyActionKind.Scramble, 1, Cross, "White noise"), S(Attack, 8, Column, "Triangulate"), S(EnemyActionKind.Command, 2, Near, "Relay orders"),
            S(Attack, 8, Cross, "Broadcast"), S(Rest, 0, Cross, "Listen")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss };
        return new(ZoneId.Relay, 3, "Relay Station", "Every word in the city passes through here. Somebody is always listening.",
            "A mast hill commands one flank. Jammers cost you AP next round; spotters and snipers work as a pair.", Layout.Mound, 2, 2, 2, 2,
            ["Antenna row", "Switch room", "Dead broadcast", "Camera nest", "Listening post", "Cable trench", "Dish farm", "Signal trench"],
            listener, guard, [guard, spotter], [[spotter, sniper, guard], [jammer, guard, sniper], [rack, tech, guard], [jammer, spotter, tech]],
            [[jammer, sniper, rack], [jammer, jammer, tech]], [jammer, sniper]);
    }

    // ---- Tier 4: the civic spire. Riot lines and private armies. ----

    private static ZoneDef Checkpoint()
    {
        var constable = Like(Content.Patrol, "constable", "Riot Constable", EnemyLook.Standard, "Baton round", "Lock shields", "Baton round", "Hold the line");
        var shield = Like(Content.Enforcer, "shield-line", "Shield Line", EnemyLook.Shield, "Testudo", "Shield bash", "Rotate the rank");
        var driver = Like(Content.Pusher, "riot-driver", "Riot Driver", EnemyLook.Loader, "Drive them back", "Shock baton", "Recharge");
        var gas = Like(Content.Controller, "gas", "Gas Grenadier", EnemyLook.Bomber, "Gas canister", "Launcher", "Load canister");
        var adjutant = Like(Content.Commander, "adjutant", "Prefect's Adjutant", EnemyLook.Officer, "By the book", "Service pistol", "Behind the cordon");
        // Signature: the Watchtower never moves and never stops covering its column.
        var tower = new EnemyDef("watchtower", "Watchtower", 20,
        [
            S(Rest, 0, Column, "Searchlight sweep"), S(Attack, 7, Column, "Tower gun")
        ]) { Look = EnemyLook.Turret };
        var prefect = new EnemyDef("prefect", "The Prefect", 54,
        [
            S(EnemyActionKind.Lockdown, 0, Cross, "Curfew"), S(Attack, 8, Column, "Disperse"), S(EnemyActionKind.Summon, 1, Cross, "Call the reserve"),
            S(EnemyActionKind.Command, 2, Near, "Read the order"), S(Attack, 9, Cross, "Final warning"), S(Rest, 0, Cross, "File the report")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss, Spawns = Swarm("reserve", "Reserve Constable", EnemyLook.Standard, 9) };
        return new(ZoneId.Checkpoint, 4, "Checkpoint Plaza", "Papers, cordons and a square built to be cleared in ninety seconds.",
            "Civic steps rise on both flanks of a barricaded boulevard. Shield lines advance under gas while a Watchtower covers its whole column.", Layout.Steps, 2, 4, 2, 2,
            ["Tribunal square", "Civic checkpoint", "Archive steps", "Ministry bridge", "Registry hall", "Clerks' court", "Seal office", "Records annex"],
            prefect, constable, [constable, shield], [[shield, constable, gas], [adjutant, constable, tower], [driver, shield, constable], [gas, tower, constable]],
            [[adjutant, shield, driver], [tower, gas, shield]], [adjutant, shield]);
    }

    private static ZoneDef Arcology()
    {
        var guard = Like(Content.Patrol, "house-guard", "House Guard", EnemyLook.Standard, "Compact SMG", "Glass panel", "Compact SMG", "Earpiece");
        var close = Like(Content.Enforcer, "close-protection", "Close Protection", EnemyLook.Shield, "Body shield", "Takedown", "Adjust cuffs");
        var medic = Like(Content.Engineer, "trauma-tech", "Trauma Tech", EnemyLook.Tech, "Stim injection", "Sidearm", "Plasma bag");
        var hunter = Swarm("lobby-drone", "Lobby Drone", EnemyLook.Drone, 9);
        var hub = Like(Content.Reinforcer, "security-hub", "Security Hub", EnemyLook.Rig, "Lock the lifts", "Scan the floor", "Release a drone", "Ceiling gun") with { Spawns = hunter };
        var sentry = new EnemyDef("lobby-sentry", "Lobby Sentry", 18,
        [
            S(Rest, 0, Column, "Acquire"), S(Attack, 6, Column, "Burst")
        ]) { Look = EnemyLook.Turret };
        // Signature: Auditors take cards and AP in turn. Left alone they starve a hand.
        var auditor = new EnemyDef("auditor", "Compliance Auditor", 16,
        [
            S(EnemyActionKind.Pilfer, 1, Cross, "Freeze assets"), S(EnemyActionKind.Scramble, 1, Cross, "Injunction"), S(Attack, 4, Cross, "Enforcement")
        ], Movement: EnemyMove.Step) { Look = EnemyLook.Officer };
        var director = new EnemyDef("director", "The Director", 54,
        [
            S(EnemyActionKind.Pilfer, 1, Cross, "Hostile takeover"), S(Attack, 8, Column, "Severance"), S(EnemyActionKind.Summon, 1, Cross, "Asset protection"),
            S(EnemyActionKind.Scramble, 1, Cross, "Injunction"), S(Attack, 9, Cross, "Liquidation"), S(Rest, 0, Cross, "Take a call")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss, Spawns = hunter };
        return new(ZoneId.Arcology, 4, "Corporate Arcology", "A tower that is its own country, with its own law and its own army.",
            "Mezzanines overlook a glass concourse. Auditors bleed your cards and AP while hubs release drones.", Layout.Mezzanine, 3, 2, 2, 2,
            ["Atrium nine", "Executive plaza", "Glass concourse", "Tower lobby", "Skybridge", "Mirror walk", "Penthouse lift", "Trading floor"],
            director, guard, [guard, close], [[auditor, guard, close], [hub, medic, guard], [sentry, auditor, guard], [close, medic, sentry]],
            [[auditor, auditor, close], [hub, sentry, medic]], [auditor, close]);
    }

    // ---- Tier 5: the glass ward. The army. ----

    private static ZoneDef Garrison()
    {
        var rifle = Like(Content.Patrol, "rifleman", "Rifleman", EnemyLook.Standard, "Aimed fire", "Take cover", "Aimed fire", "Reload");
        var observer = Like(Content.Spotter, "observer", "Forward Observer", EnemyLook.Scout, "Lase target", "Carbine", "Shift position");
        var marksman = Like(Content.Sniper, "designated", "Designated Marksman", EnemyLook.Marksman, "Range it", "Precision fire", "Displace");
        var officer = Like(Content.Commander, "field-officer", "Field Officer", EnemyLook.Officer, "Fire and movement", "Sidearm", "Behind the wire");
        var sapper = Like(Content.Engineer, "combat-engineer", "Combat Engineer", EnemyLook.Tech, "Field repair", "Demolition charge", "Dig in");
        // Signatures: the Gunner denies a whole row; Shock Troopers vault in and throw pieces off their ground.
        var gunner = new EnemyDef("gunner", "Heavy Gunner", 20,
        [
            S(Attack, 6, Row, "Sustained fire"), S(Guard, 4, Cross, "Change the belt"), S(Attack, 6, Row, "Sustained fire"), S(Rest, 0, Row, "Barrel swap")
        ], Movement: EnemyMove.Step) { Look = EnemyLook.Brute };
        var shock = new EnemyDef("shock", "Shock Trooper", 20,
        [
            S(EnemyActionKind.Push, 5, Near, "Breach and clear"), S(Attack, 6, Near, "Close assault"), S(Rest, 0, Near, "Regroup")
        ], EnemyRole.Pusher, EnemyMove.Knight) { Look = EnemyLook.Runner };
        var marshal = new EnemyDef("glass-marshal", "The Glass Marshal", 60,
        [
            S(EnemyActionKind.Command, 2, Row, "Combined arms"), S(Attack, 9, Row, "Enfilade"), S(EnemyActionKind.Lockdown, 0, Cross, "Wire the perimeter"),
            S(Attack, 9, Column, "Fire mission"), S(EnemyActionKind.Summon, 1, Cross, "Commit the reserve"), S(Rest, 0, Cross, "Study the map")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss, Spawns = Swarm("reservist", "Reservist", EnemyLook.Standard, 10) };
        return new(ZoneId.Garrison, 5, "Military Garrison", "Wire, bunkers and a regiment that has been waiting for exactly this.",
            "Bunkers and a firing step over open tarmac. Gunners rake whole rows; Shock Troopers vault in and shove.", Layout.Trenches, 3, 4, 3, 2,
            ["Parade square", "Motor pool", "Wire gate", "Barracks row", "Firing range", "Fuel dump", "Signals hut", "Guard post"],
            marshal, rifle, [rifle, observer], [[observer, marksman, rifle], [officer, gunner, rifle], [shock, sapper, rifle], [gunner, observer, shock]],
            [[officer, gunner, shock], [marksman, gunner, sapper]], [officer, gunner]);
    }

    private static ZoneDef Foundry()
    {
        var drone = Like(Content.Patrol, "line-drone", "Line Drone", EnemyLook.Drone, "Rivet burst", "Fold plating", "Rivet burst", "Idle");
        var welder = Like(Content.Engineer, "welder", "Arc Welder", EnemyLook.Tech, "Weld the frame", "Arc lance", "Cool the tip");
        var fabricator = Like(Content.Reinforcer, "fabricator", "Fabricator", EnemyLook.Rig, "Heat the mould", "Pour", "Finish a drone", "Slag spit") with
            { Spawns = Swarm("fresh-drone", "Fresh Drone", EnemyLook.Drone, 9) };
        var node = Like(Content.Commander, "overseer", "Overseer Node", EnemyLook.Rig, "Synchronise the line", "Laser", "Raise shutters") with { Movement = EnemyMove.Hold };
        var sentry = new EnemyDef("sentry-gun", "Sentry Gun", 16,
        [
            S(Rest, 0, Column, "Acquire"), S(Attack, 6, Column, "Burst")
        ]) { Look = EnemyLook.Turret };
        // Signature: the Walker's pulse hits everything within two cells. Stay out, or kill it first.
        var walker = new EnemyDef("walker", "Assault Walker", 26,
        [
            S(Attack, 6, AttackPattern.Burst, "Shock pulse"), S(Guard, 5, Cross, "Seal plating"), S(Attack, 6, AttackPattern.Burst, "Shock pulse"), S(Rest, 0, Cross, "Vent heat")
        ], Movement: EnemyMove.Step) { Look = EnemyLook.Walker };
        var core = new EnemyDef("assembly-core", "The Assembly Core", 60,
        [
            S(EnemyActionKind.Summon, 1, Cross, "Fabricate"), S(Attack, 8, AttackPattern.Burst, "Overload"), S(Guard, 5, Cross, "Self-repair"),
            S(Attack, 9, Column, "Cutting beam"), S(EnemyActionKind.Hazard, 4, Cross, "Slag vent"), S(Rest, 0, Cross, "Recompile")
        ], EnemyRole.Reinforcer, EnemyMove.Step) { Look = EnemyLook.Walker, Spawns = Swarm("fresh-drone", "Fresh Drone", EnemyLook.Drone, 9) };
        return new(ZoneId.Foundry, 5, "Drone Foundry", "No soldiers. The factory makes its own.",
            "A gantry runs above slag channels and fuel stores. Walkers pulse everything within two cells; fabricators never stop.", Layout.Gantry, 3, 2, 4, 3,
            ["Casting hall", "Assembly line", "Slag channel", "Press floor", "Cooling yard", "Test range", "Furnace approach", "Parts store"],
            core, drone, [drone, sentry], [[walker, drone, drone], [fabricator, welder, drone], [node, sentry, drone], [walker, welder, sentry]],
            [[walker, walker, welder], [node, fabricator, sentry]], [walker, welder]);
    }

    // ---- Central Command. One zone, and a different master of it for each leader. ----

    private static ZoneDef Command()
    {
        var guard = Like(Content.Patrol, "command-guard", "Command Guard", EnemyLook.Standard);
        return new(ZoneId.Command, 6, "Central Command", "The room every order in the city came from.",
            "A dais between two towers. Whoever waits here was chosen to stop you in particular.", Layout.Citadel, 2, 3, 3, 3,
            ["Central Command"], Content.Architect with { Look = EnemyLook.Boss }, guard, [guard], [[guard]], [[guard]], []);
    }

    public static readonly IReadOnlyDictionary<ZoneId, ZoneDef> All = new[]
    {
        Shanty(), Sewers(), Tenements(), Warehouse(), Transit(), Relay(), Checkpoint(), Arcology(), Garrison(), Foundry(), Command()
    }.ToDictionary(zone => zone.Id);

    public static ZoneDef Of(ZoneId id) => All[id];

    /// <summary>The zone types a district can be. Two for each of the five districts; Central Command is always itself.</summary>
    public static IReadOnlyList<ZoneDef> Variants(int act)
    {
        if (act is < 1 or > RunState.FinaleAct) throw new ArgumentOutOfRangeException(nameof(act));
        return All.Values.Where(zone => zone.Tier == act).ToArray();
    }

    /// <summary>Which zone type a district is in this run. Fixed by the run's seed.</summary>
    public static ZoneDef For(int seed, int act)
    {
        var options = Variants(act);
        return options[new Random(unchecked(seed * 131 + act * 7)).Next(options.Count)];
    }

    /// <summary>
    /// The master of Central Command and their guard. Each leader meets the one built from their own faction's methods:
    /// the way they fight, turned against them.
    /// </summary>
    public static (EnemyDef Boss, EnemyDef[] Escort) Nemesis(FactionId faction) => faction switch
    {
        FactionId.Security => (new EnemyDef("brandt", "High Marshal Brandt", 70,
        [
            S(Guard, 5, Near, "Shield wall"), S(EnemyActionKind.Command, 2, Near, "Close ranks"), S(Attack, 8, Row, "Volley by rank"),
            S(EnemyActionKind.Lockdown, 0, Cross, "Hold this ground"), S(Attack, 9, Cross, "Advance"), S(Rest, 0, Cross, "Dress the line")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss },
        [
            Like(Content.Enforcer, "praetorian", "Praetorian", EnemyLook.Shield, "Lock shields", "Shield bash", "Rotate the rank"),
            Like(Content.Enforcer, "praetorian", "Praetorian", EnemyLook.Shield, "Lock shields", "Shield bash", "Rotate the rank"),
            Of(ZoneId.Garrison).Escort[1]
        ]),
        FactionId.Collective => (new EnemyDef("argus", "ARGUS, the Root Process", 62,
        [
            S(EnemyActionKind.Scramble, 1, Cross, "Root access"), S(Attack, 7, Column, "Trace route"), S(EnemyActionKind.Summon, 1, Cross, "Spawn process"),
            S(EnemyActionKind.Hazard, 4, Cross, "Live grid"), S(Attack, 8, AttackPattern.Burst, "Kernel panic"), S(Rest, 0, Cross, "Garbage collection")
        ], EnemyRole.Controller) { Look = EnemyLook.Rig, Spawns = Swarm("daemon", "Daemon", EnemyLook.Drone, 9) },
        [Of(ZoneId.Relay).Escort[0], Of(ZoneId.Foundry).Squads[1][0], Of(ZoneId.Foundry).Opening[1]]),
        FactionId.Syndicate => (new EnemyDef("comptroller", "The Comptroller", 66,
        [
            S(EnemyActionKind.Pilfer, 1, Cross, "Seize assets"), S(Attack, 7, Column, "Audit"), S(EnemyActionKind.Command, 2, Near, "Call in every debt"),
            S(EnemyActionKind.Scramble, 1, Cross, "Freeze accounts"), S(Attack, 9, Cross, "Foreclose"), S(Rest, 0, Cross, "Balance the books")
        ], EnemyRole.Commander, EnemyMove.Step) { Look = EnemyLook.Boss },
        [Of(ZoneId.Arcology).Escort[0], Of(ZoneId.Arcology).Escort[1], Of(ZoneId.Garrison).Squads[0][1]]),
        _ => (Content.Architect with { Look = EnemyLook.Boss },
        [
            Like(Content.Commander, "command-officer", "Command Officer", EnemyLook.Officer),
            Like(Content.Sniper, "rail-sniper", "Rail Sniper", EnemyLook.Marksman),
            Like(Content.Spotter, "signal-spotter", "Signal Spotter", EnemyLook.Scout)
        ])
    };
}
