using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy.Application;

public partial class ExpeditionAudio : Node
{
    private readonly Dictionary<string, AudioStreamPlayer> _effects = new();
    private readonly Dictionary<string, AudioStreamPlayer> _gameplay = new();
    private int _footstepVariant;
    private AudioStreamPlayer _campAmbience = null!;
    private AudioStreamPlayer _dungeonAmbience = null!;
    private AudioStreamPlayer _activeAmbience = null!;
    private Tween? _ambienceTween;
    private bool _insideCamp = true;
    private bool _audible;
    public bool Muted { get; private set; }

    public override void _Ready()
    {
        AddToGroup("expedition_audio");
        _campAmbience = MakePlayer("Meadow", -17);
        _dungeonAmbience = MakePlayer("Cavern", -17);
        _activeAmbience = _campAmbience;
        bool writingMovie = !string.IsNullOrEmpty(Engine.GetWriteMoviePath());
        _audible = (DisplayServer.GetName() != "headless" || writingMovie) &&
            (AudioServer.GetDriverName() != "Dummy" || writingMovie);
        foreach (string name in new[] { "Edge", "Hit", "Step", "Gate", "Relic" })
            _effects[name] = MakePlayer(name, name == "Gate" ? -11 : -8);
        foreach (string name in new[] {
            "Slash", "Thrust", "GrassCut", "HitEnemy", "HitPlayer", "RatBite", "ChestOpen", "Coins", "ShieldBlock", "LevelUp",
            "FootGrassWalkA", "FootGrassWalkB", "FootGrassRunA", "FootGrassRunB",
            "FootDirtWalkA", "FootDirtWalkB", "FootDirtRunA", "FootDirtRunB",
            "FootStoneWalkA", "FootStoneWalkB", "FootStoneRunA", "FootStoneRunB"
        })
            _gameplay[name] = MakePlayer(name, name.StartsWith("Foot", System.StringComparison.Ordinal) ? -13 : name is "RatBite" or "ChestOpen" ? -4 : -7);
        foreach (string gait in new[] { "Walk", "Run" })
        foreach (string variation in new[] { "A", "B" })
        {
            string name = $"FootWood{gait}{variation}";
            _gameplay[name] = MakePlayer(name, -13, MakeTimberFootstep(gait == "Run", variation == "B"));
        }
        var settings = new ConfigFile();
        if (settings.Load("user://audio.cfg") == Error.Ok) Muted = settings.GetValue("audio", "mute", false).AsBool();
        if (!Muted && _audible) _activeAmbience.Play();
    }

    private AudioStreamPlayer MakePlayer(string name, float volume, AudioStream? suppliedStream = null)
    {
        string extension = name is "Meadow" or "Cavern" or "Edge" or "Hit" or "Step" or "Gate" or "Relic" ? "ogg" : "wav";
        AudioStream stream = suppliedStream ?? GD.Load<AudioStream>($"res://Assets/Audio/{name}.{extension}");
        if (name is "Meadow" or "Cavern" && stream is AudioStreamOggVorbis ambienceStream)
            ambienceStream.Loop = true;
        var player = new AudioStreamPlayer {
            Name = name, VolumeDb = volume, MaxPolyphony = 3, Stream = stream
        };
        AddChild(player);
        return player;
    }

    private static AudioStreamWav MakeTimberFootstep(bool running, bool alternate)
    {
        const int sampleRate = 22050;
        int sampleCount = (int)(sampleRate * (running ? .092f : .118f));
        byte[] pcm = new byte[sampleCount * 2];
        float pitch = alternate ? 1.105f : .965f;
        float amplitude = running ? .37f : .33f;
        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float attack = 1f - MathF.Exp(-time * 1150f);
            float decay = MathF.Exp(-time * (running ? 35f : 29f)) * MathF.Min(1f, (sampleCount - 1 - i) / 160f);
            // Short, inharmonic resonances give the impact a dry wooden knock.
            float knock = MathF.Sin(2f * MathF.PI * 178f * pitch * time)
                + .43f * MathF.Sin(2f * MathF.PI * 337f * pitch * time + .28f)
                + .21f * MathF.Sin(2f * MathF.PI * 612f * pitch * time + .71f);
            float click = MathF.Exp(-time * 175f) * MathF.Sin(2f * MathF.PI * 1280f * pitch * time);
            float sample = Math.Clamp((knock * .42f + click * .12f) * attack * decay * amplitude, -1f, 1f);
            short value = (short)(sample * short.MaxValue);
            pcm[i * 2] = (byte)(value & 0xff);
            pcm[i * 2 + 1] = (byte)((value >> 8) & 0xff);
        }
        return new AudioStreamWav
        {
            Data = pcm,
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = sampleRate,
            Stereo = false,
            LoopMode = AudioStreamWav.LoopModeEnum.Disabled,
        };
    }

    public override void _ExitTree()
    {
        _ambienceTween?.Kill();
        foreach (var player in _effects.Values) { player.Stop(); player.Stream = null; }
        foreach (var player in _gameplay.Values) { player.Stop(); player.Stream = null; }
        if (_campAmbience is not null) { _campAmbience.Stop(); _campAmbience.Stream = null; }
        if (_dungeonAmbience is not null) { _dungeonAmbience.Stop(); _dungeonAmbience.Stream = null; }
    }

    public void Sound(string name)
    {
        if (!_audible || Muted) return;
        if (_effects.TryGetValue(name, out var player)) player.Play();
        else if (_gameplay.TryGetValue(name, out player)) player.Play();
    }

    public void Attack(bool thrust) => Sound(thrust ? "Thrust" : "Slash");

    public static string RidgeSurfaceAt(Image ridge, Vector2 foot)
    {
        int x = Mathf.Clamp(Mathf.FloorToInt(foot.X), 0, ridge.GetWidth() - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(foot.Y), 0, ridge.GetHeight() - 1);
        Color ground = ridge.GetPixel(x, y);
        // On the authored Ridge plate, sand and stone are warm. The pale
        // stepping stones have more green and blue than the ochre dirt.
        if (ground.R <= ground.G + .065f || ground.B < .40f) return "Grass";
        return ground.G > .82f && ground.B > .60f ? "Stone" : "Dirt";
    }

    public void Footstep(string surface, bool running)
    {
        string material = surface is "Grass" or "Dirt" or "Wood" ? surface : "Stone";
        string gait = running ? "Run" : "Walk";
        string variation = (_footstepVariant++ & 1) == 0 ? "A" : "B";
        Sound($"Foot{material}{gait}{variation}");
    }

    public void SetCamp(bool inside)
    {
        _insideCamp = inside;
        AudioStreamPlayer target = inside ? _campAmbience : _dungeonAmbience;
        if (_activeAmbience == target) return;

        _ambienceTween?.Kill();
        AudioStreamPlayer previous = _activeAmbience;
        _activeAmbience = target;
        if (!_audible || Muted)
        {
            previous.Stop();
            target.Stop();
            target.VolumeDb = -17;
            return;
        }

        target.VolumeDb = -38;
        target.Play();
        _ambienceTween = CreateTween().SetParallel(true);
        _ambienceTween.TweenProperty(target, "volume_db", -17f, 1.4f);
        _ambienceTween.TweenProperty(previous, "volume_db", -38f, 1.4f);
        _ambienceTween.Chain().TweenCallback(Callable.From(() => previous.Stop()));
    }

    public void ToggleMute()
    {
        Muted = !Muted;
        _ambienceTween?.Kill();
        if (Muted)
        {
            _campAmbience.Stop();
            _dungeonAmbience.Stop();
            foreach (var player in _effects.Values) player.Stop();
            foreach (var player in _gameplay.Values) player.Stop();
        }
        else if (_audible)
        {
            _activeAmbience.VolumeDb = -17;
            _activeAmbience.Play();
        }
        var config = new ConfigFile();
        config.SetValue("audio", "mute", Muted);
        config.Save("user://audio.cfg");
    }
}
