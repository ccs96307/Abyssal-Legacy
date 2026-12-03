using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using DiagnosticsProcess = System.Diagnostics.Process;

namespace AbyssalLegacy;

/// <summary>Opt-in ABBA profiler for the town's attached ambient shader effects.</summary>
public partial class ProceduralTownArtWalk
{
    private const double TownProfileSettleSeconds = 1.5;
    private const double TownProfileMeasureSeconds = 4.0;
    private const int TownProfileMaxFrameSamples = 16_384;
    private const int TownProfileMonitorStride = 30;
    private static readonly bool[] TownProfileAmbientSequence = [false, true, true, false, false, true, true, false];

    private bool _townProfileRunning;
    private string? _townProfilePath;
    private double _townProfilePhaseStarted;
    private double _townProfileLastFrame;
    private double _townProfileLastMonitor;
    private int _townProfilePhaseIndex;
    private int _townProfilePhaseFrameCount;
    private bool _townProfileRenderingMeasureEnabled;
    private DisplayServer.VSyncMode _townProfilePreviousVsync;
    private int _townProfilePreviousMaxFps;
    private bool _townProfilePreviousAmbient;
    private DiagnosticsProcess? _townProfileProcess;
    private Vector2 _townProfileCameraTarget;
    private List<double> _townProfileFrameMs = null!;
    private List<double> _townProfileCpuRenderMs = null!;
    private List<double> _townProfileGpuRenderMs = null!;
    private List<double> _townProfileWorkingSetBytes = null!;
    private List<object> _townProfilePhases = null!;

    /// <summary>Starts a fixed-camera, two-repeat ABBA run (ambient off/on/on/off).</summary>
    internal void BeginTownProfile(string filePath)
    {
        if (_townProfileRunning || string.IsNullOrWhiteSpace(filePath)) return;
        if (DisplayServer.GetName() == "headless")
        {
            WriteTownProfileUnavailable(filePath, "A real display is required for an uncapped frame benchmark.");
            GetTree().Quit(1);
            return;
        }

        _townProfilePath = Path.GetFullPath(filePath);
        Directory.CreateDirectory(Path.GetDirectoryName(_townProfilePath)!);
        _townProfilePreviousMaxFps = Engine.MaxFps;
        _townProfilePreviousAmbient = _motion;
        _townProfilePreviousVsync = DisplayServer.WindowGetVsyncMode();
        Engine.MaxFps = OS.GetCmdlineUserArgs().Contains("--town-60") ? 60 : 0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        _townProfileProcess = DiagnosticsProcess.GetCurrentProcess();
        _townProfileFrameMs = new List<double>(TownProfileMaxFrameSamples);
        _townProfileCpuRenderMs = new List<double>(512);
        _townProfileGpuRenderMs = new List<double>(512);
        _townProfileWorkingSetBytes = new List<double>(128);
        _townProfilePhases = new List<object>(8);
        _townProfilePhaseIndex = 0;

        Vector2 focus = FindDensestTownProfileCameraTarget();
        _studyCameraTarget = focus;
        _townProfileCameraTarget = focus;
        _cameraCenter = focus;
        UpdateCamera(1f);

        var viewportRid = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewportRid, true);
        _townProfileRenderingMeasureEnabled = true;
        _townProfileRunning = true;
        StartTownProfilePhase();
    }

    /// <summary>Called once at the end of _Process while an opt-in run is active.</summary>
    internal void TickTownProfile()
    {
        if (!_townProfileRunning) return;
        double now = Time.GetTicksUsec() / 1_000_000.0;
        double elapsed = now - _townProfilePhaseStarted;
        if (elapsed < TownProfileSettleSeconds)
        {
            _townProfileLastFrame = now;
            return;
        }

        if (_townProfilePhaseFrameCount == 0)
        {
            _townProfileLastFrame = now;
            _townProfileLastMonitor = now;
        }
        else
        {
            if (_townProfileFrameMs.Count < TownProfileMaxFrameSamples)
                _townProfileFrameMs.Add((now - _townProfileLastFrame) * 1000.0);
            if (_townProfilePhaseFrameCount % TownProfileMonitorStride == 0)
                SampleTownProfileMonitors(now);
        }
        _townProfilePhaseFrameCount++;
        _townProfileLastFrame = now;

        if (elapsed < TownProfileSettleSeconds + TownProfileMeasureSeconds) return;
        FinishTownProfilePhase();
        _townProfilePhaseIndex++;
        if (_townProfilePhaseIndex >= TownProfileAmbientSequence.Length)
        {
            FinishTownProfile();
            return;
        }
        StartTownProfilePhase();
    }

    private void StartTownProfilePhase()
    {
        bool ambientEnabled = TownProfileAmbientSequence[_townProfilePhaseIndex];
        SetAmbientMotion(ambientEnabled);
        _townProfileFrameMs.Clear();
        _townProfileCpuRenderMs.Clear();
        _townProfileGpuRenderMs.Clear();
        _townProfileWorkingSetBytes.Clear();
        _townProfilePhaseFrameCount = 0;
        _townProfilePhaseStarted = Time.GetTicksUsec() / 1_000_000.0;
        _townProfileLastFrame = _townProfilePhaseStarted;
        _townProfileLastMonitor = _townProfilePhaseStarted;
    }

    private void SampleTownProfileMonitors(double now)
    {
        var rid = GetViewport().GetViewportRid();
        double cpuMs = RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid);
        double gpuMs = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
        if (cpuMs > 0) _townProfileCpuRenderMs.Add(cpuMs);
        if (gpuMs > 0) _townProfileGpuRenderMs.Add(gpuMs);
        if (now - _townProfileLastMonitor >= 1.0 && _townProfileProcess is { HasExited: false } process)
        {
            process.Refresh();
            _townProfileWorkingSetBytes.Add(process.WorkingSet64);
            _townProfileLastMonitor = now;
        }
    }

    private void FinishTownProfilePhase()
    {
        _townProfilePhases.Add(new
        {
            order = _townProfilePhaseIndex + 1,
            repeat = _townProfilePhaseIndex / 4 + 1,
            condition = TownProfileAmbientSequence[_townProfilePhaseIndex] ? "ambient_on" : "ambient_off",
            frames = _townProfileFrameMs.Count,
            frameIntervalMs = TownProfileDistribution(_townProfileFrameMs),
            frameIntervalsOver20ms = _townProfileFrameMs.Count(value => value > 20),
            frameIntervalsOver16_67ms = _townProfileFrameMs.Count(value => value > 16.67),
            cpuRenderMs = TownProfileRenderDistribution(_townProfileCpuRenderMs),
            gpuRenderMs = TownProfileRenderDistribution(_townProfileGpuRenderMs),
            workingSetBytes = TownProfileDistribution(_townProfileWorkingSetBytes),
            drawCalls = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame),
            videoMemoryBytes = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed),
            textureMemoryBytes = Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed),
        });
    }

    private void FinishTownProfile()
    {
        int animatedVisible = 0;
        var assets = new Dictionary<string, int>(StringComparer.Ordinal);
        Rect2 viewportRect = GetViewportRect();
        foreach (var sprite in _ambient.Keys)
        {
            if (!GodotObject.IsInstanceValid(sprite) || !sprite.IsVisibleInTree()) continue;
            Rect2 screenRect = sprite.GetGlobalTransformWithCanvas() * sprite.GetRect();
            if (!screenRect.Intersects(viewportRect)) continue;
            animatedVisible++;
            string key = sprite.GetMeta("asset_key", "unknown").AsString();
            assets.TryGetValue(key, out int count);
            assets[key] = count + 1;
        }
        int cap = Engine.MaxFps;
        bool vsyncOff = DisplayServer.WindowGetVsyncMode() == DisplayServer.VSyncMode.Disabled;
        SetAmbientMotion(_townProfilePreviousAmbient);
        if (_townProfileRenderingMeasureEnabled)
        {
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), false);
            _townProfileRenderingMeasureEnabled = false;
        }
        _studyCameraTarget = null;
        Engine.MaxFps = _townProfilePreviousMaxFps;
        DisplayServer.WindowSetVsyncMode(_townProfilePreviousVsync);
        _townProfileRunning = false;
        _townProfileProcess?.Dispose();
        _townProfileProcess = null;

        // Window viewport texture dimensions can be scaled twice by canvas_items.
        // Read back once, after timing, to report physical framebuffer pixels.
        using var frame = GetViewport().GetTexture().GetImage();
        var report = new
        {
            schema = 1,
            benchmark = "town_ambient_shader_abba",
            createdUtc = DateTimeOffset.UtcNow,
            display = new
            {
                driver = DisplayServer.GetName(),
                vsyncDisabled = vsyncOff,
                maxFps = cap,
                adapterVendor = RenderingServer.GetVideoAdapterVendor(),
                adapterName = RenderingServer.GetVideoAdapterName(),
                adapterType = RenderingServer.GetVideoAdapterType().ToString(),
                adapterApiVersion = RenderingServer.GetVideoAdapterApiVersion(),
                driverInfo = OS.GetVideoAdapterDriverInfo(),
                logicalViewportPixels = new[] { (int)GetViewportRect().Size.X, (int)GetViewportRect().Size.Y },
                renderedPixels = new[] { frame.GetWidth(), frame.GetHeight() },
                windowPixels = new[] { GetWindow().Size.X, GetWindow().Size.Y },
            },
            town = new
            {
                seed = _town.Streets.Seed,
                reference = _town.IsReferenceStreet,
                cameraTargetProjected = new[] { _townProfileCameraTarget.X, _townProfileCameraTarget.Y },
                visibleAnimatedProps = animatedVisible,
                visibleAnimatedPropsByAsset = assets,
            },
            renderMetrics = new
            {
                drawCalls = "Godot Performance.RenderTotalDrawCallsInFrame (final sample of phase)",
                videoMemoryBytes = "Godot Performance.RenderVideoMemUsed (final sample of phase)",
                textureMemoryBytes = "Godot Performance.RenderTextureMemUsed (final sample of phase)",
                cpuGpuSamplingEveryFrames = TownProfileMonitorStride,
                zeroRenderTimeSamplesAreReportedAsUnsupported = true,
            },
            phases = _townProfilePhases,
        };
        File.WriteAllText(_townProfilePath!, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"TOWN_PROFILE: wrote {_townProfilePath}");
        _townProfilePath = null;
        GetTree().Quit();
    }

    public override void _ExitTree()
    {
        if (!_townProfileRunning) return;
        if (_townProfileRenderingMeasureEnabled)
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), false);
        Engine.MaxFps = _townProfilePreviousMaxFps;
        DisplayServer.WindowSetVsyncMode(_townProfilePreviousVsync);
        _townProfileProcess?.Dispose();
        _townProfileProcess = null;
        _townProfileRenderingMeasureEnabled = false;
        _townProfileRunning = false;
    }

    private Vector2 FindDensestTownProfileCameraTarget()
    {
        Vector2 fallback = TownProjection.Ground(new Vector2(_town.Streets.Width, _town.Streets.Height) * (CellPixels * .5f));
        Rect2 viewportRect = GetViewportRect();
        Vector2 best = fallback;
        int bestCount = -1;
        foreach (var candidate in _ambient.Keys)
        {
            if (!GodotObject.IsInstanceValid(candidate) || !candidate.IsVisibleInTree()) continue;
            _studyCameraTarget = candidate.Position;
            _cameraCenter = candidate.Position;
            UpdateCamera(1f);
            // Include the basin for the comparison whenever possible, so a
            // denser outer forest cannot displace the actual town square.
            int visibleCount = 0;
            foreach (var sprite in _ambient.Keys)
            {
                if (!GodotObject.IsInstanceValid(sprite) || !sprite.IsVisibleInTree()) continue;
                Rect2 screenRect = sprite.GetGlobalTransformWithCanvas() * sprite.GetRect();
                if (screenRect.Intersects(viewportRect)) visibleCount++;
                if (sprite.Name == "MarketFountain" && viewportRect.Encloses(screenRect))
                    visibleCount += _ambient.Count;
            }
            if (visibleCount > bestCount)
            {
                best = candidate.Position;
                bestCount = visibleCount;
            }
        }
        return best;
    }

    private static object TownProfileRenderDistribution(List<double> values) => values.Count == 0
        ? new { supported = false, samples = 0, median = (double?)null, p95 = (double?)null, p99 = (double?)null }
        : new { supported = true, samples = values.Count, median = (double?)Percentile(values, .50), p95 = (double?)Percentile(values, .95), p99 = (double?)Percentile(values, .99) };

    private static object TownProfileDistribution(List<double> values) => values.Count == 0
        ? new { samples = 0, median = (double?)null, p95 = (double?)null, p99 = (double?)null, mean = (double?)null }
        : new { samples = values.Count, median = (double?)Percentile(values, .50), p95 = (double?)Percentile(values, .95), p99 = (double?)Percentile(values, .99), mean = (double?)values.Average() };

    private static double Percentile(List<double> values, double percentile)
    {
        values.Sort();
        int index = (int)Math.Ceiling(percentile * values.Count) - 1;
        return values[Math.Clamp(index, 0, values.Count - 1)];
    }

    private void WriteTownProfileUnavailable(string filePath, string reason)
    {
        string output = Path.GetFullPath(filePath);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllText(output, JsonSerializer.Serialize(new { schema = 1, benchmark = "town_ambient_shader_abba", available = false, reason }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
