using Godot;

namespace FutureDark.Presentation;

/// <summary>
/// Short-lived battlefield effects: tracers, sparks, debris, smoke, shockwaves and floating text.
/// Pure presentation with its own clock. <see cref="BoardView"/> schedules effects against it and draws them every frame;
/// nothing here reads or changes the fight.
/// </summary>
public sealed class BoardFx
{
    private enum Shape { Streak, Chunk, Puff }

    private struct Particle
    {
        public Vector2 Pos, Vel;
        public float Age, Life, Size, Gravity, Drag, Grow;
        public Color Colour;
        public Shape Shape;
    }

    private sealed record Tracer(Vector2 From, Vector2 To, float Start, float Life, Color Colour, float Width);
    private sealed record Ring(Vector2 Centre, float Start, float Life, float From, float To, Color Colour, float Width, bool Ground);
    private sealed record Glow(Vector2 Centre, float Start, float Life, float Radius, Color Colour);
    private sealed record Popup(string Text, Vector2 At, float Start, float Life, Color Colour, int Size);

    private const int MaxParticles = 700;
    private const float Afterglow = .14f;

    private readonly List<Particle> _particles = [];
    private readonly List<Tracer> _tracers = [];
    private readonly List<Ring> _rings = [];
    private readonly List<Glow> _glows = [];
    private readonly List<Popup> _popups = [];
    private readonly List<(float At, Action Run)> _queue = [];
    private readonly Random _random = new(9);
    private float _trauma;

    public float Clock { get; private set; }

    /// <summary>Runs <paramref name="run"/> after a delay on the effect clock, so a volley can be staggered.</summary>
    public void At(float delay, Action run)
    {
        if (delay <= 0) run();
        else _queue.Add((Clock + delay, run));
    }

    public void Update(float delta)
    {
        Clock += delta;
        for (int i = 0; i < _queue.Count;)
        {
            if (_queue[i].At > Clock) { i++; continue; }
            var run = _queue[i].Run;
            _queue.RemoveAt(i);
            run();
        }
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += delta;
            if (p.Age >= p.Life) { _particles.RemoveAt(i); continue; }
            p.Vel.Y += p.Gravity * delta;
            p.Vel *= Mathf.Max(0, 1 - p.Drag * delta);
            p.Pos += p.Vel * delta;
            p.Size += p.Grow * delta;
            _particles[i] = p;
        }
        _tracers.RemoveAll(t => Clock > t.Start + t.Life + Afterglow);
        _rings.RemoveAll(r => Clock > r.Start + r.Life);
        _glows.RemoveAll(g => Clock > g.Start + g.Life);
        _popups.RemoveAll(p => Clock > p.Start + p.Life);
        _trauma = Mathf.Max(0, _trauma - delta * 2.2f);
    }

    public void Shake(float amount) => _trauma = Mathf.Min(1, _trauma + amount);

    /// <summary>Board offset for this frame. Squared so small knocks stay small and a blast really lands.</summary>
    public Vector2 Offset(float strength) =>
        new Vector2(Mathf.Sin(Clock * 91), Mathf.Cos(Clock * 73)) * (_trauma * _trauma * 9 * strength);

    private float Rand(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private void Add(Particle particle)
    {
        if (_particles.Count < MaxParticles) _particles.Add(particle);
    }

    public void Sparks(Vector2 at, Color colour, int count, float speed = 190, Vector2? toward = null, float spread = Mathf.Pi)
    {
        float aim = toward is { } direction && direction.LengthSquared() > .01f ? direction.Angle() : -Mathf.Pi / 2;
        for (int i = 0; i < count; i++)
            Add(new Particle
            {
                Pos = at, Vel = Vector2.FromAngle(aim + Rand(-spread, spread)) * Rand(speed * .35f, speed),
                Life = Rand(.18f, .42f), Size = Rand(1.2f, 2.2f), Gravity = 260, Drag = 2.4f, Colour = colour, Shape = Shape.Streak
            });
    }

    public void Debris(Vector2 at, Color colour, int count, float speed = 170)
    {
        for (int i = 0; i < count; i++)
            Add(new Particle
            {
                Pos = at + new Vector2(Rand(-8, 8), Rand(-10, 0)), Vel = new Vector2(Rand(-1, 1) * speed * .7f, -Rand(.3f, 1) * speed),
                Life = Rand(.5f, .9f), Size = Rand(2, 4.5f), Gravity = 620, Drag = .6f, Colour = colour.Darkened(Rand(0, .35f)), Shape = Shape.Chunk
            });
    }

    public void Smoke(Vector2 at, int count, float width = 18, Color? colour = null)
    {
        for (int i = 0; i < count; i++)
            Add(new Particle
            {
                Pos = at + new Vector2(Rand(-width, width), Rand(-6, 4)), Vel = new Vector2(Rand(-14, 14), -Rand(16, 46)),
                Life = Rand(.7f, 1.4f), Size = Rand(5, 10), Grow = 14, Drag = .8f, Colour = colour ?? new Color(.55f, .57f, .58f, .2f), Shape = Shape.Puff
            });
    }

    public void Trace(Vector2 from, Vector2 to, Color colour, float life, float width = 2)
        => _tracers.Add(new Tracer(from, to, Clock, Mathf.Max(.01f, life), colour, width));

    /// <summary>An expanding ring. Ground rings are squashed to lie on the dimetric floor.</summary>
    public void Pulse(Vector2 centre, float from, float to, Color colour, float life = .4f, float width = 2, bool ground = true)
        => _rings.Add(new Ring(centre, Clock, life, from, to, colour, width, ground));

    public void Flash(Vector2 centre, float radius, Color colour, float life = .12f)
        => _glows.Add(new Glow(centre, Clock, life, radius, colour));

    public void Say(string text, Vector2 at, Color colour, int size = 15, float life = 1.1f)
        => _popups.Add(new Popup(text, at, Clock, life, colour, size));

    public void Explosion(Vector2 ground, Color hot, Color ember, float scale)
    {
        Vector2 core = ground + new Vector2(0, -14 * scale);
        Flash(core, 46 * scale, Colors.White, .1f);
        Flash(core, 74 * scale, hot, .3f);
        Pulse(ground, 10 * scale, 124 * scale, hot, .5f, 3);
        Pulse(ground, 6 * scale, 80 * scale, new Color(1, 1, 1, .7f), .3f, 2);
        Sparks(core, ember, 36, 430 * scale);
        Sparks(core, Colors.White, 10, 300 * scale);
        Debris(ground, new Color("#3a302b"), 16, 270 * scale);
        Smoke(core, 12, 26 * scale);
        Shake(.85f);
    }

    public void DrawGround(CanvasItem canvas)
    {
        foreach (var ring in _rings)
            if (ring.Ground) DrawRing(canvas, ring);
    }

    public void DrawAir(CanvasItem canvas)
    {
        foreach (var glow in _glows)
        {
            float t = (Clock - glow.Start) / glow.Life;
            if (t is < 0 or >= 1) continue;
            float fade = (1 - t) * (1 - t);
            canvas.DrawCircle(glow.Centre, glow.Radius * (.55f + .45f * t), new Color(glow.Colour, glow.Colour.A * fade * .35f));
            canvas.DrawCircle(glow.Centre, glow.Radius * .45f * (1 - t * .5f), new Color(glow.Colour, glow.Colour.A * fade * .7f));
        }
        foreach (var tracer in _tracers)
        {
            float t = (Clock - tracer.Start) / tracer.Life;
            if (t < 0) continue;
            float after = t <= 1 ? 1 : Mathf.Clamp(1 - (Clock - tracer.Start - tracer.Life) / Afterglow, 0, 1);
            Vector2 head = tracer.From.Lerp(tracer.To, Mathf.Min(1, t)), tail = tracer.From.Lerp(tracer.To, Mathf.Clamp(t - .4f, 0, 1));
            canvas.DrawLine(tracer.From, head, new Color(tracer.Colour, .22f * after), tracer.Width, true);
            if (t <= 1)
            {
                canvas.DrawLine(tail, head, new Color(tracer.Colour, .95f), tracer.Width + 1, true);
                canvas.DrawCircle(head, tracer.Width + 1.5f, new Color(1, 1, 1, .9f));
            }
        }
        foreach (var p in _particles)
        {
            float life = 1 - p.Age / p.Life;
            switch (p.Shape)
            {
                case Shape.Streak:
                    canvas.DrawLine(p.Pos - p.Vel * .035f, p.Pos, new Color(p.Colour, p.Colour.A * life), p.Size, true);
                    break;
                case Shape.Chunk:
                    canvas.DrawRect(new Rect2(p.Pos - Vector2.One * p.Size / 2, Vector2.One * p.Size), new Color(p.Colour, p.Colour.A * Mathf.Min(1, life * 2)));
                    break;
                default:
                    canvas.DrawCircle(p.Pos, p.Size, new Color(p.Colour, p.Colour.A * life));
                    break;
            }
        }
        foreach (var ring in _rings)
            if (!ring.Ground) DrawRing(canvas, ring);
        foreach (var popup in _popups)
        {
            float t = (Clock - popup.Start) / popup.Life;
            if (t is < 0 or >= 1) continue;
            float alpha = t < .7f ? 1 : 1 - (t - .7f) / .3f, rise = 26 * (1 - (1 - t) * (1 - t));
            canvas.Centered(popup.Text, popup.At.X + 1, popup.At.Y - rise + 1, popup.Size, new Color(0, 0, 0, alpha * .8f), Palette.Bold);
            canvas.Centered(popup.Text, popup.At.X, popup.At.Y - rise, popup.Size, new Color(popup.Colour, alpha), Palette.Bold);
        }
    }

    private void DrawRing(CanvasItem canvas, Ring ring)
    {
        float t = (Clock - ring.Start) / ring.Life;
        if (t is < 0 or >= 1) return;
        float radius = Mathf.Lerp(ring.From, ring.To, 1 - (1 - t) * (1 - t));
        BoardArt.Arc(canvas, ring.Centre, new Vector2(radius, ring.Ground ? radius * .49f : radius), 0, Mathf.Tau,
            new Color(ring.Colour, ring.Colour.A * (1 - t)), ring.Width);
    }
}
