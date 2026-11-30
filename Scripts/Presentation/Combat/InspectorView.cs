using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>
/// The dossier: a floating plate in the top-right corner of the field with the full rules for whatever is under the
/// pointer or selected (card, supply, ability, pile, recruit, enemy, troop, HQ, terrain). It shows nothing when
/// nothing is being looked at, and it never takes the mouse.
/// </summary>
public partial class InspectorView : Control
{
    private const float Width = 340, Inset = 16;

    private sealed record Line(string Text, int Size, Color Colour, Font Font, int MaxLines = 12);

    private CombatScreen _screen = null!;
    private readonly List<Line> _lines = [];
    private string _tag = "", _title = "";
    private Color _tone;

    public static InspectorView Create(CombatScreen screen)
    {
        var view = new InspectorView { Name = "inspector", _screen = screen, MouseFilter = MouseFilterEnum.Ignore };
        view.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        view.OffsetLeft = -Width - 14;
        view.OffsetRight = -14;
        view.OffsetTop = 12;
        view.OffsetBottom = 12;
        return view;
    }

    public override void _Process(double delta) => QueueRedraw();

    private void Heading(string tag, string title, Color tone)
    {
        _lines.Clear();
        _tag = tag.ToUpperInvariant();
        _title = title;
        _tone = tone;
    }

    private void Body(string text, Color? colour = null, int size = 15) { if (text.Length > 0) _lines.Add(new Line(text, size, colour ?? Palette.Paper, Palette.Regular)); }
    private void Stats(string text) => _lines.Add(new Line(text, 16, Palette.Paper, Palette.Mono, 2));

    public override void _Draw()
    {
        _title = "";
        Compose(_screen.Battle);
        if (_title.Length == 0) return;
        float inner = Width - Inset * 2;
        float Height(string text, int size, Font font, int max) => Math.Min(max, Brush.Wrap(text, inner, size, font).Count()) * Palette.Size(size) * 1.35f;
        float height = 30 + Height(_title, 21, Palette.Bold, 2) + 14 + _lines.Sum(l => Height(l.Text, l.Size, l.Font, l.MaxLines) + 9) + 6;

        // Never cover what is being pointed at: with the pointer underneath, the plate drops to the bottom corner.
        if (GetParent() is Control field && new Rect2(0, 0, Width, height).Grow(28).HasPoint(GetLocalMousePosition()))
            DrawSetTransform(new Vector2(0, Mathf.Max(0, field.Size.Y - height - 56 - OffsetTop)));
        this.Box(new Rect2(0, 0, Width, height), new Color(Palette.Ink, .94f), _tone.Darkened(.35f));
        DrawRect(new Rect2(0, 0, Width, 3), _tone);
        this.Tag(_tag, Inset, 22, _tone);
        float y = this.Paragraph(_title, Inset, 28 + Palette.Size(21), inner, 21, Palette.Paper, 2, Palette.Bold) - Palette.Size(21) + 4;
        this.Rule(Inset, y, inner, _tone.Darkened(.5f));
        y += 10 + Palette.Size(15);
        foreach (var line in _lines) y = this.Paragraph(line.Text, Inset, y, inner, line.Size, line.Colour, line.MaxLines, line.Font) + 9;
        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Picks what to describe: what the pointer is on first, then what is selected.</summary>
    private void Compose(Combat battle)
    {
        var board = _screen.Board;
        var hand = _screen.Hand;
        Color faction = Palette.Faction(_screen.Faction).Lightened(.3f);
        Cell? pointed = board.Cursor ?? board.HoverCell;
        Troop? Standing(Cell? cell) => battle.Troops.FirstOrDefault(t => t.Cell == cell);

        if (hand.HoverCard is { } hoverCard && battle.Hand.Contains(hoverCard)) DescribeCard(battle, hoverCard);
        else if (hand.HoverSupply is { } slot && slot < battle.Supplies.Count)
        {
            var supply = Content.Supply(battle.Supplies[slot]);
            Heading("Supply", supply.Name, Palette.Muted);
            Body(supply.Description);
            Body($"Uses left this round: {battle.SupplyUses}. Supplies sit outside your deck and are spent when used.", Palette.Muted, 14);
        }
        else if (hand.HoverAbility && battle.Ability is { } ability)
        {
            Heading($"Leader ability / {_screen.LeaderName}", ability.Name, faction);
            Body(ability.Description);
            Body(battle.AbilityCooldown > 0 ? $"Recharging: ready in {battle.AbilityCooldown} round(s)." : "Ready. Costs no AP.", faction, 14);
            Body($"Recharges for {battle.AbilityRecharge} rounds after use.", Palette.Muted, 14);
        }
        else if (hand.HoverPile is { } pile)
        {
            bool draw = pile == Zone.Draw;
            Heading("Pile", draw ? $"Draw pile / {battle.DrawPile.Count}" : $"Discard pile / {battle.DiscardPile.Count}", Palette.Muted);
            Body(draw ? "You draw from here at the start of each round. When it runs out, the discard pile is shuffled back in."
                : "Played and discarded cards wait here until the draw pile runs out.");
            Body("Click to look through it.", Palette.Muted, 14);
        }
        else if (battle.Reserve.FirstOrDefault(c => c.Id == board.HoverRecruit) is { } waiting) DescribeRecruit(battle, waiting);
        else if (board.HoverEnemy is { } hostile) DescribeEnemy(battle, hostile);
        else if (Standing(pointed) is { } near) DescribeTroop(battle, near, faction);
        else if (pointed == battle.CommanderCell) DescribeCommander(battle);
        else if (Field(battle, pointed) is { } field)
        {
            Heading($"Terrain / {field.Cell}", field.Title, field.Danger ? Palette.Warning : faction);
            Body(field.Text);
            Body(field.Advice, Palette.Muted, 14);
        }
        else if (battle.Reserve.FirstOrDefault(c => c.Id == _screen.SelectedRecruit) is { } chosen) DescribeRecruit(battle, chosen);
        else if (_screen.SelectedCard is { } selectedCard && battle.Hand.Contains(selectedCard)) DescribeCard(battle, selectedCard);
        else if (battle.Enemies.FirstOrDefault(e => e.Id == _screen.SelectedEnemy) is { } marked) DescribeEnemy(battle, marked);
        else if (battle.Troops.FirstOrDefault(t => t.Card.Id == _screen.SelectedTroop) is { } troop) DescribeTroop(battle, troop, faction);
        else if (_screen.CommanderSelected) DescribeCommander(battle);
    }

    private void DescribeCard(Combat battle, int id)
    {
        var card = battle.GetCard(id);
        var colour = Palette.Category(card.Definition.Kind);
        string owner = card.Definition.Faction is { } faction ? Content.Faction(faction).Name : "Shared";
        string cost = card.Definition.Effect == EffectKind.Deploy ? "Recruit AP" : $"{card.Definition.Cost} AP";
        Heading($"{card.Definition.Kind} / {cost} / {owner}", card.Name, colour);
        Body(Content.RulesText(card));
        Body(card.Definition.Synergy, colour, 14);
        if (card.Definition.Exhaust) Body("Exhausts: gone for the rest of this fight once played.", Palette.Muted, 14);
    }

    private void DescribeRecruit(Combat battle, Card recruit)
    {
        var piece = Content.Pieces[recruit.Definition.Piece!.Value];
        Heading($"Reserve / {recruit.Definition.Cost} AP to deploy", recruit.Name, Palette.Category(CardKind.Troop));
        Stats($"HP {piece.Hp + (recruit.Upgraded ? 2 : 0)}   ATK {piece.Damage + (recruit.Upgraded ? 1 : 0)}");
        Body($"Move: {piece.MoveText}.\nDefault action {piece.ActionName}: {piece.AttackText.ToLowerInvariant()}." + (piece.TraitText.Length > 0 ? "\n" + piece.TraitText : ""), Palette.Muted, 14);
        bool order = battle.Hand.Any(id => battle.GetCard(id).Definition.Effect == EffectKind.Deploy);
        Body(order ? "Click the recruit, then a marked landing tile. It can move this turn and acts when the turn ends."
            : "Waiting for a Deploy order. None is in your hand this round.", order ? Palette.Paper : Palette.Warning, 14);
    }

    private void DescribeEnemy(Combat battle, Enemy enemy)
    {
        var intent = battle.GetIntent(enemy);
        Heading($"Hostile / {enemy.Cell}", enemy.Definition.Name, Palette.Warning);
        Stats($"HP {enemy.Hp}   Guard {enemy.Block}");
        Body(intent.Observed ? intent.Detail : intent.Label + " / get a troop close or use intel for detail", Palette.Warning.Lightened(.2f), 14);
        if (intent.Target is { } aim && enemy.Jammed == 0) Body(aim == battle.CommanderCell ? "Committed objective: your HQ." : $"Committed objective: {aim}.", Palette.Paper, 14);
        Body(Role(enemy), Palette.Muted, 14);
        var status = new List<string>();
        if (enemy.Mark > 0) status.Add($"Marks {enemy.Mark}");
        if (enemy.Corrosion > 0) status.Add($"Corrosion {enemy.Corrosion}");
        if (enemy.Jammed > 0) status.Add($"Jammed {enemy.Jammed}");
        if (enemy.Suppressed > 0) status.Add($"Suppressed -{enemy.Suppressed}");
        if (battle.FormationArmour(enemy) > 0) status.Add($"Formation armour {battle.FormationArmour(enemy)}");
        if (status.Count > 0) Body(string.Join("   ", status), Palette.Category(CardKind.Action), 14);
    }

    private void DescribeTroop(Combat battle, Troop troop, Color faction)
    {
        Heading($"Friendly / {troop.Cell}", troop.Card.Name, faction);
        Stats($"HP {troop.Hp}/{troop.MaxHp}   Block {troop.Block}   ATK {troop.Damage}");
        Body($"Move: {troop.Piece.MoveText}.\nDefault action {troop.Piece.ActionName}: {troop.Piece.AttackText.ToLowerInvariant()}." +
            (troop.Piece.TraitText.Length > 0 ? "\n" + troop.Piece.TraitText : ""), Palette.Muted, 14);
        var targets = battle.Enemies.Where(e => battle.AttackCells(troop.Kind, troop.Cell).Contains(e.Cell)).ToArray();
        Body(targets.Length == 0 ? "Nothing in its pattern from here. It will hold fire when the turn ends." :
            "When the turn ends:\n" + string.Join("\n", targets.Select(e => $"{e.Definition.Name}: {battle.PreviewAttack(troop, e).Damage} before defence")));
        if (troop.ExtraAttacks > 0) Body($"Armed with {troop.ExtraAttacks} extra attack{(troop.ExtraAttacks == 1 ? "" : "s")} this turn.", Palette.Category(CardKind.Action), 14);
        if (battle.Phase == Phase.Command)
            Body(troop.MovesLeft > 0 ? $"{troop.MovesLeft} move{(troop.MovesLeft == 1 ? "" : "s")} left. Click a marked tile to reposition." : "Moved. It acts from here.", Palette.Muted, 14);
    }

    private void DescribeCommander(Combat battle)
    {
        Heading($"Command / HQ {battle.CommanderCell}", _screen.LeaderName, Palette.Paper);
        Stats($"HP {battle.OrganisationHp}/{_screen.MaxHp}   Block {battle.OrganisationBlock}");
        Body("Your organisation. Every hit on HQ is organisation damage; nothing else is.");
        Body(battle.RawThreat > 0 ? $"Incoming this enemy turn: {battle.RawThreat} before block." : "Nothing is aimed here this turn.", battle.RawThreat > 0 ? Palette.Warning : Palette.Muted, 14);
        Body($"HQ does not attack. It can relocate one tile each turn ({(battle.CommanderMoveReady ? "ready" : "used")}): step out of a firing lane, or behind your pieces.", Palette.Muted, 14);
    }

    /// <summary>Rules for the interactive terrain under the pointer, if there is any.</summary>
    private static (Cell Cell, string Title, string Text, string Advice, bool Danger)? Field(Combat battle, Cell? at)
    {
        if (at is not { } cell) return null;
        var board = battle.Board;
        if (board.Volatile.TryGetValue(cell, out int blast))
            return (cell, "Fuel cell", $"Fragile cover with {board.Cover[cell]} HP. Destroyed, it deals {blast} damage to everything within one cell, " +
                "friend or foe, and sets off any fuel cell beside it. Every enemy it hits is a BLAST RADIUS combination.",
                "Your pieces hold fire on it while your own side is in the blast. Enemy volleys do not.", true);
        if (battle.Tiles.FirstOrDefault(t => t.Cell == cell && t.IsRelay) is { } relay)
            return (cell, relay.Kind == TileKind.FireRelay ? "Fire relay" : "Aegis relay", $"A battle power, online at +{relay.Power} for the rest of this fight.",
                "A hostile that reaches this tile disrupts it. Hold the ground around it.", false);
        if (!board.Features.TryGetValue(cell, out var feature)) return null;
        return feature == FeatureKind.Cache
            ? (cell, "Supply cache", "The first friendly piece to enter gains 1 AP and draws a card, immediately.",
                "A hostile that reaches it first takes it off the board.", false)
            : (cell, "Uplink tower", "While your commander or a troop stands here, every enemy plan is revealed: exact damage, firing lanes and destinations.",
                battle.UplinkHeld ? "Feed live." : "It sits on the best perch on the map, where ranged fire also gains +2 per level.", false);
    }

    private static string Role(Enemy enemy)
    {
        var def = enemy.Definition;
        string role = def.Role switch
        {
            EnemyRole.Spotter => "Marks a committed tile. While it lives unjammed, snipers hit marked troops for +3.",
            EnemyRole.Sniper => "Moves into a firing column. Gains +3 against a marked troop while a spotter is active.",
            EnemyRole.Shield => "Adjacent allies take 2 less from direct hits. Separate them or jam the shield.",
            EnemyRole.Controller => "Energises its committed tile. Entering it damages and roots a troop; riot units push you into it.",
            EnemyRole.Commander => "Command arms allies within two cells for +2 damage. Kill or jam the officer, or break the formation.",
            EnemyRole.Reinforcer => $"Calls a {(def.Spawns ?? Content.ResponseDrone).Name.ToLowerInvariant()} into a fixed landing tile. Block the tile or jam the call.",
            EnemyRole.Pusher => "Leaps like a knight. Pushes its target toward a live hazard, or one cell back. Off a ledge, that is a fall.",
            EnemyRole.Support => "Repairs the most damaged ally within two cells. Focus it, or the squad outlasts you.",
            _ => def.Movement == EnemyMove.Hold ? "Holds its position and follows a repeating routine." : "Advances on your HQ unless one of your pieces threatens it, then follows a repeating routine."
        };
        var extra = new List<string>();
        if (def.Movement == EnemyMove.Tunnel) extra.Add("Tunnels: surfaces on any open tile within three cells, whatever is in the way.");
        if (def.Routine.Any(s => s.Kind == EnemyActionKind.Pilfer)) extra.Add("Pilfer: you draw fewer cards next round. Jam it or kill it first.");
        if (def.Routine.Any(s => s.Kind == EnemyActionKind.Scramble)) extra.Add("Scramble: you have less AP next round. Jam it or kill it first.");
        if (def.Routine.Any(s => s.Pattern == AttackPattern.Burst)) extra.Add("Burst fire reaches every tile within two cells.");
        if (def.Routine.Any(s => s.Pattern == AttackPattern.Diagonals)) extra.Add("Strikes along the diagonals.");
        return extra.Count == 0 ? role : role + "\n" + string.Join("\n", extra);
    }
}
