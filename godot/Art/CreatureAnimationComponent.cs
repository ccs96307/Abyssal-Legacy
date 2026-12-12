using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy.Art;

/// <summary>
/// Runtime player for the v3 action-major creature sprite sheets. The sheet manifest is the source of
/// truth for cell sizes, action rows, frame counts, rates, and looping behavior.
/// </summary>
[GlobalClass]
public partial class CreatureAnimationComponent : Node
{
    [Export] public string AssetId { get; set; } = "goblin_archer";
    [Export] public string ManifestPath { get; set; } = "res://Assets/Art/CreaturesV3/manifest.json";
    [Export] public string TexturePath { get; set; } = "";
    [Export] public NodePath SpritePath { get; set; } = new("../CreatureSprite");
    [Export] public float DirectionDeadZone { get; set; } = 0.12f;

    private static readonly string[] Directions = ["north", "west", "east", "south"];
    private AnimatedSprite2D? _sprite;
    private string _direction = "south";
    private string _action = "idle";
    private bool _moving;
    private bool _actionLocked;
    private bool _combatFacingLocked;
    private bool _windingUp;
    private bool _holdingCharge;
    private Vector2 _appliedAtlasScale = Vector2.One;
    private int _impactFrame;
    private float _windupDuration;
    private float _windupElapsed;
    private readonly Dictionary<string, int> _impactFrames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Vector2> _projectileReleasePoints = new(StringComparer.Ordinal);

    public AnimatedSprite2D? Sprite => _sprite;
    public Vector2I CellSize { get; private set; }
    public float TexturePixelsPerUnit { get; private set; } = 1f;
    public string CurrentAction => _action;
    public string CurrentDirection => _direction;
    public string RestAction { get; set; } = "idle";
    public event Action<string>? ActionCompleted;

    /// <summary>Set player loadout visuals while keeping the four-direction base sheet intact.</summary>
    public override void _Ready()
    {
        _sprite = GetNodeOrNull<AnimatedSprite2D>(SpritePath);
        if (_sprite is null)
        {
            var host = GetParent() ?? this;
            _sprite = new AnimatedSprite2D { Name = "CreatureSprite" };
            CallDeferred(nameof(AttachSprite), host, _sprite);
        }

        if (!string.IsNullOrWhiteSpace(TexturePath))
            ConfigureFromManifest(AssetId, TexturePath, ManifestPath);
        else
            GD.PushWarning($"{Name}: set TexturePath to a v3 creature action sheet.");

        if (_sprite is not null) _sprite.AnimationFinished += OnAnimationFinished;
    }

    public void ConfigureFromManifest(string assetId, string texturePath, string manifestPath = "res://Assets/Art/CreaturesV3/manifest.json")
    {
        var texture = GD.Load<Texture2D>(texturePath)
            ?? throw new InvalidOperationException($"Creature sheet not found: {texturePath}");
        var definition = FindAssetDefinition(manifestPath, assetId);
        Configure(texture, definition);
    }

    /// <summary>Configure directly from one manifest asset dictionary; exposed for tests and tool previews.</summary>
    public void Configure(Texture2D texture, Godot.Collections.Dictionary definition)
    {
        ArgumentNullException.ThrowIfNull(texture);
        CellSize = ReadCellSize(definition);
        TexturePixelsPerUnit = Mathf.Max(0.01f, ReadFloat(definition, "texture_pixels_per_unit", 1f));
        _impactFrames.Clear();
        _projectileReleasePoints.Clear();
        var actions = definition["actions"].AsGodotDictionary();
        foreach (var action in actions.Keys)
        {
            var row = actions[action].AsGodotDictionary();
            if (row.ContainsKey("impact_frame")) _impactFrames[action.AsString()] = row["impact_frame"].AsInt32();
        }
        // Authored points use native pixels relative to the top-left of a cel.
        // The public transform method converts them through the sprite's live transform,
        // so creature scale, facing, and foot-line offset are all respected.
        if (definition.ContainsKey("projectile_release_px"))
        {
            var points = definition["projectile_release_px"].AsGodotDictionary();
            foreach (Variant key in points.Keys)
            {
                var value = points[key].AsGodotArray();
                if (value.Count >= 2)
                    _projectileReleasePoints[key.AsString()] = new Vector2(value[0].AsInt32(), value[1].AsInt32());
            }
        }
        _sprite ??= GetNodeOrNull<AnimatedSprite2D>(SpritePath);
        if (_sprite is null)
        {
            var host = GetParent() ?? this;
            _sprite = new AnimatedSprite2D { Name = "CreatureSprite" };
            CallDeferred(nameof(AttachSprite), host, _sprite);
        }
        PixelArtFactory.ApplyPixelRules(_sprite);
        // Fit the character on its registered foot plane while keeping the atlas at its source resolution.
        // Remove the previous atlas scale before applying a new definition to the same sprite.
        var atlasScale = ReadDisplayScale(definition) / TexturePixelsPerUnit;
        _sprite.Scale = _sprite.Scale / _appliedAtlasScale * atlasScale;
        _appliedAtlasScale = atlasScale;
        if (TexturePixelsPerUnit > 1f)
            _sprite.TextureFilter = CanvasItem.TextureFilterEnum.NearestWithMipmaps;
        _sprite.SpriteFrames = BuildSpriteFrames(texture, definition);
        if (definition.ContainsKey("foot_y"))
            _sprite.Offset = new Vector2(_sprite.Offset.X, CellSize.Y * .5f - definition["foot_y"].AsSingle());
        _action = "idle";
        _direction = "south";
        _actionLocked = false;
        ApplyAnimation(restart: true);
    }

    /// <summary>
    /// Resolve a manifest-authored cel pixel into world space. The pixel coordinate is
    /// relative to the cel's upper-left corner, not the whole atlas.
    /// </summary>
    public bool TryGetProjectileReleasePointToGlobal(out Vector2 globalPosition)
    {
        globalPosition = default;
        if (_sprite is null || !_projectileReleasePoints.TryGetValue(_direction, out var point)) return false;
        var localPosition = point - new Vector2(CellSize.X * .5f, CellSize.Y * .5f) + _sprite.Offset;
        globalPosition = _sprite.ToGlobal(localPosition);
        return true;
    }

    /// <summary>Set walk/idle animation and cardinal facing from world velocity.</summary>
    public void SetMotion(Vector2 velocity)
    {
        _moving = velocity.LengthSquared() > DirectionDeadZone * DirectionDeadZone;
        if (_moving && !_combatFacingLocked) Face(velocity);
        if (!_actionLocked)
        {
            string next = _moving ? "walk" : RestAction;
            if (_action != next && _sprite?.SpriteFrames?.HasAnimation(AnimName(next, _direction)) == true)
            {
                _action = next;
                ApplyAnimation(restart: true);
            }
        }
    }

    /// <summary>Change cardinal facing. Vertical wins ties to make diagonal input deterministic.</summary>
    public void Face(Vector2 direction)
    {
        if (_combatFacingLocked || direction.LengthSquared() <= DirectionDeadZone * DirectionDeadZone) return;
        string next = Mathf.Abs(direction.X) > Mathf.Abs(direction.Y)
            ? (direction.X < 0 ? "west" : "east")
            : (direction.Y < 0 ? "north" : "south");
        if (next == _direction) return;
        _direction = next;
        ApplyAnimation(restart: true, preserveLoopPhase: true);
    }

    /// <summary>Play a named action using the current facing. Non-loop actions return to idle/walk on completion.</summary>
    public bool PlayAction(string action)
    {
        if (_sprite?.SpriteFrames is null || !_sprite.SpriteFrames.HasAnimation(AnimName(action, _direction))) return false;
        _action = action;
        _windingUp = _holdingCharge = false;
        _combatFacingLocked = action == "death";
        bool loop = _sprite.SpriteFrames.GetAnimationLoopMode(AnimName(action, _direction)) != SpriteFrames.LoopMode.None;
        _actionLocked = action == "death" || !loop;
        ApplyAnimation(restart: true);
        return true;
    }

    public bool HasAction(string action) => _sprite?.SpriteFrames?.HasAnimation(AnimName(action, _direction)) == true;

    // The preparation cels are advanced independently of the contact and
    // recovery cels so the hit cannot get ahead of the physical attack.
    public void WindUpCombatAction(string action, Vector2 direction, float seconds)
    {
        _combatFacingLocked = false;
        Face(direction);
        if (!PlayAction(action)) return;
        string key = AnimName(action, _direction);
        int count = _sprite!.SpriteFrames!.GetFrameCount(key);
        _impactFrame = count > 1 ? Mathf.Clamp(_impactFrames.GetValueOrDefault(action, count / 2), 1, count - 1) : 0;
        _combatFacingLocked = _windingUp = _actionLocked = true;
        _windupDuration = Mathf.Max(seconds, .016f);
        _windupElapsed = 0;
        _sprite.Pause();
        _sprite.SetFrameAndProgress(0, 0);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_windingUp || _sprite is null) return;
        _windupElapsed += (float)delta;
        int frame = Mathf.FloorToInt(_windupElapsed / _windupDuration * _impactFrame);
        _sprite.SetFrameAndProgress(Mathf.Clamp(frame, 0, Math.Max(0, _impactFrame - 1)), 0);
    }

    public void CommitCombatAction(bool holdForCharge)
    {
        if (!_windingUp || _sprite is null) return;
        _windingUp = false;
        _holdingCharge = holdForCharge;
        if (!holdForCharge) _sprite.Play();
        _sprite.SetFrameAndProgress(_impactFrame, 0);
    }

    public void FinishChargeAnimation()
    {
        if (!_holdingCharge || _sprite is null) return;
        _holdingCharge = false;
        _sprite.Play();
    }

    /// <summary>Start a separate release animation on its real hit or launch frame.</summary>
    internal void PlayCommittedAction(string action, Vector2 direction, bool startAtImpact)
    {
        _combatFacingLocked = false;
        Face(direction);
        if (!PlayAction(action) || _sprite?.SpriteFrames is not { } frames) return;
        _combatFacingLocked = true;
        if (startAtImpact && _impactFrames.TryGetValue(action, out int impact))
            _sprite.SetFrameAndProgress(Mathf.Clamp(impact, 0, frames.GetFrameCount(_sprite.Animation) - 1), 0);
    }

    /// <summary>Change facing and play an action in one call.</summary>
    public bool PlayAction(string action, Vector2 facing)
    {
        Face(facing);
        return PlayAction(action);
    }

    public static Godot.Collections.Dictionary FindAssetDefinition(string manifestPath, string assetId)
    {
        if (!FileAccess.FileExists(manifestPath)) throw new InvalidOperationException($"Creature manifest not found: {manifestPath}");
        var parsed = Json.ParseString(FileAccess.GetFileAsString(manifestPath));
        if (parsed.VariantType != Variant.Type.Dictionary) throw new InvalidOperationException($"Invalid creature manifest: {manifestPath}");
        var root = parsed.AsGodotDictionary();
        if (!root.ContainsKey("assets")) throw new InvalidOperationException("Creature manifest has no assets array.");
        foreach (Variant entry in root["assets"].AsGodotArray())
        {
            var item = entry.AsGodotDictionary();
            if (item.ContainsKey("id") && item["id"].AsString() == assetId) return item;
        }
        throw new KeyNotFoundException($"Creature asset '{assetId}' is not in {manifestPath}.");
    }

    public static SpriteFrames BuildSpriteFrames(Texture2D texture, Godot.Collections.Dictionary definition)
    {
        var size = ReadCellSize(definition);
        var actions = definition["actions"].AsGodotDictionary();
        var order = ReadStringArray(definition, "action_order");
        var directions = ReadStringArray(FindRootDirections(definition), "direction_order");
        if (directions.Count != 4) directions = new List<string>(Directions);
        if (order.Count == 0) order = DefaultActionOrder(actions);

        int columns = texture.GetWidth() / size.X;
        int rowCount = texture.GetHeight() / size.Y;
        bool hasPackedRects = definition.ContainsKey("frame_rects");
        var packedRects = hasPackedRects ? definition["frame_rects"].AsGodotArray() : null;
        int packedFrameIndex = 0;
        var frames = new SpriteFrames();
        if (frames.HasAnimation("default")) frames.RemoveAnimation("default");
        int actionIndex = 0;
        foreach (string action in order)
        {
            if (!actions.ContainsKey(action)) continue;
            var metadata = actions[action].AsGodotDictionary();
            int count = Mathf.Max(1, ReadInt(metadata, "frames", 1));
            if (!hasPackedRects) count = Mathf.Min(count, columns);
            float fps = Mathf.Max(0.1f, ReadFloat(metadata, "fps", 6f));
            bool loop = ReadBool(metadata, "loop", false);
            for (int directionIndex = 0; directionIndex < directions.Count; directionIndex++)
            {
                int row = actionIndex * directions.Count + directionIndex;
                if (!hasPackedRects && row >= rowCount) throw new InvalidOperationException($"{action}/{directions[directionIndex]} row {row} exceeds creature sheet height.");
                string name = AnimName(action, directions[directionIndex]);
                frames.AddAnimation(name);
                frames.SetAnimationSpeed(name, fps);
                frames.SetAnimationLoopMode(name, loop ? SpriteFrames.LoopMode.Linear : SpriteFrames.LoopMode.None);
                for (int column = 0; column < count; column++)
                {
                    if (hasPackedRects)
                    {
                        if (packedFrameIndex >= packedRects!.Count)
                            throw new InvalidOperationException($"Packed creature atlas has too few frame_rects (missing {action}/{directions[directionIndex]}/{column}).");
                        frames.AddFrame(name, MakePackedRegion(texture, size, packedRects[packedFrameIndex++]));
                    }
                    else
                        frames.AddFrame(name, PixelArtFactory.MakeRegion(texture, size, column, row));
                }
            }
            actionIndex++;
        }
        if (hasPackedRects && packedFrameIndex != packedRects!.Count)
            throw new InvalidOperationException($"Packed creature atlas has {packedRects.Count - packedFrameIndex} unused frame_rects.");
        return frames;
    }

    private static AtlasTexture MakePackedRegion(Texture2D texture, Vector2I cellSize, Variant frameRect)
    {
        var values = frameRect.AsGodotArray();
        if (values.Count < 6) throw new InvalidOperationException("Each packed frame_rects entry must be [x,y,width,height,offsetX,offsetY].");
        int x = values[0].AsInt32();
        int y = values[1].AsInt32();
        int width = values[2].AsInt32();
        int height = values[3].AsInt32();
        int offsetX = values[4].AsInt32();
        int offsetY = values[5].AsInt32();
        if (width <= 0 || height <= 0 || offsetX < 0 || offsetY < 0 || offsetX + width > cellSize.X || offsetY + height > cellSize.Y)
            throw new InvalidOperationException($"Packed creature frame does not fit logical cel {cellSize}: [{x},{y},{width},{height},{offsetX},{offsetY}].");
        if (x < 0 || y < 0 || x + width > texture.GetWidth() || y + height > texture.GetHeight())
            throw new InvalidOperationException($"Packed creature frame is outside atlas bounds: [{x},{y},{width},{height}].");
        return new AtlasTexture
        {
            Atlas = texture,
            Region = new Rect2(x, y, width, height),
            Margin = new Rect2(offsetX, offsetY, cellSize.X - width, cellSize.Y - height),
            FilterClip = true,
        };
    }

    public static Rect2 GetFrameRect(Godot.Collections.Dictionary definition, string action, string direction, int frameIndex)
    {
        var actions = definition["actions"].AsGodotDictionary();
        if (!actions.ContainsKey(action)) throw new KeyNotFoundException($"No action '{action}'.");
        var size = ReadCellSize(definition);
        var order = ReadStringArray(definition, "action_order");
        if (order.Count == 0) order = DefaultActionOrder(actions);
        int actionIndex = order.IndexOf(action);
        int directionIndex = new List<string>(Directions).IndexOf(direction);
        if (actionIndex < 0 || directionIndex < 0) throw new ArgumentException("Unknown action or cardinal direction.");
        var metadata = actions[action].AsGodotDictionary();
        int count = ReadInt(metadata, "frames", 1);
        if (frameIndex < 0 || frameIndex >= count) throw new ArgumentOutOfRangeException(nameof(frameIndex));
        if (definition.ContainsKey("frame_rects"))
        {
            var rectangles = definition["frame_rects"].AsGodotArray();
            int packedIndex = 0;
            foreach (string priorAction in order)
            {
                if (!actions.ContainsKey(priorAction)) continue;
                var priorMetadata = actions[priorAction].AsGodotDictionary();
                int priorCount = Mathf.Max(1, ReadInt(priorMetadata, "frames", 1));
                if (priorAction == action)
                {
                    packedIndex += directionIndex * count + frameIndex;
                    if (packedIndex >= rectangles.Count) break;
                    var packed = rectangles[packedIndex].AsGodotArray();
                    return new Rect2(packed[0].AsInt32(), packed[1].AsInt32(), packed[2].AsInt32(), packed[3].AsInt32());
                }
                packedIndex += priorCount * 4;
            }
            throw new InvalidOperationException($"Packed creature frame_rects does not contain {action}/{direction}/{frameIndex}.");
        }
        int row = actionIndex * 4 + directionIndex;
        return new Rect2(frameIndex * size.X, row * size.Y, size.X, size.Y);
    }

    private void ApplyAnimation(bool restart, bool preserveLoopPhase = false)
    {
        if (_sprite?.SpriteFrames is not { } frames) return;
        string name = AnimName(_action, _direction);
        if (!frames.HasAnimation(name)) return;
        bool keepPhase = preserveLoopPhase && frames.HasAnimation(_sprite.Animation)
            && frames.GetAnimationLoopMode(_sprite.Animation) != SpriteFrames.LoopMode.None
            && frames.GetAnimationLoopMode(name) != SpriteFrames.LoopMode.None;
        int frame = keepPhase ? Mathf.Min(_sprite.Frame, frames.GetFrameCount(name) - 1) : 0;
        float progress = keepPhase ? _sprite.FrameProgress : 0;
        if (restart || _sprite.Animation != name) _sprite.Play(name);
        if (restart) _sprite.SetFrameAndProgress(frame, progress);
    }

    private void AttachSprite(Node host, AnimatedSprite2D sprite)
    {
        if (GodotObject.IsInstanceValid(host) && GodotObject.IsInstanceValid(sprite) && sprite.GetParent() is null)
            host.AddChild(sprite);
    }

    private void OnAnimationFinished()
    {
        if (_sprite?.SpriteFrames is null) return;
        ActionCompleted?.Invoke(_action);
        if (_action == "death") return;
        bool loop = _sprite.SpriteFrames.GetAnimationLoopMode(AnimName(_action, _direction)) != SpriteFrames.LoopMode.None;
        if (!loop)
        {
            _actionLocked = false;
            _combatFacingLocked = false;
            _action = _moving ? "walk" : RestAction;
            ApplyAnimation(restart: true);
        }
    }

    private static string AnimName(string action, string direction) => $"{action}_{direction}";

    private static Vector2I ReadCellSize(Godot.Collections.Dictionary definition)
    {
        var values = definition["cell_px"].AsGodotArray();
        if (values.Count < 2) throw new InvalidOperationException("Creature asset cell_px must contain width and height.");
        return new Vector2I(values[0].AsInt32(), values[1].AsInt32());
    }

    private static Vector2 ReadDisplayScale(Godot.Collections.Dictionary definition)
    {
        if (!definition.TryGetValue("display_scale", out var value)) return Vector2.One;
        var axes = value.AsGodotArray();
        if (axes.Count == 2)
        {
            var scale = new Vector2(axes[0].AsSingle(), axes[1].AsSingle());
            if (scale.IsFinite() && scale.X > 0 && scale.Y > 0) return scale;
        }
        throw new InvalidOperationException("Creature display_scale must contain two positive, finite scale factors.");
    }

    private static List<string> ReadStringArray(Godot.Collections.Dictionary dictionary, string key)
    {
        if (!dictionary.ContainsKey(key)) return new List<string>();
        var result = new List<string>();
        foreach (Variant value in dictionary[key].AsGodotArray()) result.Add(value.AsString());
        return result;
    }

    // For definitions from the compact runtime manifest, directions are the canonical contract above.
    private static Godot.Collections.Dictionary FindRootDirections(Godot.Collections.Dictionary definition) => definition;
    private static int ReadInt(Godot.Collections.Dictionary dictionary, string key, int fallback) => dictionary.ContainsKey(key) ? dictionary[key].AsInt32() : fallback;
    private static float ReadFloat(Godot.Collections.Dictionary dictionary, string key, float fallback) => dictionary.ContainsKey(key) ? dictionary[key].AsSingle() : fallback;
    private static bool ReadBool(Godot.Collections.Dictionary dictionary, string key, bool fallback) => dictionary.ContainsKey(key) ? dictionary[key].AsBool() : fallback;

    private static List<string> DefaultActionOrder(Godot.Collections.Dictionary actions)
    {
        var result = new List<string>();
        foreach (string action in new[] { "idle", "walk", "attack", "hit", "death", "telegraph", "melee", "slam", "rift", "phase_shift", "recovery" })
            if (actions.ContainsKey(action)) result.Add(action);
        return result;
    }
}
