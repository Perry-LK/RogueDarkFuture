# FutureDark: Game Design Document

## Current build: four factions, leaders, doctrines and operations

This section records the accepted direction of the current build. It supersedes anything below that conflicts with it.

### The commander turn

HQ is the faction leader, not a second health pool. It starts at the center of the rear line and can relocate one tile a turn. **It has no attack.** Enemies plan one move and one routine action per round. They seek a firing position on HQ unless a troop already threatens them. An attack only hits the commander if the actual firing lane still covers its current tile.

A turn is one stage, in a fixed order. This supersedes the earlier build, in which the player triggered each attack and HQ carried a sidearm.

1. **Orders.** Cards, supplies, the leader ability, deployments and moves share one phase and mix freely. Each piece has one move; cards can grant more. Nothing fires.
2. **Discard.** Ending the turn asks for two discards (fewer if the hand is smaller, in which case it is automatic). The rest of the hand is kept.
3. **Action.** Every deployed piece carries out its default action, in deployment order: its support effect (Medic treats adjacent troops, Sentinel shields them, Operator corrodes enemies within two cells), then its whole attack pattern, then any extra attacks cards armed it with this turn (Crossfire Order, Hit and Run, Decisive Push). A piece skips a fuel cell whose blast would reach its own side. The player does not aim: position is the decision.
4. **Enemy.** Committed moves, then each enemy's routine action. Then the next round's draw.

Troop dossiers populate the reserve shown beside the field; encounter hands contain generic Deploy orders instead. Choose any waiting recruit and any legal landing tile. A veteran adds a Forward Deploy order that also reaches the row in front of the deployment zone.

**Why it changed.** Firing every piece by hand made a turn a long list of clicks whose outcome was already decided by where the pieces stood. Making the action automatic puts the whole decision into movement, placement and card timing, and makes a turn read the same way for both sides: orders, then everything acts.

### Zones

A district is no longer just a difficulty number. Each tier of the city has two zone types and `Zones.For(seed, act)` picks one per run; Central Command is always the sixth and last.

| Tier | Zone | Layout | Signature | Commander |
|---|---|---|---|---|
| 1 | Shanty Town | Terraces | Scavenger: Pilfer (draw 1 fewer next round) | Mother Rust |
| 1 | Sewer Network | Channel | Lurker: Tunnel (any open tile within 3) | The Sump King |
| 2 | Fortified Housing Block | Courtyard | Barricader: Lockdown behind shield walls | The Superintendent |
| 2 | Abandoned Warehouse | Docks | Dispatch Rig: summons Forklift Drones; four fuel cells | The Quartermaster |
| 3 | Transit Hub | Platforms | Rail Runner: Diagonals; Platform Turret: Row | The Stationmaster |
| 3 | Relay Station | Mound | Jammer: Scramble (1 less AP next round) | The Listener |
| 4 | Checkpoint Plaza | Steps | Watchtower: holds, attack 7 down its column | The Prefect |
| 4 | Corporate Arcology | Mezzanine | Auditor: Pilfer and Scramble | The Director |
| 5 | Military Garrison | Trenches | Heavy Gunner: Row; Shock Trooper | The Glass Marshal |
| 5 | Drone Foundry | Gantry | Assault Walker: Burst (every cell within 2) | The Assembly Core |
| 6 | Central Command | Citadel | The player faction's nemesis | see below |

- A zone owns its board generation (layout, and how many buildings, cover pieces, fuel cells and hazards), its squads, elites, opening fight, boss and boss escort, and the names of its operations.
- Every layout has a second level and ramps. The middle column is the street: nothing is ever built on it, so there is always a lane between HQ and the far side.
- Zone enemies are themed units built on shared archetypes (same routine shape, own name, look and step names) plus one or two signature units with a rule nobody else has.
- **Nemesis.** The final boss depends on who the player is: The Architect (Resistance), High Marshal Brandt (Security), ARGUS, the Root Process (Collective), The Comptroller (Night Exchange). This answers the earlier open question about faction-specific bosses.
- Presentation is a separate table (`ZoneTheme`): ground and street colours, one muted accent, what stands on a blocked tile, the cover style, the horizon, the weather and the hazard's name. Rules never read it.

### Interface

The combat screen is deliberately three things: the field, the row of cards, and a slim top bar.

- The top bar has six gauges (organisation HP and block, incoming damage, hostiles left, alert, funds, zone) and six icons (deck, record, run sheet, guide, tactical view, pause). Each explains itself in a tooltip; nothing else is permanently on screen.
- The dossier appears in the corner of the field only while something is pointed at or selected, and never takes the mouse.
- Reserves stand beside the field as clickable pads. Clicking one takes up a Deploy order from the hand.
- The card row holds, left to right: AP, the draw pile, the leader ability as a pinned card, the hand, supplies still held as small cards, the turn's four steps with the current one lit, and the discard pile under the End Turn button. A full hand overlaps; cost is top-left so it stays readable.
- Cards travel: dealt face-down from the draw pile and turned over, thrown in an arc onto the discard pile, shuffled back across the row when the draw pile runs out, burnt when exhausted. Deals wait for the board to finish.

Every district has connected terraces, a raised landing option and a second level to climb. Ranged attacks gain +2 per level of downhill fire. Fire Control Relays add attack damage; Aegis Relays mitigate enemy attacks. Both work team-wide and can be disrupted by a hostile entering or firing on their tile. The flat tactical view sacrifices silhouettes for unobstructed tile selection.

### Interactive terrain and feedback

The map is something to use, not scenery. This supersedes the older "no falling damage" and "no explosive barrels" notes below.

- **Fuel cells** are 2 HP cover that detonate when destroyed: 6 damage in the first two districts, 7 in the next two, 8 after, to everything within one cell (diagonals included), both sides, HQ included. They chain. Enemy volleys set them off, and a squad can finish itself that way. Each enemy hit is a Blast Radius combination. Two per board, three from the third district; none start beside HQ.
- **Ledges.** A push, pull or riot-driver shove that moves a piece to lower ground without a ramp is a fall: 3 damage per level, bypassing enemy guard (Long Drop). Uphill shoves stay blocked.
- **Supply cache.** First friendly piece to enter: +1 AP and draw 1. A hostile entering removes it. One per board, two from the third district, always outside the landing zone.
- **Uplink.** One per board on the highest open tile. While HQ or a troop stands on it every enemy plan counts as observed. It is not consumed and grants nothing else.
- **Feedback.** Every impact has a shot, a landing and an aftermath: tracers from the shooter (card effects fire from HQ), sparks, a hit flash on the target, debris when cover breaks, a fireball, shockwave and scorch mark for fuel cells. Pieces drop in when deployed and break up when the hit that removed them lands. Ordinary fire stays in the ivory and grey palette with quiet foley; cyan, amber, camera shake and the loud hit remain reserved for combinations and detonations. Reduced motion swaps all of it for static outlines and text.
- **Previews.** With a piece selected, hovering a legal tile shows the path, the climb or descent, and which targets it could fire on from there. Targets in the current pattern show the damage a shot would deal before defence. Known enemy firing lanes are tinted on the ground at all times; hovering a fuel cell outlines its blast.

**Why it changed.** The earlier build played one faction through a branching node route with random relic pickups, which read too much like other deckbuilders. The run structure now leans on what is specific to FutureDark: territory, committed enemy plans, and a leader with a point of view.

### Factions and leaders

Four factions, one leader each, all playable from the first run. Factions share the combat rules and a shared card pool; each adds its own cards, troops, doctrines, starter deck and leader.

| Faction | Leader | Identity | Troops |
|---|---|---|---|
| The Resistance | Mara Okonkwo, the Courier | Mobility, reconnaissance, improvised traps | Runner, Marksman, Breacher, Sapper |
| District Security | Halden Rook, the Inspector | Formations, shields, controlled advances | Trooper, Sentinel, Field Medic |
| The Signal Collective | Wren, the Operator | Corrosion, jamming, expendable drones | Strike Drone, Operator |
| The Night Exchange | Madame Sable, the Broker | Funds, supplies, hired muscle | Bruiser, Fixer |

- A **leader passive** is a set of stat modifiers active all run. A **leader ability** is used during card play, costs no AP, and recharges for a fixed number of rounds. Abilities resolve through the same effect pipeline as cards.
- Rewards offer mostly faction cards (two thirds, rounded up) plus shared cards. Vendors stock three of each.
- Security's campaign faces the same garrisons as everyone else: Rook is taking command from the people who built it, not defending it. Only the final commander differs by faction.

### Doctrines replace relics

- No random relic pickups and no relics at vendors.
- Beating a district headquarters offers **three doctrines** (one from the faction when any remain). Each is a permanent run-long change with an explicit cost. The player may decline.
- A doctrine is only stat modifiers, so its text is the whole rule. 6 shared, 3 per faction.
- Red zones and headquarters pay **veteran** card rewards (already upgraded). Vendors sell a **refit** (upgrade one card) for a rising fee.

### District operations board replaces the branching route

- A district is a 5x3 grid of blocks holding 9-13 operations. Column 0 is the foothold; the headquarters is on the far side. The middle row always exists, so every block is reachable.
- An operation is open when it is in the foothold column or orthogonally adjacent to a secured block. The headquarters opens once any block beside it is secured.
- Kinds: Skirmish, Red zone, Contact, Exchange, Sabotage, Headquarters. Each district guarantees an Exchange, a Red zone, a Sabotage and two story contacts.
- **Alert** rises by 1 per completed operation (Red zone 2, Sabotage -2, some contact choices change it). Tiers: 2 watchful (+2 enemy HP), 5 hunted (+4 HP and an extra patrol in every fight), 8 lockdown (every other operation closes; the headquarters commander gains +8 HP). Alert resets in each new district.
- The tension is deliberate: more operations give more cards and funds but a harder district and boss.
- Districts are still taken in order (Outer Blocks to Glass Ward) to keep the run-down-to-high-rise progression. Four open Central Command. The fifth is optional but **unites the city**: +8 maximum HP (gained immediately), +1 AP in the first round of every fight, and two doctrine picks instead of one. It is deliberately not a full heal.

### Economy and limits

- Funds are meant to be short. Victory pays 14 (skirmish), 28 (red zone), 44 (headquarters) or 8 (sabotage). Cards cost 50-65, supplies 30-50, removal 60 (+20 per use), refit 70 (+25 per use). Shakedown pays 5 and an Open Contract 7.
- Enemy guard is capped at 12 so a unit that keeps bracing cannot stall a fight.

### Kept from the previous direction

Three AP, five draws, nine-card hand, two-card cleanup; pick one card from an offer after a fight; committed enemy plans; terrain, cover and hazards; linked story events; three autosaved runs; XP unlock packs with no permanent stat boosts.

### Other additions in this build

- 61 collectible cards and recruit dossiers, 11 troop types, a Field Engineer enemy that repairs its squad, 8 supplies, and an informant event that trades funds against alert.
- New statuses: **suppressed** (an enemy's attacks deal less this phase) and per-enemy **bounty** (funds paid when it dies).
- Funds earned by cards during a fight (Shakedown, Open Contract) are paid out on victory.
- Menus rebuilt: title, leader select, options with sliders, pause, run slots, collection, field guide. Per-leader records (runs, victories, best districts) are kept with the unlock profile.

### Still open

- Balance of the four factions, of the ten zones and of alert pacing needs human playtesting. The automated policy completes campaigns in every zone, which is a regression check and not a difficulty target.
- Whether leaders should eventually be unlocked rather than all available.
- Faction-specific narrative and events. (Faction-specific final bosses now exist.)

## Five-district campaign (previous direction; still valid except where superseded above)

The working map/icon/UI preview was approved; the remaining systems below were implemented. Multiplayer remains deferred. The Security faction, deferred at the time, is now playable (see above).

The interface retains:

- A horizontally scrollable, non-crossing route graph, with variable-length angular street connections and reconvergence only at encounter nodes. Mouse wheel, map/scrollbar dragging and keyboard navigation are supported.
- Textured illustrated dystopian emblems. Main HUD/actions favour icons and numbers; hover/focus explains them. Keep full card rules and important confirmations readable.

The campaign adds:

- Five main districts and a short central finale. Keep the two-thirds threshold: the centre unlocks after four districts, with the fifth optional.
- District-specific generated battlefields, roughly 7x6 through 9x8. Start with similar small squads; later encounters prioritise tougher specialists rather than simply flooding the board, while gradually increasing numbers.
- Raised streets, rooftops and walkways connected by ramps. Normal movement changes levels via ramps; leap pieces may jump one level. Ranged troop attacks gain +1 damage against lower targets. Organisation damage does not gain this bonus.
- Solid walls block troop fire but do not change proximity intel. Add destructible cover and persistent environmental hazards. No falling damage: pushes and pulls must follow connected terrain/ramps. Explosive barrels and switch/lift systems are not included.
- Linked narrative events with consequences in later encounters.
- Ten-card Resistance starter: two Runners, three basic direct attacks, three organisation-block cards, one Recon and one Forced March. Future factions receive their own basic thematic decks.
- XP from victories and defeats unlocks themed card packs for future runs, aiming to open the current collection within roughly 3-5 meaningful runs. Unlock options, not permanent stat boosts.
- Up to three concurrent autosaved runs replace manual saves. Continue selects the most recently played run. Autosave on room entry; loading restarts that room. Both save-and-return-to-menu and save-and-quit preserve checkpoint semantics. Explicit abandonment awards no XP. No legacy manual-save files were present to remove.
- Options on title and pause menus: master, ambience/music, combat and UI volume; default volume 50%; mute on focus loss. Add quiet dark ambience and subtle UI clicks, retaining the strongest feedback for combinations.
- Visual options: windowed/borderless/fullscreen, resolution, UI/text scale, shake strength, flash/combo intensity, reduced motion and a separate fast-animation mode.

Districts are Outer Blocks, Foundry Belt, Signal Ward, Civic Spire and Glass Ward. Factory gantries, mirrored signal platforms, civic terraces and glass-ward flanks have distinct generated layouts. Enemies can damage cover, but a shot never extends through cover it just destroyed. Environmental hazards affect entry (including deployment) and each enemy phase.

The courier/relay chain enables later boss sabotage; broker investment leads to vendor discounts and a dividend, while theft strengthens later elites. Story state rolls back with the room entrance.

XP is awarded only once per completed/lost run: `min(160, victories * 8 + completed districts * 18 + (victory ? 40 : 0))`. Cumulative thresholds are 0/60/140/240/360; Disruption, Chemical Warfare, Formations and Logistics add card/relic options. A run's unlock tier never changes after creation. Unlocks survive run deletion. Native and deterministic verification instructions are in the [README](../README.md#validate).

## First expanded prototype (historical)

The following records the earlier two-act build; current campaign, terrain, progression and autosave decisions above supersede it:

- **Board-first UI:** compact phase/HP/funds bar, small enemy-intent badges, one hover/selection inspector, straight card row. Dossier cards use olive (troop), rust (action), steel blue (block), and faded purple (board), with separate category symbols. Card dealing, hover lift, play/discard travel and piece movement animate; reduced motion removes movement.
- **Two acts plus central command:** Outer Blocks and Glass Ward each generate a seeded nine-room branching route on entry. Icons open encounter dialogs. Paths commit forward; branches are left behind. Events, fights and red zones vary by seed; a vendor and act boss are guaranteed.
- **Between-act city overview:** jagged district borders, rough streets, rundown outer architecture and denser high-rises. Completed districts fill with faded amber. The centre unlocks after `ceil(main act count * 2 / 3)` completions, requiring both current acts.
- **Enemy squads, not enemy decks:** movement and fixed routines are authored per type. Plans lock at round start. Occupied/denied destinations cause a hold, not surprise retargeting. Actual troop attacks are restricted to the overlap of the committed area and the pattern from the actual final position; organisation damage is never removed by a blocked move.
- **Enemy synergies:** marked troops enable a surviving, unjammed spotter's sniper bonus; adjacent shield units provide breakable formation armour; commanders empower nearby allies; controllers lay hazards that riot units push troops into; relay carriers summon drones into committed landing tiles. Summons wait until the next round and squads cap at six. Jam disables movement, action and support for the entire enemy phase.
- **Action-heavy builds:** forty distinct cards and six troop types support precision, corrosion/detonation, displacement/traps, formations and supply manipulation. A small troop core can support an action-led deck. No special starter-deck selection was added.
- **Economy:** one wallet across the run, reset on new runs. Initial HP is 64 and funds 65. Vendors sell cards, supplies and relics, buy back only supplies at half price, and offer paid card removal (45 funds initially, +15 per use, minimum eight cards).
- **Supplies:** three slots, one item each. One free use per round in card play. Cards and relics can increase uses or improve effects. Recovery and AP/draw engines exhaust where necessary to avoid self-sustaining loops.
- **Relics:** twelve passive upgrades, active for the entire run, reset on a new run. Elite/boss victories grant an unowned relic when one remains; vendors and black-market events can also grant them.
- **Manual saves:** one slot per unique run, unlimited distinct runs. Saving during a room stores its entrance snapshot; reloading restores all resources and deterministic content together. Saving at a route/city boundary stores that boundary. No autosave. Defeat deletes that run's saved slot.

Normal victories recover three HP and grant twenty funds; elites grant forty-two funds; bosses recover eighteen HP and grant sixty-five funds, before relic modifiers. Healing caps at maximum. Events offer explicit costs and resolve once. Rewards may be skipped.

### Additional combo contracts

- **Breach:** a direct hit consumes one mark for +3 damage (+5 with Targeting Prism). Troop previews include the mark bonus exactly once.
- **Meltdown:** Detonate consumes all corrosion and adds twice its stack count. Corrosion otherwise ticks before enemy movement, ignores guard, and decays by one.
- **Dead End:** entering a friendly trap or mine triggers and consumes it once; displacement can force this. Traps root for the pending enemy phase.
- **Fire Support:** Breach Charge adds five damage when a friendly troop is within two Manhattan cells.
- **United Front / Hold Fast:** Rally grants bonuses to currently adjacent allies; Entrenched Fire requires no movement that round.
- **Hotwired:** an amplified damaging supply produces combo feedback on actual HP loss. Non-damaging supply setup remains quiet.

All successful enemy combinations also produce feedback. Normal hits, empty setup, fully absorbed hits and failed moves remain visually restrained. Difficulty needs continued human playtesting; automated tactical policies are regression checks, not a promise of a target human win rate.

## Initial prototype decisions (historical)

The repository now contains the **short playable resistance run**, rather than only the M1 board sandbox. This scope and the following defaults were accepted for the first implementation; they supersede conflicting "Open" or "Proposed" labels below for this prototype only.

- Godot 4.7.2 .NET, C#, desktop. Layered vector silhouettes on a dimetric 2D grid implement the 2.5D presentation without 3D models.
- Brutalist tactical-terminal aesthetic: charcoal, concrete, worn ivory. Electric cyan and hot amber are reserved for successful combo feedback; ordinary turns remain desaturated. A muted red incoming-threat warning is the accessibility exception.
- Controlled combo trails, brief impact rings, a small board-only impulse and synthesized audio. Reduced motion replaces motion effects with a static target outline; audio and threat haze have separate controls.
- Three AP; five draw attempts from an initially empty hand; nine-card cap; one basic move per troop; all covered enemies hit in deployment order. Close card play before movement. Choose `min(2, hand size)` discards after automatic attacks, before enemy actions. The attack control explicitly holds every unused move.
- Terrain and temporary denied tiles affect destinations only, never attacks, organisation damage, or vision. Breachers can jump intermediate cells; all movement rejects occupied, missing or denied destinations.
- Organisation and troop block are consumed independently and expire after enemy actions. Enemy guard stacks and remains until consumed. Enemies resolve in spawn order; organisation defeat stops resolution immediately.
- Manhattan-distance-two proximity reveals the next intent. Recon reveals all enemies for the current round (two rounds when upgraded). Unobserved intent never exposes exact damage or target tiles. The warning uses raw incoming organisation attack damage at or above 25% of current HP, independent of block.
- Starting organisation HP: 56. The relay offers either 14 healing (capped at maximum) or one permanent card upgrade. Normal fights offer one of three random cards or a skip. Boss victory applies eight recovery once and ends the prototype.
- No mid-run save or permanent unlocks; accessibility settings alone persist.

### Combo contract

1. **Ghost Signal:** A Marksman attacking while Recon Sweep's intel effect is active gains +3 damage. Proximity intel alone does not enable this.
2. **Momentum:** A Runner affected by Forced March gains +3 damage after making at least two actual moves this round. Holding is not movement.
3. **Kill Circuit:** A troop with Coordinated Strike attacking an enemy on Exposed Ground gains +3 additional damage, on top of Strike (+2) and exposure (+2).

Different combos stack. Multiple copies of Recon refresh duration, rather than multiplying Ghost Signal. Strike bonuses stack, but Kill Circuit adds its +3 once per hit; exposure on a tile is replaced rather than multiplied. Combo audiovisual events require **positive enemy HP loss** after guard. An armed combo or fully guarded hit produces no spectacle.

### Authored starting content

The sixteen-card starting deck contains two Runners, two Marksmen, one Breacher, three Emergency Networks, one Field Armour, one Intercept Package, two Recon Sweeps, one Forced March, one Coordinated Strike, one Barricade and one Exposed Ground.

| Piece | Cost | HP / attack | Move | Attack |
|---|---|---|---|---|
| Runner | 1 | 11 / 3 | One orthogonal cell | Orthogonal neighbours |
| Marksman | 2 | 8 / 4 | One orthogonal cell | Up to four cells toward row 1 in its column |
| Breacher | 2 | 14 / 4 | Knight leap | All eight adjacent cells |

Recon costs zero; other non-troop cards cost one. Network and Armour grant seven block to their respective recipients; Intercept grants four to each. Barricade and Exposed Ground last two enemy phases. Upgraded troops gain two HP and one attack; block cards gain three block; Recon/Barricade gain one phase of duration; March gains another move; Strike/Exposed gain one damage.

Route: **Checkpoint 09** -> **Dead Frequency** (event) or **The Foundry** (fight) -> **Underpass** -> **The Warden**. See the [README](../README.md) for controls and validation commands. The remainder of this document retains the wider design and deferred decisions.

## 1. Vision

**Confirmed:** A dark-future dystopian tactical deckbuilding roguelike. The player controls one faction leader per run, travelling through a district represented by branching encounter maps. Battles combine card play, chess-inspired troop movement, automatic patterned attacks, and persistent organisation health.

### Design pillars

1. **Protect the movement, or protect its people.** Organisation block and troop block are separate investments.
2. **Commit at the right moment.** Deploy and position troops to exploit enemy routines without leaving them exposed.
3. **Information is a resource.** Broad enemy intentions are visible; proximity and intel cards reveal actionable detail.
4. **Build a tactical identity.** Troop, action, block, and board cards support different approaches to the same core rules.
5. **Make the board readable.** Movement, attack patterns, danger, deployment zones, and temporary effects need clear previews.

### Core player decisions

- Spend AP on deployment, damage, intel, board control, or protection?
- Block organisation damage, troop damage, or some of each?
- Move into attack range now, remain safe, or spend a card to create a better opening?
- Keep a useful card for later or discard it to manage the hand?
- Take a risky encounter for deck improvement or seek recovery through an event?

## 2. Presentation and platform

| Topic | Decision |
|---|---|
| Working title | **Confirmed:** FutureDark |
| Engine/language | **Confirmed:** Godot with C# |
| Presentation | **Confirmed:** 2D board with 2.5D characters |
| Initial platform | **Confirmed:** Desktop |
| Later platform | **Confirmed direction:** Mobile, substantially later |
| Development scale | **Confirmed:** Solo-developer prototype |
| Engine release | **Proposed:** Pin a stable Godot 4 .NET release at project creation |

**Proposed art direction:** Industrial architecture, surveillance infrastructure, harsh artificial light, worn equipment, and strong faction silhouettes. Resistance uses improvised equipment and repurposed technology; security uses standardised equipment and institutional visual language.

For the prototype, interpret 2.5D as layered character art with depth sorting on a 2D board. Actual 3D models are an **open presentation choice**, not a requirement for proving combat.

## 3. Playable factions

**Confirmed:** Each run uses one leader. Both factions challenge the same district and share the core gameplay rules.

| Faction | Confirmed identity | Proposed mechanical emphasis |
|---|---|---|
| Resistance | Rebels challenging the status quo | Mobility, reconnaissance, improvised board control |
| District security | Security chief trying to make a name for themselves | Formation play, reinforcement, controlled advances |

Each leader has faction-specific card options alongside a shared card pool. Differences should be comparable to distinct deckbuilding characters, not separate games.

**Current build:** Resistance, District Security, the Signal Collective and the Night Exchange are all playable, one leader each. See the first section of this document.

**Open:** The security campaign's exact opponents, political relationships, and reasons for confronting each district boss. Reuse the district structure without assuming every faction has identical enemies or events.

## 4. Run structure

**Confirmed full-game target:** Five main acts, followed by a short sixth-act finale.

- A main act covers an area of the same district.
- Each area is a branching tree of encounter nodes.
- Nodes are fights or events.
- Each main act ends with a boss encounter.
- The sixth act is a short final-boss-style conclusion; its precise encounter count is open.
- Organisation HP persists across encounters and acts.
- Healing can occur at events and after an act boss before entering the next act.
- Organisation HP reaching zero ends the run.
- Defeat requires starting another run.
- Permanent unlocks are desirable later, but excluded from the initial scope.

**Proposed thematic progression, not approved locations:**

| Act | Area concept | Design purpose |
|---|---|---|
| 1 | Outer blocks | Teach deployment, block, and simple routines |
| 2 | Industrial belt | Introduce more board effects |
| 3 | Transit and surveillance grid | Test information and positioning |
| 4 | Administrative core | Combine established enemy behaviours |
| 5 | Command precinct | Test complete deck strategies |
| 6 | District stronghold | Short finale using established rules |

No separate shop, rest, or elite node category is required for the prototype. Recovery and deck modification can be delivered through events.

## 5. Combat board

### Geometry and deployment

**Confirmed:**

- Boards are grid-based but may have different dimensions and shapes.
- Battles may contain one or many enemies.
- Troops deploy only into the player's starting area.
- Troops have piece-specific movement and attack patterns inspired by chess.
- Cards can modify tiles, deny access, extend movement, or alter damage and other board states.

**Proposed:** Use an orthogonal square grid represented by a set of valid coordinates, rather than assuming every board is a filled rectangle. Mark deployment tiles explicitly.

Display valid moves, deployment cells, and attack patterns before commitment. A troop may stay still.

### Obstacles: unresolved detail

**Confirmed invariant:** Obstacles, distance, and troop positioning never prevent the organisation-damage component of an enemy attack.

**Open:** The earlier description of obstacles being "fully in the way" and diagonals not blocking needs a concrete rule for troop attacks, incoming troop damage, movement, and vision. Do not silently interpret these as the same system.

**Proposed prototype restriction:** Begin with inaccessible terrain that affects movement only. Add attack-blocking terrain after deciding straight-line and diagonal examples. Keep organisation damage unchanged in every case.

## 6. Combat round

**Confirmed phase order:** Draw cards -> play cards -> troop actions -> enemy turn.

**Proposed precise resolution:**

1. **Round start:** Reset AP to the configured per-turn amount.
2. **Draw:** Attempt five draws, resolving hand overflow immediately.
3. **Card phase:** Spend AP and play legal cards in any order.
4. **Troop phase:** Choose movement or hold for each troop, then resolve automatic attacks.
5. **Hand cleanup:** Choose two cards to discard; discard all remaining cards if fewer than two are held.
6. **Enemy phase:** Resolve each surviving enemy's current routine step.
7. **Round end:** Expire organisation block and applicable temporary effects; advance surviving enemy routines.

The placement of mandatory discard after troop actions and before enemy resolution is **proposed**, since only the broad phase order and end-of-turn discard were confirmed.

**Proposed:** Card play ends when the troop phase begins. Extended movement and other action-card effects can grant explicit allowances consumed during the troop phase.

### Troop control and automatic attacks

**Confirmed:**

- The player may choose not to move a troop.
- Troop movement follows that piece's movement type.
- Attacks are automatic according to the troop's attack pattern unless a card overrides it.
- The UI highlights targets covered by the pattern.

**Proposed defaults:**

- Each troop may make one basic movement per round; holding uses no AP.
- The player completes movement decisions before automatic attacks begin.
- Every living enemy in a troop's highlighted pattern is hit once by its basic attack.
- Resolve troop attacks in deployment order; dead targets are skipped.
- Recalculate highlights after moves and relevant card effects.

**Open:** Confirm whether every covered target should be hit or whether some troop patterns select only one target. Multi-target attacks and ordering are prototype defaults, not established requirements.

## 7. Organisation HP, troop HP, and block

### Damage contract

**Confirmed:** Every enemy attack deals its attack damage to organisation HP and the same base amount to every troop that attack reaches. The organisation is an off-board HP pool.

Each recipient has an independent block pool:

`HP loss for a recipient = max(0, incoming damage - that recipient's block)`

**Proposed:** Block absorbs and is consumed by incoming damage. Organisation-targeted block protects only the organisation; troop-targeted block protects only its selected troop unless a card explicitly says otherwise.

Example: An enemy attacks for 6. Organisation block is 4, and an affected troop has 2 block. Organisation loses 2 HP and the troop loses 4 HP. A troop outside the pattern takes no damage; the organisation still loses 2 HP.

An enemy with no troop targets still attacks the organisation. An obstacle never redirects or cancels that organisation attack. Killing the enemy before its turn prevents its action; a future explicit attack-cancellation effect would need equally explicit card rules.

### Persistence and defeat

- **Confirmed:** Only organisation HP persists between fights.
- **Confirmed:** Troops remain deployed during a fight until defeated.
- **Confirmed:** A defeated troop is unavailable for the remainder of that fight unless a special effect changes this.
- **Confirmed:** After combat, all troop cards return to the deck and the board is prepared afresh next fight.
- **Proposed:** Every troop begins a new fight at its normal full HP.
- **Confirmed:** Organisation block expires at the end of the turn.
- **Proposed timing:** Expire organisation block after enemy actions, not before.
- **Proposed:** Troop block also expires after the enemy phase.
- **Proposed:** On organisation HP reaching zero, defeat resolves immediately, even if a simultaneous effect would otherwise complete the fight.

## 8. Cards, AP, and deck lifecycle

### Card categories

| Category | Confirmed purpose |
|---|---|
| Troop | Place a persistent combat piece in the deployment area |
| Action | Perform tactical actions, including intel or modified movement |
| Block | Protect the organisation or troop recipients |
| Board | Change tiles and board conditions |

Cards can be upgraded and the deck can be modified.

### Hand and draw rules

**Confirmed:**

- Five cards are drawn by default at the beginning of a turn.
- Maximum hand size is nine.
- Excess drawn cards go to discard, not permanent removal.
- When the draw pile runs out, the discard pile is shuffled into a new draw pile.
- Played cards go to discard unless represented by a piece in play or an explicit card rule.
- Two cards must be discarded at turn end; if fewer than two remain, discard the remaining hand.
- Unplayed cards not selected for discard remain in hand, subject to the timing proposal above.

**Proposed AP default:** Three AP per round, no carryover. Tune costs and AP together rather than treating this as final balance.

### Card state rules

**Proposed implementation contract:**

- A card instance occupies exactly one encounter zone: draw, hand, discard, in play, or defeated/unavailable.
- Deploying a troop moves its card to the in-play zone; it cannot be drawn while deployed.
- Defeating that troop moves its card to the unavailable zone, not ordinary discard.
- An explicit recovery effect may return an unavailable troop according to its own rules.
- At combat end, rebuild from the run's deck, preserving card upgrades and permanent deck changes but clearing encounter-only state.
- Do not duplicate cards when rebuilding the deck.
- If both draw and discard are empty, further draws produce no card.
- Overflow is handled on each draw; an overflowed card may enter a later reshuffle under the normal draw rules.

**Open:** Starting hand, opening-turn draw, opening deployment opportunities, and whether the opening enemy routine step varies. Prototype recommendation: start with an empty hand and use the normal five-card first draw, avoiding a hidden extra opening draw.

## 9. Enemies and information

### Enemy routines

**Confirmed:** Each enemy follows a fixed repeating sequence. Available steps include:

- Attack.
- Reinforce, such as gaining guard/block.
- Affect tiles.
- Rest.

Different enemy types have their own routines.

**Proposed:** Only attack steps apply automatic organisation damage. Non-attack steps do not deal damage unless explicitly designed as attacks. Enemy block is a separate stat from organisation and troop block.

### Intel

**Confirmed:**

- Proximity/visibility from a troop or an intel card reveals enemy action detail.
- Without intel, show a rough intention, not exact damage or exact action detail.
- Revealed information is visible only while the visibility condition or intel-card effect applies.
- A large incoming-damage threat triggers a red haze or another warning.
- The warning threshold is prototype tuning.

**Proposed information tiers:**

| State | Visible information |
|---|---|
| Not observed | Enemy piece, broad next-action category, applicable danger warning |
| Observed | Exact upcoming action, damage, and affected troop tiles |
| Intel effect | Exact upcoming information for the targets and duration stated on the card |

Exact full-routine previews are not included by default. Losing sight hides detailed intentions again; player memory does not need to be prevented.

**Proposed vision:** A troop reveals enemies within two Manhattan-distance cells, without obstacle occlusion for the first prototype. This is a placeholder pending the obstacle/vision decision.

**Proposed warning:** Flag a round when total raw organisation attack damage due that enemy phase is at least 25% of current organisation HP. Make the threshold configurable and use both icon/text and optional haze. Do not expose hidden numeric damage through tooltips, logs visible to players, or an exact warning meter.

**Open:** Whether the warning should reflect raw damage or damage after current organisation block. Use raw damage for the first prototype, clearly label it as an incoming-threat warning, and test whether it is useful rather than noisy.

## 10. Suggested first-playable content

Everything in this section is **proposed** content, not a balance commitment.

### Initial card set

| Card | Category | Prototype role |
|---|---|---|
| Runner | Troop | Orthogonal one-cell movement; adjacent single-pattern pressure |
| Marksman | Troop | Limited movement; directional ranged pattern |
| Breacher | Troop | Distinct movement; close-range multi-cell pattern |
| Emergency Network | Block | Organisation-only protection |
| Field Armour | Block | Protection for one selected troop |
| Intercept Package | Block | Smaller protection split between organisation and one troop |
| Recon Sweep | Action | Temporary exact intel |
| Forced March | Action | Extra troop movement allowance |
| Coordinated Strike | Action | Explicit automatic-attack modification |
| Barricade | Board | Temporarily deny movement through a valid tile |
| Exposed Ground | Board | Increase damage to occupants under an explicit duration rule |

Use a small starting deck with duplicate cards drawn from this set. Choose exact counts, costs, and numbers through early tests; ensure opening hands can deploy and protect without making either guaranteed.

### Enemy set

- **Patrol:** Attack -> reinforce -> attack -> rest.
- **Enforcer:** Reinforce -> heavy attack -> rest.
- **Controller:** Tile effect -> attack -> reinforce.
- **Boss:** A longer, authored repeating routine that combines known mechanics.

The boss must not require undisclosed new rules to survive.

### Short area

Proposed map: entry fight -> choice of fight or event -> convergence fight -> boss -> recovery/area-complete screen.

Events should offer at least one healing choice and one deck-modification choice across the prototype's event set. Show costs and consequences before confirmation.

## 11. Prototype success criteria

- A player can complete a short resistance run from map entry to boss victory or organisation defeat.
- The player understands why an attack damages the organisation even with no nearby troop.
- At least some turns present a meaningful choice between protecting troops and organisation HP.
- Moving into vision creates useful information without becoming mandatory busywork.
- Chess-like movement and automatic attack previews are reliable.
- Organisation HP persists correctly; troop combat state does not.
- Irregular boards and at least one board-modifying card work without special-case combat rules.
- A player can explain an outcome using visible state and the rules rather than guessing at resolution order.

**Proposed playtest questions:** Was organisation damage avoidable through planning and block? Did troop survival matter? Were intel cards worth their cost? Did hidden damage create tension or feel arbitrary? Did retained hands create decisions or hand congestion?

## 12. Decisions to resolve before the affected milestone

| Decision | Needed before |
|---|---|
| Accept or adjust AP, movement, attack ordering, discard timing, and block defaults | Combat rules implementation |
| Attack patterns hit all covered targets or select targets | Troop attack implementation |
| Obstacle rules for movement, attacks, diagonals, and vision | Attack-blocking terrain |
| Enemy block consumption/expiry and reinforcement stacking | Reinforce implementation |
| Warning threshold, aggregation, and accessibility behaviour | Intel UI validation |
| Starting deck counts, stats, card costs, and healing amounts | Balance playtests |
| Post-fight card reward structure and event choices | Run-loop implementation |
| Exact meaning of 2.5D assets | Presentation polish |
| Final-act length and security campaign opposition | Full-game expansion |

## 13. Explicitly deferred

Implemented since this list was written: Security as a playable faction, five full areas and the finale, permanent unlock progression.

Still deferred:

- Mobile builds and touch-specific UX.
- Multiplayer, real-time combat, and live-service systems.
- Large procedural content generation, extensive narrative branching, and production art.

Author the small prototype before introducing systems intended only to support hypothetical scale.
