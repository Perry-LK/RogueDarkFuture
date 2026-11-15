using Godot;

namespace FutureDark.Presentation;

/// <summary>The encounter's after-action record: every resolution in order.</summary>
public partial class LogOverlay : Overlay
{
    protected override void Build()
    {
        var body = Sheet("After-action record", "Every consequence, accounted for.", 900, 640);
        var lines = Ui.VBox(4);
        foreach (string entry in Run.Battle?.Log.TakeLast(60) ?? [])
        {
            var line = Ui.Label(entry, UiTheme.Muted, true);
            line.AddThemeFontOverride("font", Palette.Mono);
            line.AddThemeFontSizeOverride("font_size", Palette.Size(14));
            lines.AddChild(line);
        }
        var scroll = Ui.Scroll(lines);
        body.AddChild(scroll);
        body.AddChild(Footer(CloseButton()));
        Callable.From(() => scroll.ScrollVertical = (int)scroll.GetVScrollBar().MaxValue).CallDeferred();
    }
}
