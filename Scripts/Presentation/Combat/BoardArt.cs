using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

public enum UnitFigure { Light, Rifle, Heavy, Drone }

/// <summary>
/// The battlefield's sprites, drawn as vectors around the origin. <see cref="BoardView"/> sets a transform for the
/// tile and scale first, so nothing here knows about the grid. Props are drawn for a tile 64 units half-wide.
/// Buildings and cover come in one style per zone theme; enemies in one design per <see cref="EnemyLook"/>.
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

    /// <summary>The body an enemy design is built on. A Standard look falls back to the unit's role.</summary>
    public static UnitFigure FigureOf(EnemyDef enemy) => enemy.Look switch
    {
        EnemyLook.Drone => UnitFigure.Drone,
        EnemyLook.Marksman or EnemyLook.Tech => UnitFigure.Rifle,
        EnemyLook.Brute or EnemyLook.Shield or EnemyLook.Officer or EnemyLook.Loader or EnemyLook.Boss => UnitFigure.Heavy,
        EnemyLook.Standard => enemy.Id == "drone" ? UnitFigure.Drone : enemy.Role switch
        {
            EnemyRole.Sniper or EnemyRole.Spotter => UnitFigure.Rifle,
            EnemyRole.Shield or EnemyRole.Commander or EnemyRole.Pusher => UnitFigure.Heavy,
            _ => UnitFigure.Light
        },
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

    /// <summary>A block standing on the tile: a lit face, a shadowed face and a roof. Returns the roof corners (top, right, front, left).</summary>
    private static Vector2[] Block(CanvasItem c, float half, float height, Color lit, Color dark, Color roofColour, Vector2 at = default)
    {
        float rise = half * 31f / 63f;
        Vector2 top = at + new Vector2(0, -height);
        Vector2[] roof = [top + new Vector2(0, -rise), top + new Vector2(half, 0), top + new Vector2(0, rise), top + new Vector2(-half, 0)];
        c.DrawPolygon([roof[3], roof[2], at + new Vector2(0, rise), at + new Vector2(-half, 0)], [lit, lit, lit.Darkened(.4f), lit.Darkened(.4f)]);
        c.DrawPolygon([roof[2], roof[1], at + new Vector2(half, 0), at + new Vector2(0, rise)], [dark, dark, dark.Darkened(.35f), dark.Darkened(.35f)]);
        c.DrawPolygon(roof, [roofColour]);
        c.Outline(roof, new Color(Palette.Paper, .2f));
        return roof;
    }

    /// <summary>A panel on one of a block's two visible faces, between two points along its top edge and two drops below it.</summary>
    private static Vector2[] Face(Vector2[] roof, bool litSide, float from, float to, float top, float bottom)
    {
        Vector2 a = litSide ? roof[3] : roof[2], b = litSide ? roof[2] : roof[1];
        return [a.Lerp(b, from) + new Vector2(0, top), a.Lerp(b, to) + new Vector2(0, top), a.Lerp(b, to) + new Vector2(0, bottom), a.Lerp(b, from) + new Vector2(0, bottom)];
    }

    // ---- Pieces ---------------------------------------------------------------------------------------------

    /// <summary>
    /// A piece on its base. Friendly pieces are pale and carry their faction's colour; hostiles are dark with their
    /// zone's accent, built on the same bodies and then given the gear of their <paramref name="look"/>.
    /// </summary>
    public static void Unit(CanvasItem c, UnitFigure figure, bool hostile, bool commander, Color accent, float time,
        float flash = 0, float alpha = 1, bool selected = false, EnemyLook look = EnemyLook.Standard)
    {
        Color T(Color colour) => new(colour.Lerp(Colors.White, flash * .85f), colour.A * alpha);
        c.Ellipse(new Vector2(0, 2), new Vector2(22, 10), new Color(0, 0, 0, .5f * alpha));
        c.Ellipse(new Vector2(0, -1), new Vector2(18, 7.5f), T(hostile ? new Color("#3a3536") : accent.Darkened(.35f)));
        Arc(c, new Vector2(0, -1), new Vector2(18, 7.5f), 0, Mathf.Tau, T(hostile ? Palette.Warning.Darkened(.2f) : accent.Lightened(.25f)), 1.5f);
        if (commander) Arc(c, new Vector2(0, -1), new Vector2(25, 10.5f), 0, Mathf.Tau, T(accent.Lightened(.45f)), 1.5f);
        if (selected) Spinner(c, new Vector2(0, -1), new Vector2(30, 13), time * 1.6f, 6, .62f, new Color(Palette.Paper, alpha), 2);

        Vector2 p = new(0, figure == UnitFigure.Drone ? Mathf.Sin(time * 2.6f) * 3 : Mathf.Sin(time * 1.9f) * .9f);
        Color cloth = T(hostile ? new Color("#2b3035").Lerp(accent, .14f) : new Color("#7f8988").Lerp(accent, .35f));
        Color light = T(hostile ? new Color("#6c7677") : Palette.Paper);
        Color trim = T(hostile ? accent : accent.Lightened(.4f));
        if (hostile && Machine(c, look, p, cloth, light, trim, time)) return;
        if (look == EnemyLook.Boss)
        {
            c.DrawPolygon([p + new Vector2(-14, -32), p + new Vector2(-25, -3), p + new Vector2(-12, -6)], [cloth.Darkened(.35f)]);
            c.DrawPolygon([p + new Vector2(14, -32), p + new Vector2(25, -3), p + new Vector2(12, -6)], [cloth.Darkened(.35f)]);
            Arc(c, new Vector2(0, -1), new Vector2(27, 11.5f), 0, Mathf.Tau, new Color(trim, trim.A * (.5f + .3f * Mathf.Sin(time * 3))), 2);
        }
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
            Gear(c, look, p, cloth, light, trim, time);
        }
        else
        {
            c.DrawPolygon([p + new Vector2(-8, -39), p + new Vector2(-1, -48), p + new Vector2(7, -39)], [light.Darkened(.2f)]);
            c.DrawLine(p + new Vector2(-3, -37), p + new Vector2(4, -37), new Color(Palette.Ink, alpha), 3);
        }
    }

    /// <summary>Designs that are not a person at all. Returns false for looks that use a humanoid body.</summary>
    private static bool Machine(CanvasItem c, EnemyLook look, Vector2 p, Color cloth, Color light, Color trim, float time)
    {
        switch (look)
        {
            case EnemyLook.Turret:
                foreach (var foot in new Vector2[] { new(-12, 2), new(12, 2), new(0, 6) }) c.DrawLine(new Vector2(0, -16), foot, cloth.Darkened(.2f), 3);
                c.DrawPolygon([new(-9, -30), new(9, -30), new(11, -14), new(-11, -14)], [cloth]);
                c.DrawRect(new Rect2(6, -28, 8, 10), cloth.Darkened(.3f));
                c.DrawLine(new Vector2(-4, -23), new Vector2(-27, -11), light.Darkened(.15f), 4, true);
                c.DrawCircle(new Vector2(2, -23), 2.5f, new Color(trim, trim.A * (.6f + .4f * Mathf.Sin(time * 5))));
                return true;
            case EnemyLook.Rig:
                c.DrawPolygon([new(-13, -2), new(13, -2), new(13, -40), new(-13, -40)], [cloth.Darkened(.25f), cloth.Darkened(.25f), cloth, cloth]);
                c.DrawPolygon([new(13, -2), new(19, -6), new(19, -44), new(13, -40)], [cloth.Darkened(.45f)]);
                c.DrawPolygon([new(-13, -40), new(13, -40), new(19, -44), new(-7, -44)], [light.Darkened(.45f)]);
                for (int i = 0; i < 3; i++)
                {
                    c.DrawLine(new Vector2(-10, -12 - i * 9), new Vector2(10, -12 - i * 9), cloth.Darkened(.5f), 1.5f);
                    c.DrawCircle(new Vector2(-7 + i * 7, -34), 1.8f, new Color(trim, trim.A * (Mathf.Sin(time * 4 + i * 2) > 0 ? 1 : .25f)));
                }
                c.DrawLine(new Vector2(7, -44), new Vector2(7, -64), light.Darkened(.3f), 2);
                c.DrawCircle(new Vector2(7, -64), 2.5f, trim);
                return true;
            case EnemyLook.Walker:
                c.DrawPolyline([p + new Vector2(-9, -24), new(-14, -11), new(-10, 1)], cloth.Darkened(.2f), 5);
                c.DrawPolyline([p + new Vector2(9, -24), new(14, -11), new(10, 1)], cloth.Darkened(.2f), 5);
                c.DrawPolygon([p + new Vector2(-17, -54), p + new Vector2(17, -54), p + new Vector2(20, -24), p + new Vector2(-20, -24)], [cloth]);
                c.DrawPolygon([p + new Vector2(-10, -50), p + new Vector2(10, -50), p + new Vector2(12, -30), p + new Vector2(-12, -30)], [light.Darkened(.5f)]);
                c.DrawLine(p + new Vector2(14, -48), p + new Vector2(31, -41), light.Darkened(.2f), 6, true);
                c.DrawLine(p + new Vector2(-8, -43), p + new Vector2(8, -43), trim, 3);
                return true;
            case EnemyLook.Lurker:
                c.DrawPolygon([p + new Vector2(-15, -15), p + new Vector2(-4, -24), p + new Vector2(10, -22), p + new Vector2(17, -10), p + new Vector2(8, -3), p + new Vector2(-12, -3)], [cloth]);
                c.DrawLine(p + new Vector2(12, -12), new Vector2(25, -3), light.Darkened(.2f), 2);
                c.DrawLine(p + new Vector2(14, -9), new Vector2(26, 3), light.Darkened(.2f), 2);
                c.DrawLine(p + new Vector2(-13, -10), new Vector2(-22, 1), cloth.Darkened(.3f), 4);
                c.DrawCircle(p + new Vector2(-8, -24), 7, cloth.Darkened(.2f));
                c.DrawCircle(p + new Vector2(-11, -25), 2, trim);
                c.DrawCircle(p + new Vector2(-5, -25), 2, trim);
                return true;
            default: return false;
        }
    }

    /// <summary>What sets a humanoid enemy design apart: what it carries and wears.</summary>
    private static void Gear(CanvasItem c, EnemyLook look, Vector2 p, Color cloth, Color light, Color trim, float time)
    {
        switch (look)
        {
            case EnemyLook.Thug:
                c.DrawLine(p + new Vector2(-8, -33), p + new Vector2(8, -33), trim, 3);
                c.DrawLine(p + new Vector2(11, -19), p + new Vector2(21, -45), light.Darkened(.1f), 3, true);
                break;
            case EnemyLook.Scout:
                c.DrawPolygon([p + new Vector2(-10, -35), p + new Vector2(0, -51), p + new Vector2(10, -35)], [cloth.Darkened(.25f)]);
                c.DrawCircle(p + new Vector2(-3, -39), 2.2f, trim);
                c.DrawCircle(p + new Vector2(3, -39), 2.2f, trim);
                break;
            case EnemyLook.Marksman:
                c.DrawLine(p + new Vector2(22, -46), p + new Vector2(31, -57), light.Darkened(.15f), 3, true);
                c.DrawCircle(p + new Vector2(14, -37), 2.2f, trim);
                break;
            case EnemyLook.Brute:
                c.DrawPolygon([p + new Vector2(-20, -33), p + new Vector2(-9, -37), p + new Vector2(-9, -26), p + new Vector2(-19, -24)], [light.Darkened(.35f)]);
                c.DrawPolygon([p + new Vector2(20, -33), p + new Vector2(9, -37), p + new Vector2(9, -26), p + new Vector2(19, -24)], [light.Darkened(.35f)]);
                break;
            case EnemyLook.Bomber:
                c.DrawRect(new Rect2(p + new Vector2(14, -31), new Vector2(4, 9)), light.Darkened(.2f));
                c.DrawCircle(p + new Vector2(16, -35), 6 + Mathf.Sin(time * 9), new Color(trim, trim.A * .25f));
                c.DrawCircle(p + new Vector2(16, -35), 3, trim);
                break;
            case EnemyLook.Scavenger:
                c.DrawPolygon([p + new Vector2(-18, -35), p + new Vector2(-7, -35), p + new Vector2(-7, -12), p + new Vector2(-18, -12)], [cloth.Darkened(.25f)]);
                c.DrawLine(p + new Vector2(-19, -37), p + new Vector2(-6, -37), light.Darkened(.3f), 4);
                c.DrawPolyline([p + new Vector2(-16, -12), p + new Vector2(-20, -4), p + new Vector2(-15, 0)], trim, 1.5f);
                break;
            case EnemyLook.Shield:
                c.DrawPolygon([p + new Vector2(1, -41), p + new Vector2(22, -35), p + new Vector2(22, -4), p + new Vector2(1, -8)], [new Color(light.Darkened(.3f), light.A * .92f)]);
                c.DrawLine(p + new Vector2(7, -33), p + new Vector2(17, -30), cloth, 3);
                c.DrawLine(p + new Vector2(1, -41), p + new Vector2(1, -8), trim, 2);
                break;
            case EnemyLook.Officer:
                c.DrawPolygon([p + new Vector2(-13, -10), p + new Vector2(13, -10), p + new Vector2(15, -2), p + new Vector2(-15, -2)], [cloth.Darkened(.2f)]);
                c.DrawRect(new Rect2(p + new Vector2(-9, -48), new Vector2(18, 5)), cloth.Lightened(.15f));
                c.DrawLine(p + new Vector2(-9, -43), p + new Vector2(11, -42), trim, 2);
                c.DrawLine(p + new Vector2(-15, -31), p + new Vector2(-8, -32), trim, 3);
                c.DrawLine(p + new Vector2(8, -32), p + new Vector2(15, -31), trim, 3);
                break;
            case EnemyLook.Loader:
                c.DrawLine(p + new Vector2(-14, -30), p + new Vector2(-25, -12), light.Darkened(.4f), 6);
                c.DrawLine(p + new Vector2(14, -30), p + new Vector2(26, -14), light.Darkened(.4f), 6);
                c.DrawPolyline([p + new Vector2(-29, -14), p + new Vector2(-25, -8), p + new Vector2(-21, -14)], light, 2);
                c.DrawPolyline([p + new Vector2(22, -16), p + new Vector2(26, -10), p + new Vector2(30, -16)], light, 2);
                for (int i = 0; i < 3; i++) c.DrawLine(p + new Vector2(-9 + i * 6, -14), p + new Vector2(-5 + i * 6, -22), trim, 2);
                break;
            case EnemyLook.Runner:
                c.DrawLine(p + new Vector2(12, -18), p + new Vector2(29, -37), light, 2, true);
                c.DrawPolyline([p + new Vector2(-4, -33), p + new Vector2(-15, -30 + Mathf.Sin(time * 6) * 2), p + new Vector2(-25, -34)], trim, 3);
                break;
            case EnemyLook.Jammer:
                c.DrawRect(new Rect2(p + new Vector2(-17, -34), new Vector2(8, 20)), cloth.Darkened(.3f));
                c.DrawLine(p + new Vector2(-15, -34), p + new Vector2(-17, -58), light.Darkened(.2f), 1.5f);
                c.DrawLine(p + new Vector2(-11, -34), p + new Vector2(-10, -53), light.Darkened(.2f), 1.5f);
                for (int i = 0; i < 2; i++)
                {
                    float phase = (time * .8f + i * .5f) % 1;
                    Arc(c, p + new Vector2(-17, -58), Vector2.One * (4 + phase * 12), -2.6f, -.5f, new Color(trim, trim.A * (1 - phase)), 1.5f);
                }
                break;
            case EnemyLook.Tech:
                c.DrawLine(p + new Vector2(-6, -40), p + new Vector2(6, -40), trim, 3);
                c.DrawCircle(p + new Vector2(23, -47), Mathf.Sin(time * 14) > 0 ? 3 : 1.5f, trim);
                break;
            case EnemyLook.Boss:
                c.DrawPolyline([p + new Vector2(-8, -46), p + new Vector2(-5, -54), p + new Vector2(-2, -47), p + new Vector2(0, -56),
                    p + new Vector2(2, -47), p + new Vector2(5, -54), p + new Vector2(8, -46)], trim, 2);
                break;
        }
    }

    /// <summary>Health, block and what the piece will do. <paramref name="extra"/> is how many attacks cards have armed beyond its default action.</summary>
    public static void Status(CanvasItem c, int hp, int maxHp, int block, Color bar, int moves, int extra, bool star)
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
        for (int i = 0; i < Math.Min(extra, 3); i++)
            c.DrawPolygon([new(16 - i * 9, -62), new(20 - i * 9, -58), new(16 - i * 9, -54), new(12 - i * 9, -58)], [Palette.Category(CardKind.Action).Lightened(.25f)]);
        if (star) c.Tag("+", 13, -43, Palette.Paper);
    }

    // ---- Buildings and cover, one style per zone ------------------------------------------------------------

    public static void Structure(CanvasItem c, StructureStyle style, float seed, Color accent, float time)
    {
        c.Ellipse(new Vector2(8, 8), new Vector2(58, 22), new Color(0, 0, 0, .32f));
        bool On(int i) => ((int)(seed * 97) + i * 7) % 3 == 0;
        Color window = new(accent, .75f), unlit = new("#161c20");
        Vector2[] roof;
        switch (style)
        {
            case StructureStyle.Shack:
                roof = Block(c, 44, 30, new Color("#5d4c3c"), new Color("#2b221c"), new Color("#6e5d4a"));
                for (int i = 1; i < 6; i++) c.DrawLine(roof[3].Lerp(roof[0], i / 6f), roof[2].Lerp(roof[1], i / 6f), new Color(Palette.Ink, .35f), 1);
                c.DrawPolygon(Face(roof, true, .12f, .62f, 3, 22), [new Color(accent.Darkened(.45f), .9f)]);
                c.DrawPolygon(Face(roof, false, .35f, .62f, 10, 30), [new Color("#120e0b")]);
                c.DrawLine(roof[2], roof[2] + new Vector2(0, 9), Palette.Muted.Darkened(.4f), 1);
                c.DrawCircle(roof[2] + new Vector2(0, 11), 7, new Color(accent, .16f));
                c.DrawCircle(roof[2] + new Vector2(0, 11), 2.5f, accent);
                break;
            case StructureStyle.Pipes:
                roof = Block(c, 42, 24, new Color("#3f4d46"), new Color("#1a221f"), new Color("#4d5c53"));
                c.DrawRect(new Rect2(-9, -78, 18, 56), new Color("#34413b"));
                c.DrawRect(new Rect2(2, -78, 7, 56), new Color("#202824"));
                for (int i = 0; i < 3; i++) c.DrawLine(new Vector2(-10, -30 - i * 18), new Vector2(10, -30 - i * 18), new Color("#566860"), 3);
                Arc(c, new Vector2(-22, -8), new Vector2(8, 8), 0, Mathf.Tau, accent.Darkened(.2f), 2);
                c.DrawLine(new Vector2(-30, -8), new Vector2(-14, -8), accent.Darkened(.2f), 2);
                c.DrawCircle(new Vector2(20, -2 + time * 14 % 12), 1.5f, new Color(accent, .7f));
                break;
            case StructureStyle.Tenement:
                roof = Block(c, 46, 82, new Color("#3d404a"), new Color("#181a20"), new Color("#4b4f5a"));
                for (int row = 0; row < 4; row++)
                for (int column = 0; column < 3; column++)
                {
                    c.DrawPolygon(Face(roof, true, .1f + column * .3f, .28f + column * .3f, 8 + row * 18, 18 + row * 18), [On(row * 3 + column) ? window : unlit]);
                    if (column < 2) c.DrawPolygon(Face(roof, false, .16f + column * .4f, .4f + column * .4f, 8 + row * 18, 18 + row * 18), [On(row + column + 5) ? new Color(accent, .4f) : new Color("#0d0f13")]);
                }
                c.DrawRect(new Rect2(-14, -100, 16, 14), new Color("#2c3038"));
                c.DrawLine(new Vector2(14, -86), new Vector2(14, -108), Palette.Muted.Darkened(.4f), 2);
                break;
            case StructureStyle.Containers:
                roof = Block(c, 46, 30, new Color("#3f5a55"), new Color("#1a2826"), new Color("#4c6a64"));
                for (int i = 1; i < 7; i++) c.DrawLine(roof[3].Lerp(roof[2], i / 7f), roof[3].Lerp(roof[2], i / 7f) + new Vector2(0, 30), new Color(Palette.Ink, .3f), 1);
                var upper = Block(c, 36, 28, new Color("#6a4a3a"), new Color("#2d1f18"), new Color("#7a5847"), new Vector2(-4, -30));
                for (int i = 1; i < 6; i++) c.DrawLine(upper[3].Lerp(upper[2], i / 6f), upper[3].Lerp(upper[2], i / 6f) + new Vector2(0, 28), new Color(Palette.Ink, .3f), 1);
                c.DrawPolygon(Face(upper, false, .1f, .9f, 10, 15), [accent.Darkened(.25f)]);
                break;
            case StructureStyle.Carriage:
                roof = Block(c, 48, 36, new Color("#47525c"), new Color("#1c2228"), new Color("#56626d"));
                c.DrawPolygon(Face(roof, true, .06f, .94f, 6, 16), [new Color(accent.Lerp(Palette.Paper, .5f), .35f)]);
                for (int i = 1; i < 5; i++) c.DrawLine(roof[3].Lerp(roof[2], i / 5f) + new Vector2(0, 6), roof[3].Lerp(roof[2], i / 5f) + new Vector2(0, 16), new Color("#1c2228"), 2);
                c.DrawPolygon(Face(roof, true, 0, 1, 24, 27), [accent.Darkened(.3f)]);
                c.DrawPolygon(Face(roof, false, .3f, .7f, 6, 34), [new Color("#0f1418")]);
                c.DrawPolyline([new(-14, -36), new(-4, -50), new(10, -46)], Palette.Muted.Darkened(.3f), 2);
                break;
            case StructureStyle.Mast:
                Block(c, 28, 20, new Color("#3b4853"), new Color("#18212a"), new Color("#485866"));
                for (int i = 0; i < 5; i++)
                {
                    float y = -20 - i * 18, w = 11 - i * 1.6f;
                    c.DrawPolyline([new(-w, y), new(w - 1.6f, y - 18), new(-w + 1.6f, y - 18), new(w, y)], Palette.Muted.Darkened(.35f), 1.5f);
                }
                c.DrawLine(new Vector2(0, -110), new Vector2(0, -124), Palette.Muted.Darkened(.2f), 2);
                c.Ellipse(new Vector2(12, -84), new Vector2(10, 6), new Color("#34424e"));
                c.DrawCircle(new Vector2(0, -124), 3, new Color(accent, Mathf.Sin(time * 2.4f + seed * 6) > 0 ? 1 : .2f));
                break;
            case StructureStyle.Booth:
                roof = Block(c, 34, 46, new Color("#4c4e52"), new Color("#1f2023"), new Color("#5b5d62"));
                c.DrawPolygon(Face(roof, true, .14f, .86f, 8, 22), [new Color(accent, .55f)]);
                c.DrawPolygon(Face(roof, false, .2f, .8f, 8, 22), [new Color(accent, .25f)]);
                for (int i = 0; i < 6; i++)
                    c.DrawLine(new Vector2(-34 - i * 5, 2 + i * 2.5f), new Vector2(-39 - i * 5, 4.5f + i * 2.5f), i % 2 == 0 ? Palette.Warning : Palette.Paper, 4);
                c.DrawCircle(new Vector2(0, -64), 3, accent);
                c.DrawCircle(new Vector2(0, -64), 9, new Color(accent, .14f));
                break;
            case StructureStyle.Pillar:
                roof = Block(c, 30, 92, new Color(accent.Darkened(.55f), .92f), new Color(accent.Darkened(.8f), .95f), new Color(accent.Darkened(.35f), .95f));
                c.DrawPolygon(Face(roof, true, .42f, .58f, 2, 90), [new Color(accent, .8f)]);
                c.DrawPolygon(Face(roof, true, .08f, .2f, 6, 84), [new Color(1, 1, 1, .08f)]);
                for (int i = 1; i < 5; i++) c.DrawLine(roof[2] + new Vector2(0, i * 18), roof[1] + new Vector2(0, i * 18), new Color(accent, .25f), 1);
                break;
            case StructureStyle.Bunker:
                roof = Block(c, 50, 26, new Color("#494e3e"), new Color("#1f2219"), new Color("#585e4a"));
                c.DrawPolygon(Face(roof, true, .2f, .8f, 7, 13), [new Color("#0c0e09")]);
                c.DrawPolygon(Face(roof, false, .25f, .7f, 7, 13), [new Color("#080906")]);
                for (int i = 0; i < 5; i++) c.Ellipse(roof[3].Lerp(roof[2], .12f + i * .19f) + new Vector2(0, -3), new Vector2(9, 5), new Color("#77704f").Darkened(i % 2 * .15f));
                c.DrawLine(roof[3].Lerp(roof[2], .5f) + new Vector2(0, 10), roof[3].Lerp(roof[2], .5f) + new Vector2(-16, 16), Palette.Muted.Darkened(.3f), 3);
                break;
            case StructureStyle.Press:
                roof = Block(c, 44, 50, new Color("#4c3c33"), new Color("#201813"), new Color("#5c4a40"));
                float stroke = 6 + 5 * Mathf.Sin(time * 2.2f + seed * 6);
                c.DrawRect(new Rect2(-10, -78 + stroke, 20, 26), new Color("#6a5a50"));
                c.DrawRect(new Rect2(-14, -56, 28, 6), new Color("#2a201a"));
                c.DrawPolygon(Face(roof, true, .2f, .8f, 30, 38), [new Color(accent, .55f + .3f * Mathf.Sin(time * 3 + seed * 4))]);
                c.DrawPolygon(Face(roof, false, .2f, .5f, 14, 44), [new Color("#0d0907")]);
                c.DrawRect(new Rect2(22, -84, 9, 30), new Color("#2f241e"));
                c.DrawCircle(new Vector2(26, -86), 4, new Color(accent, .35f));
                break;
            default:
                c.DrawPolygon([new(-26, 0), new(0, 13), new(-9, -96), new(-14, -90)], [new Color("#2a2530"), new Color("#1d1a22"), new Color("#3a3342"), new Color("#3a3342")]);
                c.DrawPolygon([new(0, 13), new(26, 0), new(12, -90), new(-9, -96)], [new Color("#0f0d12"), new Color("#0a090c"), new Color("#1b1820"), new Color("#1b1820")]);
                c.DrawLine(new Vector2(0, 13), new Vector2(-9, -96), new Color(accent, .7f + .3f * Mathf.Sin(time * 2)), 2);
                c.DrawLine(new Vector2(-18, -4), new Vector2(-12, -70), new Color(accent, .35f), 1);
                Spinner(c, new Vector2(-2, -104), new Vector2(18, 7), time * .8f, 3, 1.3f, new Color(accent, .8f), 2);
                break;
        }
    }

    public static void Cover(CanvasItem c, CoverStyle style, int hp)
    {
        c.Ellipse(new Vector2(4, 6), new Vector2(40, 12), new Color(0, 0, 0, .35f));
        const float w = 36;
        Vector2 a = new(-w, 2), b = new(w * .55f, -w * .7f), up = new(0, -w * .56f), cap = new(w * .34f, w * .17f);
        if (style == CoverStyle.Sandbags)
        {
            for (int row = 0; row < 3; row++)
            for (int i = 0; i < 5 - row; i++)
                c.Ellipse(a.Lerp(b, (i + .5f + row * .5f) / 5f) + cap * .5f + new Vector2(0, -row * 8), new Vector2(11, 6), new Color("#8a8062").Darkened(.12f * ((i + row) % 2) + row * .04f));
            return;
        }
        if (style == CoverStyle.Crates)
        {
            var big = Block(c, 20, 22, new Color("#6a5a44"), new Color("#2e261c"), new Color("#7d6c52"), new Vector2(-12, 4));
            c.DrawLine(big[3].Lerp(big[2], .5f), big[3].Lerp(big[2], .5f) + new Vector2(0, 22), new Color(Palette.Ink, .5f), 2);
            var small = Block(c, 15, 15, new Color("#5c5f4c"), new Color("#272920"), new Color("#6d705b"), new Vector2(18, -8));
            c.DrawLine(small[0], small[2], new Color(Palette.Ink, .4f), 1);
            return;
        }
        bool scrap = style == CoverStyle.Scrap;
        Color face = scrap ? new Color("#6f5440") : new Color("#77705f");
        c.DrawPolygon([a, b, b + up, a + up], [face.Darkened(.25f)]);
        c.DrawPolygon([b, b + cap, b + cap + up, b + up], [face.Darkened(.45f)]);
        c.DrawPolygon([a + up, b + up, b + up + cap, a + up + cap], [face.Lightened(.3f)]);
        c.DrawPolygon([a + cap, b + cap, b + cap + up, a + cap + up], [face.Darkened(.2f), face.Darkened(.2f), face, face]);
        for (int i = 1; i < (scrap ? 10 : 6); i++)
        {
            Vector2 foot = a.Lerp(b, i / (scrap ? 10f : 6f)) + cap;
            if (scrap) c.DrawLine(foot, foot + up, new Color(Palette.Ink, .35f), 1);
            else c.DrawLine(foot + up * .15f, foot + (b - a) / 12 + up * .55f, new Color(Palette.Ink, .7f), 3);
        }
        if (hp <= 3)
        {
            Vector2 crack = a.Lerp(b, .45f) + cap + up;
            c.DrawPolyline([crack, crack + new Vector2(4, 7), crack + new Vector2(-2, 12), crack + new Vector2(5, 20)], Palette.Ink, 2);
        }
        c.Outline([a + up, b + up, b + up + cap, a + up + cap], new Color(Palette.Paper, .22f));
    }

    /// <summary>A street lamp and the pool of light under it.</summary>
    public static void Lamp(CanvasItem c, Color accent, float time, float seed)
    {
        float glow = seed > .82f && Mathf.Sin(time * 23 + seed * 40) < -.55f ? .3f : 1;
        c.DrawPolygon([new(-17, -76), new(-52, 4), new(12, 10)], [new Color(accent, .2f * glow), new Color(accent, 0), new Color(accent, 0)]);
        c.Ellipse(new Vector2(-18, 6), new Vector2(34, 14), new Color(accent, .07f * glow));
        c.DrawLine(new Vector2(0, 4), new Vector2(0, -74), new Color("#39434a"), 3);
        c.DrawLine(new Vector2(0, -74), new Vector2(-17, -80), new Color("#39434a"), 3);
        c.DrawCircle(new Vector2(-17, -77), 9, new Color(accent, .16f * glow));
        c.DrawCircle(new Vector2(-17, -77), 3.5f, new Color(accent.Lightened(.3f), glow));
    }

    // ---- Interactive props ----------------------------------------------------------------------------------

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
