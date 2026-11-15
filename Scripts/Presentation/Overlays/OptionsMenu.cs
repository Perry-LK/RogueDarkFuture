using Godot;

namespace FutureDark.Presentation;

public partial class OptionsMenu : Overlay
{
    private static readonly float[] UiScales = [.8f, .9f, 1, 1.1f, 1.2f];
    private static readonly float[] TextScales = [.85f, .9f, 1, 1.1f, 1.2f];
    private int _tab;

    protected override void Build()
    {
        var s = Game.Settings;
        var body = Sheet("Options", "Options", 760, 560);
        body.AddChild(Ui.Tabs("options-tab", ["AUDIO", "DISPLAY", "FEEDBACK"], _tab, tab => { _tab = tab; Refresh(); }));
        var rows = Ui.VBox(14);
        body.AddChild(rows.Expand(false, true));
        void Save() => Game.SaveSettings();

        if (_tab == 0)
        {
            rows.AddChild(Ui.Slider("option-master", "Master volume", s.Master, 0, 1, .05f, v => { s.Master = v; Save(); }));
            rows.AddChild(Ui.Slider("option-ambient", "Ambience", s.Ambient, 0, 1, .05f, v => { s.Ambient = v; Save(); }));
            rows.AddChild(Ui.Slider("option-effects", "Combat effects", s.Effects, 0, 1, .05f, v => { s.Effects = v; Save(); }));
            rows.AddChild(Ui.Slider("option-interface", "Interface sounds", s.Interface, 0, 1, .05f, v => { s.Interface = v; Save(); }));
            rows.AddChild(Ui.Toggle("option-mute", "Mute all sound (M)", s.Muted, on => { s.Muted = on; Save(); }));
            rows.AddChild(Ui.Toggle("option-focus", "Mute when the window loses focus", s.MuteUnfocused, on => { s.MuteUnfocused = on; Save(); }));
            rows.AddChild(Ui.Label("A quiet ambient bed and interface clicks sit below combat feedback. Successful combinations carry the strongest sound.", UiTheme.Muted, true));
        }
        else if (_tab == 1)
        {
            void Display() { s.ApplyDisplay(GetWindow()); Save(); Refresh(); }
            rows.AddChild(Ui.Choice("option-display", "Window mode", Settings.DisplayModes, s.DisplayMode, i => { s.DisplayMode = i; Display(); }));
            rows.AddChild(Ui.Choice("option-resolution", "Windowed resolution", Settings.Resolutions.Select(r => $"{r.X} x {r.Y}").ToArray(),
                s.Resolution, i => { s.Resolution = i; Display(); }, s.DisplayMode == 0));
            rows.AddChild(Ui.Choice("option-ui", "Interface scale", UiScales.Select(v => $"{v * 100:0}%").ToArray(), Nearest(UiScales, s.UiScale),
                i => { s.UiScale = UiScales[i]; Display(); }));
            rows.AddChild(Ui.Choice("option-text", "Text size", TextScales.Select(v => $"{v * 100:0}%").ToArray(), Nearest(TextScales, s.TextScale),
                i => { s.TextScale = TextScales[i]; Save(); Game.ApplyTextScale(); }));
            rows.AddChild(Ui.Label("Interface scale resizes everything together. Text size changes lettering only, on every screen.", UiTheme.Muted, true));
        }
        else
        {
            rows.AddChild(Ui.Slider("option-shake", "Screen shake", s.Shake, 0, 1, .25f, v => { s.Shake = v; Save(); }));
            rows.AddChild(Ui.Slider("option-intensity", "Combo effect intensity", s.ComboIntensity, 0, 1, .25f, v => { s.ComboIntensity = v; Save(); }));
            rows.AddChild(Ui.Toggle("option-reduced", "Reduced motion", s.ReducedMotion, on => { s.ReducedMotion = on; Save(); }));
            rows.AddChild(Ui.Toggle("option-fast", "Fast animations (2x)", s.FastAnimations, on => { s.FastAnimations = on; Save(); }));
            rows.AddChild(Ui.Toggle("option-threat", "High-threat warning overlay", s.ThreatOverlay, on => { s.ThreatOverlay = on; Save(); }));
            rows.AddChild(Ui.Label("Reduced motion removes movement and replaces combo trails with a static outline. Zero intensity hides impact effects, never damage numbers.", UiTheme.Muted, true));
        }
        body.AddChild(Footer(CloseButton("BACK")));
    }

    private static int Nearest(float[] values, float value)
        => Array.IndexOf(values, values.OrderBy(v => Math.Abs(v - value)).First());
}
