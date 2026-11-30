using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>The right-hand panel: full rules for whatever is hovered or selected (card, supply, ability, enemy, troop).</summary>
public partial class InspectorView : Control
{
    private CombatScreen _screen = null!;

    public static InspectorView Create(CombatScreen screen)
    {
        var view = new InspectorView { Name = "inspector", _screen = screen, MouseFilter = MouseFilterEnum.Ignore };
        view.CustomMinimumSize = new Vector2(330, 0);
        return view;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        var battle = _screen.Battle;
        float x = 18, width = Size.X - 36, y = 34;
        this.Box(new Rect2(Vector2.Zero, Size), Palette.Panel, Palette.Line.Darkened(.2f));

        void Heading(string tag, string title, Color colour)
        {
            DrawRect(new Rect2(0, 0, Size.X, 4), colour);
            this.Tag(tag.ToUpperInvariant(), x, y, colour);
            y = this.Paragraph(title, x, y + 36, width, 25, Palette.Paper, 2, Palette.Bold) + 2;
            this.Rule(x, y - 12, width, colour.Darkened(.5f));
            y += 12;
        }
        void Body(string text, Color? colour = null, int size = 16) => y = this.Paragraph(text, x, y, width, size, colour ?? Palette.Paper, 12) + 10;

        int? cardId = _screen.HoverCard ?? _screen.SelectedCard;
        Enemy? enemy = _screen.HoverEnemy ?? battle.Enemies.FirstOrDefault(e => e.Id == _screen.SelectedEnemy);
        Troop? troop = battle.Troops.FirstOrDefault(t => t.Card.Id == _screen.SelectedTroop);
        var reserve = battle.Reserve.FirstOrDefault(c => c.Id == _screen.SelectedRecruit);
        if (reserve is not null && _screen.HoverCard is null)
        {
            Heading($"Reserve / {reserve.Definition.Cost} AP", reserve.Name, Palette.Category(CardKind.Troop));
            Body(Content.RulesText(reserve));
            Body(_screen.SelectedCard.HasValue ? "Choose a highlighted landing tile. The recruit can move and fire immediately." :
                "Choose a Deploy order to mark legal landing tiles.", Palette.Muted);
        }
        else if (cardId.HasValue && battle.Hand.Contains(cardId.Value))
        {
            var card = battle.GetCard(cardId.Value);
            var colour = Palette.Category(card.Definition.Kind);
            string owner = card.Definition.Faction is { } faction ? Content.Faction(faction).Name : "Shared";
            string cost = card.Definition.Effect == EffectKind.Deploy ? "Recruit AP" : $"{card.Definition.Cost} AP";
            Heading($"{card.Definition.Kind} / {cost} / {owner}", card.Name, colour);
            Body(Content.RulesText(card));
            Body(card.Definition.Synergy, colour, 15);
        }
        else if (_screen.HoverSupply is { } supplyId)
        {
            var supply = Content.Supply(supplyId);
            Heading("Supply", supply.Name, Palette.Muted);
            Body(supply.Description);
            Body($"Uses left this round: {battle.SupplyUses}. Supplies sit outside your deck and are spent when used.", Palette.Muted, 15);
        }
        else if (_screen.HoverAbility && battle.Ability is { } ability)
        {
            Color colour = Palette.Faction(_screen.Faction).Lightened(.3f);
            Heading($"Leader ability / {_screen.LeaderName}", ability.Name, colour);
            Body(ability.Description);
            Body(battle.AbilityCooldown > 0 ? $"Recharging: ready in {battle.AbilityCooldown} round(s)." : "Ready. Costs no AP.", colour, 15);
            Body($"Recharges for {battle.AbilityRecharge} rounds after use.", Palette.Muted, 15);
        }
        else if (enemy is not null)
        {
            var intent = battle.GetIntent(enemy);
            Heading($"Hostile / {enemy.Cell}", enemy.Definition.Name, Palette.Warning);
            this.Text($"HP {enemy.Hp}   Guard {enemy.Block}", x, y + 4, 18, Palette.Paper, Palette.Mono);
            y += 34;
            Body(intent.Observed ? intent.Detail : intent.Label + " / get a troop close or use intel for detail", Palette.Warning.Lightened(.2f), 15);
            if (intent.Target is { } aim && enemy.Jammed == 0) Body($"Committed objective: {aim}.", Palette.Paper, 15);
            Body(Role(enemy), Palette.Muted, 15);
            var status = new List<string>();
            if (enemy.Mark > 0) status.Add($"Marks {enemy.Mark}");
            if (enemy.Corrosion > 0) status.Add($"Corrosion {enemy.Corrosion}");
            if (enemy.Jammed > 0) status.Add($"Jammed {enemy.Jammed}");
            if (enemy.Suppressed > 0) status.Add($"Suppressed -{enemy.Suppressed}");
            if (battle.FormationArmour(enemy) > 0) status.Add($"Formation armour {battle.FormationArmour(enemy)}");
            if (status.Count > 0) Body(string.Join("   ", status), Palette.Category(CardKind.Action), 15);
        }
        else if (troop is not null)
        {
            Heading($"Friendly / {troop.Cell}", troop.Card.Name, Palette.Faction(_screen.Faction).Lightened(.3f));
            this.Text($"HP {troop.Hp}/{troop.MaxHp}   Block {troop.Block}   ATK {troop.Damage}", x, y + 4, 17, Palette.Paper, Palette.Mono);
            y += 34;
            Body($"Move: {troop.Piece.MoveText}.\nAttack: {troop.Piece.AttackText}." + (troop.Piece.TraitText.Length > 0 ? "\n" + troop.Piece.TraitText : ""), Palette.Muted, 15);
            var targets = battle.Enemies.Where(e => battle.AttackCells(troop.Kind, troop.Cell).Contains(e.Cell)).ToArray();
            Body(targets.Length == 0 ? "No enemy in its current attack pattern." :
                string.Join("\n", targets.Select(e => $"{e.Definition.Name}: {battle.PreviewAttack(troop, e).Damage} before defence")));
            if (battle.Phase == Phase.Command)
                Body($"{troop.MovesLeft} move(s) / attack {(troop.CanAttack ? "ready" : "spent")}. Click a landing tile to move or a covered enemy to fire the pattern.", Palette.Muted, 15);
        }
        else if (_screen.CommanderSelected)
        {
            Heading($"Command / HQ {battle.CommanderCell}", _screen.LeaderName, Palette.Paper);
            Body($"Organisation: {battle.OrganisationHp} HP / {battle.OrganisationBlock} block.");
            Body($"Relocate: {(battle.CommanderMoveReady ? "ready" : "spent")}. Sidearm: {(battle.CommanderAttackReady ? "ready" : "spent")}. Move one orthogonal tile or click a target up to two tiles along a clear row or column for 3 base damage.");
            Body($"Projected incoming fire: {battle.RawThreat} before block.", Palette.Warning);
        }
        else if (Field(battle, _screen.Board.Cursor ?? _screen.Board.HoverCell) is { } field)
        {
            Heading($"Terrain / {field.Cell}", field.Title, field.Danger ? Palette.Warning : Palette.Faction(_screen.Faction).Lightened(.3f));
            Body(field.Text);
            Body(field.Advice, Palette.Muted, 15);
        }
        else
        {
            (string title, string text) = battle.Phase switch
            {
                Phase.Command => ("Command the field.", "Select HQ or a deployed recruit to move and fire in either order. Play cards between orders. End Turn forfeits unused moves and attacks."),
                Phase.Discard => ("Choose what stays.", $"Select {battle.RequiredDiscards} cards to discard. The rest remain in your hand."),
                Phase.Victory => ("Sector secured.", "Organisation HP carries forward. Claim the sector to collect your reward."),
                _ => ("Signal lost.", "The organisation has fallen. Open the final report.")
            };
            Heading("Orders", title, Palette.Muted);
            Body(text, Palette.Muted);
            Body("Enemy badges show broad intent. Hover a hostile for its role; observed enemies reveal exact power and destinations.", Palette.Muted.Darkened(.15f), 15);
            Body("Faint red tiles are firing lanes you know about. Hover fuel cells, caches and the uplink to read what they do.", Palette.Muted.Darkened(.15f), 15);
        }
    }

    /// <summary>Rules for the interactive terrain under the pointer, if there is any.</summary>
    private static (Cell Cell, string Title, string Text, string Advice, bool Danger)? Field(Combat battle, Cell? at)
    {
        if (at is not { } cell) return null;
        var board = battle.Board;
        if (board.Volatile.TryGetValue(cell, out int blast))
            return (cell, "Fuel cell", $"Fragile cover with {board.Cover[cell]} HP. Destroyed, it deals {blast} damage to everything within one cell, " +
                "friend or foe, and sets off any fuel cell beside it. Every enemy it hits is a BLAST RADIUS combination.",
                "Enemy volleys set it off too. Keep your line clear, or leave them standing next to it.", true);
        if (!board.Features.TryGetValue(cell, out var feature)) return null;
        return feature == FeatureKind.Cache
            ? (cell, "Supply cache", "The first friendly piece to enter gains 1 AP and draws a card, immediately.",
                "A hostile that reaches it first takes it off the board.", false)
            : (cell, "Uplink tower", "While your commander or a troop stands here, every enemy plan is revealed: exact damage, firing lanes and destinations.",
                battle.UplinkHeld ? "Feed live." : "It sits on the best perch on the map, where ranged fire also gains +2 per level.", false);
    }

    private static string Role(Enemy enemy) => enemy.Definition.Role switch
    {
        EnemyRole.Spotter => "Marks a committed tile. While it lives unjammed, snipers hit marked troops for +3.",
        EnemyRole.Sniper => "Moves into a firing column. Gains +3 against a marked troop while a spotter is active.",
        EnemyRole.Shield => "Adjacent allies take 2 less from direct hits. Separate them or jam the shield.",
        EnemyRole.Controller => "Energises its committed tile. Entering it damages and roots a troop; riot units push you into it.",
        EnemyRole.Commander => "Command arms allies within two cells for +2 damage. Kill or jam the officer, or break the formation.",
        EnemyRole.Reinforcer => "Calls a drone into a fixed landing tile. Block the tile or jam the call.",
        EnemyRole.Pusher => "Leaps like a knight. Pushes its target toward a live hazard, or one cell back. Off a ledge, that is a fall.",
        EnemyRole.Support => "Repairs the most damaged ally within two cells. Focus it, or the squad outlasts you.",
        _ => "Moves one orthogonal cell, then follows a repeating attack and recovery routine."
    };
}
