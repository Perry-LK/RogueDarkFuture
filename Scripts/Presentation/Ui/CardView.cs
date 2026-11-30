using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>Draws a dossier card anywhere: the animated hand, reward rows, vendor shelves and deck grids.</summary>
public static class CardPainter
{
    public static void Draw(CanvasItem canvas, Card card, Rect2 rect, bool selected = false, bool hover = false,
        bool unaffordable = false, int key = 0, bool discarding = false)
    {
        var def = card.Definition;
        float x = rect.Position.X, y = rect.Position.Y, width = rect.Size.X, height = rect.Size.Y;
        Color category = Palette.Category(def.Kind);
        canvas.Box(rect, selected ? Palette.Raised.Lightened(.08f) : hover ? Palette.Raised : Palette.Panel,
            selected || hover ? category.Lightened(.25f) : category.Darkened(.4f));
        canvas.DrawRect(new Rect2(x, y, width, 29), new Color(category, .19f));
        canvas.DrawRect(new Rect2(x, y, 3, height), category);
        // Cost sits top-left so it stays readable when a full hand overlaps.
        Emblems.Draw(canvas, Emblems.Of(def.Kind), new Rect2(x + width - 32, y + 2, 26, 26), category);
        canvas.DrawCircle(new Vector2(x + 21, y + 20), 11, unaffordable ? Palette.Line.Darkened(.3f) : Palette.Paper);
        canvas.Centered(def.Effect == EffectKind.Deploy && def.Piece is null ? "1+" : def.Cost.ToString(), x + 21, y + 25, 13, unaffordable ? Palette.Muted : Palette.Ink, Palette.Mono);
        canvas.Paragraph(card.Name, x + 13, y + 50, width - 25, width < 160 ? 16 : 19, Palette.Paper, 2, Palette.Bold);
        Emblems.Draw(canvas, Emblems.Of(def), new Rect2(x + width - 72, y + 80, 66, 66), new Color(category, .16f));
        canvas.Rule(x + 13, y + 81, width - 26, category.Darkened(.5f));
        canvas.Paragraph(Content.FaceText(card), x + 13, y + 106, width - 26, 13, Palette.Muted, 3);
        canvas.Rule(x + 13, y + height - 32, width - 26);
        Emblem footer = discarding ? Emblem.Discard : def.Exhaust ? Emblem.Exhaust : def.Target switch
        {
            TargetKind.None => Emblem.Action,
            TargetKind.Deployment or TargetKind.Troop => Emblem.Troop,
            TargetKind.Enemy => Emblem.Mark,
            _ => Emblem.Board
        };
        Emblems.Draw(canvas, footer, new Rect2(x + 10, y + height - 29, 24, 24), selected ? Palette.Paper : category);
        if (def.Faction is { } faction)
            Emblems.Draw(canvas, Emblems.Of(faction), new Rect2(x + 40, y + height - 29, 24, 24), Palette.Faction(faction));
        if (key > 0) canvas.Tag($"[{key}]", x + width - 33, y + height - 13);
    }

    /// <summary>The back of a card: what the piles and cards in transit show.</summary>
    public static void Back(CanvasItem canvas, Rect2 rect, Color tint, float alpha = 1)
    {
        canvas.DrawRect(rect, new Color(Palette.Raised, alpha));
        canvas.DrawRect(rect, new Color(tint.Darkened(.2f), alpha), false, 1);
        var inner = rect.Grow(-Mathf.Min(6, rect.Size.X * .12f));
        canvas.DrawRect(inner, new Color(tint, alpha * .12f));
        canvas.DrawRect(inner, new Color(tint, alpha * .4f), false, 1);
        Vector2 c = rect.GetCenter();
        float r = Mathf.Min(rect.Size.X, rect.Size.Y) * .2f;
        canvas.DrawPolyline([c + new Vector2(0, -r), c + new Vector2(r, 0), c + new Vector2(0, r), c + new Vector2(-r, 0), c + new Vector2(0, -r)], new Color(tint, alpha * .7f), 1.5f, true);
    }
}

/// <summary>A card as a focusable control, for rows and grids outside combat. Hover or focus shows its full rules.</summary>
public partial class CardView : Control
{
    private Card _card = null!;
    private Action? _pressed;
    private bool _hover;

    public static CardView Create(string name, Card card, Action? pressed = null, float width = 200, float height = 190)
    {
        var view = new CardView { Name = name, _card = card, _pressed = pressed };
        view.CustomMinimumSize = new Vector2(width, height);
        view.FocusMode = pressed is null ? FocusModeEnum.None : FocusModeEnum.All;
        view.TooltipText = $"{card.Name}  /  {card.Definition.Kind}, {card.Definition.Cost} AP\n{Content.RulesText(card)}\n{card.Definition.Synergy}";
        view.MouseEntered += () => { view._hover = true; view.QueueRedraw(); };
        view.MouseExited += () => { view._hover = false; view.QueueRedraw(); };
        view.FocusEntered += view.QueueRedraw;
        view.FocusExited += view.QueueRedraw;
        return view;
    }

    public override void _Draw() => CardPainter.Draw(this, _card, new Rect2(Vector2.Zero, Size), HasFocus(), _hover && _pressed is not null);

    public override void _GuiInput(InputEvent @event)
    {
        if (_pressed is null) return;
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } || @event.IsActionPressed("ui_accept"))
        {
            AcceptEvent();
            _pressed();
        }
    }
}
