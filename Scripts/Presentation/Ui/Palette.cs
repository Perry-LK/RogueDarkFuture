using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>The whole visual vocabulary: charcoal, concrete and worn ivory. Cyan and amber are reserved for combo hits.</summary>
public static class Palette
{
    public static readonly Color Ink = new("#090d10");
    public static readonly Color Panel = new("#11171b");
    public static readonly Color Raised = new("#192126");
    public static readonly Color Line = new("#344046");
    public static readonly Color Muted = new("#929b9c");
    public static readonly Color Paper = new("#dedcd0");
    public static readonly Color Warning = new("#b47d74");
    public static readonly Color Cyan = new("#62eee8");
    public static readonly Color Amber = new("#ffb357");

    public static readonly Font Regular = new SystemFont { FontNames = ["Bahnschrift", "Arial", "DejaVu Sans"], FontWeight = 400 };
    public static readonly Font Bold = new SystemFont { FontNames = ["Bahnschrift", "Arial", "DejaVu Sans"], FontWeight = 700 };
    public static readonly Font Mono = new SystemFont { FontNames = ["Consolas", "DejaVu Sans Mono"], FontWeight = 400 };

    /// <summary>Set from the options menu; every text size in the game goes through <see cref="Size"/>.</summary>
    public static float TextScale { get; set; } = 1;
    public static int Size(int points) => Mathf.RoundToInt(points * TextScale);

    public static Color Category(CardKind kind) => kind switch
    {
        CardKind.Troop => new("#8d9b68"),
        CardKind.Action => new("#be805d"),
        CardKind.Block => new("#7899b0"),
        _ => new("#a18aad")
    };

    public static Color Faction(FactionId id) => new(Content.Faction(id).Colour);
}

/// <summary>Immediate-mode helpers for the custom-drawn views (board, cards, maps).</summary>
public static class Brush
{
    public static void Text(this CanvasItem canvas, string text, float x, float y, int size = 16, Color? color = null, Font? font = null)
        => canvas.DrawString(font ?? Palette.Regular, new Vector2(x, y), text, HorizontalAlignment.Left, -1, Palette.Size(size), color ?? Palette.Paper);

    public static void Centered(this CanvasItem canvas, string text, float centreX, float y, int size = 16, Color? color = null, Font? font = null)
    {
        float width = (font ?? Palette.Regular).GetStringSize(text, fontSize: Palette.Size(size)).X;
        canvas.Text(text, centreX - width / 2, y, size, color, font);
    }

    public static void Tag(this CanvasItem canvas, string text, float x, float y, Color? color = null)
        => canvas.Text(text, x, y, 11, color ?? Palette.Muted, Palette.Mono);

    public static void Rule(this CanvasItem canvas, float x, float y, float width, Color? color = null)
        => canvas.DrawLine(new Vector2(x, y), new Vector2(x + width, y), color ?? Palette.Line, 1);

    public static void Box(this CanvasItem canvas, Rect2 rect, Color? fill = null, Color? border = null)
    {
        canvas.DrawRect(rect, fill ?? Palette.Panel);
        canvas.DrawRect(rect, border ?? Palette.Line, false, 1);
    }

    public static void Outline(this CanvasItem canvas, Vector2[] points, Color color, float width = 1)
        => canvas.DrawPolyline([.. points, points[0]], color, width, true);

    public static void Ellipse(this CanvasItem canvas, Vector2 centre, Vector2 radius, Color color)
    {
        var points = new Vector2[32];
        for (int i = 0; i < points.Length; i++)
            points[i] = centre + new Vector2(Mathf.Cos(i * Mathf.Tau / 32) * radius.X, Mathf.Sin(i * Mathf.Tau / 32) * radius.Y);
        canvas.DrawPolygon(points, [color]);
    }

    /// <summary>Draws wrapped text and returns the y coordinate below the last line.</summary>
    public static float Paragraph(this CanvasItem canvas, string text, float x, float y, float width, int size = 16, Color? color = null,
        int maxLines = 20, Font? font = null)
    {
        foreach (string line in Wrap(text, width, size, font ?? Palette.Regular).Take(maxLines))
        {
            canvas.Text(line, x, y, size, color, font);
            y += Palette.Size(size) * 1.35f;
        }
        return y;
    }

    public static IEnumerable<string> Wrap(string text, float width, int size, Font face)
    {
        foreach (string paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && face.GetStringSize(next, fontSize: Palette.Size(size)).X > width)
                {
                    yield return line;
                    line = word;
                }
                else line = next;
            }
            yield return line;
        }
    }
}
