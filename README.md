# FutureDark

A playable desktop tactical deckbuilding roguelike built in **Godot 4.7.2 .NET / C#**.

Charcoal concrete, worn ivory typography and layered 2.5D pieces. Dossier cards use muted **olive troops, rust actions, blue block and purple board effects**. Ordinary fire is restrained: ivory tracers, sparks and quiet foley. Cyan and amber, the camera kick and the loud synthesized hit are kept for combinations and detonating fuel cells. No external art or audio.

Four factions want the same city. Pick a leader, take five districts block by block, and break Central Command. Every district is a different kind of place: a shanty town in one run, a sewer network in the next.

## Play

Requirements:

- **Godot 4.7.2 .NET**, not the standard edition.
- **.NET SDK 10.0.300** (or a later 10.0.3xx patch selected by `global.json`); the project targets .NET 8.

From this directory in PowerShell:

```powershell
dotnet build .\FutureDark.csproj
```

Import [project.godot](project.godot) in the Godot .NET project manager and press **F5**, or with `$Godot` set to your Godot .NET executable:

```powershell
& $Godot --path .
```

**New run** opens the leader select. Choose a leader, enter the Outer Blocks, pick an open operation on the district board and begin it. The in-game **Field guide** (H) explains the rules.

### Commanding a battle

Your leader starts at **HQ**, in the center of the friendly line. Its health **is** organisation HP. A hostile plans a route to fire on HQ unless one of your troops threatens it. Move HQ out of the committed pattern, block the approach, or break the firing lane to avoid the hit.

A turn is **one stage**, and it always runs in the same order:

1. **Orders.** Play cards, use your leader ability and supplies, deploy recruits and move pieces, in any sequence. Every piece may move once and HQ may relocate one orthogonal tile. Nothing fires yet.
2. **Discard.** End the turn and choose two cards to discard. The rest stay in your hand.
3. **Action.** Every deployed piece carries out its **default action** by itself, in the order it was deployed: Medics treat, Sentinels shield and Operators disrupt, then each piece fires its whole attack pattern. Cards such as *Crossfire Order* arm a piece with an extra attack for this phase. Pieces hold fire on a fuel cell that would catch your own side. **HQ never attacks.**
4. **Enemy.** Each hostile attempts its committed move and its routine action, and the next hand is dealt.

Select a piece during orders to see exactly what it will hit when the turn ends, with the damage. The step the turn is on is lit beside the End Turn button.

Your recruits wait in **reserve beside the field**. Every recruit contributes a generic **Deploy** order to the combat deck; at least one opens in hand if you have reserves. Click a recruit, then a marked landing tile: the order is taken from your hand and the recruit sets the AP cost. A refitted recruit contributes **Forward Deploy**, which can land *any* recruit one row farther out.

The screen is three things: the field, your cards, and a slim bar of gauges and icons. Everything else is a tooltip on that bar (organisation HP and block, incoming damage, hostiles left, alert, funds, the zone you are in) or a dossier that appears in the corner of the field for whatever you point at.

Climb marked ramps to the upper terraces: ranged fire gains **+2 damage per level above the target**. Walls and destructible cover interrupt fire. **Fire Control** and **Aegis** relays are field installations: they boost team damage or reduce incoming attacks for the battle, until enemy fire or entry disrupts the relay. Press **V** for an unobstructed tactical map.

The ground itself is in play:

| Terrain | What it does |
|---|---|
| **Fuel cell** | Fragile cover (2 HP). Destroyed, it deals 6-8 damage to everything within one cell, friend or foe, and sets off neighbouring fuel cells. Enemy volleys trigger it too. |
| **Ledge** | A push or pull that sends a piece off high ground is a fall: 3 damage per level, ignoring guard. Shoves uphill are blocked. Riot Drivers use this against you. |
| **Supply cache** | The first friendly piece to enter gains 1 AP and draws a card. A hostile that arrives first removes it. |
| **Uplink tower** | While your commander or a troop stands on it, every enemy plan is revealed. It sits on the best perch on the map. |
| **Hazard** | Damage on entry and at the start of every enemy phase. |

Select a piece and hover a tile to preview the path, the climb, and which enemies it could fire on from there. Reticles show what its default action will deal from where it stands; hovering a fuel cell outlines its blast.

### Controls

| Input | Action |
|---|---|
| Click card / **1-9** | Select a targeted card; play an untargeted card immediately |
| Click a recruit beside the field | Take up a Deploy order for it; then click a marked landing tile |
| Click a marked tile or piece | Deploy, target a card, supply or ability, or move the selected piece |
| Click a piece | Select it: its moves, and what its default action will hit |
| Click the draw or discard pile | Look through it |
| **V** | Toggle between the raised field and the unobstructed tactical map |
| **A** | Leader ability |
| **S D F G** | Supply slots 1-4 |
| **End Turn** / **Space** | End your orders, confirm the discard, or claim the sector |
| **Arrows + Enter** | Board cursor in combat; block selection on the operations board |
| **Tab / Shift+Tab**, **Enter** | Move between and activate buttons on every screen |
| **Right-click / Escape** | Cancel a selection or close a panel; Escape with nothing selected pauses |
| **H**, **M** | Field guide, mute |

Hover a card, supply, the leader ability, a pile, a recruit, any piece or a piece of terrain to read its full rules in the dossier at the corner of the field. Hover a gauge or icon in the top bar for what it means.

## Leaders

Every leader is available from the first run. Each brings a ten-card starter, a passive, and an ability that costs no AP but recharges for several rounds.

| Leader | Faction | Plays like | Passive | Ability |
|---|---|---|---|---|
| **Mara Okonkwo**, the Courier | The Resistance | Mobility, recon, traps | Intel reaches 3 cells; +1 card in round 1 | **Signal Flare** (3 rounds): 2 marks on an enemy, reveal all plans |
| **Halden Rook**, the Inspector | District Security | Formations, shields, controlled advances | Troops +2 HP; +1 damage beside an ally | **Hold the Line** (3): every troop +4 block, +2 attack if it holds |
| **Wren**, the Operator | The Signal Collective | Corrosion, jamming, expendable drones | Cards apply +1 corrosion; plans revealed in round 1 | **System Crash** (4): jam an enemy and apply 2 corrosion |
| **Madame Sable**, the Broker | The Night Exchange | Funds, supplies, hired muscle | +35 starting funds, +4 per battle, 4 supply slots | **Call in a Favour** (3): +1 AP, +1 supply use, draw a card |

Rewards and vendors draw mostly from your faction's own pool with shared cards mixed in. There are **61 collectible cards and recruit dossiers** (18 shared, 10-13 per faction) and **11 troop types**.

## Make the combinations

| Combo | Trigger | Result |
|---|---|---|
| **Ghost Signal** | Intel active + a Marksman's attack | +3 damage |
| **Momentum** | Forced March + a Runner moving at least twice | +3 damage |
| **Kill Circuit** | Coordinated Strike + an attack on Exposed Ground | +3 on top of both bonuses |
| **Breach** | A direct hit on a marked enemy | Consume one mark for +3 |
| **Meltdown** | Corrosion, then Detonate Circuit | Twice the corrosion stacks as extra damage |
| **Dead End** | Push, pull or bait an enemy onto a trap or mine | Trigger it once |
| **Fire Support** | Breach Charge with a troop within 2 cells | +5 damage |
| **United Front / Hold Fast** | Rally a formation / hold position under Entrenched Fire or Hold the Line | Extra troop attack |
| **Overclock** | Overclock a troop | +4 attack for 2 of its own HP |
| **Hotwired** | Amplify, then use a damaging supply | Improved one-use effect |
| **Payday** | Finish an enemy with Shakedown, or kill one under an Open Contract | Funds paid on victory |
| **Blast Radius** | Destroy a fuel cell beside an enemy | The blast's full damage, to every enemy within one cell |
| **Long Drop** | Push or pull an enemy off a ledge | 3 damage per level fallen, ignoring guard |

Different combinations stack. The cyan and amber link, the camera kick and the combination sound trigger **only on a combo hit that removes enemy HP**, never on setup, misses or fully guarded hits. Everything else on the board (tracers, sparks, debris, pieces dropping in and breaking up) stays in the muted palette; reduced motion replaces it all with static feedback.

## Campaign

### Zones

Each of the five tiers of the city has **two possible zones**, and the run's seed decides which you get. Each has its own ground and layout, its own look, its own garrison with a signature ability, and its own commander. They grow more militarised toward the centre.

| Tier | Zone | What is different | Commander |
|---|---|---|---|
| 1 | **Shanty Town** | Stilted shacks and scrap cover. Scavengers *pilfer*: you draw one fewer card next round | Mother Rust |
| 1 | **Sewer Network** | Walkways over a flooded channel of toxic runoff. Lurkers *tunnel*: they surface on any open tile within three cells | The Sump King |
| 2 | **Fortified Housing Block** | Balconies around a courtyard. Barricaders seal the ground behind shield walls | The Superintendent |
| 2 | **Abandoned Warehouse** | Container stacks, a loading dock and far too much fuel. Dispatch Rigs keep rolling out loader drones | The Quartermaster |
| 3 | **Transit Hub** | Two platforms across live track. Rail Runners strike along diagonals; Platform Turrets rake whole rows | The Stationmaster |
| 3 | **Relay Station** | A mast hill on one flank. Jammers *scramble*: you have one less AP next round | The Listener |
| 4 | **Checkpoint Plaza** | Civic steps over a barricaded boulevard. A Watchtower covers its whole column | The Prefect |
| 4 | **Corporate Arcology** | Mezzanines over a glass concourse. Auditors pilfer *and* scramble | The Director |
| 5 | **Military Garrison** | Bunkers and a firing step over open tarmac. Heavy Gunners rake rows; Shock Troopers vault in and shove | The Glass Marshal |
| 5 | **Drone Foundry** | A gantry over slag channels. Assault Walkers pulse everything within two cells | The Assembly Core |
| 6 | **Central Command** | Always last. Held by your faction's nemesis: The Architect (Resistance), High Marshal Brandt (Security), ARGUS, the Root Process (Collective), The Comptroller (Night Exchange) | |

The middle column of every board is the street and is never built on. The city map shows which zone each district is in this run.

### Operations board and alert

Each district is a **board of operations** on a 5x3 block grid rather than a fixed path. You start at the foothold column and may run any open operation next to territory you have secured; the headquarters sits on the far side.

| Operation | What it is | Alert |
|---|---|---|
| Skirmish | Fight. Card reward and funds | +1 |
| Red zone | Elite squad. Veteran (pre-upgraded) card, supply, extra funds | +2 |
| Contact | Story choice with lasting consequences | +1 |
| Exchange | Vendor: cards, supplies, card removal and refits | +1 |
| Sabotage | Fight. Small payout, no card | **-2** |
| Headquarters | District boss. Veteran card and a doctrine | - |

Every operation raises district **alert**. At 2 the garrison gains HP; at 5 an extra patrol joins every fight; at 8 the district **locks down** and everything closes except a reinforced headquarters. More operations mean more cards and funds, and a harder district.

Five districts (Outer Blocks, Foundry Belt, Signal Ward, Civic Spire, Glass Ward) lead to Central Command. Four unlock the finale. Taking the fifth **unites the city**: +8 maximum HP, +1 AP in the first round of every fight, and two doctrine picks instead of one.

### Doctrines

Random relics are gone. Taking a headquarters offers **three doctrines**: permanent changes for the rest of the run, each with a real cost (for example *Total Mobilisation*: +1 AP every round, draw 1 fewer card). At least one comes from your faction when any remain. You may decline them all. There are 18 doctrines: 6 shared and 3 per faction.

### Combat, economy and saves

- Generated **7x6 to 9x8** battlefields. Each zone has its own layout of two raised levels and ramps, and its own share of buildings, destructible cover, hazards and fuel cells, plus supply caches and an uplink tower. Enemy squads move by piece-specific rules and commit their plans at round start.
- Three AP, five draws, nine-card hand cap, retained hands and a two-card discard each round.
- Organisation HP (64) persists across the run; troops return fresh every fight. Enemy guard is capped at 12.
- A shared wallet, kept tight: skirmishes pay 14 funds, red zones 28, headquarters 44, sabotage 8. The Night Exchange sells cards (50-65) and supplies (30-50), buys supplies back at half price, removes cards (60, +20 each time; minimum eight) and **refits** (upgrades) a card (70, +25 each time).
- Eight supply types; carry three (Sable carries four) and use one per round during card play.
- Up to **three autosaved runs**. A run checkpoints when you enter an operation; loading restores that entrance, so purchases, choices and rewards roll back together. Finishing a run settles XP once and frees its slot. Abandoning awards nothing.
- XP from finished runs unlocks four more card-and-doctrine packs for all factions (60 / 140 / 240 / 360 XP). No permanent stat boosts. The leader select shows each leader's runs, victories and best result.

Data lives under Godot's `user://` (on Windows normally `%APPDATA%\Godot\app_userdata\FutureDark`): `runs` holds version-3 checkpoints, `progress.json` the profile and `settings.cfg` the options. Saves from earlier builds are listed as unreadable and can be abandoned from **Run slots**.

### Options

Title and pause menus share one options panel: four volume sliders, mute and mute-on-focus-loss; window mode, resolution, interface scale and text size; screen shake, combo intensity, reduced motion, fast animations and the high-threat overlay.

## Source layout

- [Scripts/Rules](Scripts/Rules): engine-independent rules. `Core` (primitives, stat sheet), `Content` (cards, pieces, enemies, events, one file per faction), `Combat`, `Run`, `Progression`.
- [Scripts/Presentation](Scripts/Presentation): Godot UI. `Game.cs` (app root), `Ui` (theme, widget factories, card and emblem painters), `Screens`, `Overlays`, `Combat` (board, zone themes, hand row, dossier), `Smoke`.
- [Game design](docs/GAME_DESIGN.md) and [implementation guide](docs/GODOT_IMPLEMENTATION.md), including **how to add a card, doctrine, faction, screen or smoke scenario**.

## Validate

Package-free, deterministic C# rule tests:

```powershell
dotnet run --project .\Tests\FutureDark.Rules.Tests.csproj
```

They cover the damage contract, the turn order and default actions, card-zone conservation, committed enemy plans, every card and leader ability, every zone's board, roster and signature ability, doctrines, the operations board and alert, saves, progression, content lint and full seeded campaigns for all four factions. Pass a word to run matching groups only, for example `-- doctrine`. Set `FUTUREDARK_CAMPAIGN_SEEDS` to widen the campaign sweep, `FUTUREDARK_CAMPAIGN_TALLY=1` to print which cards the policy played, and `FUTUREDARK_CAMPAIGN_TRACE=1` to print every decision.

Native smoke scenarios drive the real UI with injected mouse and key events, assert the result and exit (0 = pass). They need a graphical session:

```powershell
dotnet build .\FutureDark.csproj
& $Godot --path . -- --smoke-test --smoke-screen=combo --screenshot=C:\absolute\path\combo.png
```

Scenarios: `title`, `keyboard`, `leaders`, `options`, `guide`, `collection`, `city`, `liberated`, `district`, `lockdown`, `combat`, `act3`, `combo`, `preview`, `blast`, `enemyturn`, `orders`, `ability`, `vendor`, `event`, `reward`, `doctrine`, `doctrine-adopt`, `united`, `end`, `saves`, `pause`, `deck`, `sheet`, plus `zone-NAME` (a skirmish in that zone) and `boss-NAME` (its headquarters) for `shanty`, `sewers`, `tenements`, `warehouse`, `transit`, `relay`, `checkpoint`, `arcology`, `garrison`, `foundry` and `command`. Most accept a faction suffix (`-resistance`, `-security`, `-collective`, `-syndicate`), for example `combat-syndicate`. Each run isolates settings, profile and saves in a temporary folder and removes it afterwards. `--screenshot` is optional.

This remains a playable prototype. Multiplayer, mobile, production art and exported installers are deferred. Balance needs human playtesting; the automated campaign policy is a regression check, not a target win rate.
