using Godot;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AbyssalLegacy;

/// <summary>A non-rendering creative-settlement grid and its independent durable state.</summary>
public sealed partial class CreativeTownLayout
{
    public const int CurrentSaveVersion = 1;
    public const string DefaultSavePath = "user://creative-town.json";
    public const string WheatCropId = "wheat_crop";
    public const string BeanCropId = "bean_crop";
    public const double CropFirstStageSeconds = 6d;
    public const double CropRipeSeconds = 15d;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };
    private static readonly HashSet<string> CompletedFloorIds = new(StringComparer.Ordinal)
    {
        "oak_boards_east_west",
        "oak_boards_north_south",
        "weathered_boards_east_west",
        "weathered_boards_north_south",
        "end_grain_floor",
        "limestone_paving",
    };

    public Vector2I Size { get; }
    public Dictionary<Vector2I, string> Surfaces { get; } = new();
    /// <summary>Fixture anchors map to full placement records; footprints are resolved by At.</summary>
    public Dictionary<Vector2I, CreativeTownPlacement> Fixtures { get; } = new();
    public Dictionary<string, int> HarvestTotals { get; } = new(StringComparer.Ordinal)
    {
        [WheatCropId] = 0,
        [BeanCropId] = 0,
    };
    private readonly Dictionary<Vector2I, double> _cropAgesSeconds = new();
    private readonly Dictionary<Vector2I, CreativeTownResidenceLink> _residenceLinks = new();
    private readonly ReadOnlyDictionary<Vector2I, CreativeTownResidenceLink> _readOnlyResidenceLinks;
    private int _housingRevision;
    private int _housingIndexRevision = -1;
    private readonly Dictionary<Vector2I, CreativeTownHouse> _houseByCell = new();
    private readonly Dictionary<Vector2I, CreativeTownRoom> _roomByCell = new();
    private readonly Dictionary<Vector2I, CreativeTownBedroom> _bedroomByCell = new();
    public IReadOnlyDictionary<Vector2I, CreativeTownResidenceLink> ResidenceLinks => _readOnlyResidenceLinks;
    public double TownClockHours { get; private set; } = 17.5d;
    public int TownDay { get; private set; } = 1;

    public static bool IsCrop(string? id) => id is WheatCropId or BeanCropId;
    public static bool IsCropSoil(string? id) => id is "tilled_soil" or "damp_earth";
    public bool HasGrowingCrops => _cropAgesSeconds.Values.Any(age => age < CropRipeSeconds);

    /// <summary>Age in simulated gameplay seconds. Missing or non-crop anchors report zero.</summary>
    public double CropAgeSeconds(Vector2I anchor) => _cropAgesSeconds.TryGetValue(anchor, out double age) ? age : 0d;

    /// <returns>0 for seedling, 1 for growing, 2 for ripe, or -1 if there is no crop at the anchor.</returns>
    public int CropStage(Vector2I anchor)
    {
        if (!Fixtures.TryGetValue(anchor, out var crop) || !IsCrop(crop.Id)) return -1;
        double age = CropAgeSeconds(anchor);
        return age < CropFirstStageSeconds ? 0 : age < CropRipeSeconds ? 1 : 2;
    }

    /// <summary>Advance every living crop and report only anchors whose visible growth stage changed.</summary>
    public IReadOnlyDictionary<Vector2I, int> AdvanceCrops(double elapsedSeconds)
    {
        var changed = new Dictionary<Vector2I, int>();
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0d) return changed;
        foreach (var placement in Fixtures.Values)
        {
            if (!_cropAgesSeconds.TryGetValue(placement.Anchor, out double age) || age >= CropRipeSeconds) continue;
            int oldStage = CropStage(placement.Anchor);
            _cropAgesSeconds[placement.Anchor] = Math.Min(CropRipeSeconds, age + elapsedSeconds);
            int newStage = CropStage(placement.Anchor);
            if (newStage != oldStage) changed[placement.Anchor] = newStage;
        }
        return changed;
    }

    /// <summary>Harvest a ripe crop, removing its footprint and recording one item for its species.</summary>
    public bool TryHarvest(Vector2I anchor)
    {
        if (!Fixtures.TryGetValue(anchor, out var crop) || !IsCrop(crop.Id) || CropStage(anchor) < 2) return false;
        if (!HarvestTotals.TryGetValue(crop.Id, out int total) || total == int.MaxValue) return false;
        Fixtures.Remove(anchor);
        _cropAgesSeconds.Remove(anchor);
        HarvestTotals[crop.Id] = total + 1;
        return true;
    }

    public static bool IsCompletedFloor(string? surfaceId) =>
        surfaceId is not null && CompletedFloorIds.Contains(surfaceId);

    public CreativeTownLayout(Vector2I size)
    {
        if (size.X <= 0 || size.Y <= 0) throw new ArgumentOutOfRangeException(nameof(size), "Town dimensions must be positive.");
        Size = size;
        _readOnlyResidenceLinks = new ReadOnlyDictionary<Vector2I, CreativeTownResidenceLink>(_residenceLinks);
    }

    /// <summary>Set the 24-hour town clock; 24 wraps to midnight (0).</summary>
    public bool TrySetTownClockHours(double hours)
    {
        if (!double.IsFinite(hours) || hours < 0d || hours > 24d) return false;
        TownClockHours = hours >= 24d ? 0d : hours;
        return true;
    }

    internal void AdvanceTownClock(double elapsedHours)
    {
        if (!double.IsFinite(elapsedHours) || elapsedHours <= 0d) return;
        double hours = TownClockHours + elapsedHours;
        TownDay = (int)Math.Min(int.MaxValue, TownDay + Math.Floor(hours / 24d));
        TownClockHours = hours % 24d;
    }

    /// <summary>Return a valid enclosed bedroom containing the tile, or null if any requirement is missing.</summary>
    public CreativeTownBedroom? FindBedroom(Vector2I cell)
    {
        EnsureHousingIndex();
        return _bedroomByCell.GetValueOrDefault(cell);
    }

    public bool IsBedroom(Vector2I cell) => FindBedroom(cell) is not null;

    /// <summary>Return the whole enclosed house containing any interior tile, including halls.</summary>
    public CreativeTownHouse? FindHouse(Vector2I anyInteriorCell)
    {
        EnsureHousingIndex();
        return _houseByCell.GetValueOrDefault(anyInteriorCell);
    }

    /// <summary>Choose a room-level bedroom in the target room, or the nearest bedroom in its house.</summary>
    public CreativeTownBedroom? FindBedroomForResidence(Vector2I target)
    {
        EnsureHousingIndex();
        if (_bedroomByCell.TryGetValue(target, out var targetBedroom)) return targetBedroom;
        if (!_houseByCell.TryGetValue(target, out var house) || house.Bedrooms.Count == 0) return null;
        return house.Bedrooms
            .OrderBy(bedroom => bedroom.Cells.Min(cell => ManhattanDistance(target, cell)))
            .ThenBy(bedroom => bedroom.Cells.Min(cell => cell.Y))
            .ThenBy(bedroom => bedroom.Cells.Min(cell => cell.X))
            .First();
    }

    /// <summary>Link a placed house sign to an interior cell, or pass null to unlink it.</summary>
    public bool TryLinkSign(Vector2I signAnchor, Vector2I? interiorTarget)
    {
        if (interiorTarget is null) return _residenceLinks.Remove(signAnchor);
        if (!IsHouseSign(signAnchor) || interiorTarget.Value == signAnchor) return false;
        var house = FindHouse(interiorTarget.Value);
        if (house is null || house.Unfloored.Count != 0 || house.Bedrooms.Count == 0) return false;
        foreach (var (otherSign, link) in _residenceLinks)
        {
            if (otherSign == signAnchor) continue;
            var otherHouse = FindHouse(link.InteriorTarget);
            if (otherHouse is not null && SameHouse(house, otherHouse)) return false;
        }
        if (_residenceLinks.TryGetValue(signAnchor, out var existing))
            _residenceLinks[signAnchor] = existing with { InteriorTarget = interiorTarget.Value };
        else
            _residenceLinks[signAnchor] = new CreativeTownResidenceLink(signAnchor, interiorTarget.Value, null);
        return true;
    }

    /// <summary>Assign one unique resident to a valid linked residence, or pass null to unassign.</summary>
    public bool TryAssignResident(Vector2I signAnchor, string? npcId)
    {
        if (!_residenceLinks.TryGetValue(signAnchor, out var link)) return false;
        if (npcId is null)
        {
            _residenceLinks[signAnchor] = link with { NpcId = null };
            return true;
        }
        if (!IsValidNpcId(npcId) || GetValidResidence(signAnchor) is null) return false;
        if (_residenceLinks.Any(pair => pair.Key != signAnchor && string.Equals(pair.Value.NpcId, npcId, StringComparison.Ordinal)))
            return false;
        _residenceLinks[signAnchor] = link with { NpcId = npcId };
        return true;
    }

    public CreativeTownResidenceLink? GetResidenceLink(Vector2I signAnchor) =>
        _residenceLinks.TryGetValue(signAnchor, out var link) ? link : null;

    /// <summary>Returns the sign link only while the sign and its linked bedroom remain valid.</summary>
    public CreativeTownResidenceLink? GetValidResidence(Vector2I signAnchor)
    {
        if (!_residenceLinks.TryGetValue(signAnchor, out var link) || !IsHouseSign(signAnchor)) return null;
        var house = FindHouse(link.InteriorTarget);
        if (house is null || house.Unfloored.Count != 0 || house.Bedrooms.Count == 0) return null;
        foreach (var (otherSign, otherLink) in _residenceLinks)
        {
            if (otherSign == signAnchor) continue;
            if (otherLink.NpcId is not null && string.Equals(otherLink.NpcId, link.NpcId, StringComparison.Ordinal)) return null;
            var otherHouse = FindHouse(otherLink.InteriorTarget);
            if (otherHouse is not null && SameHouse(house, otherHouse)) return null;
        }
        return link;
    }

    public IReadOnlyList<CreativeTownResidenceLink> GetValidResidences() =>
        _residenceLinks.Keys.OrderBy(anchor => anchor.Y).ThenBy(anchor => anchor.X)
            .Select(GetValidResidence).Where(link => link is not null).Cast<CreativeTownResidenceLink>().ToArray();

    /// <summary>Read surface and fixture occupancy at one tile; null is returned outside the map.</summary>
    public CreativeTownCell? At(Vector2I cell)
    {
        if (!Contains(cell)) return null;
        CreativeTownPlacement? fixture = null;
        Vector2I? anchor = null;
        foreach (var (fixtureAnchor, placement) in Fixtures)
        {
            if (!Footprint(placement).Contains(cell)) continue;
            fixture = placement;
            anchor = fixtureAnchor;
            break;
        }
        return new CreativeTownCell(cell,
            Surfaces.TryGetValue(cell, out string? surface) ? surface : null,
            fixture,
            anchor == cell);
    }

    /// <summary>Paint or erase one floor cell. Fixtures may stand on top of a surface.</summary>
    public bool SetSurface(Vector2I cell, string? surfaceId)
    {
        if (!Contains(cell)) return false;
        if (string.IsNullOrWhiteSpace(surfaceId))
        {
            bool removed = Surfaces.Remove(cell);
            RemoveCropIfSoilLost(cell, null);
            if (removed) InvalidateHousingIndex();
            return removed;
        }
        if (!Surfaces.TryGetValue(cell, out var oldSurface) || oldSurface != surfaceId)
            InvalidateHousingIndex();
        Surfaces[cell] = surfaceId;
        RemoveCropIfSoilLost(cell, surfaceId);
        return true;
    }

    /// <summary>Apply a brush atomically: invalid bounds leave every surface unchanged.</summary>
    public bool TryPaint(IEnumerable<Vector2I> cells, string surfaceId)
    {
        ArgumentNullException.ThrowIfNull(cells);
        if (string.IsNullOrWhiteSpace(surfaceId)) return false;
        var brush = cells.Distinct().ToArray();
        if (brush.Length == 0 || brush.Any(cell => !Contains(cell))) return false;
        foreach (var cell in brush)
        {
            if (!Surfaces.TryGetValue(cell, out var oldSurface) || oldSurface != surfaceId)
                InvalidateHousingIndex();
            Surfaces[cell] = surfaceId;
            RemoveCropIfSoilLost(cell, surfaceId);
        }
        return true;
    }

    /// <summary>Test every cell of a rotated footprint against bounds and existing fixtures.</summary>
    public bool CanPlace(CreativeTownPlacement placement)
    {
        if (!IsValidPlacement(placement)) return false;
        if (IsCrop(placement.Id)
            && (placement.Size != Vector2I.One || placement.Rotation != 0
                || !Surfaces.TryGetValue(placement.Anchor, out var soil)
                || !IsCropSoil(soil))) return false;
        foreach (var cell in Footprint(placement))
        {
            if (!Contains(cell)) return false;
            foreach (var (anchor, existing) in Fixtures)
            {
                if (anchor == placement.Anchor) return false;
                if (Footprint(existing).Contains(cell)) return false;
            }
        }
        return true;
    }

    public bool TryPlace(CreativeTownPlacement placement)
    {
        if (!CanPlace(placement)) return false;
        Fixtures.Add(placement.Anchor, placement);
        InvalidateHousingIndex();
        if (IsCrop(placement.Id)) _cropAgesSeconds[placement.Anchor] = 0d;
        return true;
    }

    /// <summary>Remove the fixture covering the cell, or its surface when no fixture is there.</summary>
    public bool Remove(Vector2I cell)
    {
        if (!Contains(cell)) return false;
        foreach (var (anchor, placement) in Fixtures.ToArray())
        {
            if (!Footprint(placement).Contains(cell)) continue;
            if (IsCrop(placement.Id)) _cropAgesSeconds.Remove(anchor);
            if (placement.Id == "house_sign") _residenceLinks.Remove(anchor);
            bool removed = Fixtures.Remove(anchor);
            if (removed) InvalidateHousingIndex();
            return removed;
        }
        bool surfaceRemoved = Surfaces.Remove(cell);
        if (surfaceRemoved) InvalidateHousingIndex();
        return surfaceRemoved;
    }

    /// <summary>
    /// Find the 4-way open component containing a cell. Timber walls and wood gates seal edges;
    /// rail fences and ordinary fixtures do not. A component is a room only if it cannot reach
    /// the outside of the map. Grass cells are returned in Unfloored until a floor is painted.
    /// </summary>
    public CreativeTownRoom? FindRoom(Vector2I start)
    {
        var area = FindArea(start, out bool enclosed);
        if (!enclosed) return null;
        var cells = area.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
        var unfloored = cells.Where(cell => !Surfaces.TryGetValue(cell, out string? surface) || !IsCompletedFloor(surface)).ToArray();
        return new CreativeTownRoom(cells, unfloored);
    }

    internal HashSet<Vector2I> FindArea(Vector2I start, out bool enclosed)
    {
        var boundaries = Fixtures.Values
            .Where(fixture => fixture.Id is "timber_wall" or "wood_gate")
            .SelectMany(Footprint)
            .ToHashSet();
        var visited = new HashSet<Vector2I>();
        enclosed = false;
        if (!Contains(start) || boundaries.Contains(start)) return visited;

        var pending = new Queue<Vector2I>();
        var directions = new[] { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left };
        visited.Add(start);
        pending.Enqueue(start);
        enclosed = true;
        while (pending.TryDequeue(out var cell))
        {
            foreach (var direction in directions)
            {
                var next = cell + direction;
                if (!Contains(next))
                {
                    enclosed = false;
                    continue;
                }
                if (!boundaries.Contains(next) && visited.Add(next)) pending.Enqueue(next);
            }
        }
        return visited;
    }

    /// <summary>Save only this model to user://creative-town.json (or an explicit test path).</summary>
    public bool Save(string? pathOverride = null)
    {
        string path = ResolvePath(pathOverride);
        string temporary = path + ".tmp";
        try
        {
            var document = ToDocument();
            var bytes = JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var stream = new FileStream(temporary, FileMode.Create, System.IO.FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            // Verify the staged document before the same-directory atomic rename.
            var staged = JsonSerializer.Deserialize<CreativeTownSaveDocument>(File.ReadAllBytes(temporary), JsonOptions)
                ?? throw new JsonException("Creative-town staging document is empty.");
            _ = FromDocument(Size, staged);
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); } catch (IOException) { }
            GD.PushWarning($"Creative town was not saved: {ex.Message}");
            return false;
        }
    }

    /// <summary>Load an isolated town file. Missing/corrupt files produce an empty layout and a warning.</summary>
    public static CreativeTownLayout Load(Vector2I size, string? pathOverride = null)
    {
        if (TryLoad(size, out var layout, pathOverride)) return layout;
        return new CreativeTownLayout(size);
    }

    public static bool TryLoad(Vector2I size, out CreativeTownLayout layout, string? pathOverride = null)
    {
        layout = new CreativeTownLayout(size);
        string path = ResolvePath(pathOverride);
        string temporary = path + ".tmp";
        try
        {
            if (!File.Exists(path))
            {
                // A complete staged write may remain if the process stopped before rename.
                if (!File.Exists(temporary)) return false;
                var staged = JsonSerializer.Deserialize<CreativeTownSaveDocument>(File.ReadAllBytes(temporary), JsonOptions);
                if (staged is null) return false;
                layout = FromDocument(size, staged);
                File.Move(temporary, path, overwrite: true);
                return true;
            }

            var document = JsonSerializer.Deserialize<CreativeTownSaveDocument>(File.ReadAllBytes(path), JsonOptions);
            if (document is null) throw new JsonException("Creative-town save is empty.");
            layout = FromDocument(size, document);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            GD.PushWarning($"Creative town save could not be loaded; keeping an empty town: {ex.Message}");
            layout = new CreativeTownLayout(size);
            return false;
        }
    }

    private CreativeTownSaveDocument ToDocument()
    {
        var savedBudget = new CreativeTownBudgetData();
        WriteBudget(savedBudget);
        var document = new CreativeTownSaveDocument
        {
            Version = CurrentSaveVersion,
            Width = Size.X,
            Height = Size.Y,
            Surfaces = Surfaces.OrderBy(pair => pair.Key.Y).ThenBy(pair => pair.Key.X)
                .Select(pair => new CreativeTownSurfaceData { X = pair.Key.X, Y = pair.Key.Y, Id = pair.Value }).ToList(),
            Fixtures = Fixtures.Values.OrderBy(item => item.Anchor.Y).ThenBy(item => item.Anchor.X)
                .Select(item => new CreativeTownFixtureData
                {
                    Id = item.Id, X = item.Anchor.X, Y = item.Anchor.Y,
                    Width = item.Size.X, Height = item.Size.Y, Rotation = item.Rotation,
                }).ToList(),
            CropAgesSeconds = Fixtures.Values.Where(item => IsCrop(item.Id))
                .OrderBy(item => item.Anchor.Y).ThenBy(item => item.Anchor.X)
                .Select(item => new CreativeTownCropAgeData
                {
                    X = item.Anchor.X, Y = item.Anchor.Y, AgeSeconds = CropAgeSeconds(item.Anchor),
                }).ToList(),
            HarvestTotals = new Dictionary<string, int>(HarvestTotals, StringComparer.Ordinal),
            TownClockHours = TownClockHours,
            TownDay = TownDay,
            Budget = savedBudget,
            Residences = _residenceLinks.Values.OrderBy(item => item.SignAnchor.Y).ThenBy(item => item.SignAnchor.X)
                .Select(item => new CreativeTownResidenceData
                {
                    SignX = item.SignAnchor.X,
                    SignY = item.SignAnchor.Y,
                    TargetX = item.InteriorTarget.X,
                    TargetY = item.InteriorTarget.Y,
                    NpcId = item.NpcId,
                }).ToList(),
        };
        _ = FromDocument(Size, document);
        return document;
    }

    private static CreativeTownLayout FromDocument(Vector2I requestedSize, CreativeTownSaveDocument document)
    {
        if (document.Version != CurrentSaveVersion) throw new JsonException($"Unsupported creative-town save version {document.Version}.");
        if (document.Width != requestedSize.X || document.Height != requestedSize.Y)
            throw new JsonException("Creative-town save dimensions do not match the current map.");

        var result = new CreativeTownLayout(requestedSize);
        result.ReadBudget(document.Budget);
        foreach (var surface in document.Surfaces ?? new())
        {
            if (string.IsNullOrWhiteSpace(surface.Id) || !result.SetSurface(new Vector2I(surface.X, surface.Y), surface.Id))
                throw new JsonException("Creative-town save contains an invalid floor cell.");
        }
        foreach (var fixture in document.Fixtures ?? new())
        {
            var placement = new CreativeTownPlacement(fixture.Id, new Vector2I(fixture.X, fixture.Y),
                new Vector2I(fixture.Width, fixture.Height), fixture.Rotation);
            if (!result.TryPlace(placement)) throw new JsonException($"Creative-town save has an invalid or overlapping fixture '{fixture.Id}'.");
        }

        var seenCropAges = new HashSet<Vector2I>();
        foreach (var savedAge in document.CropAgesSeconds ?? new())
        {
            var anchor = new Vector2I(savedAge.X, savedAge.Y);
            if (!seenCropAges.Add(anchor)
                || !result.Fixtures.TryGetValue(anchor, out var crop)
                || !IsCrop(crop.Id)
                || !double.IsFinite(savedAge.AgeSeconds)
                || savedAge.AgeSeconds < 0d
                || savedAge.AgeSeconds > CropRipeSeconds)
                throw new JsonException("Creative-town save contains invalid crop age data.");
            result._cropAgesSeconds[anchor] = savedAge.AgeSeconds;
        }

        if (document.HarvestTotals is not null)
        {
            foreach (var (species, total) in document.HarvestTotals)
            {
                if (!IsCrop(species) || total < 0)
                    throw new JsonException("Creative-town save contains invalid crop harvest totals.");
                result.HarvestTotals[species] = total;
            }
        }

        if (document.TownClockHours is double clockHours && !result.TrySetTownClockHours(clockHours))
            throw new JsonException("Creative-town save contains invalid clock hours.");
        result.TownDay = Math.Max(1, document.TownDay ?? 1);

        var seenSigns = new HashSet<Vector2I>();
        var seenResidents = new HashSet<string>(StringComparer.Ordinal);
        foreach (var residence in document.Residences ?? new())
        {
            var signAnchor = new Vector2I(residence.SignX, residence.SignY);
            var target = new Vector2I(residence.TargetX, residence.TargetY);
            if (!seenSigns.Add(signAnchor) || !result.IsHouseSign(signAnchor) || !result.Contains(target)
                || signAnchor == target || (residence.NpcId is not null && !IsValidNpcId(residence.NpcId)))
                throw new JsonException("Creative-town save contains an invalid residence link.");
            if (residence.NpcId is not null && !seenResidents.Add(residence.NpcId))
                throw new JsonException("Creative-town save assigns one resident to multiple signs.");

            // A link may become temporarily stale when walls are edited. Keep the
            // association in the save; GetValidResidence suppresses merged-room
            // duplicates until the player repairs or unlinks one of them.
            result._residenceLinks.Add(signAnchor, new CreativeTownResidenceLink(signAnchor, target, residence.NpcId));
        }
        return result;
    }

    private void RemoveCropIfSoilLost(Vector2I cell, string? nextSurface)
    {
        if (IsCropSoil(nextSurface)) return;
        if (!Fixtures.TryGetValue(cell, out var crop) || !IsCrop(crop.Id)) return;
        Fixtures.Remove(cell);
        _cropAgesSeconds.Remove(cell);
    }

    private void InvalidateHousingIndex() => _housingRevision++;

    /// <summary>
    /// Compute enclosed open components once, then join components across shared timber/gate
    /// partitions. Exterior-connected cells are deliberately excluded from the union graph.
    /// </summary>
    private void EnsureHousingIndex()
    {
        if (_housingIndexRevision == _housingRevision) return;
        _houseByCell.Clear();
        _roomByCell.Clear();
        _bedroomByCell.Clear();

        var boundaries = Fixtures.Values
            .Where(fixture => fixture.Id is "timber_wall" or "wood_gate")
            .SelectMany(Footprint).ToHashSet();
        var componentByCell = new Dictionary<Vector2I, int>();
        var components = new List<HashSet<Vector2I>>();
        var visited = new HashSet<Vector2I>();
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

        for (int y = 0; y < Size.Y; y++)
        for (int x = 0; x < Size.X; x++)
        {
            var start = new Vector2I(x, y);
            if (boundaries.Contains(start) || !visited.Add(start)) continue;
            var cells = new HashSet<Vector2I> { start };
            var pending = new Queue<Vector2I>();
            pending.Enqueue(start);
            bool enclosed = true;
            while (pending.TryDequeue(out var cell))
            {
                foreach (var direction in directions)
                {
                    var next = cell + direction;
                    if (!Contains(next))
                    {
                        enclosed = false;
                        continue;
                    }
                    if (!boundaries.Contains(next) && visited.Add(next))
                    {
                        cells.Add(next);
                        pending.Enqueue(next);
                    }
                }
            }
            if (!enclosed) continue;
            int id = components.Count;
            components.Add(cells);
            foreach (var cell in cells) componentByCell[cell] = id;
        }

        if (components.Count == 0)
        {
            _housingIndexRevision = _housingRevision;
            return;
        }

        int[] parent = Enumerable.Range(0, components.Count).ToArray();
        int Root(int id)
        {
            while (parent[id] != id)
            {
                parent[id] = parent[parent[id]];
                id = parent[id];
            }
            return id;
        }
        void Join(int left, int right)
        {
            int a = Root(left), b = Root(right);
            if (a != b) parent[b] = a;
        }

        // Join through a partition only when both ends of the wall run
        // touch enclosed space. This also handles walls more than one tile thick.
        foreach (var boundary in boundaries)
        {
            JoinThrough(boundary, Vector2I.Down);
            JoinThrough(boundary, Vector2I.Right);
        }
        void JoinThrough(Vector2I firstWallTile, Vector2I direction)
        {
            if (!componentByCell.TryGetValue(firstWallTile - direction, out int first)) return;
            var otherSide = firstWallTile + direction;
            while (boundaries.Contains(otherSide)) otherSide += direction;
            if (componentByCell.TryGetValue(otherSide, out int second)) Join(first, second);
        }

        foreach (var group in Enumerable.Range(0, components.Count).GroupBy(Root))
        {
            var roomData = group.Select(id => BuildRoom(components[id])).ToArray();
            var houseCells = roomData.SelectMany(room => room.Room.Cells).ToHashSet();
            var bedrooms = roomData.Where(room => room.Bedroom is not null)
                .Select(room => room.Bedroom!).ToArray();
            var house = new CreativeTownHouse(
                houseCells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray(),
                houseCells.Where(cell => !Surfaces.TryGetValue(cell, out var surface) || !IsCompletedFloor(surface))
                    .OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray(),
                roomData.Select(room => room.Room).ToArray(),
                bedrooms,
                FindExteriorEntries(houseCells));
            foreach (var room in roomData)
            {
                foreach (var cell in room.Room.Cells) _roomByCell[cell] = room.Room;
                if (room.Bedroom is not null)
                    foreach (var cell in room.Bedroom.Cells) _bedroomByCell[cell] = room.Bedroom;
            }
            foreach (var cell in house.Cells) _houseByCell[cell] = house;
        }

        _housingIndexRevision = _housingRevision;
    }

    private (CreativeTownRoom Room, CreativeTownBedroom? Bedroom) BuildRoom(HashSet<Vector2I> area)
    {
        var cells = area.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
        var room = new CreativeTownRoom(cells,
            cells.Where(cell => !Surfaces.TryGetValue(cell, out var surface) || !IsCompletedFloor(surface)).ToArray());
        var beds = Fixtures.Values.Where(item => item.Id == "bed" && Footprint(item).Any(area.Contains)).ToArray();
        var lanterns = Fixtures.Values.Where(item => item.Id == "lantern" && Footprint(item).Any(area.Contains)).ToArray();
        if (beds.Length == 0 || lanterns.Length == 0) return (room, null);
        var doors = Fixtures.Values.Where(item => item.Id == "wood_gate" && HasRoomEntry(item, area)).ToArray();
        return (room, new CreativeTownBedroom(cells, beds, lanterns, doors));
    }

    private IReadOnlyList<CreativeTownPlacement> FindExteriorEntries(HashSet<Vector2I> house)
    {
        return Fixtures.Values.Where(gate => gate.Id == "wood_gate")
            .Where(gate => GateHasExteriorSide(gate, house))
            .OrderBy(gate => gate.Anchor.Y).ThenBy(gate => gate.Anchor.X).ToArray();
    }

    private bool GateHasExteriorSide(CreativeTownPlacement gate, HashSet<Vector2I> house)
    {
        Vector2I[] sides = gate.Rotation % 2 == 0
            ? [Vector2I.Up, Vector2I.Down]
            : [Vector2I.Left, Vector2I.Right];
        var gateCells = Footprint(gate).ToArray();
        foreach (var interiorSide in sides)
        {
            var outsideSide = -interiorSide;
            if (gateCells.Any(tile => house.Contains(tile + interiorSide))
                && gateCells.Any(tile => IsOutsideWalkable(tile + outsideSide, house))) return true;
        }
        return false;
    }

    private static int ManhattanDistance(Vector2I left, Vector2I right) =>
        Math.Abs(left.X - right.X) + Math.Abs(left.Y - right.Y);

    private bool IsHouseSign(Vector2I signAnchor) =>
        Fixtures.TryGetValue(signAnchor, out var sign) && sign.Id == "house_sign" && sign.Anchor == signAnchor;

    private bool HasRoomEntry(CreativeTownPlacement gate, HashSet<Vector2I> room)
    {
        Vector2I[] sides = gate.Rotation % 2 == 0
            ? [Vector2I.Up, Vector2I.Down]
            : [Vector2I.Left, Vector2I.Right];
        var gateCells = Footprint(gate).ToArray();
        foreach (var interiorSide in sides)
        {
            var outsideSide = -interiorSide;
            bool hasInterior = gateCells.Any(tile => room.Contains(tile + interiorSide));
            if (!hasInterior) continue;
            if (gateCells.Any(tile => IsOutsideWalkable(tile + outsideSide, room))) return true;
        }
        return false;
    }

    private bool IsOutsideWalkable(Vector2I cell, HashSet<Vector2I> room)
    {
        if (!Contains(cell) || room.Contains(cell)) return false;
        if (Surfaces.TryGetValue(cell, out var surface) ? surface == "water" : CreativeTownTerrain.IsWater(cell))
            return false;
        var fixture = At(cell)?.Fixture;
        return fixture is null || fixture.Id == "rug" || IsCrop(fixture.Id);
    }

    private static bool SameHouse(CreativeTownHouse left, CreativeTownHouse right) =>
        left.Cells.Count == right.Cells.Count && left.Cells.All(right.Cells.Contains);

    private static bool IsValidNpcId(string npcId) =>
        !string.IsNullOrWhiteSpace(npcId) && npcId.Length <= 128 && !npcId.Any(char.IsControl);

    private bool Contains(Vector2I cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Size.X && cell.Y < Size.Y;

    private static bool IsValidPlacement(CreativeTownPlacement placement) =>
        !string.IsNullOrWhiteSpace(placement.Id) && placement.Size.X > 0 && placement.Size.Y > 0
        && placement.Rotation is >= 0 and <= 3;

    internal static IEnumerable<Vector2I> Footprint(CreativeTownPlacement placement)
    {
        bool swap = placement.Rotation % 2 != 0;
        int width = swap ? placement.Size.Y : placement.Size.X;
        int height = swap ? placement.Size.X : placement.Size.Y;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            yield return placement.Anchor + new Vector2I(x, y);
    }

    private static string ResolvePath(string? value)
    {
        value = string.IsNullOrWhiteSpace(value) ? DefaultSavePath : value;
        return value.StartsWith("user://", StringComparison.Ordinal) || value.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(value)
            : Path.GetFullPath(value);
    }

    private sealed class CreativeTownSaveDocument
    {
        public int Version { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public List<CreativeTownSurfaceData> Surfaces { get; set; } = new();
        public List<CreativeTownFixtureData> Fixtures { get; set; } = new();
        public List<CreativeTownCropAgeData>? CropAgesSeconds { get; set; }
        public Dictionary<string, int>? HarvestTotals { get; set; }
        public List<CreativeTownResidenceData>? Residences { get; set; }
        public double? TownClockHours { get; set; }
        public int? TownDay { get; set; }
        public CreativeTownBudgetData? Budget { get; set; }
    }

    private sealed class CreativeTownSurfaceData
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string Id { get; set; } = string.Empty;
    }

    private sealed class CreativeTownFixtureData
    {
        public string Id { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int Rotation { get; set; }
    }

    private sealed class CreativeTownCropAgeData
    {
        public int X { get; set; }
        public int Y { get; set; }
        public double AgeSeconds { get; set; }
    }

    private sealed class CreativeTownResidenceData
    {
        public int SignX { get; set; }
        public int SignY { get; set; }
        public int TargetX { get; set; }
        public int TargetY { get; set; }
        public string? NpcId { get; set; }
    }
}

public sealed record CreativeTownPlacement(string Id, Vector2I Anchor, Vector2I Size, int Rotation = 0);

public sealed record CreativeTownResidenceLink(Vector2I SignAnchor, Vector2I InteriorTarget, string? NpcId);

public sealed record CreativeTownBedroom(
    IReadOnlyList<Vector2I> Cells,
    IReadOnlyList<CreativeTownPlacement> Beds,
    IReadOnlyList<CreativeTownPlacement> Lanterns,
    IReadOnlyList<CreativeTownPlacement> Doors);

public sealed record CreativeTownHouse(
    IReadOnlyList<Vector2I> Cells,
    IReadOnlyList<Vector2I> Unfloored,
    IReadOnlyList<CreativeTownRoom> Rooms,
    IReadOnlyList<CreativeTownBedroom> Bedrooms,
    IReadOnlyList<CreativeTownPlacement> Entries)
{
    public bool IsFullyFloored => Unfloored.Count == 0;
}

public sealed record CreativeTownCell(Vector2I Position, string? Surface, CreativeTownPlacement? Fixture, bool IsFixtureAnchor);

public sealed record CreativeTownRoom(IReadOnlyList<Vector2I> Cells, IReadOnlyList<Vector2I> Unfloored)
{
    public bool IsFullyFloored => Unfloored.Count == 0;
}
