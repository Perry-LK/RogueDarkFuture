using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>
/// Base for every full-window screen. A screen builds its controls from the current game state in <see cref="Build"/>;
/// after any command the game calls <see cref="Refresh"/>, which by default rebuilds and restores keyboard focus.
/// </summary>
public abstract partial class Screen : Control
{
    protected Game Game { get; private set; } = null!;
    protected RunState Run => Game.Run ?? throw new InvalidOperationException("This screen needs an active run.");

    public void Attach(Game game)
    {
        Game = game;
        this.FullRect();
        Build();
        if (game.KeyboardActive) Callable.From(FocusFirst).CallDeferred();
    }

    protected abstract void Build();

    public virtual void Refresh()
    {
        string? focused = GetViewport()?.GuiGetFocusOwner() is { } owner && IsAncestorOf(owner) ? owner.Name.ToString() : null;
        Ui.Clear(this);
        Build();
        if (focused is not null && FindChild(focused, true, false) is Control { FocusMode: not FocusModeEnum.None } control) control.GrabFocus();
        else if (Game.KeyboardActive && focused is not null) FocusFirst();
    }

    /// <summary>Escape / right-click. Return true when the screen consumed it.</summary>
    public virtual bool Cancel() => false;

    /// <summary>Screen-specific hotkeys. Only the topmost layer receives keys. Return true when handled.</summary>
    public virtual bool OnKey(InputEventKey key) => false;

    public void FocusFirst()
    {
        if (!IsInsideTree() || GetViewport().GuiGetFocusOwner() is { } owner && IsAncestorOf(owner)) return;
        FindNextValidFocus()?.GrabFocus();
    }

    /// <summary>Standard page frame: generous margins around a vertical stack.</summary>
    protected VBoxContainer Page(int gap = 16)
    {
        var stack = Ui.VBox(gap);
        AddChild(Ui.Margin(stack, 48, 28).FullRect());
        return stack;
    }
}
