using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy.Application;

public enum MusicCue
{
    None, Title, Camp, Wilderness, Town, Coast, Night, Workshop,
    Catacombs, Stronghold, Caves, Necropolis, Threshold, Guardian,
}

public partial class AdventureMusic : Node
{
    private const float FadeSeconds = 1.6f;
    private const float SilenceDb = -80f;
    private readonly Dictionary<MusicCue, AudioStreamOggVorbis?> _streams = new();
    private Voice[] _voices = [];
    private bool _audible;
    private MusicCue _requested;
    private float _volume = .75f;

    private sealed class Voice(AudioStreamPlayer player)
    {
        public AudioStreamPlayer Player { get; } = player;
        public MusicCue Cue { get; set; }
        public float Gain { get; set; }
    }

    public string RequestedCue => _requested.ToString();
    public float MusicVolume => _volume;

    public override void _Ready()
    {
        bool recording = !string.IsNullOrEmpty(Engine.GetWriteMoviePath());
        _audible = AudioServer.GetDriverName() != "Dummy" || recording;
        _voices = [MakeVoice("MusicA"), MakeVoice("MusicB")];
    }

    public void Select(MusicCue cue) => _requested = cue;

    public void SetVolume(float volume)
    {
        _volume = Mathf.Clamp(volume, 0, 1);
        foreach (var voice in _voices)
        {
            ApplyVolume(voice);
            voice.Player.StreamPaused = _volume == 0;
        }
    }

    public override void _Process(double delta)
    {
        if (_requested == MusicCue.None && _voices[0].Cue == MusicCue.None && _voices[1].Cue == MusicCue.None)
            return;
        var target = ChooseVoice();
        foreach (var voice in _voices)
        {
            if (voice.Cue == MusicCue.None) continue;
            float gain = Mathf.MoveToward(voice.Gain, voice == target ? 1f : 0f, (float)delta / FadeSeconds);
            if (voice.Gain != gain)
            {
                voice.Gain = gain;
                ApplyVolume(voice);
            }
            if (gain <= 0 && voice != target) Release(voice);
        }
    }

    private Voice? ChooseVoice()
    {
        if (_requested == MusicCue.None) return null;
        var first = _voices[0];
        var second = _voices[1];
        if (first.Cue == _requested) return first;
        if (second.Cue == _requested) return second;
        var available = first.Cue == MusicCue.None ? first : second.Cue == MusicCue.None ? second : null;
        // During a third transition, free the quieter deck before loading the new cue.
        if (available is null) return first.Gain >= second.Gain ? first : second;
        if (LoadCue(_requested) is not { } stream) return null;
        available.Cue = _requested;
        available.Player.Stream = stream;
        ApplyVolume(available);
        if (_audible) available.Player.Play();
        available.Player.StreamPaused = _volume == 0;
        return available;
    }

    private AudioStreamOggVorbis? LoadCue(MusicCue cue)
    {
        if (_streams.TryGetValue(cue, out var cached)) return cached;
        string folder = cue is MusicCue.Catacombs or MusicCue.Stronghold or MusicCue.Caves or MusicCue.Necropolis
            or MusicCue.Threshold or MusicCue.Guardian ? "Dungeon" : "Surface";
        var stream = GD.Load<AudioStreamOggVorbis>($"res://Assets/Audio/Music/{folder}/{cue}.ogg");
        if (stream is not null) stream.Loop = true;
        _streams.Add(cue, stream);
        return stream;
    }

    private Voice MakeVoice(string name)
    {
        var player = new AudioStreamPlayer { Name = name, VolumeDb = SilenceDb };
        AddChild(player);
        return new Voice(player);
    }

    private void ApplyVolume(Voice voice)
    {
        float gain = _volume * Mathf.Sqrt(voice.Gain);
        voice.Player.VolumeDb = gain > .0001f ? Mathf.LinearToDb(gain) : SilenceDb;
    }

    private static void Release(Voice voice)
    {
        voice.Player.Stop();
        voice.Player.Stream = null;
        voice.Cue = MusicCue.None;
        voice.Gain = 0;
    }

    public override void _ExitTree()
    {
        foreach (var voice in _voices) Release(voice);
        _streams.Clear();
    }
}
