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
        foreach (string material in new[] { "Jewelry", "Weapon", "Armor", "Cloth", "Potion" })
        foreach (string action in new[] { "Move", "Place", "Equip" })
        {
            string name = $"Inventory{material}{action}";
            _gameplay[name] = MakePlayer(name, action == "Equip" ? -10 : -13);
        }
        _effects["WatchBell"] = MakePlayer("WatchBell", -10, MakeBell());
        _gameplay["AmberRipple"] = MakePlayer("AmberRipple", -11, MakeAmberRipple());
        _gameplay["StoneLanding"] = MakePlayer("StoneLanding", -10, MakeStoneLanding());
        _gameplay["BasiliskGaze"] = MakePlayer("BasiliskGaze", -11, MakeBasiliskGaze());
        _gameplay["TrollMend"] = MakePlayer("TrollMend", -12, MakeTrollMending(completed: false));
        _gameplay["TrollHealed"] = MakePlayer("TrollHealed", -11, MakeTrollMending(completed: true));
        _gameplay["WispLink"] = MakePlayer("WispLink", -12, MakeWispSiphon(release: false));
        _gameplay["WispDrain"] = MakePlayer("WispDrain", -10, MakeWispSiphon(release: true));
        _gameplay["HarpyFeather"] = MakePlayer("HarpyFeather", -11, MakeHarpyFeather());
        _gameplay["BurrowerDig"] = MakePlayer("BurrowerDig", -12, MakeBurrowerEarth(burst: false));
        _gameplay["BurrowerBurst"] = MakePlayer("BurrowerBurst", -11, MakeBurrowerEarth(burst: true));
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

    private static AudioStreamWav MakeBell()
    {
        const int rate = 22050;
        byte[] data = new byte[rate * 5];
        for (int i = 0; i < data.Length / 2; i++)
        {
            double t = i / (double)rate;
            double phase = Math.Tau * 392 * t;
            // Bronze bell with a low hum, a beating pair and a quick metallic strike.
            double partials = .12 * Math.Sin(.5 * phase) + .20 * Math.Sin(phase)
                + .13 * Math.Sin(1.006 * phase) + .09 * Math.Sin(1.197 * phase)
                + .19 * Math.Sin(2.01 * phase) + .13 * Math.Exp(-7*t) * Math.Sin(4.31 * phase);
            double envelope = Math.Min(1, 260*t) * Math.Exp(-1.8*t) * Math.Min(1, (2.5-t)*6);
            short sample = (short)(short.MaxValue * partials * envelope);
            data[2*i] = (byte)(sample & 255);
            data[2*i+1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Data = data, MixRate = rate, Format = AudioStreamWav.FormatEnum.Format16Bits };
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

    private static AudioStreamWav MakeAmberRipple()
    {
        const int sampleRate = 22050;
        const float duration = .34f;
        int sampleCount = (int)(sampleRate * duration);
        byte[] pcm = new byte[sampleCount * 2];
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            // A soft descending impact with a shorter mineral overtone.
            float low = MathF.Sin(MathF.Tau * (124f * t - 111f * t * t)) * .56f;
            float bright = MathF.Sin(MathF.Tau * (417f * t - 83f * t * t)) * .22f * MathF.Exp(-24f * t);
            float envelope = MathF.Min(1, t * 360f) * MathF.Exp(-10f * t) * MathF.Min(1, (duration - t) * 90f);
            short sample = (short)((low + bright) * envelope * short.MaxValue);
            pcm[i * 2] = (byte)(sample & 255);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Data = pcm, MixRate = sampleRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
    }

    private static AudioStreamWav MakeStoneLanding()
    {
        const int sampleRate = 22050;
        const float duration = .29f;
        int sampleCount = (int)(sampleRate * duration);
        byte[] pcm = new byte[sampleCount * 2];
        var grains = new Random(0x5BC5);
        float smoothedNoise = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            smoothedNoise += ((grains.NextSingle() * 2f - 1f) - smoothedNoise) * .22f;
            float impact = MathF.Sin(MathF.Tau * (87f * t - 63f * t * t)) * .55f * MathF.Exp(-17f * t);
            float grit = smoothedNoise * .43f * MathF.Exp(-23f * t);
            float envelope = MathF.Min(1f, t * 650f) * MathF.Min(1f, (duration - t) * 120f);
            short sample = (short)((impact + grit) * envelope * short.MaxValue);
            pcm[i * 2] = (byte)(sample & 255);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Data = pcm, MixRate = sampleRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
    }

    private static AudioStreamWav MakeBasiliskGaze()
    {
        const int sampleRate = 22050;
        const float duration = .40f;
        int sampleCount = (int)(sampleRate * duration);
        byte[] pcm = new byte[sampleCount * 2];
        var grains = new Random(0xBA51);
        float lastGrain = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float grain = grains.NextSingle() * 2f - 1f;
            float hiss = (grain - lastGrain) * .12f;
            lastGrain = grain;
            float resonance = MathF.Sin(MathF.Tau * (178f * t + 63f * t * t)) * .14f;
            float envelope = MathF.Min(1f, t * 35f) * (1f - t / duration);
            short sample = (short)((hiss + resonance) * envelope * short.MaxValue);
            pcm[i * 2] = (byte)(sample & 255);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Data = pcm, MixRate = sampleRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
    }

    private static AudioStreamWav MakeTrollMending(bool completed)
    {
        const int sampleRate = 22050;
        float duration = completed ? .37f : .63f;
        int sampleCount = (int)(sampleRate * duration);
        byte[] pcm = new byte[sampleCount * 2];
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float pitch = (completed ? 192f : 79f) * t + 22f * t * t;
            float rumble = MathF.Sin(MathF.Tau * pitch);
            float overtone = MathF.Sin(MathF.Tau * pitch * (completed ? 1.5f : 2.03f));
            float envelope = MathF.Min(1f, t * 38f) * MathF.Pow(1f - t / duration, 1.35f);
            short sample = (short)((rumble * .36f + overtone * .19f) * envelope * short.MaxValue);
            pcm[i * 2] = (byte)(sample & 255);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Data = pcm, MixRate = sampleRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
    }

    private static AudioStreamWav MakeWispSiphon(bool release)
    {
        const int sampleRate = 22050;
        float duration = release ? .26f : .52f;
        int sampleCount = (int)(sampleRate * duration);
        byte[] pcm = new byte[sampleCount * 2];
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float pitch = release ? 510f * t - 380f * t * t : 247f * t + 155f * t * t;
            float glint = MathF.Sin(MathF.Tau * pitch * 1.51f) * .16f;
            float fundamental = MathF.Sin(MathF.Tau * pitch) * .33f;
            float envelope = MathF.Min(1f, t * (release ? 175f : 25f)) * MathF.Pow(1f - t / duration, 1.5f);
            short sample = (short)((fundamental + glint) * envelope * short.MaxValue);
            pcm[i * 2] = (byte)(sample & 255);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Data = pcm, MixRate = sampleRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
    }

    private static AudioStreamWav MakeHarpyFeather()
    {
        const int sampleRate = 22050;
        const float duration = .23f;
        int sampleCount = (int)(sampleRate * duration);
        byte[] pcm = new byte[sampleCount * 2];
        var grains = new Random(0x7AD1);
        float last = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float grain = grains.NextSingle() * 2f - 1f;
            float rush = (grain - last) * .16f;
            last += (grain - last) * .4f;
            float pitch = 790f * t - 1150f * t * t;
            float whistle = MathF.Sin(MathF.Tau * pitch) * .28f;
            float envelope = MathF.Min(1f, t * 160f) * MathF.Pow(1f - t / duration, 1.7f);
            short sample = (short)((rush + whistle) * envelope * short.MaxValue);
            pcm[i * 2] = (byte)(sample & 255);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Data = pcm, MixRate = sampleRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
    }

    private static AudioStreamWav MakeBurrowerEarth(bool burst)
    {
        const int sampleRate = 22050;
        float time = burst ? .21f : .44f;
        int sampleCount = (int)(sampleRate * time);
        var pcm = new byte[sampleCount * 2];
        var grain = new Random(burst ? 0x18CA : 0x32DB);
        float looseSoil = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            looseSoil += (grain.NextSingle() * 2f - 1f - looseSoil) * (burst ? .33f : .10f);
            float pitch = burst ? 114f * t - 167f * t * t : 62f * t - 26f * t * t;
            float body = MathF.Sin(MathF.Tau * pitch) * (burst ? .34f : .26f);
            float envelope = MathF.Min(1f, t * (burst ? 240f : 22f)) * MathF.Pow(1f - t / time, burst ? 2f : 1.2f);
            short sample = (short)((looseSoil * .32f + body) * envelope * short.MaxValue);
            pcm[i * 2] = (byte)(sample & 255);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 255);
        }
        return new AudioStreamWav { Data = pcm, MixRate = sampleRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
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
