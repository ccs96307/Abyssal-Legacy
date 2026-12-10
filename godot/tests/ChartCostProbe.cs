using System;
using System.Diagnostics;
using System.Security.Cryptography;
using AbyssalLegacy;
using Godot;

namespace AbyssalLegacy.Tests;

/// <summary>Reproducible isolated timing for first world-map terrain and fog builds.</summary>
public partial class ChartCostProbe : RefCounted
{
    private static readonly (int Seed, string Hash)[] ReferenceHashes =
    [
        (20261205, "B2D8008676B1EF9E"),
        (19371, "B26E8D5266170B42"),
        (330059, "437438465E9AED30"),
        (917, "3237CC5CCD75D14C"),
    ];

    public string Run()
    {
        foreach (var (seed, expectedHash) in ReferenceHashes)
        {
            var timer = Stopwatch.StartNew();
            var world = OverworldState.Create(seed);
            timer.Stop();
            double worldMs = timer.Elapsed.TotalMilliseconds;

            timer.Restart();
            var chart = SurfaceChart.For(world);
            timer.Stop();
            double terrainMs = timer.Elapsed.TotalMilliseconds;

            timer.Restart();
            var fog = chart.GetFog();
            timer.Stop();
            double fogMs = timer.Elapsed.TotalMilliseconds;

            timer.Restart();
            var warmChart = SurfaceChart.For(world);
            var warmFog = warmChart.GetFog();
            timer.Stop();
            double warmMs = timer.Elapsed.TotalMilliseconds;
            string hash = Convert.ToHexString(SHA256.HashData(chart.Terrain.GetImage().GetData()))[..16];
            GD.Print($"CHART_BENCH seed={seed} world_ms={worldMs:F1} terrain_ms={terrainMs:F1} fog_ms={fogMs:F1} warm_ms={warmMs:F3} pixels={chart.Terrain.GetWidth() * chart.Terrain.GetHeight()} terrain_sha256={hash}");
            if (hash != expectedHash) return $"FAIL: seed {seed} terrain changed; expected {expectedHash}, got {hash}";
        }
        return "PASS: chart timings and original terrain hashes";
    }
}
