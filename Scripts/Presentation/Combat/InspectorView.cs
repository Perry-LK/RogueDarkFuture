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
        if (cardId.HasValue && battle.Hand.Contains(cardId.Value))
        {
            var card = battle.GetCard(cardId.Value);
            var colour = Palette.Category(card.Definition.Kind);
            string owner = card.Definition.Faction is { } faction ? Content.Faction(faction).Name : "Shared";
            Heading($"{card.Definition.Kind} / {card.Definition.Cost} AP / {owner}", card.Name, colour);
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
            if (battle.Phase == Phase.Movement)
                Body(troop.MovesLeft > 0 ? $"{troop.MovesLeft} move(s) left. Click a marked tile, or click the troop again to hold." : "Holding position.", Palette.Muted, 15);
        }
        else
        {
            (string title, string text) = battle.Phase switch
            {
                Phase.Cards => ("Build the connection.", "Hover a card to read it. Select it, then choose a highlighted target. Your leader ability and supplies cost no AP."),
                Phase.Movement => ("Set your formation.", "Click a piece to see its legal moves and automatic attacks. Hold any moves you do not need, then commit."),
                Phase.Discard => ("Choose what stays.", $"Select {battle.RequiredDiscards} cards to discard. The rest remain in your hand."),
                Phase.Victory => ("Sector secured.", "Organisation HP carries forward. Claim the sector to collect your reward."),
                _ => ("Signal lost.", "The organisation has fallen. Open the final report.")
            };
            Heading("Orders", title, Palette.Muted);
            Body(text, Palette.Muted);
            Body("Enemy badges show broad intent. Hover a hostile for its role; observed enemies reveal exact power and destinations.", Palette.Muted.Darkened(.15f), 15);
        }
    }

    private static string Role(Enemy enemy) => enemy.Definition.Role switch
    {
        EnemyRole.Spotter => "Marks a committed tile. While it lives unjammed, snipers hit marked troops for +3.",
        EnemyRole.Sniper => "Moves into a firing column. Gains +3 against a marked troop while a spotter is active.",
        EnemyRole.Shield => "Adjacent allies take 2 less from direct hits. Separate them or jam the shield.",
        EnemyRole.Controller => "Energises its committed tile. Entering it damages and roots a troop; riot units push you into it.",
        EnemyRole.Commander => "Command arms allies within two cells for +2 damage. Kill or jam the officer, or break the formation.",
        EnemyRole.Reinforcer => "Calls a drone into a fixed landing tile. Block the tile or jam the call.",
        EnemyRole.Pusher => "Leaps like a knight. Pushes its target toward a live hazard, or one cell back.",
        EnemyRole.Support => "Repairs the most damaged ally within two cells. Focus it, or the squad outlasts you.",
        _ => "Moves one orthogonal cell, then follows a repeating attack and recovery routine."
    };
}
