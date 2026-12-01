using Godot;
using System;
using System.IO;
using System.Linq;

namespace AbyssalLegacy.Persistence;

/// <summary>Connects Main's snapshot event to the atomic store and optionally hydrates Main on scene startup.</summary>
[GlobalClass]
public partial class WorldPersistenceBridge : Node
{
    [Export] public NodePath MainPath { get; set; } = new("..");
    [Export] public string SaveSlot { get; set; } = "autosave";
    [Export] public bool RestoreOnReady { get; set; } = true;
    [Export] public bool SaveOnExit { get; set; } = true;

    public WorldLoadStatus LastLoadStatus { get; private set; } = WorldLoadStatus.NotFound;
    public string LastError { get; private set; } = string.Empty;
    public WorldRecord? CurrentRecord => _currentRecord;

    public long GetCurrentRevision() => _currentRecord?.Revision ?? 0;
    public int GetLastLoadStatus() => (int)LastLoadStatus;
    public string GetLastError() => LastError;

    private Main? _main;
    private AtomicWorldStore? _store;
    private WorldRecord? _currentRecord;
    private string? _testPathOverride;
    private string? _migrationSourceOverride;
    private string? _migrationDestinationOverride;

    public override void _Ready()
    {
        if (SwordReferenceCamp.Requested) return;
        var launchArgs = OS.GetCmdlineUserArgs();
        if (launchArgs.Contains("--climate-world")) SaveSlot = "climate-world";
        else if (launchArgs.Contains("--large-world")) SaveSlot = "large-world";
        _main = GetNodeOrNull<Main>(MainPath) ?? GetParent() as Main;
        if (_testPathOverride is null || _migrationSourceOverride is not null) MigrateBrandedUserData();
        InitializeStore();
        if (_main is not null) _main.SnapshotRequested += OnSnapshotRequested;
        if (RestoreOnReady) Callable.From(RestoreDeferred).CallDeferred();
    }

    public override void _ExitTree()
    {
        if (_main is not null)
        {
            _main.SnapshotRequested -= OnSnapshotRequested;
            if (SaveOnExit && _main.HasStarted && GodotObject.IsInstanceValid(_main))
                SaveSnapshot(_main.CaptureSnapshot());
        }
    }

    /// <summary>Called by Main.SnapshotRequested and available to test harnesses.</summary>
    public bool SaveSnapshot(Godot.Collections.Dictionary snapshot)
    {
        try
        {
            EnsureStore();
            var incomingWorldId = StringValue(snapshot, "world_id");
            var worldId = PersistentIds.IsValid(incomingWorldId) ? incomingWorldId : _currentRecord?.WorldId;
            var revision = _currentRecord?.Revision ?? 0;
            var record = MainSnapshotAdapter.FromMainSnapshot(snapshot, worldId, revision);
            if (_currentRecord is not null && _currentRecord.Seed != record.Seed)
                throw new SaveConflictException("The active session seed changed while using this save slot. Choose or create a distinct world slot.");
            _currentRecord = _store!.Save(record);
            LastError = string.Empty;
            return true;
        }
        catch (Exception ex) when (ex is InvalidWorldRecordException or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            LastError = ex.Message;
            GD.PushWarning($"Abyssal Legacy autosave rejected: {LastError}");
            return false;
        }
    }

    /// <summary>Load/validate the autosave and return Main's full dictionary contract; never starts a game by itself.</summary>
    public Godot.Collections.Dictionary? LoadSnapshot()
    {
        try
        {
            EnsureStore();
            var result = _store!.Load();
            LastLoadStatus = result.Status;
            if (!result.Success)
            {
                LastError = string.Join(" | ", result.Diagnostics);
                return null;
            }
            _currentRecord = result.Record;
            LastError = string.Join(" | ", result.Diagnostics);
            return MainSnapshotAdapter.ToMainSnapshot(_currentRecord!);
        }
        catch (Exception ex) when (ex is InvalidWorldRecordException or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            LastError = ex.Message;
            return null;
        }
    }

    /// <summary>Load the persisted record and pass the complete snapshot through Main.RestoreSnapshot.</summary>
    public bool RestoreFromDisk()
    {
        var snapshot = LoadSnapshot();
        if (snapshot is null) return false;
        if (_main is null)
        {
            _main = GetNodeOrNull<Main>(MainPath) ?? GetParent() as Main;
            if (_main is null) { LastError = "No Main node is configured; snapshot loaded but not applied."; return false; }
        }
        _main.RestoreSnapshot(snapshot);
        return true;
    }

    /// <summary>Isolated path override for a test harness; must be called before SaveSnapshot/LoadSnapshot.</summary>
    public void SetSavePathOverride(string absolutePath)
    {
        if (string.IsNullOrWhiteSpace(absolutePath)) throw new ArgumentException("Absolute save path is required.", nameof(absolutePath));
        _testPathOverride = Path.GetFullPath(absolutePath);
        _store = new AtomicWorldStore(_testPathOverride);
        _currentRecord = null;
    }

    /// <summary>Isolated migration roots for process smoke tests. Set before the node enters the tree.</summary>
    public void SetMigrationPathOverridesForTests(string oldRoot, string newRoot)
    {
        _migrationSourceOverride = Path.GetFullPath(oldRoot);
        _migrationDestinationOverride = Path.GetFullPath(newRoot);
    }

    private void MigrateBrandedUserData()
    {
        string current = ProjectSettings.GlobalizePath("user://");
        string destination = _migrationDestinationOverride ?? current;
        string source = _migrationSourceOverride ?? Path.Combine(Directory.GetParent(current.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.FullName ?? current, "Project Abyssal Legacy");
        if (!Directory.Exists(source) || string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase)) return;

        CopyIfMissing(Path.Combine(source, "settings.cfg"), Path.Combine(destination, "settings.cfg"));
        CopyIfMissing(Path.Combine(source, "audio.cfg"), Path.Combine(destination, "audio.cfg"));

        string oldSlot = Path.Combine(source, "saves", "abyssal-legacy", SafeSlot());
        string newSlot = Path.Combine(destination, "saves", "abyssal-legacy", SafeSlot());
        string[] suffixes = { "", ".tmp", ".bak", ".bak.tmp", ".restore.tmp" };
        if (!suffixes.Any(suffix => File.Exists(Path.Combine(oldSlot, "world.json") + suffix))) return;
        // Publish the entire recovery set as one directory rename. An existing destination
        // (including a newer staged/backup-only slot) is user data and always wins.
        if (Directory.Exists(newSlot) || suffixes.Any(suffix => File.Exists(Path.Combine(newSlot, "world.json") + suffix))) return;
        string? parent = Path.GetDirectoryName(newSlot);
        if (parent is null) return;
        string staging = newSlot + ".migration-" + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(parent);
            Directory.CreateDirectory(staging);
            foreach (string suffix in suffixes)
            {
                string from = Path.Combine(oldSlot, "world.json") + suffix;
                if (File.Exists(from)) File.Copy(from, Path.Combine(staging, "world.json") + suffix, false);
            }
            Directory.Move(staging, newSlot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            GD.PushWarning($"Abyssal Legacy legacy save migration skipped: {ex.Message}");
            if (Directory.Exists(staging))
                try { Directory.Delete(staging, true); } catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
        }
    }

    private string SafeSlot()
    {
        string slot = Path.GetFileName(SaveSlot.Trim());
        return string.IsNullOrWhiteSpace(slot) || slot is "." or ".." ? "autosave" : slot;
    }

    private static void CopyIfMissing(string source, string destination)
    {
        if (!File.Exists(source) || File.Exists(destination)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination, false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            GD.PushWarning($"Abyssal Legacy legacy config migration skipped: {ex.Message}");
        }
    }

    public bool HasUsableSave()
    {
        EnsureStore();
        var result = _store!.Load();
        LastLoadStatus = result.Status;
        LastError = string.Join(" | ", result.Diagnostics);
        return result.Success;
    }

    private void OnSnapshotRequested(Godot.Collections.Dictionary snapshot) => SaveSnapshot(snapshot);

    private void RestoreDeferred()
    {
        // A child node's _Ready runs before Main._Ready. Deferring lets Main construct its title/UI first.
        if (_main is not null && !_main.HasStarted) RestoreFromDisk();
    }

    private void InitializeStore()
    {
        if (!string.IsNullOrWhiteSpace(_testPathOverride)) { _store = new AtomicWorldStore(_testPathOverride); return; }
        string root = _migrationDestinationOverride is not null
            ? Path.Combine(_migrationDestinationOverride, "saves", "abyssal-legacy", SafeSlot())
            : ProjectSettings.GlobalizePath($"user://saves/abyssal-legacy/{SafeSlot()}");
        _store = new AtomicWorldStore(Path.Combine(root, "world.json"));
    }

    private void EnsureStore()
    {
        if (_store is null) InitializeStore();
    }

    private static string StringValue(Godot.Collections.Dictionary d, string key)
    {
        if (!d.ContainsKey(key)) return string.Empty;
        var value = d[key];
        return value.VariantType == Variant.Type.String ? value.AsString() : string.Empty;
    }
}
