# FutureDark

A playable desktop tactical deckbuilding roguelike built in **Godot 4.7.2 .NET / C#**.

Charcoal concrete, worn ivory typography and layered 2.5D pieces. Dossier cards use muted **olive troops, rust actions, blue block and purple board effects**. The game stays desaturated until a combination connects; only then do cyan/amber impacts and synthesized sound appear. No external art or audio.

Four factions want the same city. Pick a leader, take five districts block by block, and break Central Command.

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

### Controls

| Input | Action |
|---|---|
| Click card / **1-9** | Select a targeted card; play an untargeted card immediately |
| Click highlighted tile or piece | Deploy, target a card, supply or ability, or move the selected troop |
| Click the selected troop again / **Hold position** | Hold, spending its remaining moves |
| **A** | Leader ability |
| **S D F G** | Supply slots 1-4 |
| Phase button / **Space** | Close card play, resolve attacks, confirm discards, claim the sector |
| **Arrows + Enter** | Board cursor in combat; block selection on the operations board |
| **Tab / Shift+Tab**, **Enter** | Move between and activate buttons on every screen |
| **Right-click / Escape** | Cancel a selection or close a panel; Escape with nothing selected pauses |
| **H**, **M** | Field guide, mute |

Hover a card, supply, the ability button or an enemy to read its full rules in the inspector on the right.

## Leaders

Every leader is available from the first run. Each brings a ten-card starter, a passive, and an ability that costs no AP but recharges for several rounds.

| Leader | Faction | Plays like | Passive | Ability |
|---|---|---|---|---|
| **Mara Okonkwo**, the Courier | The Resistance | Mobility, recon, traps | Intel reaches 3 cells; +1 card in round 1 | **Signal Flare** (3 rounds): 2 marks on an enemy, reveal all plans |
| **Halden Rook**, the Inspector | District Security | Formations, shields, controlled advances | Troops +2 HP; +1 damage beside an ally | **Hold the Line** (3): every troop +4 block, +2 attack if it holds |
| **Wren**, the Operator | The Signal Collective | Corrosion, jamming, expendable drones | Cards apply +1 corrosion; plans revealed in round 1 | **System Crash** (4): jam an enemy and apply 2 corrosion |
| **Madame Sable**, the Broker | The Night Exchange | Funds, supplies, hired muscle | +35 starting funds, +4 per battle, 4 supply slots | **Call in a Favour** (3): +1 AP, +1 supply use, draw a card |

Rewards and vendors draw mostly from your faction's own pool with shared cards mixed in. There are **59 cards** (16 shared, 10-13 per faction) and **11 troop types**.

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

Different combinations stack. Colour, trails, camera impulse and sound trigger **only on a combo hit that removes enemy HP**, never on setup, misses or fully guarded hits.

## Campaign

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

- Generated **7x6 to 9x8** battlefields with raised ground, ramps, walls, destructible cover and hazards. Enemy squads move by piece-specific rules and commit their plans at round start.
- Three AP, five draws, nine-card hand cap, retained hands and a two-card cleanup each round.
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
- [Scripts/Presentation](Scripts/Presentation): Godot UI. `Game.cs` (app root), `Ui` (theme, widget factories, card and emblem painters), `Screens`, `Overlays`, `Combat` (board, hand, inspector), `Smoke`.
- [Game design](docs/GAME_DESIGN.md) and [implementation guide](docs/GODOT_IMPLEMENTATION.md), including **how to add a card, doctrine, faction, screen or smoke scenario**.

## Validate

Package-free, deterministic C# rule tests:

```powershell
dotnet run --project .\Tests\FutureDark.Rules.Tests.csproj
```

They cover the damage contract, phases, card-zone conservation, committed enemy plans, every card and leader ability, doctrines, the operations board and alert, saves, progression, content lint and full seeded campaigns for all four factions. Pass a word to run matching groups only, for example `-- doctrine`. Set `FUTUREDARK_CAMPAIGN_SEEDS` to widen the campaign sweep, `FUTUREDARK_CAMPAIGN_TALLY=1` to print which cards the policy played, and `FUTUREDARK_CAMPAIGN_TRACE=1` to print every decision.

Native smoke scenarios drive the real UI with injected mouse and key events, assert the result and exit (0 = pass). They need a graphical session:

```powershell
dotnet build .\FutureDark.csproj
& $Godot --path . -- --smoke-test --smoke-screen=combo --screenshot=C:\absolute\path\combo.png
```

Scenarios: `title`, `keyboard`, `leaders`, `options`, `guide`, `collection`, `city`, `liberated`, `district`, `lockdown`, `combat`, `act3`, `combo`, `enemyturn`, `orders`, `ability`, `vendor`, `event`, `reward`, `doctrine`, `doctrine-adopt`, `united`, `end`, `saves`, `pause`, `deck`, `sheet`. Most accept a faction suffix (`-resistance`, `-security`, `-collective`, `-syndicate`), for example `combat-syndicate`. Each run isolates settings, profile and saves in a temporary folder and removes it afterwards. `--screenshot` is optional.

This remains a playable prototype. Multiplayer, mobile, production art and exported installers are deferred. Balance needs human playtesting; the automated campaign policy is a regression check, not a target win rate.
