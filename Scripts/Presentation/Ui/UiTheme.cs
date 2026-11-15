using Godot;

namespace FutureDark.Presentation;

/// <summary>
/// The single Godot Theme shared by every menu and overlay. Change a look here, not on individual controls.
/// Variations are applied with <c>ThemeTypeVariation</c> (see the constants).
/// </summary>
public static class UiTheme
{
    public const string Primary = "PrimaryButton", Quiet = "QuietButton", Danger = "DangerButton", Tab = "TabButton";
    public const string Title = "TitleLabel", Heading = "HeadingLabel", Sub = "SubLabel", Tag = "TagLabel",
        Muted = "MutedLabel", Accent = "AccentLabel", Warn = "WarnLabel", Value = "ValueLabel";
    public const string Inset = "InsetPanel", Bare = "BarePanel", Sheet = "SheetPanel";

    public static StyleBoxFlat Flat(Color fill, Color border, int margin = 12, int borderWidth = 1)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border };
        box.SetBorderWidthAll(borderWidth);
        box.SetContentMarginAll(margin);
        return box;
    }

    private static void ButtonLook(Theme theme, string type, Color fill, Color border, Color text, Color hoverFill, Color hoverText)
    {
        theme.SetStylebox("normal", type, Flat(fill, border));
        theme.SetStylebox("hover", type, Flat(hoverFill, Palette.Paper));
        theme.SetStylebox("pressed", type, Flat(hoverFill.Lightened(.08f), Palette.Paper));
        theme.SetStylebox("hover_pressed", type, Flat(hoverFill.Lightened(.08f), Palette.Paper));
        theme.SetStylebox("disabled", type, Flat(Palette.Panel.Darkened(.25f), Palette.Line.Darkened(.45f)));
        var focus = Flat(Colors.Transparent, Palette.Paper, 12, 2);
        focus.DrawCenter = false;
        focus.SetExpandMarginAll(3);
        theme.SetStylebox("focus", type, focus);
        theme.SetColor("font_color", type, text);
        theme.SetColor("font_hover_color", type, hoverText);
        theme.SetColor("font_pressed_color", type, hoverText);
        theme.SetColor("font_hover_pressed_color", type, hoverText);
        theme.SetColor("font_focus_color", type, text);
        theme.SetColor("font_disabled_color", type, Palette.Muted.Darkened(.45f));
        theme.SetFont("font", type, Palette.Mono);
        theme.SetFontSize("font_size", type, Palette.Size(13));
    }

    private static void LabelLook(Theme theme, string type, Font font, int size, Color color)
    {
        theme.SetTypeVariation(type, "Label");
        theme.SetFont("font", type, font);
        theme.SetFontSize("font_size", type, Palette.Size(size));
        theme.SetColor("font_color", type, color);
    }

    public static Theme Build()
    {
        var theme = new Theme { DefaultFont = Palette.Regular, DefaultFontSize = Palette.Size(16) };

        ButtonLook(theme, "Button", Palette.Panel, Palette.Line, Palette.Paper, Palette.Raised.Lightened(.1f), Palette.Paper);
        foreach (string variation in new[] { Primary, Quiet, Danger, Tab }) theme.SetTypeVariation(variation, "Button");
        ButtonLook(theme, Primary, Palette.Paper, Palette.Paper, Palette.Ink, Colors.White, Palette.Ink);
        ButtonLook(theme, Quiet, Colors.Transparent, Colors.Transparent, Palette.Muted, Palette.Raised, Palette.Paper);
        ButtonLook(theme, Danger, Palette.Panel, Palette.Warning.Darkened(.3f), Palette.Warning, Palette.Warning.Darkened(.55f), Palette.Paper);
        ButtonLook(theme, Tab, Colors.Transparent, Palette.Line.Darkened(.3f), Palette.Muted, Palette.Raised, Palette.Paper);
        theme.SetStylebox("pressed", Tab, Flat(Palette.Raised, Palette.Paper));
        theme.SetStylebox("hover_pressed", Tab, Flat(Palette.Raised, Palette.Paper));

        theme.SetColor("font_color", "Label", Palette.Paper);
        theme.SetConstant("line_spacing", "Label", 4);
        LabelLook(theme, Title, Palette.Bold, 44, Palette.Paper);
        LabelLook(theme, Heading, Palette.Bold, 24, Palette.Paper);
        LabelLook(theme, Sub, Palette.Bold, 18, Palette.Paper);
        LabelLook(theme, Tag, Palette.Mono, 11, Palette.Muted);
        LabelLook(theme, Muted, Palette.Regular, 16, Palette.Muted);
        LabelLook(theme, Accent, Palette.Regular, 16, new Color("#a98a55"));
        LabelLook(theme, Warn, Palette.Regular, 16, Palette.Warning);
        LabelLook(theme, Value, Palette.Mono, 18, Palette.Paper);

        theme.SetStylebox("panel", "PanelContainer", Flat(Palette.Panel, Palette.Line, 18));
        foreach (string variation in new[] { Inset, Bare, Sheet }) theme.SetTypeVariation(variation, "PanelContainer");
        theme.SetStylebox("panel", Inset, Flat(Palette.Ink, Palette.Line.Darkened(.25f), 14));
        theme.SetStylebox("panel", Bare, Flat(Colors.Transparent, Colors.Transparent, 0, 0));
        theme.SetStylebox("panel", Sheet, Flat(Palette.Ink, Palette.Muted.Darkened(.35f), 30));

        theme.SetStylebox("panel", "TooltipPanel", Flat(Palette.Ink, Palette.Line.Lightened(.25f), 10));
        theme.SetColor("font_color", "TooltipLabel", Palette.Paper);
        theme.SetFontSize("font_size", "TooltipLabel", Palette.Size(15));

        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Palette.Line, Thickness = 1 });
        theme.SetConstant("separation", "HSeparator", 12);
        theme.SetConstant("separation", "VBoxContainer", 8);
        theme.SetConstant("separation", "HBoxContainer", 8);

        var track = Flat(Palette.Line.Darkened(.3f), Palette.Line.Darkened(.3f), 0, 0);
        track.ContentMarginTop = track.ContentMarginBottom = 2;
        var filled = Flat(Palette.Muted, Palette.Muted, 0, 0);
        theme.SetStylebox("slider", "HSlider", track);
        theme.SetStylebox("grabber_area", "HSlider", filled);
        theme.SetStylebox("grabber_area_highlight", "HSlider", Flat(Palette.Paper, Palette.Paper, 0, 0));
        var grabber = Swatch(12, 22, Palette.Paper);
        theme.SetIcon("grabber", "HSlider", grabber);
        theme.SetIcon("grabber_highlight", "HSlider", Swatch(12, 22, Colors.White));
        theme.SetIcon("grabber_disabled", "HSlider", Swatch(12, 22, Palette.Line));

        foreach (string bar in new[] { "VScrollBar", "HScrollBar" })
        {
            theme.SetStylebox("scroll", bar, Flat(Palette.Ink, Palette.Ink, 4, 0));
            theme.SetStylebox("grabber", bar, Flat(Palette.Line, Palette.Line, 4, 0));
            theme.SetStylebox("grabber_highlight", bar, Flat(Palette.Muted, Palette.Muted, 4, 0));
            theme.SetStylebox("grabber_pressed", bar, Flat(Palette.Paper, Palette.Paper, 4, 0));
        }
        return theme;
    }

    private static ImageTexture Swatch(int width, int height, Color color)
    {
        using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        image.Fill(color);
        return ImageTexture.CreateFromImage(image);
    }
}
