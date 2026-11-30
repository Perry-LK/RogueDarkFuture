using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

public enum UnitFigure { Light, Rifle, Heavy, Drone }

/// <summary>
/// The battlefield's sprites, drawn as vectors around the origin. <see cref="BoardView"/> sets a transform for the
/// tile and scale first, so nothing here knows about the grid. Props are drawn for a tile 64 units half-wide.
/// </summary>
public static class BoardArt
{
    public static UnitFigure FigureOf(PieceKind kind) => kind switch
    {
        PieceKind.Marksman or PieceKind.Trooper or PieceKind.Operator => UnitFigure.Rifle,
        PieceKind.Breacher or PieceKind.Sentinel or PieceKind.Bruiser => UnitFigure.Heavy,
        PieceKind.Drone => UnitFigure.Drone,
        _ => UnitFigure.Light
    };

    public static UnitFigure FigureOf(EnemyDef enemy) => enemy.Id == "drone" ? UnitFigure.Drone : enemy.Role switch
    {
        EnemyRole.Sniper or EnemyRole.Spotter => UnitFigure.Rifle,
        EnemyRole.Shield or EnemyRole.Commander or EnemyRole.Pusher => UnitFigure.Heavy,
        _ => UnitFigure.Light
    };

    /// <summary>An elliptical arc; a full turn is a ground ring in the board's projection.</summary>
    public static void Arc(CanvasItem c, Vector2 centre, Vector2 radius, float from, float to, Color colour, float width = 1)
    {
        int count = Math.Max(2, (int)(Mathf.Abs(to - from) / Mathf.Tau * 40) + 2);
        var points = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Lerp(from, to, i / (float)(count - 1));
            points[i] = centre + new Vector2(Mathf.Cos(angle) * radius.X, Mathf.Sin(angle) * radius.Y);
        }
        c.DrawPolyline(points, colour, width, true);
    }

    private static void Spinner(CanvasItem c, Vector2 centre, Vector2 radius, float time, int segments, float sweep, Color colour, float width)
    {
        for (int i = 0; i < segments; i++)
        {
            float angle = time + i * Mathf.Tau / segments;
            Arc(c, centre, radius, angle, angle + sweep, colour, width);
        }
    }

    /// <summary>A block standing on the tile: a lit face, a shadowed face and a roof.</summary>
    private static Vector2[] Block(CanvasItem c, float half, float height, Color lit, Color dark, Color roofColour)
    {
        float rise = half * 31f / 63f;
        Vector2 top = new(0, -height);
        Vector2[] roof = [top + new Vector2(0, -rise), top + new Vector2(half, 0), top + new Vector2(0, rise), top + new Vector2(-half, 0)];
        c.DrawPolygon([roof[3], roof[2], new Vector2(0, rise), new Vector2(-half, 0)], [lit, lit, lit.Darkened(.4f), lit.Darkened(.4f)]);
        c.DrawPolygon([roof[2], roof[1], new Vector2(half, 0), new Vector2(0, rise)], [dark, dark, dark.Darkened(.35f), dark.Darkened(.35f)]);
        c.DrawPolygon(roof, [roofColour]);
        c.Outline(roof, new Color(Palette.Paper, .2f));
        return roof;
    }

    public static void Unit(CanvasItem c, UnitFigure figure, bool hostile, bool commander, Color accent, float time,
        float flash = 0, float alpha = 1, bool selected = false)
    {
        Color T(Color colour) => new(colour.Lerp(Colors.White, flash * .85f), colour.A * alpha);
        c.Ellipse(new Vector2(0, 2), new Vector2(22, 10), new Color(0, 0, 0, .5f * alpha));
        c.Ellipse(new Vector2(0, -1), new Vector2(18, 7.5f), T(hostile ? new Color("#3a3536") : accent.Darkened(.35f)));
        Arc(c, new Vector2(0, -1), new Vector2(18, 7.5f), 0, Mathf.Tau, T(hostile ? Palette.Warning.Darkened(.2f) : accent.Lightened(.25f)), 1.5f);
        if (commander) Arc(c, new Vector2(0, -1), new Vector2(25, 10.5f), 0, Mathf.Tau, T(accent.Lightened(.45f)), 1.5f);
        if (selected) Spinner(c, new Vector2(0, -1), new Vector2(30, 13), time * 1.6f, 6, .62f, new Color(Palette.Paper, alpha), 2);

        Vector2 p = new(0, figure == UnitFigure.Drone ? Mathf.Sin(time * 2.6f) * 3 : Mathf.Sin(time * 1.9f) * .9f);
        Color cloth = T(hostile ? new Color("#2b3035") : new Color("#7f8988").Lerp(accent, .35f));
        Color light = T(hostile ? new Color("#6c7677") : Palette.Paper);
        Color trim = T(hostile ? Palette.Warning : accent.Lightened(.4f));
        if (figure == UnitFigure.Drone)
        {
            Vector2 hull = p + new Vector2(0, -30);
            c.DrawLine(new Vector2(0, -18) + p, new Vector2(0, -5), new Color(cloth, cloth.A * .3f), 1);
            c.DrawPolygon([hull + new Vector2(0, -9), hull + new Vector2(15, 0), hull + new Vector2(0, 9), hull + new Vector2(-15, 0)], [cloth]);
            float rotor = 8 + 13 * Mathf.Abs(Mathf.Cos(time * 19));
            c.DrawLine(hull + new Vector2(-rotor, -10), hull + new Vector2(rotor, -10), light.Darkened(.2f), 2);
            c.DrawLine(hull + new Vector2(0, -10), hull + new Vector2(0, -6), light.Darkened(.3f), 2);
            c.DrawCircle(hull, 3.5f, trim);
            return;
        }
        if (commander)
        {
            c.DrawLine(p + new Vector2(-14, -6), p + new Vector2(-14, -66), light.Darkened(.35f), 2);
            c.DrawPolygon([p + new Vector2(-14, -66), p + new Vector2(-30, -60), p + new Vector2(-14, -53)], [trim]);
            c.DrawPolygon([p + new Vector2(-13, -31), p + new Vector2(13, -31), p + new Vector2(16, -4), p + new Vector2(-15, -4)], [cloth.Darkened(.15f)]);
        }
        if (figure == UnitFigure.Rifle)
        {
            c.DrawPolygon([p + new Vector2(-9, -32), p + new Vector2(6, -34), p + new Vector2(15, -6), p + new Vector2(-14, -5)], [cloth]);
            c.DrawLine(p + new Vector2(5, -25), p + new Vector2(22, -46), light.Darkened(.15f), 4, true);
            c.DrawLine(p + new Vector2(-6, -28), p + new Vector2(-11, -9), light.Darkened(.3f), 2);
        }
        else if (figure == UnitFigure.Heavy)
        {
            c.DrawPolygon([p + new Vector2(-14, -31), p + new Vector2(14, -31), p + new Vector2(13, -9), p + new Vector2(-14, -9)], [cloth]);
            c.DrawPolygon([p + new Vector2(3, -31), p + new Vector2(21, -25), p + new Vector2(19, -7), p + new Vector2(3, -12)], [light.Darkened(.15f)]);
            c.DrawLine(p + new Vector2(8, -26), p + new Vector2(15, -23), cloth, 2);
        }
        else
        {
            c.DrawPolygon([p + new Vector2(-9, -30), p + new Vector2(7, -31), p + new Vector2(10, -10), p + new Vector2(-8, -10)], [cloth]);
            c.DrawLine(p + new Vector2(-3, -28), p + new Vector2(9, -22), light, 4);
            c.DrawLine(p + new Vector2(8, -21), p + new Vector2(18, -27), light.Darkened(.3f), 3);
        }
        c.DrawLine(p + new Vector2(-5, -11), new Vector2(-7, -3), cloth.Darkened(.3f), 5);
        c.DrawLine(p + new Vector2(5, -11), new Vector2(7, -3), cloth.Darkened(.3f), 5);
        c.DrawLine(p + new Vector2(-10, -29), p + new Vector2(-3, -31), trim, 2);
        c.DrawCircle(p + new Vector2(0, -37), 8, cloth.Darkened(.15f));
        if (hostile)
        {
            c.DrawRect(new Rect2(p + new Vector2(-8, -43), new Vector2(16, 7)), light);
            c.DrawLine(p + new Vector2(-6, -39.5f), p + new Vector2(6, -39.5f), trim, 2);
        }
        else
        {
            c.DrawPolygon([p + new Vector2(-8, -39), p + new Vector2(-1, -48), p + new Vector2(7, -39)], [light.Darkened(.2f)]);
            c.DrawLine(p + new Vector2(-3, -37), p + new Vector2(4, -37), new Color(Palette.Ink, alpha), 3);
        }
    }

    /// <summary>Health, block and what the piece can still do this turn. <paramref name="attack"/> is null for pieces that show no order pips.</summary>
    public static void Status(CanvasItem c, int hp, int maxHp, int block, Color bar, int moves, bool? attack, bool star)
    {
        c.DrawRect(new Rect2(-20, 11, 40, 5), new Color(Palette.Ink, .92f));
        float fill = 38f * Math.Clamp(hp / (float)Math.Max(1, maxHp), 0, 1);
        if (fill > 0) c.DrawRect(new Rect2(-19, 12, fill, 3), bar);
        for (int i = 1; i < 4; i++) c.DrawLine(new Vector2(-19 + i * 9.5f, 12), new Vector2(-19 + i * 9.5f, 15), Palette.Ink, 1);
        if (block > 0)
        {
            c.Text($"{hp}", -17, 28, 11, Palette.Paper, Palette.Mono);
            c.Text($"+{block}", 1, 28, 11, Palette.Category(CardKind.Block).Lightened(.3f), Palette.Mono);
        }
        else c.Centered($"{hp}", 0, 28, 11, Palette.Paper, Palette.Mono);
        for (int i = 0; i < Math.Min(moves, 4); i++) c.DrawCircle(new Vector2(-16 + i * 6, -58), 2, Palette.Paper);
        if (attack is { } ready)
        {
            Vector2[] pip = [new(16, -62), new(20, -58), new(16, -54), new(12, -58)];
            if (ready) c.DrawPolygon(pip, [Palette.Paper]);
            else c.Outline(pip, Palette.Muted.Darkened(.3f));
        }
        if (star) c.Tag("+", 13, -43, Palette.Paper);
    }

    public static void Wall(CanvasItem c, float seed)
    {
        var roof = Block(c, 46, 60, new Color("#39444a"), new Color("#161d21"), new Color("#4a5559"));
        for (int row = 0; row < 2; row++)
        for (int column = 0; column < 3; column++)
        {
            float along = .16f + column * .27f;
            Vector2 a = roof[3].Lerp(roof[2], along) + new Vector2(0, 13 + row * 20), b = roof[3].Lerp(roof[2], along + .15f) + new Vector2(0, 13 + row * 20);
            bool lit = ((int)(seed * 97) + row * 3 + column * 5) % 4 == 0;
            c.DrawPolygon([a, b, b + new Vector2(0, 8), a + new Vector2(0, 8)], [lit ? new Color(Palette.Paper, .45f) : new Color("#1b2327")]);
        }
        Vector2 vent = roof[2].Lerp(roof[1], .28f) + new Vector2(0, 16), ventEnd = roof[2].Lerp(roof[1], .72f) + new Vector2(0, 16);
        for (int i = 0; i < 3; i++) c.DrawLine(vent + new Vector2(0, i * 5), ventEnd + new Vector2(0, i * 5), new Color("#0b1013"), 2);
        if (seed > .5f)
        {
            c.DrawLine(new Vector2(12, -64), new Vector2(12, -92), Palette.Muted.Darkened(.3f), 2);
            c.DrawCircle(new Vector2(12, -92), 2, Palette.Warning);
        }
        else c.DrawPolygon([new(-18, -66), new(-4, -72), new(8, -66), new(-6, -60)], [new Color("#2b3438")]);
    }

    public static void Cover(CanvasItem c, int hp)
    {
        const float w = 36;
        Vector2 a = new(-w, 2), b = new(w * .55f, -w * .7f), up = new(0, -w * .56f), cap = new(w * .34f, w * .17f);
        Color face = new("#77705f");
        c.Ellipse(new Vector2(4, 6), new Vector2(40, 12), new Color(0, 0, 0, .35f));
        c.DrawPolygon([a, b, b + up, a + up], [face.Darkened(.25f)]);
        c.DrawPolygon([b, b + cap, b + cap + up, b + up], [face.Darkened(.45f)]);
        c.DrawPolygon([a + up, b + up, b + up + cap, a + up + cap], [face.Lightened(.3f)]);
        c.DrawPolygon([a + cap, b + cap, b + cap + up, a + cap + up], [face.Darkened(.2f), face.Darkened(.2f), face, face]);
        for (int i = 1; i < 6; i++)
        {
            Vector2 foot = a.Lerp(b, i / 6f) + cap;
            c.DrawLine(foot + up * .15f, foot + (b - a) / 12 + up * .55f, new Color(Palette.Ink, .7f), 3);
        }
        if (hp <= 3)
        {
            Vector2 crack = a.Lerp(b, .45f) + cap + up;
            c.DrawPolyline([crack, crack + new Vector2(4, 7), crack + new Vector2(-2, 12), crack + new Vector2(5, 20)], Palette.Ink, 2);
        }
        c.Outline([a + up, b + up, b + up + cap, a + up + cap], new Color(Palette.Paper, .22f));
    }

    public static void FuelCell(CanvasItem c, float time)
    {
        float pulse = .5f + .5f * Mathf.Sin(time * 5);
        c.Ellipse(new Vector2(0, 2), new Vector2(42, 20), new Color(Palette.Warning, .06f + .08f * pulse));
        Spinner(c, new Vector2(0, 2), new Vector2(42, 20), time * .7f, 8, .45f, new Color(Palette.Warning, .35f + .4f * pulse), 1.5f);
        Color body = new("#6a4337"), shade = new("#3d2620");
        c.Ellipse(new Vector2(0, 3), new Vector2(20, 8), new Color(0, 0, 0, .5f));
        c.Ellipse(Vector2.Zero, new Vector2(17, 7), shade);
        c.DrawRect(new Rect2(-17, -34, 34, 34), body);
        c.DrawRect(new Rect2(3, -34, 14, 34), shade);
        c.DrawRect(new Rect2(-17, -23, 34, 8), new Color("#b3aa86"));
        for (int i = 0; i < 4; i++)
            c.DrawPolygon([new(-16 + i * 8, -15), new(-12 + i * 8, -15), new(-8 + i * 8, -23), new(-12 + i * 8, -23)], [Palette.Ink]);
        c.Ellipse(new Vector2(0, -34), new Vector2(17, 7), body.Lightened(.22f));
        Arc(c, new Vector2(0, -34), new Vector2(17, 7), 0, Mathf.Tau, new Color(Palette.Paper, .3f));
        c.DrawCircle(new Vector2(0, -36), 8, new Color(Palette.Amber, .14f * pulse));
        c.DrawCircle(new Vector2(0, -36), 3, Palette.Warning.Lerp(Palette.Amber, pulse));
    }

    public static void Cache(CanvasItem c, float time, Color accent)
    {
        Color glow = accent.Lightened(.4f);
        Spinner(c, new Vector2(0, 2), new Vector2(32, 15), -time * .8f, 6, .6f, new Color(glow, .55f), 1.5f);
        c.Ellipse(new Vector2(2, 4), new Vector2(22, 9), new Color(0, 0, 0, .45f));
        var lid = Block(c, 20, 20, new Color("#5b6153"), new Color("#2a2e28"), new Color("#737a6b"));
        c.DrawLine(lid[3].Lerp(lid[0], .5f), lid[2].Lerp(lid[1], .5f), accent, 3);
        c.DrawLine(lid[3].Lerp(lid[2], .5f), lid[3].Lerp(lid[2], .5f) + new Vector2(0, 20), accent.Darkened(.2f), 3);
        c.DrawCircle(new Vector2(0, -20), 2.5f, new Color(glow, Mathf.Sin(time * 3) > .2f ? 1 : .25f));
        float hover = -44 + Mathf.Sin(time * 2.4f) * 2.5f;
        c.DrawPolyline([new(-7, hover), new(0, hover + 7), new(7, hover)], glow, 2, true);
    }

    public static void Uplink(CanvasItem c, float time, bool held, Color accent)
    {
        Color metal = new("#7c8686"), frame = new("#39434a");
        Color signal = held ? accent.Lightened(.5f) : Palette.Muted.Darkened(.25f);
        Arc(c, new Vector2(0, 2), new Vector2(36, 17), 0, Mathf.Tau, new Color(signal, held ? .8f : .35f), 1.5f);
        c.Ellipse(new Vector2(2, 5), new Vector2(18, 7), new Color(0, 0, 0, .4f));
        foreach (var foot in new Vector2[] { new(-14, 4), new(14, 4), new(0, 10) }) c.DrawLine(new Vector2(0, -16), foot, frame, 3);
        c.DrawLine(new Vector2(0, 2), new Vector2(0, -66), metal, 3);
        c.DrawLine(new Vector2(-10, -42), new Vector2(10, -42), frame, 2);
        c.Ellipse(new Vector2(7, -55), new Vector2(11, 6.5f), frame);
        Arc(c, new Vector2(7, -55), new Vector2(11, 6.5f), 0, Mathf.Tau, metal, 1.5f);
        c.DrawLine(new Vector2(7, -55), new Vector2(17, -64), metal, 2);
        c.DrawCircle(new Vector2(0, -68), 3, signal);
        if (!held) return;
        c.DrawCircle(new Vector2(0, -68), 8, new Color(signal, .15f + .1f * Mathf.Sin(time * 6)));
        for (int i = 0; i < 3; i++)
        {
            float phase = (time * .9f + i / 3f) % 1;
            Arc(c, new Vector2(0, -68), Vector2.One * (8 + phase * 30), -2.4f, -.75f, new Color(signal, (1 - phase) * .8f), 2);
        }
    }

    public static void Relay(CanvasItem c, float time, bool fire)
    {
        Color glow = Palette.Category(CardKind.Board).Lightened(.3f);
        float pulse = .5f + .5f * Mathf.Sin(time * 3);
        c.Ellipse(new Vector2(0, 2), new Vector2(36, 17), new Color(glow, .06f + .07f * pulse));
        Spinner(c, new Vector2(0, 2), new Vector2(36, 17), time * .9f, 4, .9f, new Color(glow, .8f), 2);
        c.DrawPolygon([new(-3, -40), new(3, -40), new(1, -86), new(-1, -86)], [new Color(glow, .5f), new Color(glow, .5f), new Color(glow, 0), new Color(glow, 0)]);
        c.DrawPolygon([new(-10, 2), new(10, 2), new(6, -30), new(-6, -30)], [new Color("#2a2f37"), new Color("#15191d"), new Color("#22272e"), new Color("#3b4250")]);
        c.DrawPolygon([new(0, -48), new(9, -38), new(0, -28), new(-9, -38)], [glow.Darkened(.1f + .2f * (1 - pulse))]);
        Emblems.Draw(c, fire ? Emblem.Battle : Emblem.Shield, new Rect2(-9, -22, 18, 18), glow);
    }
}
