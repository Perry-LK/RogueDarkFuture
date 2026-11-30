using Godot;

namespace FutureDark.Presentation;

/// <summary>Player options, persisted to settings.cfg separately from runs and progression.</summary>
public sealed class Settings
{
    public static readonly Vector2I[] Resolutions = [new(1280, 800), new(1440, 900), new(1920, 1080), new(2560, 1440), new(3440, 1440)];
    public static readonly string[] DisplayModes = ["Windowed", "Borderless", "Fullscreen"];

    public float Master = .5f, Ambient = .5f, Effects = .5f, Interface = .5f;
    public float Shake = 1, ComboIntensity = 1, UiScale = 1, TextScale = 1;
    public bool Muted, MuteUnfocused = true, ReducedMotion, FastAnimations, ThreatOverlay = true;
    public int DisplayMode, Resolution = 1;

    private readonly string _path;
    public Settings(string path) => _path = path;

    /// <summary>Returns an error message, or null. Out-of-range values fall back to their defaults.</summary>
    public string? Load()
    {
        var config = new ConfigFile();
        var error = config.Load(_path);
        if (error == Error.FileNotFound) return null;
        if (error != Error.Ok) return $"Settings could not be loaded ({error}).";
        float Number(string key, float fallback, float min, float max)
        {
            var value = config.GetValue("options", key, fallback);
            if (value.VariantType is not (Variant.Type.Float or Variant.Type.Int)) return fallback;
            float number = (float)value.AsDouble();
            return float.IsFinite(number) && number >= min && number <= max ? number : fallback;
        }
        bool Flag(string key, bool fallback) => config.GetValue("options", key, fallback).AsBool();
        Master = Number("master", .5f, 0, 1); Ambient = Number("ambient", .5f, 0, 1);
        Effects = Number("effects", .5f, 0, 1); Interface = Number("interface", .5f, 0, 1);
        Shake = Number("shake", 1, 0, 1); ComboIntensity = Number("intensity", 1, 0, 1);
        UiScale = Number("ui_scale", 1, .8f, 1.3f); TextScale = Number("text_scale", 1, .85f, 1.25f);
        DisplayMode = (int)Number("display", 0, 0, DisplayModes.Length - 1);
        Resolution = (int)Number("resolution", 1, 0, Resolutions.Length - 1);
        Muted = Flag("muted", false); MuteUnfocused = Flag("mute_unfocused", true);
        ReducedMotion = Flag("reduced_motion", false); FastAnimations = Flag("fast", false); ThreatOverlay = Flag("threat_overlay", true);
        return null;
    }

    public string? Save()
    {
        var config = new ConfigFile();
        config.SetValue("options", "master", Master); config.SetValue("options", "ambient", Ambient);
        config.SetValue("options", "effects", Effects); config.SetValue("options", "interface", Interface);
        config.SetValue("options", "shake", Shake); config.SetValue("options", "intensity", ComboIntensity);
        config.SetValue("options", "ui_scale", UiScale); config.SetValue("options", "text_scale", TextScale);
        config.SetValue("options", "display", DisplayMode); config.SetValue("options", "resolution", Resolution);
        config.SetValue("options", "muted", Muted); config.SetValue("options", "mute_unfocused", MuteUnfocused);
        config.SetValue("options", "reduced_motion", ReducedMotion); config.SetValue("options", "fast", FastAnimations);
        config.SetValue("options", "threat_overlay", ThreatOverlay);
        var error = config.Save(_path);
        return error == Error.Ok ? null : $"Settings could not be saved ({error}).";
    }

    public void ApplyDisplay(Window window)
    {
        window.Mode = Window.ModeEnum.Windowed;
        window.Borderless = DisplayMode == 1;
        if (DisplayMode == 1)
        {
            window.Position = DisplayServer.ScreenGetPosition(window.CurrentScreen);
            window.Size = DisplayServer.ScreenGetSize(window.CurrentScreen);
        }
        else if (DisplayMode == 2) window.Mode = Window.ModeEnum.Fullscreen;
        else window.Size = Resolutions[Resolution];
        window.ContentScaleFactor = UiScale;
    }
}

/// <summary>
/// All sound is synthesized at start-up: a quiet ambient bed, interface clicks, restrained combat foley,
/// and the two loud moments: a combination connecting and a fuel cell going up.
/// </summary>
public partial class AudioBus : Node
{
    private AudioStreamPlayer _combo = null!, _ambient = null!, _click = null!, _card = null!;
    private AudioStreamPlayer _shot = null!, _hit = null!, _blast = null!, _break = null!, _deploy = null!, _pickup = null!, _step = null!, _down = null!;
    private Settings _settings = null!;
    private bool _focused = true;

    public void Start(Settings settings)
    {
        _settings = settings;
        _combo = Player(Tone(.34, t => Math.Min(1, t * 180) * Math.Exp(-t * 14) * .65 *
            (Math.Sin(Math.Tau * (180 * t + 450 * t * t)) * .48 + Math.Sin(Math.Tau * 880 * t) * .22 + Math.Sin(Math.Tau * 1320 * t) * .12)));
        _click = Player(Tone(.05, t => Math.Sin(Math.Tau * 420 * t) * Math.Exp(-t * 95) * Math.Min(1, t * 1000) * .16));
        var noise = new Random(11);
        double Hiss() => noise.NextDouble() * 2 - 1;
        double low = 0;
        // Filtered noise: a lower pass value gives a duller, heavier sound.
        double Rumble(double pass) => low += (Hiss() - low) * pass;
        // A card leaving or reaching a pile: a short paper swish.
        _card = Player(Tone(.11, t => Rumble(.5) * Math.Sin(Math.PI * t / .11) * Math.Exp(-t * 16) * .55));
        _shot = Player(Tone(.09, t => Hiss() * Math.Exp(-t * 60) * .42 + Math.Sin(Math.Tau * (900 - 4200 * t) * t) * Math.Exp(-t * 48) * .25));
        _hit = Player(Tone(.09, t => Math.Sin(Math.Tau * 140 * t) * Math.Exp(-t * 42) * .5 + Hiss() * Math.Exp(-t * 90) * .18));
        _break = Player(Tone(.24, t => Rumble(.35) * Math.Exp(-t * 17) * .9 + Math.Sin(Math.Tau * 95 * t) * Math.Exp(-t * 26) * .25));
        _blast = Player(Tone(.75, t => Math.Min(1, t * 400) * (Rumble(.09) * Math.Exp(-t * 4.6) * 2.4 +
            Math.Sin(Math.Tau * (72 - 38 * t) * t) * Math.Exp(-t * 5.5) * .55 + Hiss() * Math.Exp(-t * 28) * .3)));
        _deploy = Player(Tone(.16, t => Math.Sin(Math.Tau * (120 - 210 * t) * t) * Math.Exp(-t * 21) * .6 + Hiss() * Math.Exp(-t * 70) * .08));
        _pickup = Player(Tone(.22, t => Math.Sin(Math.Tau * (t < .09 ? 660 : 990) * t) * Math.Exp(-(t < .09 ? t : t - .09) * 20) * .28));
        _step = Player(Tone(.06, t => Math.Sin(Math.Tau * 210 * t) * Math.Exp(-t * 75) * Math.Min(1, t * 900) * .2));
        _down = Player(Tone(.3, t => Math.Sin(Math.Tau * (190 - 260 * t) * t) * Math.Exp(-t * 9) * .38 + Hiss() * Math.Exp(-t * 22) * .1));
        var bed = Tone(4, t => (.14 * Math.Sin(Math.Tau * 55 * t) + .05 * Math.Sin(Math.Tau * 82.5 * t) +
            .02 * Math.Sin(Math.Tau * 110 * t)) * (.8 + .2 * Math.Sin(Math.Tau * .25 * t)));
        bed.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        bed.LoopEnd = bed.Data.Length / 2;
        _ambient = Player(bed);
        GetWindow().FocusEntered += () => { _focused = true; Apply(); };
        GetWindow().FocusExited += () => { _focused = false; Apply(); };
        Apply();
    }

    private AudioStreamPlayer Player(AudioStream stream)
    {
        var player = new AudioStreamPlayer { Stream = stream };
        AddChild(player);
        return player;
    }

    private static AudioStreamWav Tone(double seconds, Func<double, double> signal)
    {
        const int rate = 22050;
        int samples = (int)(rate * seconds);
        var data = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            short sample = (short)(Math.Clamp(signal((double)i / rate), -1, 1) * short.MaxValue);
            data[i * 2] = (byte)(sample & 255);
            data[i * 2 + 1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Stereo = false, Data = data };
    }

    private bool Silent => _settings.Muted || _settings.MuteUnfocused && !_focused;

    public void Apply()
    {
        float master = Silent ? 0 : _settings.Master;
        static float Db(float value) => value <= 0 ? -80 : Mathf.LinearToDb(value);
        _combo.VolumeDb = Db(master * _settings.Effects * .5f);
        _blast.VolumeDb = Db(master * _settings.Effects * .55f);
        foreach (var player in new[] { _shot, _hit, _break, _deploy, _pickup, _step, _down })
            player.VolumeDb = Db(master * _settings.Effects * .32f);
        _ambient.VolumeDb = Db(master * _settings.Ambient * .35f);
        _click.VolumeDb = Db(master * _settings.Interface * .3f);
        _card.VolumeDb = Db(master * _settings.Interface * .34f);
        if (master * _settings.Ambient > 0) { if (!_ambient.Playing) _ambient.Play(); }
        else _ambient.Stop();
    }

    public void Combo() { if (!Silent) _combo.Play(); }
    public void Shot() { if (!Silent) _shot.Play(); }
    public void Hit() { if (!Silent) _hit.Play(); }
    public void Blast() { if (!Silent) _blast.Play(); }
    public void Break() { if (!Silent) _break.Play(); }
    public void Deploy() { if (!Silent) _deploy.Play(); }
    public void Pickup() { if (!Silent) _pickup.Play(); }
    public void Step() { if (!Silent) _step.Play(); }
    public void Down() { if (!Silent) _down.Play(); }
    public void Click() { if (!Silent) _click.Play(); }
    public void Card() { if (!Silent) _card.Play(); }
    public bool AmbientPlaying => _ambient.Playing;
}
