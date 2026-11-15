using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>The alert track: one segment per point, with the tier thresholds marked.</summary>
public partial class AlertMeter : Control
{
    private RunState _run = null!;

    public static AlertMeter Create(RunState run)
    {
        var meter = new AlertMeter { _run = run, MouseFilter = MouseFilterEnum.Ignore };
        meter.CustomMinimumSize = new Vector2(0, 34);
        return meter;
    }

    public override void _Draw()
    {
        int cap = _run.AlertCap;
        float gap = 4, width = (Size.X - gap * (cap - 1)) / cap;
        for (int i = 0; i < cap; i++)
        {
            var segment = new Rect2(i * (width + gap), 0, width, 16);
            int level = i + 1;
            Color colour = level >= RunState.HuntedAlert ? Palette.Warning : level >= RunState.WatchfulAlert ? Palette.Warning.Lerp(Palette.Paper, .55f) : Palette.Paper;
            DrawRect(segment, i < _run.Alert ? colour : Palette.Line.Darkened(.45f));
            if (i >= _run.Alert) DrawRect(segment, colour.Darkened(.55f), false, 1);
        }
        void Mark(int at, string label)
        {
            if (at > cap) return;
            this.Tag(label, Math.Max(0, (at - 1) * (width + gap)), 31, _run.Alert >= at ? Palette.Paper : Palette.Muted.Darkened(.2f));
        }
        Mark(RunState.WatchfulAlert, "WATCHFUL");
        Mark(RunState.HuntedAlert, "HUNTED");
        Mark(cap, "LOCK");
    }
}
