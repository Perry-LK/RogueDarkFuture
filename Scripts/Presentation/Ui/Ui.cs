using Godot;

namespace FutureDark.Presentation;

/// <summary>
/// Small factories so screens read as layout, not node plumbing.
/// Give interactive controls a <c>name</c>: keyboard focus restoration and the smoke runner both find controls by name.
/// </summary>
public static class Ui
{
    public static Label Label(string text, string variation = "", bool wrap = false, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label { Text = text, ThemeTypeVariation = variation, HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore };
        if (wrap)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        return label;
    }

    public static Button Button(string name, string text, Action pressed, string variation = "", bool enabled = true, string tooltip = "")
    {
        var button = new Button { Name = name, Text = text, ThemeTypeVariation = variation, Disabled = !enabled, TooltipText = tooltip };
        button.Pressed += pressed;
        return button;
    }

    /// <summary>An emblem-only or emblem-plus-count button for HUD bars.</summary>
    public static Button IconButton(string name, Emblem emblem, string tooltip, Action pressed, string text = "", bool enabled = true)
    {
        var button = Button(name, "", pressed, UiTheme.Quiet, enabled, tooltip);
        var face = HBox(6, Icon(emblem, 28, enabled ? null : new Color(1, 1, 1, .3f)));
        if (text.Length > 0) face.AddChild(Label(text, UiTheme.Value));
        face.Alignment = BoxContainer.AlignmentMode.Center;
        face.MouseFilter = Control.MouseFilterEnum.Ignore;
        button.AddChild(face.FullRect());
        button.CustomMinimumSize = new Vector2(text.Length == 0 ? 46 : 52 + text.Length * 12, 42);
        return button;
    }

    public static TextureRect Icon(Emblem emblem, float size, Color? tint = null) => new()
    {
        Texture = Emblems.Texture(emblem),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        CustomMinimumSize = new Vector2(size, size),
        Modulate = tint ?? Colors.White,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };

    public static VBoxContainer VBox(int gap, params Control[] children) => Fill(new VBoxContainer(), gap, children);
    public static HBoxContainer HBox(int gap, params Control[] children) => Fill(new HBoxContainer(), gap, children);

    private static T Fill<T>(T box, int gap, Control[] children) where T : BoxContainer
    {
        box.AddThemeConstantOverride("separation", gap);
        foreach (var child in children) box.AddChild(child);
        return box;
    }

    public static GridContainer Grid(int columns, int gap, params Control[] children)
    {
        var grid = new GridContainer { Columns = columns };
        grid.AddThemeConstantOverride("h_separation", gap);
        grid.AddThemeConstantOverride("v_separation", gap);
        foreach (var child in children) grid.AddChild(child);
        return grid;
    }

    public static PanelContainer Panel(Control child, string variation = "")
    {
        var panel = new PanelContainer { ThemeTypeVariation = variation };
        panel.AddChild(child);
        return panel;
    }

    public static MarginContainer Margin(Control child, int horizontal, int vertical)
    {
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", horizontal);
        margin.AddThemeConstantOverride("margin_right", horizontal);
        margin.AddThemeConstantOverride("margin_top", vertical);
        margin.AddThemeConstantOverride("margin_bottom", vertical);
        margin.AddChild(child);
        return margin;
    }

    public static ScrollContainer Scroll(Control child)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        child.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(child);
        return scroll;
    }

    public static CenterContainer Centre(Control child)
    {
        var centre = new CenterContainer();
        centre.AddChild(child);
        return centre;
    }

    public static Control Spacer(float width = 0, float height = 0) => new()
    {
        CustomMinimumSize = new Vector2(width, height),
        SizeFlagsHorizontal = width == 0 && height == 0 ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
        SizeFlagsVertical = width == 0 && height == 0 ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };

    public static HSeparator Rule() => new();

    public static T Expand<T>(this T control, bool horizontal = true, bool vertical = false) where T : Control
    {
        if (horizontal) control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (vertical) control.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return control;
    }

    public static T Min<T>(this T control, float width, float height = 0) where T : Control
    {
        control.CustomMinimumSize = new Vector2(width, height);
        return control;
    }

    public static T FullRect<T>(this T control) where T : Control
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return control;
    }

    /// <summary>Label + slider + percentage readout. <paramref name="changed"/> receives the new value.</summary>
    public static Control Slider(string name, string label, float value, float min, float max, float step, Action<float> changed,
        Func<float, string>? format = null)
    {
        format ??= v => $"{v * 100:0}%";
        var readout = Label(format(value), UiTheme.Value).Min(64);
        readout.HorizontalAlignment = HorizontalAlignment.Right;
        var slider = new HSlider { Name = name, MinValue = min, MaxValue = max, Step = step, Value = value };
        slider.Expand().Min(180, 26);
        slider.ValueChanged += v => { readout.Text = format((float)v); changed((float)v); };
        return HBox(14, Label(label).Min(190), slider, readout);
    }

    /// <summary>Label + ON/OFF button.</summary>
    public static Control Toggle(string name, string label, bool value, Action<bool> changed)
    {
        var button = new Button { Name = name, ToggleMode = true, ButtonPressed = value, Text = value ? "ON" : "OFF", ThemeTypeVariation = UiTheme.Tab };
        button.Min(84, 34);
        button.Toggled += on => { button.Text = on ? "ON" : "OFF"; changed(on); };
        return HBox(14, Label(label).Expand(), button);
    }

    /// <summary>Label + previous/next buttons around the current option.</summary>
    public static Control Choice(string name, string label, string[] options, int index, Action<int> changed, bool enabled = true)
    {
        var current = Label(options[index], UiTheme.Value, align: HorizontalAlignment.Center).Min(210);
        void Step(int delta)
        {
            index = (index + delta + options.Length) % options.Length;
            current.Text = options[index];
            changed(index);
        }
        return HBox(8, Label(label).Expand(), Button(name + "-prev", "<", () => Step(-1), UiTheme.Tab, enabled).Min(40, 34), current,
            Button(name + "-next", ">", () => Step(1), UiTheme.Tab, enabled).Min(40, 34));
    }

    /// <summary>A row of mutually exclusive tab buttons.</summary>
    public static HBoxContainer Tabs(string prefix, string[] names, int selected, Action<int> changed)
    {
        var row = HBox(6);
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var tab = new Button { Name = $"{prefix}-{i}", Text = names[i], ToggleMode = true, ButtonPressed = i == selected, ThemeTypeVariation = UiTheme.Tab };
            tab.Pressed += () => changed(index);
            row.AddChild(tab);
        }
        return row;
    }

    /// <summary>A selectable button whose face is arbitrary content (leader cards, doctrine cards, save slots).</summary>
    public static Button Tile(string name, Control content, Action pressed, bool selected = false, float width = 0, float height = 0, bool enabled = true)
    {
        var tile = new Button { Name = name, ToggleMode = true, ButtonPressed = selected, ThemeTypeVariation = UiTheme.Tab, Disabled = !enabled };
        tile.CustomMinimumSize = new Vector2(width, height);
        tile.Pressed += pressed;
        var margin = Margin(content, 16, 12).FullRect();
        margin.MouseFilter = Control.MouseFilterEnum.Ignore;
        content.MouseFilter = Control.MouseFilterEnum.Ignore;
        tile.AddChild(margin);
        return tile;
    }

    /// <summary>Removes and frees every child immediately so rebuilt controls can reuse their names.</summary>
    public static void Clear(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
