using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>
/// The hand: a straight row of cards that deal in, lift on hover, reflow when one leaves, and travel when played
/// or discarded. Custom-drawn so every card can animate independently.
/// </summary>
public partial class HandView : Control
{
    private const float CardWidth = 194, CardHeight = 177, Gap = 10, Lift = 12;

    private sealed class Slot(Rect2 rect, float start)
    {
        public Rect2 Rect = rect;
        public float Start = start;
    }
    private sealed record Flight(Card Card, Rect2 From, Rect2 To, float Start);

    private CombatScreen _screen = null!;
    private readonly Dictionary<int, Slot> _slots = new();
    private readonly List<Flight> _flights = [];
    private Vector2 _mouse = new(-9999, -9999);

    public int? HoverCard { get; private set; }

    public static HandView Create(CombatScreen screen)
    {
        var view = new HandView { Name = "hand", _screen = screen };
        view.CustomMinimumSize = new Vector2(0, CardHeight + Lift + 6);
        view.MouseExited += () => view._mouse = new Vector2(-9999, -9999);
        return view;
    }

    private Rect2 Target(int index, int count)
    {
        float width = count * (CardWidth + Gap) - Gap <= Size.X ? CardWidth : (Size.X - (count - 1) * Gap) / Math.Max(count, 1);
        float start = (Size.X - (count * (width + Gap) - Gap)) / 2;
        return new Rect2(start + index * (width + Gap), Lift + 4, width, CardHeight);
    }

    /// <summary>Where a card currently is on screen, for travel animations.</summary>
    public Rect2 RectOf(int id) => _slots.TryGetValue(id, out var slot) ? slot.Rect : new Rect2(Size.X / 2 - 90, Lift, CardWidth, CardHeight);
    public Vector2 CentreOf(int id) => GlobalPosition + RectOf(id).GetCenter();

    /// <summary>Sends a card that has just left the hand toward a point in this view's coordinates.</summary>
    public void Fly(Card card, Vector2 to)
    {
        var from = RectOf(card.Id);
        _slots.Remove(card.Id);
        if (!_screen.Options.ReducedMotion) _flights.Add(new Flight(card, from, new Rect2(to - new Vector2(27, 35), new Vector2(54, 70)), _screen.Clock));
    }

    public override void _Process(double delta)
    {
        var battle = _screen.Battle;
        HoverCard = null;
        for (int i = battle.Hand.Count - 1; i >= 0 && HoverCard is null; i--)
            if (Target(i, battle.Hand.Count).HasPoint(_mouse)) HoverCard = battle.Hand[i];
        _flights.RemoveAll(f => _screen.Clock - f.Start > .48f);
        foreach (int gone in _slots.Keys.Where(id => !battle.Hand.Contains(id)).ToArray()) _slots.Remove(gone);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion) _mouse = motion.Position;
        else if (@event is InputEventMouseButton { Pressed: true } click)
        {
            _mouse = click.Position;
            AcceptEvent();
            if (click.ButtonIndex == MouseButton.Right) { _screen.App.Cancel(); return; }
            var battle = _screen.Battle;
            for (int i = battle.Hand.Count - 1; i >= 0; i--)
                if (click.ButtonIndex == MouseButton.Left && Target(i, battle.Hand.Count).HasPoint(click.Position)) { _screen.ClickCard(battle.Hand[i]); return; }
        }
    }

    public override void _Draw()
    {
        var battle = _screen.Battle;
        bool reduced = _screen.Options.ReducedMotion;
        int count = battle.Hand.Count;
        this.Rule(0, 0, Size.X);
        for (int i = 0; i < count; i++)
        {
            int id = battle.Hand[i];
            var target = Target(i, count);
            bool hover = HoverCard == id;
            bool selected = _screen.SelectedCard == id || _screen.Discards.Contains(id);
            if (hover || selected) target.Position -= new Vector2(0, Lift);
            if (!_slots.TryGetValue(id, out var slot))
            {
                // New cards are dealt from the draw pile's corner, slightly staggered.
                slot = new Slot(reduced ? target : new Rect2(-40, CardHeight, target.Size.X, target.Size.Y), _screen.Clock + (reduced ? 0 : _slots.Count % 9 * .035f));
                _slots[id] = slot;
            }
            if (reduced) slot.Rect = target;
            else if (_screen.Clock >= slot.Start)
            {
                float weight = 1 - Mathf.Exp(-18 * _screen.Delta);
                slot.Rect = new Rect2(slot.Rect.Position.Lerp(target.Position, weight), slot.Rect.Size.Lerp(target.Size, weight));
            }
            var card = battle.GetCard(id);
            CardPainter.Draw(this, card, slot.Rect, selected, hover, battle.Phase == Phase.Command && card.Definition.Cost > battle.Ap,
                i + 1, battle.Phase == Phase.Discard && selected);
        }
        if (count == 0)
        {
            this.Centered("NO CARDS IN HAND", Size.X / 2, CardHeight / 2, 11, Palette.Muted, Palette.Mono);
            this.Centered("Your deployed pieces still receive orders.", Size.X / 2, CardHeight / 2 + 28, 16, Palette.Muted);
        }
        foreach (var flight in _flights)
        {
            float t = Mathf.Clamp((_screen.Clock - flight.Start) / .48f, 0, 1), ease = 1 - Mathf.Pow(1 - t, 3);
            var rect = new Rect2(flight.From.Position.Lerp(flight.To.Position, ease), flight.From.Size.Lerp(flight.To.Size, ease));
            Color colour = new(Palette.Category(flight.Card.Definition.Kind), 1 - t * .6f);
            this.Box(rect, new Color(Palette.Panel, 1 - t * .5f), colour);
            float icon = rect.Size.X * .34f;
            Emblems.Draw(this, Emblems.Of(flight.Card.Definition.Kind), new Rect2(rect.GetCenter() - Vector2.One * icon / 2, Vector2.One * icon), colour);
        }
    }
}
