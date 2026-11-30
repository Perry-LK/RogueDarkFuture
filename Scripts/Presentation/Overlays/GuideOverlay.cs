using Godot;

namespace FutureDark.Presentation;

/// <summary>The in-game manual. One short page per topic; add a page by adding an entry to <see cref="Pages"/>.</summary>
public partial class GuideOverlay : Overlay
{
    private static readonly (string Tab, string Title, string Text)[] Pages =
    [
        ("THE ROUND", "Take command.",
            "COMMAND — Draw 5 and spend 3 AP. Mix cards, supplies, your leader ability and field orders in any sequence. Each piece gets one move and one attack. Cards can grant extra moves or immediate attacks.\n\n" +
            "DEPLOY — Choose an order, a waiting recruit, then a free tile in the friendly zone. Pay the recruit's listed AP. A veteran contributes a Forward Deploy order: any recruit can land one row farther out.\n\n" +
            "FIRE — Select a troop and click an enemy in its pattern to fire on all covered targets. HQ instead takes one aimed shot. End Turn gives up unused orders. Discard up to 2 as prompted; other cards stay.\n\n" +
            "ENEMIES — Each attempts its committed move and routine action. Deny the landing tile, leave the firing lane or jam the attacker."),
        ("PROTECTION", "Protect your commander's position.",
            "HQ is your leader on the field. Its HP is organisation HP. Enemies advance on HQ unless a deployed troop threatens them. An enemy shot only damages HQ if its committed firing pattern actually reaches the commander's tile.\n\n" +
            "Organisation block and troop block are separate pools and both expire after the enemy phase. Enemy guard stays until it is broken, up to a maximum of 12.\n\n" +
            "Use ramps to claim a perch: ranged attacks gain +2 per level above the target. Solid walls and destructible cover interrupt fire. Install Fire Control or Aegis relays in safe places for team-wide bonuses until enemy fire or entry disrupts them.\n\n" +
            "Organisation HP carries through the run. Troops return at full strength next fight."),
        ("TERRAIN", "The ground is a weapon.",
            "FUEL CELLS — fragile cover. Destroy one and it hits everything within one cell, friend or foe, and sets off the fuel cell next to it. " +
            "Enemy volleys set them off too: leave hostiles standing beside one, never your own line.\n\n" +
            "LEDGES — a push or pull that sends a piece off high ground is a fall: 3 damage per level, ignoring guard. Riot Drivers will do it to you. " +
            "A shove uphill is simply blocked.\n\n" +
            "SUPPLY CACHE — the first friendly piece to step on it gains 1 AP and draws a card. A hostile that gets there first removes it.\n\n" +
            "UPLINK — while your commander or a troop stands on the tower, every enemy plan is revealed. It sits on the best perch on the map.\n\n" +
            "Select a piece and hover a tile to see the path, the climb, and who it could fire on from there. Hover a fuel cell to see its blast."),
        ("COMBINATIONS", "Connections, not just troops.",
            "Colour and sound appear only when a combination removes enemy HP.\n\n" +
            "GHOST SIGNAL — intel active + a Marksman's attack: +3.\n" +
            "MOMENTUM — Forced March + a Runner that moved twice: +3.\n" +
            "KILL CIRCUIT — Coordinated Strike into Exposed Ground: +3 on top of both.\n" +
            "BREACH — a direct hit consumes one mark: +3.\n" +
            "MELTDOWN — Detonate consumes corrosion for twice its stacks.\n" +
            "DEAD END — push, pull or bait an enemy onto a trap or mine.\n" +
            "UNITED FRONT / HOLD FAST — rallied formations and troops that hold their ground.\n" +
            "BLAST RADIUS — an enemy caught by a fuel cell. LONG DROP — an enemy shoved off a ledge.\n" +
            "OVERCLOCK, HOTWIRED, PAYDAY, FIRE SUPPORT — faction specialities. Different combinations stack."),
        ("OPERATIONS", "Take the district block by block.",
            "Each district is a board of operations. You start at the foothold column and may run any open operation next to territory you have secured. Reach the far side to assault the headquarters.\n\n" +
            "Every operation raises district ALERT (red zones by 2). At 2 the garrison gains HP, at 5 extra patrols join every fight, and at the cap the district LOCKS DOWN: everything closes except a reinforced headquarters.\n\n" +
            "Sabotage operations lower alert by 2. Some contacts can bury reports too. More operations mean more cards and funds — and a harder district.\n\n" +
            "Four districts expose Central Command. Taking all five unites the city: +8 maximum HP, +1 AP in the first round of every fight, and a second doctrine."),
        ("LEADERS", "Four leaders, four ways to win.",
            "Each leader brings a starter deck, a passive, and an ability that costs no AP but must recharge for several rounds.\n\n" +
            "Rewards draw mostly from your faction's own cards, with shared cards mixed in. Red zones and headquarters pay out veteran cards that arrive already upgraded.\n\n" +
            "Beating a headquarters offers DOCTRINES: permanent changes for the rest of the run, each with a real cost. You may decline them all.\n\n" +
            "XP from finished runs unlocks more cards and doctrines for every leader. It never adds raw power."),
        ("CONTROLS", "Mouse or keyboard.",
            "1-9  select or play a card          SPACE  advance the phase\n" +
            "A  leader ability                    S D F G  supplies\n" +
            "ARROWS + ENTER  board cursor         TAB  move between buttons\n" +
            "ESC / RIGHT CLICK  cancel, then pause\n" +
            "H  this guide                        M  mute\n\n" +
            "V  toggle the flat tactical map to select any obscured tile. Click HQ or a troop for moves and targets. Inspect a hostile to read its role and, when observed, its exact plan.")
    ];

    private int _page;

    protected override void Build()
    {
        var body = Sheet("Field manual", Pages[_page].Title, 900, 600);
        body.AddChild(Ui.Tabs("guide-tab", Pages.Select(p => p.Tab).ToArray(), _page, page => { _page = page; Refresh(); }));
        body.AddChild(Ui.Scroll(Ui.Label(Pages[_page].Text, wrap: true)));
        body.AddChild(Footer(CloseButton("UNDERSTOOD")));
    }
}
