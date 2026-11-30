using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>
/// Everything the commander holds, in one row: action points and the draw pile on the left, the leader's ability
/// pinned beside them, the hand in the middle, supplies as small cards, and the discard pile on the right.
/// Custom-drawn so every card can travel on its own: dealt face-down from the draw pile and turned over, thrown to
/// the discard pile, shuffled back across the row, or burnt when it is exhausted.
/// </summary>
public partial class HandView : Control
{
    public const float RowHeight = 208, Side = 176, Pad = 18;
    private const float CardWidth = 168, CardHeight = 178, Gap = 8, Lift = 18, PileWidth = 84, PileHeight = 116,
        SupplyWidth = 70, SupplyHeight = 96, AbilityWidth = 124, AbilityHeight = 170;
    private static readonly string[] Stages = ["ORDERS", "DISCARD", "ACTION", "ENEMY"];
    private static readonly string[] SupplyKeys = ["S", "D", "F", "G"];

    private enum Travel { Play, Discard, Burn, Shuffle }

    private sealed class Slot(Rect2 rect, float start)
    {
        public Rect2 Rect = rect;
        public readonly float Start = start;
        public bool Dealt;
    }

    /// <summary>A card in transit. <paramref name="Waits"/>: it is shown at its origin until its turn to leave.</summary>
    private sealed record Flight(Card? Card, Rect2 From, Rect2 To, float Start, float Duration, Travel Kind, float Spin = 0, bool Waits = false)
    {
        public bool Launched { get; set; }
    }

    private CombatScreen _screen = null!;
    private readonly Dictionary<int, Slot> _slots = new();
    private readonly List<Flight> _flights = [];
    private Vector2 _mouse = new(-9999, -9999);
    private float _nextDeal, _drawBump = -9, _discardBump = -9;
    private int _discarded, _round, _peak;

    public int? HoverCard { get; private set; }
    public int? HoverSupply { get; private set; }
    public bool HoverAbility { get; private set; }
    public Zone? HoverPile { get; private set; }

    public static HandView Create(CombatScreen screen)
    {
        var view = new HandView { Name = "hand", _screen = screen };
        view.CustomMinimumSize = new Vector2(0, RowHeight);
        view.MouseExited += () => view._mouse = new Vector2(-9999, -9999);
        return view;
    }

    // ---- Layout ---------------------------------------------------------------------------------------------

    public Rect2 DrawPileRect => new(Pad + 6, RowHeight - PileHeight - 12, PileWidth, PileHeight);
    public Rect2 DiscardPileRect => new(Size.X - Pad - PileWidth, RowHeight - PileHeight - 12, PileWidth, PileHeight);
    public Rect2 AbilityRect => new(Pad + 116, RowHeight - AbilityHeight - 12, AbilityWidth, AbilityHeight);
    /// <summary>Only supplies still held take up room; a used one hands its space back to the hand.</summary>
    public Rect2 SupplyRect(int slot)
    {
        int held = _screen.Battle.Supplies.Count;
        return new Rect2(Size.X - Pad - Side - 16 - (held - slot) * (SupplyWidth + 6) + 6, RowHeight - SupplyHeight - 12, SupplyWidth, SupplyHeight);
    }

    private float HandLeft => AbilityRect.End.X + 16;
    private float HandRight => (_screen.Battle.Supplies.Count > 0 ? SupplyRect(0).Position.X : Size.X - Pad - Side) - 16;

    private Rect2 Target(int index, int count)
    {
        float room = HandRight - HandLeft;
        float step = count <= 1 ? 0 : Mathf.Min(CardWidth + Gap, (room - CardWidth) / (count - 1));
        float start = HandLeft + (room - (step * (count - 1) + CardWidth)) / 2;
        return new Rect2(start + index * step, RowHeight - CardHeight - 6, CardWidth, CardHeight);
    }

    /// <summary>Where a card currently is on screen, for travel animations.</summary>
    public Rect2 RectOf(int id) => _slots.TryGetValue(id, out var slot) ? slot.Rect : new Rect2((HandLeft + HandRight - CardWidth) / 2, Lift, CardWidth, CardHeight);

    /// <summary>A point on a card that no other card covers, however far the hand overlaps. Used by the smoke runner.</summary>
    public Vector2 Grip(int id)
    {
        var hand = _screen.Battle.Hand;
        int index = Math.Max(0, hand.ToList().IndexOf(id));
        var rect = Target(index, hand.Count);
        float shown = index < hand.Count - 1 ? Target(index + 1, hand.Count).Position.X - rect.Position.X : CardWidth;
        return rect.Position + new Vector2(Mathf.Min(shown, CardWidth) / 2, CardHeight / 2);
    }

    private int? SupplyAt(Vector2 point)
    {
        for (int i = 0; i < _screen.Battle.Supplies.Count; i++)
            if (SupplyRect(i).Grow(3).HasPoint(point)) return i;
        return null;
    }

    /// <summary>The card under the pointer. The one already lifted keeps the pointer until it leaves its whole face.</summary>
    private int? CardAt(Vector2 point, int? held)
    {
        var hand = _screen.Battle.Hand;
        for (int i = 0; i < hand.Count; i++)
            if (hand[i] == held && Target(i, hand.Count).GrowIndividual(0, Lift, 0, 6).HasPoint(point)) return held;
        for (int i = hand.Count - 1; i >= 0; i--)
            if (Target(i, hand.Count).HasPoint(point)) return hand[i];
        return null;
    }

    // ---- Travel ---------------------------------------------------------------------------------------------

    /// <summary>A played card goes to its target (a point in this view's coordinates), then on to wherever the rules put it.</summary>
    public void Play(Card card, Vector2 to, Zone ends)
    {
        var from = RectOf(card.Id);
        _slots.Remove(card.Id);
        if (_screen.Options.ReducedMotion) return;
        float now = _screen.Clock;
        var landing = new Rect2(to - new Vector2(30, 32), new Vector2(60, 64));
        _flights.Add(new Flight(card, from, landing, now, .34f, Travel.Play));
        if (ends == Zone.Discard) _flights.Add(new Flight(card, landing, DiscardPileRect, now + .34f, .4f, Travel.Discard, .5f));
        else if (ends is Zone.Exhausted or Zone.Unavailable)
            _flights.Add(new Flight(card, landing, new Rect2(landing.Position + new Vector2(0, -54), landing.Size), now + .34f, .6f, Travel.Burn));
    }

    /// <summary>Throws a card from the hand onto the discard pile. <paramref name="order"/> staggers several thrown together.</summary>
    public void Discard(Card card, int order)
    {
        var from = RectOf(card.Id);
        _slots.Remove(card.Id);
        if (_screen.Options.ReducedMotion) { _discardBump = _screen.Clock; return; }
        _flights.Add(new Flight(card, from, DiscardPileRect, _screen.Clock + order * .13f, .52f, Travel.Discard, order % 2 == 0 ? .45f : -.45f, true));
    }

    public override void _Process(double delta)
    {
        var battle = _screen.Battle;
        var audio = _screen.App.Audio;
        float now = _screen.Clock;
        bool calm = _screen.Options.ReducedMotion;
        // Cards wait for whatever is playing out on the board before they move.
        float free = now + Mathf.Max(0, _screen.LockLeft - .2f);

        // The discard pile only ever shrinks when it is shuffled back into the draw pile.
        int discarded = battle.DiscardPile.Count;
        if (discarded < _discarded && !calm)
        {
            int moved = Math.Min(7, _discarded - discarded);
            for (int i = 0; i < moved; i++)
                _flights.Add(new Flight(null, DiscardPileRect, DrawPileRect, free + i * .06f, .5f, Travel.Shuffle, i % 2 == 0 ? .6f : -.6f));
            _nextDeal = Mathf.Max(_nextDeal, free + moved * .06f + .44f);
        }
        _discarded = discarded;

        for (int i = 0; i < battle.Hand.Count; i++)
        {
            if (_slots.ContainsKey(battle.Hand[i])) continue;
            float start = calm ? now : Mathf.Max(free, _nextDeal);
            _nextDeal = start + .09f;
            _slots[battle.Hand[i]] = new Slot(calm ? Target(i, battle.Hand.Count) : DrawPileRect, start);
        }
        foreach (int gone in _slots.Keys.Where(id => !battle.Hand.Contains(id)).ToArray()) _slots.Remove(gone);

        foreach (var flight in _flights.ToArray())
        {
            if (!flight.Launched && now >= flight.Start)
            {
                flight.Launched = true;
                if (flight.Kind is Travel.Discard or Travel.Shuffle) audio.Card();
            }
            if (now < flight.Start + flight.Duration) continue;
            if (flight.Kind == Travel.Discard) _discardBump = now; else if (flight.Kind == Travel.Shuffle) _drawBump = now;
            _flights.Remove(flight);
        }

        int? held = HoverCard;
        HoverCard = HoverSupply = null;
        HoverPile = null;
        HoverAbility = battle.Ability is not null && AbilityRect.Grow(3).HasPoint(_mouse);
        if (!HoverAbility && (HoverSupply = SupplyAt(_mouse)) is null)
        {
            if (DrawPileRect.Grow(4).HasPoint(_mouse)) HoverPile = Zone.Draw;
            else if (DiscardPileRect.Grow(4).HasPoint(_mouse)) HoverPile = Zone.Discard;
            else HoverCard = CardAt(_mouse, held);
        }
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
            if (click.ButtonIndex != MouseButton.Left) return;
            if (_screen.Battle.Ability is not null && AbilityRect.Grow(3).HasPoint(click.Position)) _screen.ArmAbility();
            else if (SupplyAt(click.Position) is { } slot) _screen.SelectSupply(slot);
            else if (DrawPileRect.Grow(4).HasPoint(click.Position)) _screen.OpenPile(Zone.Draw);
            else if (DiscardPileRect.Grow(4).HasPoint(click.Position)) _screen.OpenPile(Zone.Discard);
            else if (CardAt(click.Position, HoverCard) is { } id) _screen.ClickCard(id);
        }
    }

    // ---- Drawing --------------------------------------------------------------------------------------------

    public override void _Draw()
    {
        var battle = _screen.Battle;
        float now = _screen.Clock;
        bool command = battle.Phase == Phase.Command;
        Color tone = Palette.Faction(_screen.Faction).Lightened(.3f);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("#0b1013"));
        DrawRect(new Rect2(0, 0, Size.X, 1), Palette.Line);

        DrawPoints(battle, tone);
        DrawPile(DrawPileRect, "DRAW", battle.DrawPile.Count + _slots.Values.Count(s => now < s.Start), HoverPile == Zone.Draw, _drawBump, tone);
        DrawPile(DiscardPileRect, "DISCARD", Math.Max(0, battle.DiscardPile.Count - _flights.Count(f => f.Kind == Travel.Discard)),
            HoverPile == Zone.Discard, _discardBump, Palette.Muted);
        DrawStages();
        if (battle.Ability is { } ability) DrawAbility(battle, ability, command, tone);
        DrawSupplies(battle, command);
        DrawHand(battle, command, tone);
        DrawFlights(tone);
    }

    private void DrawPoints(Combat battle, Color tone)
    {
        if (battle.Round != _round) { _round = battle.Round; _peak = 0; }
        _peak = Math.Max(_peak, battle.Ap);
        string number = battle.Ap.ToString();
        float x = Pad + 6;
        this.Text(number, x, 54, 36, battle.Ap > 0 ? Palette.Paper : Palette.Muted, Palette.Bold);
        float after = x + Palette.Bold.GetStringSize(number, fontSize: Palette.Size(36)).X + 9;
        this.Tag("AP", after, 32);
        for (int i = 0; i < Math.Min(_peak, 5); i++)
        {
            Vector2 c = new(after + 5 + i * 13, 46);
            Vector2[] pip = [c + new Vector2(0, -5), c + new Vector2(5, 0), c + new Vector2(0, 5), c + new Vector2(-5, 0)];
            if (i < battle.Ap) DrawPolygon(pip, [tone]); else this.Outline(pip, Palette.Line);
        }
    }

    private void DrawPile(Rect2 rect, string label, int count, bool hover, float bump, Color tint)
    {
        float swell = _screen.Options.ReducedMotion ? 0 : Mathf.Clamp(1 - (_screen.Clock - bump) / .24f, 0, 1) * 5;
        this.Tag(label, rect.Position.X, rect.Position.Y - 11, hover ? Palette.Paper : Palette.Muted);
        if (count == 0)
        {
            DrawRect(rect, new Color(Palette.Line, .1f));
            DrawRect(rect, hover ? Palette.Muted : Palette.Line.Darkened(.3f), false, 1);
        }
        else
            for (int layer = Math.Min(2, count / 3); layer >= 0; layer--)
                CardPainter.Back(this, new Rect2(rect.Position - Vector2.One * layer * 3, rect.Size).Grow(layer == 0 ? swell : 0), hover ? tint.Lightened(.35f) : tint);
        this.Centered(count.ToString(), rect.GetCenter().X, rect.End.Y - 12, 18, count == 0 ? Palette.Muted : Palette.Paper, Palette.Mono);
    }

    /// <summary>The order a turn always runs in, with the current step lit.</summary>
    private void DrawStages()
    {
        float x = Size.X - Pad - Side, y = DiscardPileRect.Position.Y + 14;
        int stage = _screen.Stage;
        for (int i = 0; i < Stages.Length; i++)
        {
            bool now = i == stage;
            DrawRect(new Rect2(x, y + i * 26 - 9, 3, 12), now ? Palette.Paper : Palette.Line.Darkened(.2f));
            this.Tag(Stages[i], x + 10, y + i * 26 + 1, now ? Palette.Paper : Palette.Muted.Darkened(.35f));
        }
    }

    private void DrawAbility(Combat battle, AbilityDef ability, bool command, Color tone)
    {
        var rect = AbilityRect;
        bool ready = command && battle.AbilityCooldown == 0, armed = _screen.AbilityArmed, hover = HoverAbility && ready;
        if (hover || armed) rect.Position -= new Vector2(0, 10);
        float x = rect.Position.X, y = rect.Position.Y, width = rect.Size.X, height = rect.Size.Y;
        this.Box(rect, armed ? Palette.Raised.Lightened(.08f) : hover ? Palette.Raised : Palette.Panel, armed ? Palette.Paper : hover ? tone.Lightened(.25f) : tone.Darkened(.4f));
        DrawRect(new Rect2(x, y, width, 29), new Color(tone, .19f));
        DrawRect(new Rect2(x, y, 3, height), tone);
        Emblems.Draw(this, Emblems.Of(_screen.Faction), new Rect2(x + 8, y + 2, 26, 26), tone);
        this.Tag("LEADER", x + 40, y + 19, tone);
        Emblems.Draw(this, Emblems.Of(_screen.Faction), new Rect2(x + width - 62, y + 76, 58, 58), new Color(tone, .13f));
        float below = this.Paragraph(ability.Name, x + 11, y + 50, width - 20, 15, Palette.Paper, 2, Palette.Bold);
        this.Paragraph(ability.Description, x + 11, below + 4, width - 20, 11, Palette.Muted, 5);
        DrawRect(new Rect2(x + 1, y + height - 30, width - 2, 29), Palette.Panel);
        this.Rule(x + 11, y + height - 30, width - 22);
        if (battle.AbilityCooldown > 0)
        {
            DrawRect(rect, new Color(Palette.Ink, .5f));
            float charged = 1 - battle.AbilityCooldown / (float)Math.Max(1, battle.AbilityRecharge);
            DrawRect(new Rect2(x + 11, y + height - 8, (width - 22) * charged, 2), tone);
            this.Tag($"RECHARGE {battle.AbilityCooldown}", x + 11, y + height - 13, Palette.Muted);
        }
        else this.Tag(armed ? "CHOOSE TARGET" : "READY  [A]", x + 11, y + height - 11, ready ? tone.Lightened(.2f) : Palette.Muted);
    }

    private void DrawSupplies(Combat battle, bool command)
    {
        if (battle.Supplies.Count == 0) return;
        var first = SupplyRect(0);
        this.Tag($"SUPPLY x{battle.SupplyUses}", first.Position.X, first.Position.Y - 11,
            battle.SupplyUses > 0 ? Palette.Muted : Palette.Muted.Darkened(.35f));
        for (int i = 0; i < battle.Supplies.Count; i++)
        {
            var rect = SupplyRect(i);
            var supply = Content.Supply(battle.Supplies[i]);
            bool usable = command && battle.SupplyUses > 0, selected = _screen.SelectedSupply == i, hover = HoverSupply == i && usable;
            if (hover || selected) rect.Position -= new Vector2(0, 8);
            Color ink = usable ? Palette.Paper : Palette.Muted.Darkened(.25f), edge = selected ? Palette.Paper : hover ? Palette.Muted : Palette.Line;
            this.Box(rect, selected ? Palette.Raised.Lightened(.08f) : hover ? Palette.Raised : Palette.Panel, edge);
            DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X, 3)), usable ? Palette.Muted : Palette.Line);
            Emblems.Draw(this, Emblems.Of(supply), new Rect2(rect.Position.X + rect.Size.X / 2 - 19, rect.Position.Y + 9, 38, 38), usable ? null : new Color(1, 1, 1, .35f));
            this.Paragraph(supply.Name, rect.Position.X + 6, rect.Position.Y + 62, rect.Size.X - 10, 11, ink, 2);
            if (i < SupplyKeys.Length) this.Tag($"[{SupplyKeys[i]}]", rect.End.X - 24, rect.End.Y - 6, Palette.Muted.Darkened(.2f));
        }
    }

    private void DrawHand(Combat battle, bool command, Color tone)
    {
        float now = _screen.Clock;
        bool calm = _screen.Options.ReducedMotion, discarding = battle.Phase == Phase.Discard;
        int count = battle.Hand.Count;
        if (count == 0 && _flights.Count == 0)
        {
            float centre = (HandLeft + HandRight) / 2;
            this.Centered("NO CARDS IN HAND", centre, RowHeight / 2 - 6, 11, Palette.Muted, Palette.Mono);
            this.Centered("Your pieces still move, and still act when the turn ends.", centre, RowHeight / 2 + 20, 15, Palette.Muted);
        }
        var face = new Rect2(-CardWidth / 2, -CardHeight / 2, CardWidth, CardHeight);
        // Lifted cards are drawn last so an overlapping hand never hides the one being read.
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < count; i++)
        {
            int id = battle.Hand[i];
            if (!_slots.TryGetValue(id, out var slot) || now < slot.Start) continue;
            bool hover = HoverCard == id, selected = _screen.SelectedCard == id || _screen.Discards.Contains(id);
            if ((hover || selected) != (pass == 1)) continue;
            var target = Target(i, count);
            if (hover || selected) target.Position -= new Vector2(0, Lift);
            if (!slot.Dealt)
            {
                slot.Dealt = true;
                if (!calm) _screen.App.Audio.Card();
            }
            if (calm) slot.Rect = target;
            else
            {
                float weight = 1 - Mathf.Exp(-13 * _screen.Delta);
                slot.Rect = new Rect2(slot.Rect.Position.Lerp(target.Position, weight), slot.Rect.Size.Lerp(target.Size, weight));
            }
            // Dealt face-down, turned over on the way to its place.
            float turn = calm ? 1 : Mathf.Clamp((now - slot.Start) / .3f, 0, 1), scale = slot.Rect.Size.X / CardWidth;
            DrawSetTransform(slot.Rect.GetCenter(), 0, new Vector2(scale * Mathf.Max(.05f, Mathf.Abs(Mathf.Cos(turn * Mathf.Pi))), scale));
            var card = battle.GetCard(id);
            if (turn < .5f) CardPainter.Back(this, face, tone);
            else CardPainter.Draw(this, card, face, selected, hover, command && card.Definition.Cost > battle.Ap, i + 1, discarding && selected);
            DrawSetTransform(Vector2.Zero);
            if (discarding && selected) this.Centered("DISCARD", slot.Rect.GetCenter().X, slot.Rect.Position.Y - 5, 11, Palette.Warning.Lightened(.2f), Palette.Mono);
        }
    }

    private void DrawFlights(Color tone)
    {
        float now = _screen.Clock;
        var face = new Rect2(-CardWidth / 2, -CardHeight / 2, CardWidth, CardHeight);
        foreach (var flight in _flights)
        {
            float raw = (now - flight.Start) / flight.Duration;
            if (raw < 0 && !flight.Waits) continue;
            float t = Mathf.Clamp(raw, 0, 1), ease = t * t * (3 - 2 * t);
            Vector2 from = flight.From.GetCenter(), to = flight.To.GetCenter();
            float small = flight.From.Size.X / CardWidth, large = flight.To.Size.X / CardWidth;
            switch (flight.Kind)
            {
                case Travel.Play:
                    float quick = 1 - Mathf.Pow(1 - t, 3);
                    DrawSetTransform(from.Lerp(to, quick), 0, Vector2.One * Mathf.Lerp(small, large, quick));
                    CardPainter.Draw(this, flight.Card!, face, true);
                    break;
                case Travel.Burn:
                    DrawSetTransform(from.Lerp(to, t), 0, Vector2.One * small);
                    CardPainter.Back(this, face, Palette.Warning, 1 - t);
                    DrawSetTransform(Vector2.Zero);
                    this.Centered("EXHAUSTED", to.X, from.Lerp(to, t).Y - 40, 11, new Color(Palette.Warning.Lightened(.2f), 1 - t), Palette.Mono);
                    break;
                default:
                    bool shuffle = flight.Kind == Travel.Shuffle;
                    // Thrown in an arc, turning over as it goes so it lands face-down on the pile.
                    float over = flight.Card is null ? 1 : Mathf.Clamp((ease - .2f) / .35f, 0, 1), scale = Mathf.Lerp(small, large, ease);
                    DrawSetTransform(from.Lerp(to, ease) + new Vector2(0, -(shuffle ? 66 : 48) * Mathf.Sin(t * Mathf.Pi)), flight.Spin * Mathf.Sin(ease * Mathf.Pi),
                        new Vector2(scale * Mathf.Max(.05f, Mathf.Abs(Mathf.Cos(over * Mathf.Pi))), scale));
                    if (over < .5f) CardPainter.Draw(this, flight.Card!, face, false, false, false, 0, true);
                    else CardPainter.Back(this, face, shuffle ? tone : Palette.Muted);
                    break;
            }
            DrawSetTransform(Vector2.Zero);
        }
    }
}
