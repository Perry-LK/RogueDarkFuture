using Godot;
using FutureDark.Rules;
using System.Text.Json;

namespace FutureDark.Presentation;

/// <summary>
/// Application root (Scenes/Main.tscn). Owns services and the active run, shows exactly one <see cref="Screen"/>
/// plus a stack of <see cref="Overlay"/>s, and is the only place that saves, settles or switches screens.
/// Screens call <see cref="Do"/> with the result of a rules command; everything else follows from run state.
/// </summary>
public partial class Game : Control
{
    private Control _screens = null!, _overlays = null!, _toastHolder = null!;
    private Label _toast = null!;
    private float _toastTime;
    private Screen? _screen;
    private readonly List<Overlay> _stack = [];
    private RunSaveStore _saves = null!;
    private ProgressStore _progress = null!;
    private bool _servicesReady;
    private string _checkpointStamp = "";
    private string? _settled;

    public Settings Settings { get; private set; } = null!;
    public AudioBus Audio { get; private set; } = null!;
    public RunState? Run { get; private set; }
    public ProgressProfile Profile { get; private set; } = new();
    public int EarnedXp { get; private set; }
    public bool KeyboardActive { get; private set; }
    public bool IsSmoke { get; private set; }
    public string DataRoot { get; private set; } = "";
    public Screen? Current => _screen;
    public Overlay? TopOverlay => _stack.Count > 0 ? _stack[^1] : null;
    public bool Finished => Run is not null && (Run.Screen is RunScreen.Complete or RunScreen.Defeat || Run.Battle?.Phase == Phase.Defeat);

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        IsSmoke = args.Contains("--smoke-test");
        DataRoot = IsSmoke ? Path.Combine(Path.GetTempPath(), "FutureDark-native-" + Guid.NewGuid().ToString("N")) : ProjectSettings.GlobalizePath("user://");
        Settings = new Settings(Path.Combine(DataRoot, "settings.cfg"));
        _saves = new RunSaveStore(Path.Combine(DataRoot, "runs"));
        _progress = new ProgressStore(Path.Combine(DataRoot, "progress.json"));

        this.FullRect();
        Palette.TextScale = Settings.TextScale;
        Theme = UiTheme.Build();
        AddChild(new ColorRect { Color = Palette.Ink, MouseFilter = MouseFilterEnum.Ignore }.FullRect());
        AddChild(_screens = new Control { MouseFilter = MouseFilterEnum.Ignore }.FullRect());
        AddChild(_overlays = new Control { MouseFilter = MouseFilterEnum.Ignore }.FullRect());
        _toast = Ui.Label("", align: HorizontalAlignment.Center);
        _toast.AddThemeStyleboxOverride("normal", UiTheme.Flat(Palette.Ink, Palette.Line, 10));
        _toastHolder = Ui.Centre(_toast);
        _toastHolder.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _toastHolder.OffsetTop = -60;
        _toastHolder.MouseFilter = MouseFilterEnum.Ignore;
        _toastHolder.ZIndex = 50;
        _toastHolder.Visible = false;
        AddChild(_toastHolder);

        string? problem = null;
        try
        {
            Directory.CreateDirectory(DataRoot);
            problem = Settings.Load();
            Profile = _progress.Load();
            _servicesReady = true;
        }
        catch (Exception error) when (IsPersistenceError(error))
        {
            GD.PushError(error.ToString());
            problem = "Cannot read progression. No data has been overwritten: " + error.Message;
        }
        Palette.TextScale = Settings.TextScale;
        Theme = UiTheme.Build();
        if (IsSmoke) Settings.Muted = true; else Settings.ApplyDisplay(GetWindow());
        AddChild(Audio = new AudioBus());
        Audio.Start(Settings);
        GetTree().AutoAcceptQuit = false;
        GetWindow().CloseRequested += () => SaveAndExit(true);
        ShowTitle();
        if (problem is not null) Toast(problem, true);
        if (IsSmoke) AddChild(SmokeRunner.Create(this, args));
    }

    public override void _Process(double delta)
    {
        if (_toastTime <= 0) return;
        _toastTime -= (float)delta;
        _toastHolder.Modulate = new Color(1, 1, 1, Mathf.Clamp(_toastTime / .4f, 0, 1));
        _toastHolder.Visible = _toastTime > 0;
    }

    // ---- Screens and overlays -------------------------------------------------------------------------------

    private void SetScreen(Screen screen)
    {
        while (_stack.Count > 0) PopOverlay();
        if (_screen is not null) { _screens.RemoveChild(_screen); _screen.QueueFree(); }
        _screen = screen;
        _screens.AddChild(screen);
        screen.Attach(this);
        UpdateFocusScope();
    }

    public void Open(Overlay overlay)
    {
        _stack.Add(overlay);
        _overlays.AddChild(overlay);
        overlay.Attach(this);
        UpdateFocusScope();
    }

    public void CloseOverlay()
    {
        if (_stack.Count == 0) return;
        PopOverlay();
        UpdateFocusScope();
        if (TopOverlay is { } below) below.Refresh(); else Sync();
    }

    private void PopOverlay()
    {
        var overlay = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        _overlays.RemoveChild(overlay);
        overlay.QueueFree();
    }

    /// <summary>Only the topmost layer may take keyboard focus, so Tab never escapes a modal.</summary>
    private void UpdateFocusScope()
    {
        _screens.FocusBehaviorRecursive = _stack.Count > 0 ? FocusBehaviorRecursiveEnum.Disabled : FocusBehaviorRecursiveEnum.Inherited;
        for (int i = 0; i < _stack.Count; i++)
            _stack[i].FocusBehaviorRecursive = i < _stack.Count - 1 ? FocusBehaviorRecursiveEnum.Disabled : FocusBehaviorRecursiveEnum.Inherited;
    }

    public void Toast(string message, bool error = false)
    {
        if (message.Length == 0) return;
        _toast.Text = message;
        _toast.ThemeTypeVariation = error ? UiTheme.Warn : "";
        _toastTime = 4;
        _toastHolder.Modulate = Colors.White;
        _toastHolder.Visible = true;
        if (error) GD.Print($"[Rejected] {message}");
    }

    /// <summary>Rebuilds the theme and every visible layer after a text-scale change.</summary>
    public void ApplyTextScale()
    {
        Palette.TextScale = Settings.TextScale;
        Theme = UiTheme.Build();
        _screen?.Refresh();
        foreach (var overlay in _stack) overlay.Refresh();
    }

    // ---- Run flow -------------------------------------------------------------------------------------------

    /// <summary>Reports a command result, then brings the screen in line with the run. Returns whether it succeeded.</summary>
    public bool Do(CommandResult result)
    {
        if (!result.Ok || result.Message.Length > 0) Toast(result.Message, !result.Ok);
        if (result.Ok) Sync();
        return result.Ok;
    }

    /// <summary>Shows the screen for the run's current state, checkpoints at boundaries and settles finished runs.</summary>
    public void Sync()
    {
        if (Run is null) { _screen?.Refresh(); return; }
        if (Finished) Settle(); else Checkpoint();
        Type wanted = Run.Screen switch
        {
            RunScreen.City => typeof(CityScreen),
            RunScreen.District => typeof(DistrictScreen),
            RunScreen.Combat => typeof(CombatScreen),
            RunScreen.Reward => typeof(RewardScreen),
            RunScreen.Event => typeof(EventScreen),
            RunScreen.Vendor => typeof(VendorScreen),
            RunScreen.Doctrine => typeof(DoctrineScreen),
            _ => typeof(EndScreen)
        };
        if (_screen?.GetType() == wanted) _screen.Refresh();
        else SetScreen((Screen)Activator.CreateInstance(wanted)!);
    }

    public void ShowTitle()
    {
        Run = null;
        SetScreen(new TitleScreen());
    }

    public void ShowLeaderSelect()
    {
        if (!_servicesReady) { Toast("Progression storage is unavailable.", true); return; }
        if (ListSaves().Count >= RunSaveStore.Slots)
        {
            Open(new SavesMenu());
            Toast("Three runs are active. Resume one or abandon a slot.", true);
            return;
        }
        Run = null;
        SetScreen(new LeaderSelectScreen());
    }

    public void BeginRun(FactionId faction, int? seed = null)
    {
        StartRun(new RunState(seed ?? (int)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() & int.MaxValue), faction, Profile.Tier));
    }

    /// <summary>Makes a run active. Also used by the smoke runner to inject fixtures.</summary>
    public void StartRun(RunState run)
    {
        Run = run;
        _checkpointStamp = "";
        _settled = null;
        EarnedXp = 0;
        Sync();
    }

    public IReadOnlyList<SaveEntry> ListSaves()
    {
        try { return _saves.List(); }
        catch (Exception error) when (IsPersistenceError(error))
        {
            GD.PushError(error.ToString());
            Toast("Could not list saves: " + error.Message, true);
            return [];
        }
    }

    public void ContinueLatest()
    {
        var latest = ListSaves().FirstOrDefault();
        if (latest is null) { Toast("No active run to continue.", true); return; }
        if (latest.Error is not null) { Open(new SavesMenu()); Toast("The latest slot cannot be read: " + latest.Error, true); return; }
        LoadRun(latest.RunId);
    }

    public void LoadRun(string id)
    {
        if (!_servicesReady) { Toast("Progression storage is unavailable.", true); return; }
        try
        {
            if (Profile.AwardedRuns.Contains(id))
            {
                _saves.Delete(id);
                Toast("That run has already ended. Its stale checkpoint was removed.", true);
                TopOverlay?.Refresh();
                return;
            }
            var loaded = _saves.Load(id);
            _saves.Save(loaded);
            StartRun(loaded);
            Toast("Signal restored at the operation's entrance.");
        }
        catch (Exception error) when (IsPersistenceError(error))
        {
            GD.PushError(error.ToString());
            Toast("Could not load this run: " + error.Message, true);
        }
    }

    public bool AbandonRun(string id)
    {
        try { _saves.Delete(id); return true; }
        catch (Exception error) when (IsPersistenceError(error))
        {
            GD.PushError(error.ToString());
            Toast("Could not remove the slot: " + error.Message, true);
            return false;
        }
    }

    public void SaveAndExit(bool quit)
    {
        if (Run is not null && !(Finished ? Settle() : TrySave())) return;
        if (quit) GetTree().Quit(); else ShowTitle();
    }

    private void Checkpoint()
    {
        if (Run is null || !_servicesReady) return;
        string boundary = Run.Screen is RunScreen.District or RunScreen.City or RunScreen.Doctrine
            ? $"{Run.Screen}:{Run.Completed.Count}:{Run.Doctrines.Count}" : "room";
        string stamp = $"{Run.RunId}:{Run.Act}:{Run.CurrentSite?.Id}:{boundary}";
        if (stamp == _checkpointStamp) return;
        _checkpointStamp = stamp;
        TrySave();
    }

    private bool TrySave()
    {
        try { _saves.Save(Run!); return true; }
        catch (Exception error) when (IsPersistenceError(error))
        {
            GD.PushError(error.ToString());
            Toast("Save failed: " + error.Message, true);
            return false;
        }
    }

    /// <summary>Awards XP exactly once, then deletes the slot. Award persists first so a failed delete cannot duplicate XP.</summary>
    private bool Settle()
    {
        if (Run is null || _settled == Run.RunId) return true;
        try
        {
            var award = _progress.Award(Run);
            Profile = award.Profile;
            if (award.Earned > 0) EarnedXp = award.Earned;
            _saves.Delete(Run.RunId);
            _settled = Run.RunId;
            return true;
        }
        catch (Exception error) when (IsPersistenceError(error))
        {
            GD.PushError(error.ToString());
            Toast("Run settlement failed. Save & exit retries safely: " + error.Message, true);
            return false;
        }
    }

    private static bool IsPersistenceError(Exception error)
        => error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException;

    public void SaveSettings()
    {
        if (Settings.Save() is { } problem) Toast(problem, true);
        Audio.Apply();
    }

    // ---- Input ----------------------------------------------------------------------------------------------

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true }) KeyboardActive = true;
        else if (@event is InputEventMouseButton { Pressed: true }) KeyboardActive = false;
    }

    /// <summary>Escape or right-click: the top layer may consume it. Only Escape falls through to the pause menu.</summary>
    public void Cancel(bool mayPause = false)
    {
        Screen? layer = (Screen?)TopOverlay ?? _screen;
        if (layer is not null && !layer.Cancel() && mayPause && Run is not null && TopOverlay is null) Open(new PauseMenu());
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        Screen? layer = (Screen?)TopOverlay ?? _screen;
        if (layer is null) return;
        bool escape = @event.IsActionPressed("ui_cancel");
        if (escape || @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            Cancel(escape);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (layer.OnKey(key)) { GetViewport().SetInputAsHandled(); return; }
        if (key.Keycode == Key.M) { Settings.Muted = !Settings.Muted; SaveSettings(); Toast(Settings.Muted ? "Sound off." : "Sound on."); }
        else if (key.Keycode == Key.H && TopOverlay is null) Open(new GuideOverlay());
        else return;
        GetViewport().SetInputAsHandled();
    }
}
