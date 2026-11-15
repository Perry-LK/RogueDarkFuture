using Godot;

namespace FutureDark.Presentation;

/// <summary>The muted city silhouette behind the title and end screens.</summary>
public partial class SkylineView : Control
{
    public SkylineView() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        var bounds = new Rect2(Vector2.Zero, Size);
        DrawRect(bounds, new Color("#10171b"));
        const int towers = 24;
        for (int i = 0; i < towers; i++)
        {
            float x = i * Size.X / towers;
            float height = Size.Y * (.2f + (i * 137 % 340) / 340f * .55f);
            var rect = new Rect2(x, Size.Y - height, Size.X / towers * (1 + i % 3 * .35f), height);
            this.Box(rect, i % 2 == 0 ? new Color("#182024") : new Color("#131a1e"), new Color("#2a3337"));
            DrawRect(new Rect2(x + 8, rect.Position.Y - 12, 12, 12), Palette.Line.Darkened(.4f));
            for (int row = 1; row < height / 24; row++)
            for (int col = 0; col < 3; col++)
                if ((row * 3 + col * 7 + i) % 5 == 0)
                    DrawRect(new Rect2(x + 8 + col * 12, rect.Position.Y + row * 24, 4, 8), Palette.Muted.Darkened(.65f));
        }
        float tx = Size.X * .57f, top = Size.Y * .15f;
        DrawPolygon([new(tx - 86, Size.Y), new(tx - 45, top), new(tx + 66, top), new(tx + 115, Size.Y)], [new Color("#202a2e")]);
        for (float y = top + 36; y < Size.Y - 20; y += 28) this.Rule(tx - 25, y, 77);
        DrawLine(new(tx + 12, top), new(tx + 12, top - 80), Palette.Muted, 2);
        DrawCircle(new(tx + 12, top - 80), 3, Palette.Paper);
        for (int i = 0; i < 5; i++) this.Rule(0, Size.Y - 25 + i * 5, Size.X, Palette.Ink);
        this.Tag("DISTRICT AUTHORITY / SECTOR 09", 32, 36);
    }
}
