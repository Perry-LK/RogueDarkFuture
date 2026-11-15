using Godot;

namespace FutureDark.Presentation;

/// <summary>The in-game manual. One short page per topic; add a page by adding an entry to <see cref="Pages"/>.</summary>
public partial class GuideOverlay : Overlay
{
    private static readonly (string Tab, string Title, string Text)[] Pages =
    [
        ("THE ROUND", "Build the connection. Then commit.",
            "1  CARDS — Draw 5 and spend 3 AP. Deploy troops, play actions, use supplies and your leader ability.\n" +
            "2  ORDERS — Move each troop by its own rule, or hold.\n" +
            "3  ATTACK — Every troop automatically hits every enemy in its pattern.\n" +
            "4  CLEANUP — Discard 2 cards. The rest stay in your hand (limit 9).\n" +
            "5  ENEMIES — Their plans were committed at round start and now resolve in order.\n\n" +
            "Enemy movement and targets never change mid-round. Block a destination, jam a unit or kill it first and that part of the plan simply fails."),
        ("PROTECTION", "Two different things to protect.",
            "Every enemy attack damages organisation HP, wherever your troops are. Troops standing in the attack's pattern take the same hit separately.\n\n" +
            "Organisation block and troop block are separate pools and both expire after the enemy phase. Enemy guard stays until it is broken, up to a maximum of 12.\n\n" +
            "Organisation HP carries through the whole run. Troops return at full strength in the next fight, even if they fell."),
        ("COMBINATIONS", "Connections, not just troops.",
            "Colour and sound appear only when a combination removes enemy HP.\n\n" +
            "GHOST SIGNAL — intel active + a Marksman's attack: +3.\n" +
            "MOMENTUM — Forced March + a Runner that moved twice: +3.\n" +
            "KILL CIRCUIT — Coordinated Strike into Exposed Ground: +3 on top of both.\n" +
            "BREACH — a direct hit consumes one mark: +3.\n" +
            "MELTDOWN — Detonate consumes corrosion for twice its stacks.\n" +
            "DEAD END — push, pull or bait an enemy onto a trap or mine.\n" +
            "UNITED FRONT / HOLD FAST — rallied formations and troops that hold their ground.\n" +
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
            "Click a troop during orders to see its legal moves and attack pattern; click it again to hold. Hover any enemy to read its role and, when observed, its exact plan.")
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
