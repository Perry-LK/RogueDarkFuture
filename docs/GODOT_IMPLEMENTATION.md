# FutureDark: Godot/C# Implementation Outline

This document retains the development plan and verification contracts. A playable five-district, four-faction campaign now exists. **The "Architecture" and "How to extend" sections below describe the code as it is today**; later sections are the original plan and historical notes. The current decisions at the top of the [game design document](GAME_DESIGN.md) take precedence over the historical open decisions below.

## Architecture

Two layers. The rules never reference Godot; the presentation never decides a rule.

### Rules (`Scripts/Rules`, namespace `FutureDark.Rules`)

| Folder | Contents |
|---|---|
| `Core` | `Cell`, enums, `CommandResult`; `Stat` / `StatMod` / `StatSheet`; atomic JSON writes |
| `Content` | Records for cards, pieces, enemies, supplies, doctrines, leaders, factions; the shared pool; enemy archetypes and squad scaling; `Zones.cs` (the eleven zone types: layout, rosters, bosses, nemeses); data-driven events; `Catalog.cs` (registry, lookups, `Content.Validate()` lint) |
| `Content/Factions` | One file per faction: leader, starter deck, cards, doctrines |
| `Combat` | `Combat` (zones, phases), `Combat.Effects` (one handler per `EffectKind`), `Combat.Enemies` (committed plans and resolution), `Combat.Terrain`, `Board`, units |
| `Run` | `RunState` (the campaign state machine), `District` (operations board), `RunSaveStore` (version-3 snapshots) |
| `Progression` | XP tiers, unlock pools, per-leader records |

Design rules that keep it easy to change:

- **Content is data.** A card is a `CardDef`: `{p}` in its text is replaced by `Power` (+`UpgradePower`). Troop card text is generated from its `PieceDef` (move rule, attack pattern, range, aura). Nothing in the rules checks for a specific card id.
- **Modifiers are stats.** Leader passives and doctrines are lists of `StatMod`. Rules read the summed `StatSheet` (`_stats[Stat.TroopAttack]`), never "does the run own X".
- **One-stage turn.** `Combat.Play`, movement, the commander's relocation, the ability and supplies share `Phase.Command`. `EndTurn` moves to `Phase.Discard`; `ConfirmDiscard` discards and runs the action phase (`ResolvePieces`: each troop's support effect, pattern attack, then the extra attacks in `Troop.Orders`) and leaves `Phase.Enemy`; `EnemyTurn` resolves the enemy and starts the next round. There is no player-triggered attack command. `CommanderCell` is occupied and uses organisation HP and block directly.
- **Zones are data.** A `ZoneDef` carries its `Layout`, terrain counts, squads, elites, boss and escort. `Board.Generate(seed, zone, depth)` and `Encounters.Squad(zone, ...)` read it; `RunState.Zone` is `Zones.For(Seed, Act)`, so nothing about a zone is saved.
- **Effect pipeline.** Single-target and untargeted effects dispatch through `Combat.Resolve` and `Handlers`. Deployment validates both a reserve recruit ID and a landing tile before spending AP. The troop keeps its recruit card for stats and its independent `OrderId` for encounter-zone accounting and recall. Troop dossiers in run snapshots remain unchanged.
- **Board powers.** Fire and shield relays are encounter-local tile effects without a duration; their team bonuses come from the live tiles. Enemy entry or a resolved firing footprint can remove them.
- **Commands return results.** Every state change is a method returning `CommandResult`; a rejected command changes nothing.
- **Seeds, not saved state.** A snapshot stores the seed plus player-owned state; districts, squads, boards, shops and offers are regenerated deterministically.

### Presentation (`Scripts/Presentation`, namespace `FutureDark.Presentation`)

| Path | Contents |
|---|---|
| `Game.cs` | Application root attached to [Main.tscn](../Scenes/Main.tscn). Services, the active run, one `Screen`, a stack of `Overlay`s, saving and settlement, global input |
| `App` | `Settings` and the synthesized `AudioBus` |
| `Ui` | `Palette` and `Brush` (drawing helpers), `UiTheme` (the single Godot Theme), `Ui` (widget factories), `Screen` / `Overlay` bases, `RunBar`, `CardView` + `CardPainter`, `Emblems` |
| `Screens` | Title, leader select, city, district, event, vendor, reward, doctrine, end; the custom-drawn city and district maps |
| `Overlays` | Pause, options, run slots, collection, guide, deck, run sheet, log, card picker, confirm dialog |
| `Combat` | `CombatScreen` (top bar, selection, input, the turn's timing), `BoardView` (layout, picking, the frame, reserves), `ZoneTheme` (how each zone is dressed), `BoardArt` (vector sprites for pieces, enemy looks, structures and props), `BoardFx` (particles, tracers, shockwaves, shake), `HandView` (the card row and every card animation), `InspectorView` (the floating dossier) |
| `Smoke` | `SmokeRunner`: native scenarios with injected input |

How it fits together:

- **Hybrid UI.** Menus, HUD strips and overlays are ordinary Godot `Control` nodes built in code from `Ui` factories and styled by one Theme, so they get layout, focus navigation, tooltips and scrolling for free. The board, hand, inspector, cards and maps are custom-drawn controls because they animate per element.
- **Screens are rebuilt, not mutated.** A `Screen` implements `Build()` from current state. After any command the game calls `Refresh()`, which rebuilds and restores keyboard focus by control name. `CombatScreen` overrides `Refresh()` and rebuilds nothing: its top-bar gauges are closures that re-read the fight, and its views keep their animation state.
- **The turn's timing lives in `CombatScreen`.** Every command goes through `Execute`, which animates what changed and sets a lock. `Locked` is true while the lock runs or the rules are waiting in `Phase.Enemy`; when the lock ends in that phase `_Process` calls `EnemyTurn` itself. `HandView` reads `LockLeft` so cards are dealt after the board has finished.
- **One way to change state.** A screen calls `Game.Do(run.SomeCommand())`. `Do` reports a rejection as a toast; on success `Sync()` checkpoints, settles a finished run, and shows the screen matching `run.Screen`.
- **Scaling.** The project uses `canvas_items` stretch with `expand` aspect on a 1440x900 base; containers absorb extra width. Interface scale is the window's content scale factor; text size rebuilds the Theme.
- **Conventions.** One Godot-derived class per file, named like the file. Godot classes take no constructor arguments; use a static `Create(...)`. Name every interactive control: focus restoration and smoke scenarios find controls by name.

## How to extend

**Add a card.** Add a `CardDef` to the faction file (or `SharedCards()` in `Content/Shared.cs`). Reuse an existing `EffectKind` where possible. Set `Tier` (0 = available from the first run). Run the tests: the card-pool group plays every card normally and upgraded, and `Content.Validate()` checks its shape.

**Add an effect.** Add a member to `EffectKind`, add one entry to `Handlers` in `Combat.Effects.cs`, and if it can be unplayable add a line to `Requirement`. Add a scoring line in `Tests/AutoPlayer.cs` so the campaign policy can use it, and an emblem mapping in `Emblems.Of(CardDef)` if it deserves its own stencil.

**Add a troop.** Add a `PieceKind`, a `PieceDef` in `Content.Pieces` (`Catalog.cs`) and a `TroopCard(...)` in a faction. Movement, attack pattern, range, ledge-leaping, extra moves, auras and corrosion-on-hit are all fields; a new behaviour means a new field read in `Combat`. Pick a silhouette in `BoardView.FigureOf`.

**Add a doctrine or change a passive.** Add a `DoctrineDef` with `StatMod`s (it needs at least one positive and one negative modifier). For a new kind of modifier, add a `Stat` member and read it where the rule applies.

**Add a faction.** Add a `FactionId`, a file under `Content/Factions` returning a `FactionDef`, register it in the `Content` static constructor, and add an emblem. The leader select, collection, rewards, vendors, saves and tests pick it up from the registry.

**Add an enemy.** Add an `EnemyDef` in the zone's method in `Content/Zones.cs` (use `Like(archetype, ...)` to theme a shared archetype, or a new `EnemyDef` for a signature unit) and put it in that zone's squads. Give it an `EnemyLook`; a new look is a case in `BoardArt.Unit`. A new action needs an `EnemyActionKind`, a case in `ResolveEnemies`, a label in `GetIntent`, an intent emblem in `BoardView.DrawIntent` and a line in `InspectorView.Role`.

**Add a zone.** Add a `ZoneId` and a method in `Zones.cs` returning a `ZoneDef`, list it in `Zones.All` under its tier, add a `Layout` case in `Board.Rise` if it needs new ground, and add its entry to `ZoneTheme.Themes` (a new street, structure, cover or skyline style is one case each in `BoardView.DrawSurface`, `BoardArt.Structure`, `BoardArt.Cover` and `BoardView.DrawBackdrop`). `Tests/ZoneChecks.cs` and the `zone-NAME` / `boss-NAME` smoke scenarios cover it without changes.

**Add an event.** Add an `EventDef` to `Events.All` and its id to `Events.Pool`. Outcomes are data (`EventOutcome`); a new kind of outcome is a new field applied in `RunState.ResolveEvent`.

**Add a screen.** Subclass `Screen`, implement `Build()` with `Ui` factories, and map a `RunScreen` value to it in `Game.Sync`. For a modal, subclass `Overlay` and open it with `Game.Open(...)`.

**Change the look.** Colours and fonts live in `Palette`; control styles in `UiTheme.Build()`; the card face in `CardPainter`; emblem artwork in `Emblems`.

**Add terrain.** Static props are data on `Board` (`Cover`, `Volatile`, `Features`, `Hazards`); place them at the end of `Board.Generate` so earlier placements keep their seeds, and keep the board `Connected()`. Rules that fire on entry go through `Combat.Collect` / `TriggerFriendlyTile` / `TriggerEnemyTile`; anything destructible goes through `HitCover`. Draw the prop in `BoardArt`, place it in `BoardView.DrawOccupants`, describe it in `BoardView.Describe` and `InspectorView.Field`.

**Add combat feedback.** The rules report what happened as `Impact` records with an `ImpactKind`. `CombatScreen.Execute` wraps every command: it snapshots the pieces, runs the command, then staggers the impacts and hands them to `BoardView.PlayImpacts`, which schedules a shot and a landing for each on the `BoardFx` clock. A new kind of feedback is a new `ImpactKind`, one line where the rule adds the impact, and a case in `BoardView.Land`. Sounds are synthesized in `AudioBus.Start`.

**Add a smoke scenario.** Add a case to `SmokeRunner.Script()` using `Press(name)`, `ClickCell`, `ClickCard`, `ClickRecruit`, `ClickRow` (ability, supplies, piles), `EndTurn`, `Tap(key)` and `Check(condition, message)`; build fixtures with `Fresh`, `At` and `WithDeck`. Steps wait while the combat screen is locked unless they ask not to.

## Previous single-view implementation (historical)

The notes in this section describe the earlier build, in which all presentation lived in one `GameView` control and the campaign used a branching route. File names here no longer exist.

The route UI uses a monotone, order-preserving graph, engine-independent [RouteLayout.cs](../Scripts/Presentation/RouteLayout.cs), clipped horizontal rendering/input in [GameView.Route.cs](../Scripts/Presentation/GameView.Route.cs), and cached native SVG emblems in [GameView.Icons.cs](../Scripts/Presentation/GameView.Icons.cs). Geometric tests cover 640 seeded maps; `mapscroll` exercises actual wheel, drag, keyboard and post-scroll click input.

The expansion includes five generated districts and a central finale, forty progressively unlocked cards, tactical squads, vendors, supplies, relics and three room-entry autosaves. Four districts unlock the finale; the fifth is optional. The current campaign section of the [design document](GAME_DESIGN.md) overrides older milestone assumptions.

- [project.godot](../project.godot) pins the Godot 4.7 .NET project; [FutureDark.csproj](../FutureDark.csproj) pins `Godot.NET.Sdk/4.7.2` and targets .NET 8. [global.json](../global.json) selects .NET SDK 10.0.300 with patch roll-forward.
- [Definitions.cs](../Scripts/Rules/Definitions.cs) contains typed immutable C# records and the small authored content catalogue.
- [Combat.cs](../Scripts/Rules/Combat.cs) owns seeded shuffles, card zones, phases, queries, recipients, intents, temporary effects and combo events.
- [CombatActions.cs](../Scripts/Rules/CombatActions.cs) resolves typed actions, supplies, status damage and terrain triggers. [EnemyTactics.cs](../Scripts/Rules/EnemyTactics.cs) creates committed plans, forecasts squad bonuses and resolves stable movement/action order.
- [RunState.cs](../Scripts/Rules/RunState.cs) owns the route, deck, organisation HP handoff, events, rewards and terminal transitions. During combat, `RunState.Hp` reads the battle's authoritative HP, not a second UI copy.
- [ExpansionContent.cs](../Scripts/Rules/ExpansionContent.cs) authors the expanded card pool, specialist squads, relics and supplies.
- [BoardTerrain.cs](../Scripts/Rules/BoardTerrain.cs) generates connected district layouts with elevation, ramps, walls, cover and hazards. [CombatTerrain.cs](../Scripts/Rules/CombatTerrain.cs) resolves cover and environmental damage. Fire recipients are snapshotted before breaking cover; ranged high-ground bonuses affect board units, never organisation HP or proximity intel.
- [Progression.cs](../Scripts/Rules/Progression.cs) defines frozen per-run unlock pools and idempotent terminal XP awards. [GameView.Progress.cs](../Scripts/Presentation/GameView.Progress.cs) owns automatic checkpoints, settlement, collection and abandonment. Award persists before save deletion so a failed deletion cannot duplicate XP.
- [RunSaveStore.cs](../Scripts/Rules/RunSaveStore.cs) stores validated, versioned snapshots using a unique run ID as the filename. Writes go through a flushed temporary file and replacement; loading reconstructs the seed-generated route and optionally re-enters the saved room. Mid-room effects never enter the saved entrance snapshot.
- [Main.tscn](../Scenes/Main.tscn) hosts [GameView.cs](../Scripts/Presentation/GameView.cs), a scalable Godot Control with shared draw/input coordinates, depth-sorted vector pieces, explicit command feedback, keyboard focus, modals and combo-only audio/animation. Logical resolution commits once before presentation; inputs lock briefly during resolution.
- The view's [campaign partial](../Scripts/Presentation/GameView.Campaign.cs) handles city/route/event/vendor/save interfaces; its [tactical partial](../Scripts/Presentation/GameView.Tactical.cs) handles inspection, category art, input-driven card travel, movement interpolation and turn announcements. Save failures and unreadable slots are surfaced in the UI and Godot diagnostics.
- [GameView.World.cs](../Scripts/Presentation/GameView.World.cs) projects larger raised boards and the six-section city. [GameView.Options.cs](../Scripts/Presentation/GameView.Options.cs) handles display, text/UI scaling, independent audio channels, focus muting and motion/intensity/speed settings. Settings and the XP profile are separate from version-2 run snapshots.
- [Tests](../Tests) contains a dependency-free console rule runner and deterministic tactical policy. Native smoke scenarios inject real Godot mouse/key events and optionally save viewport captures.

**Deliberate simplifications:** Authored definitions use immutable typed C# records rather than Godot Resource assets so the compact catalogue and simulation can be tested without the engine. All screen presentations share a single native Control instead of separate scene hierarchies. Neither choice adds a generic effect engine or external UI framework; content can migrate to Resources if editor-based authoring becomes necessary.

**Validation:** The package-free runner covers 34 behavioral groups, including full campaigns, card resolutions, squad disruption, planar routes, terrain connectivity, high ground, shot occlusion, ledge displacement, hazards, linked events, idempotent XP, three slots and file-backed room rollback. Native scenarios cover map/combat input, cover targeting, options persistence/audio focus muting, unlocks and autosave/Continue. Smoke scenarios isolate settings, profile and saves together, then delete only their owned temporary directory. These checks do not replace human balance or accessibility playtesting. Instructions are in the [README](../README.md#validate).

## 1. Technical direction

**Confirmed:** Godot, C#, solo development, desktop first, 2D board with 2.5D characters.

**Proposed foundation:**

- Use the .NET edition of a pinned stable Godot 4 release and its supported .NET SDK.
- Start with a simple 2D renderer appropriate to the eventual visual style; avoid assuming 3D is required.
- Use plain C# for rule calculations and Godot nodes for scene lifecycle, input, and presentation.
- Use typed Godot Resources for authored card, troop, enemy, board, and encounter definitions.
- Keep mutable battle state separate from shared Resource assets.
- Prefer explicit phases and small direct methods over a generic rules engine.
- Inject a seeded random source for shuffling and route generation so failures can be reproduced.
- Ship one authored area first; procedural generation is not required.

**Open before coding:** Choose the exact engine/SDK versions and accept or revise the proposed gameplay defaults.

## 2. Suggested project layout

These are proposed directories and responsibilities, not existing code.

| Directory | Purpose |
|---|---|
| `Scenes` | Map, combat, encounter result, and reusable UI scenes |
| `Scripts/Rules` | Grid queries, targeting, damage, card zones, and phase rules |
| `Scripts/Combat` | Combat state and controller integration |
| `Scripts/Run` | Run state, map traversal, rewards, and encounter transitions |
| `Scripts/Presentation` | Board views, input, previews, animation, and HUD |
| `Data/Cards` | Authored card definitions |
| `Data/Troops` | Troop stats and movement/attack patterns |
| `Data/Enemies` | Enemy definitions and repeating routines |
| `Data/Boards` | Valid cells, deployment cells, and terrain |
| `Data/Encounters` | Fights, events, and the prototype area graph |
| `Tests` | Rule tests when test tooling is introduced |

Keep the initial implementation compact. Split files when they acquire distinct responsibilities, not merely to match this table.

## 3. Main scenes and ownership

### Run scene

Owns the active run and switches between map, combat, events, rewards, and run results.

`RunState` stores faction, organisation HP/max HP, the run deck with instance IDs and upgrades, route position, and run seed. Add currency only if an actual prototype reward/event needs it.

Do not store organisation HP independently in the map and combat UIs. They must read the authoritative run/combat state.

### Map scene

Shows the current area's node graph, selected route, completed nodes, and legal next nodes. Selecting a node launches exactly one encounter.

### Combat scene

Suggested children:

- Board view and tile overlays.
- Troop/enemy views.
- Hand and AP display.
- Organisation HP/block display.
- Enemy intent displays.
- Phase controls and discard selector.
- Combat result overlay.

`CombatController` owns the phase transition flow and calls rule methods. UI code requests actions; it does not calculate damage or mutate card piles directly.

### Event/result scenes

Present explicit choices and apply their effects once. Returning to the map preserves organisation HP and deck changes while clearing encounter-only state.

## 4. Data model

### Immutable authored definitions

| Definition | Essential content |
|---|---|
| Card | ID, faction/shared pool, category, AP cost, targeting, effects, upgrade |
| Troop | ID, base HP, movement pattern, attack pattern, damage, presentation |
| Enemy | ID, base stats, ordered repeating action sequence |
| Enemy action | Category, attack damage/pattern or explicit non-attack effect |
| Board | Valid coordinates, deployment cells, terrain |
| Encounter | Board, enemy placements, reward configuration |
| Event | Choices, requirements, explicit consequences |
| Area | Nodes, edges, encounter references, terminal boss |

Use enums and typed effect fields for the small initial effect set. Avoid an expression language, reflection-driven effect scripting, or a complex inheritance tree.

### Runtime instances

| State | Essential content |
|---|---|
| Card instance | Unique ID, definition ID, upgrade state, current encounter zone |
| Troop instance | Unique ID, source card ID, coordinate, HP, block, remaining allowances |
| Enemy instance | Unique ID, definition ID, coordinate, HP, block, routine index |
| Tile effect | Source, coordinate(s), typed effect, expiry rule |
| Combat state | Phase, round, AP, piles, units, board effects, block, outcome |
| Intel state | Visibility sources and explicit card effects with durations |

A troop's source card must be traceable throughout deployment, defeat, recovery, and combat cleanup. Never identify two duplicate cards solely by definition ID.

## 5. Rules contracts

### Board and patterns

- Represent playable cells as integer grid coordinates with membership checks.
- Keep coordinate-to-screen conversion out of movement and targeting rules.
- Validate deployment against the starting zone, occupancy, and tile effects.
- Movement patterns and attack patterns are separate definitions.
- Centralise legal-target queries so previews and action resolution agree.
- Define whether movement can jump and whether intermediate cells matter for each pattern.
- Prevent movement to missing or inaccessible cells, including holes in irregular boards.
- Keep movement denial, attack occlusion, and vision occlusion separate.

### Phase controller

Suggested phases: round start, draw, card play, troop movement, troop attack, discard, enemy resolution, round end, victory, defeat.

Expose legal commands for the active phase. Reject invalid requests with clear UI feedback and development diagnostics; do not silently apply partial actions.

Lock gameplay input during resolution animations. Commit logical effects once, then animate their results; repeated clicks must not replay effects.

### Cards and draw

- Validate AP, target, phase, and card ownership before spending or moving a card.
- Resolve five draw attempts, checking the nine-card hand limit on each.
- Reshuffle discard only when a draw needs a card and the draw pile is empty.
- Do not shuffle in-play or unavailable troop cards into the draw pile.
- End-of-turn discard requires `min(2, hand count)` selected cards.
- Rebuild encounter zones from the run deck at each combat start.
- Keep upgrades and permanent deck modifications separate from encounter effects.

### Damage and protection

For an attack, determine recipients from authoritative board state, then apply:

1. One damage application to the organisation, regardless of board position or obstacles.
2. One application of the same base damage to each troop covered by that enemy's attack.
3. Independent block consumption for each recipient.
4. Troop defeat and card unavailability where HP reaches zero.
5. Immediate organisation defeat if HP reaches zero.

Keep organisation damage outside any troop line-of-sight or target-availability condition. This is the most important regression boundary.

Stop enemy resolution once the run ends. Only advance routines for actions that actually resolve under the chosen outcome rules.

### Enemy routines and intel

- Read the current action from the routine index.
- Advance and wrap the index after that enemy resolves its action.
- Resolve enemies in a stable, documented order; proposed default is encounter spawn order.
- Recalculate visibility after movement, deployment, death, and relevant card effects.
- Keep exact enemy action data in the simulation, but expose a filtered presentation model.
- Hidden UI must not leak exact damage through previews or debug overlays intended for players.
- Compute the danger warning from the authoritative upcoming enemy actions, including unseen enemies.
- Respect intel duration and hide exact details when a revealing source expires.

### Combat cleanup

- Persist organisation HP, card upgrades, and explicit run-level rewards.
- Clear troop HP, troop block, organisation block, tile effects, intel effects, routine state, and encounter card zones.
- Return all run-deck troop cards, including defeated troops, to next combat's setup.
- Apply boss recovery once at the intended transition.

## 6. UI and input outline

Desktop prototype controls are **proposed**:

- Click a card to inspect/select it, then click a valid target.
- Click a troop during its movement phase to display legal moves and automatic attack previews.
- Click its current cell or a Hold control to stay still.
- Right-click or Escape cancels an uncommitted selection.
- Explicit controls advance from card play to troop actions and confirm mandatory discard.
- Hover/focus displays exact rules text and relevant numerical values when information is known.

Always distinguish selected tiles, valid movement, deployment, friendly attack patterns, enemy threats, and denied cells using shapes/icons as well as colour.

Show separate organisation and troop block values. Display only the rough enemy action when intel is absent. Make red haze optional and offer a non-flashing text/icon warning.

For later mobile compatibility, avoid rules that depend on hover, keep input routed through semantic commands, and plan scalable layouts. Do not build touch controls during the first prototype.

## 7. Development milestones

Each milestone produces a playable or testable increment. Complete its exit criteria before expanding content.

### M0: Lock the small rules contract

**Work:** Pin Godot/.NET versions; decide AP, attack targeting/order, discard timing, block expiry, and initial vision. Accept a movement-only obstacle prototype or resolve attack-blocking geometry first.

**Exit:** A written example round has one unambiguous outcome, including organisation damage, troop damage, discard, and block expiry.

### M1: Board sandbox

**Work:** Load one board, deploy placeholder troops in marked starting cells, implement movement patterns and attack overlays.

**Exit:** At least two troop movement patterns work on an irregular board; illegal deployment and moves are rejected; highlights match rule queries.

### M2: Complete one combat round

**Dependency:** M1.

**Work:** AP, hand/piles, troop deployment cards, automatic attacks, one enemy routine, independent organisation/troop block, round phases, defeat.

**Exit:** A multi-round fight runs without debug state editing. An enemy attack damages the organisation with no troop nearby. A troop can die without its card reappearing that fight.

### M3: Tactical vertical slice

**Dependency:** M2.

**Work:** A small card set covering all four categories, additional troops/enemies, intel, danger warning, movement-denial terrain, temporary effects.

**Exit:** A player can choose organisation protection versus troop protection, reveal and lose intel, and use board effects. Previews and resolved effects agree.

### M4: Small playable run

**Dependency:** M3.

**Work:** One authored branching area, fight/event transitions, healing, deck modification/upgrades, boss, victory/defeat, restart.

**Exit:** Complete the prototype route without developer tools. Organisation HP persists; troops reset; rewards and boss recovery apply once; restart clears the previous run.

### M5: Playtest and presentation

**Dependency:** M4.

**Work:** Placeholder-to-2.5D presentation pass, readable intent and block UI, feedback, accessibility options, balance iteration.

**Exit:** New testers can explain damage and phase outcomes, use intel, and complete or deliberately restart a run without guidance. Record confusing situations before adding content.

### Beyond the prototype

Only after the core loop works: security leader, expanded card pools, additional acts, finale, persistent unlocks, production assets, and eventual mobile investigation.

## 8. Verification matrix

The package-free C# test runner now exercises these contracts. Continue using this matrix for regression tests and focused in-engine checks as content changes.

| Area | Required check |
|---|---|
| Organisation damage | Enemy attack damages organisation with zero deployed troops |
| Obstacles | No obstacle or distance removes organisation attack damage |
| Independent block | Blocking organisation does not protect troops; blocking troops does not protect organisation |
| Multiple recipients | Two affected troops each receive the full base attack, independently blocked |
| Non-attack step | Rest/reinforce does not accidentally cause organisation damage |
| Block timing | Organisation block survives until attacks and expires at round end |
| Troop defeat | Defeated troop card is unavailable until combat ends or an explicit recovery effect |
| Reset | Troops return next fight at fresh HP; organisation HP persists |
| Draw | Five draw attempts with normal reshuffling |
| Hand cap | At nine cards, overflow enters discard; hand never exceeds nine |
| Empty piles | Drawing with empty draw/discard ends safely without a loop |
| Discard | Zero/one/two/three-card hands require zero/one/two/two discards |
| Card conservation | Each card instance is in exactly one zone; no duplicate deployment |
| Upgrades | Permanent upgrades survive fight transitions and are not applied twice |
| Movement | Hold is legal; missing cells and denied cells reject movement |
| Pattern attacks | Every highlighted target follows the agreed attack-order contract |
| Routine | Enemy sequence repeats exactly and remains stable through presentation |
| Intel | Entering/leaving visibility reveals/hides exact action detail correctly |
| Warning boundary | Just below/at the chosen threshold gives the expected warning state |
| Outcome | Organisation at zero ends the run and prevents subsequent queued actions |
| Map | Only connected next nodes can be selected; encounters/rewards resolve once |
| Boss transition | Recovery applies once; next encounter begins with cleared combat state |
| Restart | New run contains no state from the defeated run |

Use deterministic seeds and compact state snapshots for failures. Run the smallest relevant test set after each rules change, then an in-engine fight for scene/input changes.

## 9. Main risks and controls

| Risk | Control |
|---|---|
| Unavoidable organisation damage becomes a block-card tax | Tune encounter damage and recovery around meaningful protection/offence tradeoffs |
| Hidden damage feels arbitrary | Clear broad intentions, useful intel, danger warnings, legible repeatable routines |
| Automatic attacks feel outside player control | Accurate previews, explicit movement commitment, documented target resolution |
| Retained hand plus overflow creates congestion | Show discard clearly and test deck/hand behaviour before expanding card counts |
| Troop cards become stranded during combat | Visible in-play/unavailable zones and explicit recovery rules |
| Shared assets accidentally retain mutable HP or upgrades | Separate immutable definitions from runtime instances |
| Two factions and six acts overwhelm a solo scope | One resistance area first; reuse proven systems before adding content |
| Presentation obscures grid targeting | Keep rules on 2D coordinates and effects behind readable overlays |

## 10. First implementation task

The original next step was an M1-only board sandbox. The accepted implementation request superseded that limit with one complete short resistance run (M1-M4 and an initial M5 presentation pass). Do not expand this prototype into both leaders or the six-act campaign without a new scope decision. The next useful work is human playtesting of combo clarity, hand retention, block tradeoffs and difficulty.
