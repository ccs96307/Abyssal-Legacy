using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AbyssalLegacy.Persistence;

public enum WorldLoadStatus { NotFound, Loaded, Recovered, Corrupt, UnsupportedVersion }

public sealed class WorldLoadResult
{
    public WorldLoadStatus Status { get; }
    public WorldRecord? Record { get; }
    public string? RecoveredFrom { get; }
    public IReadOnlyList<string> Diagnostics { get; }
    public bool Success => Record is not null && Status is WorldLoadStatus.Loaded or WorldLoadStatus.Recovered;

    internal WorldLoadResult(WorldLoadStatus status, WorldRecord? record, string? recoveredFrom, IReadOnlyList<string> diagnostics)
    {
        Status = status;
        Record = record;
        RecoveredFrom = recoveredFrom;
        Diagnostics = diagnostics;
    }
}

/// <summary>
/// Versioned, validated, single-file world snapshots with same-directory atomic replacement and backup recovery.
/// Use one instance per save slot. No Godot scene/node types enter the persistence model.
/// </summary>
public sealed class AtomicWorldStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    private readonly object _gate = new();
    private readonly string _primaryPath;
    private readonly string _temporaryPath;
    private readonly string _backupPath;
    private readonly string _backupTemporaryPath;

    public string PrimaryPath => _primaryPath;
    public string TemporaryPath => _temporaryPath;
    public string BackupPath => _backupPath;

    public AtomicWorldStore(string primaryPath)
    {
        if (string.IsNullOrWhiteSpace(primaryPath)) throw new ArgumentException("Save path is required.", nameof(primaryPath));
        _primaryPath = Path.GetFullPath(primaryPath);
        _temporaryPath = _primaryPath + ".tmp";
        _backupPath = _primaryPath + ".bak";
        _backupTemporaryPath = _backupPath + ".tmp";
    }

    /// <summary>
    /// Write the complete snapshot to a same-directory staging file, flush it to disk, read/validate it,
    /// rotate a verified primary to backup, then atomically replace the primary. Caller state is not mutated.
    /// </summary>
    public WorldRecord Save(WorldRecord snapshot) => SaveCore(snapshot, copy: true);

    // Only for the bridge's freshly adapted record. It transfers exclusive
    // ownership and discards the record on failure. Disk verification stays
    // identical to Save, which still isolates caller-owned objects.
    internal WorldRecord SaveOwned(WorldRecord record) => SaveCore(record, copy: false);

    private WorldRecord SaveCore(WorldRecord snapshot, bool copy)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_primaryPath)!);
            var primaryBeforeWrite = File.Exists(_primaryPath) ? ReadCandidate(_primaryPath) : null;
            if (primaryBeforeWrite?.Failure is UnsupportedWorldVersionException future)
                throw new UnsupportedWorldVersionException(future.FoundVersion, future.SupportedVersion);
            if (primaryBeforeWrite is { Record: null })
            {
                var temp = File.Exists(_temporaryPath) ? ReadCandidate(_temporaryPath) : null;
                if (temp?.Record is not null) { PromoteTemporary(); primaryBeforeWrite = temp; }
                else
                {
                    var backup = File.Exists(_backupPath) ? ReadCandidate(_backupPath) : null;
                    if (backup?.Record is not null) { PromoteBackup(); primaryBeforeWrite = backup; }
                    else throw new IOException("An existing save is corrupt and no verified recovery copy exists; refusing to overwrite it.", primaryBeforeWrite.Failure);
                }
            }
            else if (primaryBeforeWrite is null)
            {
                var temp = File.Exists(_temporaryPath) ? ReadCandidate(_temporaryPath) : null;
                if (temp?.Failure is UnsupportedWorldVersionException tempFuture)
                    throw new UnsupportedWorldVersionException(tempFuture.FoundVersion, tempFuture.SupportedVersion);
                if (temp?.Record is not null) { PromoteTemporary(); primaryBeforeWrite = temp; }
                else if (File.Exists(_backupPath))
                {
                    var backup = ReadCandidate(_backupPath);
                    if (backup.Failure is UnsupportedWorldVersionException backupFuture)
                        throw new UnsupportedWorldVersionException(backupFuture.FoundVersion, backupFuture.SupportedVersion);
                    if (backup.Record is not null) { PromoteBackup(); primaryBeforeWrite = backup; }
                }
            }

            var record = copy ? DeepClone(snapshot) : snapshot;
            record = WorldRecordMigrator.Migrate(record);
            if (primaryBeforeWrite?.Record is { } previous)
            {
                if (!string.Equals(previous.WorldId, record.WorldId, StringComparison.Ordinal))
                    throw new SaveConflictException("The slot contains a different WorldId; refusing to replace another world.");
                if (record.Revision != previous.Revision)
                    throw new SaveConflictException($"Stale world snapshot revision {record.Revision}; disk is at revision {previous.Revision}.");
                record.Revision = checked(previous.Revision + 1);
            }
            else
            {
                if (record.Revision != 0)
                    throw new SaveConflictException($"A new slot must start at revision 0, received {record.Revision}.");
                record.Revision = 1;
            }
            record.SavedUtc = DateTimeOffset.UtcNow;
            WorldRecordValidator.ThrowIfInvalid(record);

            var bytes = JsonSerializer.SerializeToUtf8Bytes(record, SerializerOptions);
            WriteDurably(_temporaryPath, bytes);
            var staged = ReadCandidate(_temporaryPath);
            if (staged.Record is null)
            {
                TryDelete(_temporaryPath);
                throw new IOException("Staged world save failed its read-back verification.", staged.Failure);
            }

            if (primaryBeforeWrite?.Record is not null)
            {
                WriteDurably(_backupTemporaryPath, File.ReadAllBytes(_primaryPath));
                File.Move(_backupTemporaryPath, _backupPath, overwrite: true);
            }
            File.Move(_temporaryPath, _primaryPath, overwrite: true);
            return record;
        }
    }

    /// <summary>
    /// Apply a multi-entity workflow to an isolated copy, validate it, then atomically commit it as one revision.
    /// Use this for death, grave recovery, item transfer, resurrection, and floor regeneration transactions.
    /// </summary>
    public WorldRecord Commit(WorldRecord current, Action<WorldRecord> transaction)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(transaction);
        var candidate = DeepClone(current);
        var expectedRevision = candidate.Revision;
        var expectedWorldId = candidate.WorldId;
        transaction(candidate);
        if (candidate.Revision != expectedRevision || !string.Equals(candidate.WorldId, expectedWorldId, StringComparison.Ordinal))
            throw new SaveConflictException("A transaction cannot change the world ID or save revision.");
        return Save(candidate);
    }

    /// <summary>Load the committed primary; if missing or corrupt, prefer a complete staged write then the last verified backup.</summary>
    public WorldLoadResult Load()
    {
        lock (_gate)
        {
            var diagnostics = new List<string>();
            var existed = File.Exists(_primaryPath) || File.Exists(_temporaryPath) || File.Exists(_backupPath);
            var primary = File.Exists(_primaryPath) ? ReadCandidate(_primaryPath) : null;
            if (primary?.Record is not null)
                return new(WorldLoadStatus.Loaded, primary.Record, null, diagnostics);
            if (primary?.Failure is UnsupportedWorldVersionException future)
            {
                diagnostics.Add($"Primary save schema {future.FoundVersion} is newer than supported {future.SupportedVersion}; it was left untouched.");
                return new(WorldLoadStatus.UnsupportedVersion, null, null, diagnostics);
            }
            if (primary?.Failure is not null) diagnostics.Add($"Primary save rejected: {primary.Failure.Message}");

            var temporary = File.Exists(_temporaryPath) ? ReadCandidate(_temporaryPath) : null;
            if (temporary?.Record is not null)
            {
                try { PromoteTemporary(); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    diagnostics.Add($"The staged snapshot is usable, but primary replacement could not complete: {ex.Message}");
                }
                diagnostics.Add("Recovered a fully written staged snapshot left by an interrupted replacement.");
                return new(WorldLoadStatus.Recovered, temporary.Record, _temporaryPath, diagnostics);
            }
            if (temporary?.Failure is UnsupportedWorldVersionException tempFuture)
            {
                diagnostics.Add($"Temporary save schema {tempFuture.FoundVersion} is newer than supported {tempFuture.SupportedVersion}.");
                return new(WorldLoadStatus.UnsupportedVersion, null, null, diagnostics);
            }
            if (temporary?.Failure is not null) diagnostics.Add($"Temporary save rejected: {temporary.Failure.Message}");

            var backup = File.Exists(_backupPath) ? ReadCandidate(_backupPath) : null;
            if (backup?.Record is not null)
            {
                try { PromoteBackup(); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    diagnostics.Add($"The backup is usable, but primary restoration could not complete: {ex.Message}");
                }
                diagnostics.Add("Recovered the most recent verified backup.");
                return new(WorldLoadStatus.Recovered, backup.Record, _backupPath, diagnostics);
            }
            if (backup?.Failure is UnsupportedWorldVersionException backupFuture)
            {
                diagnostics.Add($"Backup schema {backupFuture.FoundVersion} is newer than supported {backupFuture.SupportedVersion}.");
                return new(WorldLoadStatus.UnsupportedVersion, null, null, diagnostics);
            }
            if (backup?.Failure is not null) diagnostics.Add($"Backup rejected: {backup.Failure.Message}");
            return new(existed ? WorldLoadStatus.Corrupt : WorldLoadStatus.NotFound, null, null, diagnostics);
        }
    }

    private void PromoteTemporary() => File.Move(_temporaryPath, _primaryPath, overwrite: true);

    private void PromoteBackup()
    {
        var restorePath = _primaryPath + ".restore.tmp";
        WriteDurably(restorePath, File.ReadAllBytes(_backupPath));
        File.Move(restorePath, _primaryPath, overwrite: true);
    }

    private static void WriteDurably(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None,
            bufferSize: 64 * 1024, options: FileOptions.WriteThrough);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush(flushToDisk: true);
    }

    private static CandidateRead ReadCandidate(string path)
    {
        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            var record = JsonSerializer.Deserialize<WorldRecord>(json, SerializerOptions)
                ?? throw new JsonException("Save document was JSON null.");
            record = WorldRecordMigrator.Migrate(record);
            WorldRecordValidator.ThrowIfInvalid(record);
            return new(record, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidWorldRecordException or UnsupportedWorldVersionException or InvalidOperationException or FormatException or ArgumentException)
        {
            return new(null, ex);
        }
    }

    private static WorldRecord DeepClone(WorldRecord source)
    {
        var json = JsonSerializer.Serialize(source, SerializerOptions);
        return JsonSerializer.Deserialize<WorldRecord>(json, SerializerOptions)
            ?? throw new InvalidOperationException("Could not clone world snapshot.");
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private sealed record CandidateRead(WorldRecord? Record, Exception? Failure);
}

public sealed class SaveConflictException : InvalidOperationException
{
    public SaveConflictException(string message) : base(message) { }
}
