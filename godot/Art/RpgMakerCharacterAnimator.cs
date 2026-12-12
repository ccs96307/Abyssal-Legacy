using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Combat;
using AbyssalLegacy.Application;

namespace AbyssalLegacy.Art;

[GlobalClass]
public partial class RpgMakerCharacterAnimator : Node
{
    private const int LpcCell = 128;
    private int LpcVirtualCell => HeroAppearanceStyle.CellSize(AppearanceStyleId);
    private float LpcTextureDensity => HeroAppearanceStyle.Density(AppearanceStyleId);
    private Vector2 _lpcNativeOffset;
    private const string LpcArt = "res://Assets/Art/SwordReference/";
    private static readonly Dictionary<(string Style, string Kind, Color Accent), Texture2D> LpcBladePalettes = new();
    private const string EquipmentPaletteShaderPath = "res://Art/HeroEquipmentPalette.gdshader";

    private static readonly string[] Directions = ["down", "left", "right", "up"];
    [Export] public string WalkSheetPath { get; set; } = "res://Assets/Art/CharactersRpgMaker/hero_v2_walk.png";
    [Export] public string AttackSheetPath { get; set; } = "res://Assets/Art/CharactersRpgMaker/hero_v2_swing.png";
    [Export] public string AttackGripPath { get; set; } = "res://Assets/Art/CharactersRpgMaker/hero_v2_swing.json";
    [Export] public string RollSheetPath { get; set; } = "res://Assets/Art/CharactersRpgMaker/hero_v2_roll.png";
    [Export] public NodePath SpritePath { get; set; } = new("../RpgMakerSprite");
    [Export] public float WalkFps { get; set; } = 7f;
    [Export] public string StartingWeapon { get; set; } = "";

    private AnimatedSprite2D _sprite = null!;
    private HeroEquipmentVisual? _equipment;
    private bool _lpcHasWeapon;
    private Color _lpcBladeAccent = Colors.White;
    private ShaderMaterial? _lpcArmorMaterial;
    private string _lpcArmor = "";
    private string _lpcWeaponKind = "sword";
    private string _renderedWeaponKind = "sword";
    private string _lpcWeapon = "";
    private Node? _campAtmosphere;
    public bool UseLpcWarrior { get; set; }
    public string AppearanceStyleId { get; set; } = HeroAppearanceStyle.Original;
    public bool UseCampRhythm { get; set; }
    public bool ShowCombatAim { get; set; }
    private PlayerCombatController? _controller;
    private bool _moving, _drivenByCombat;
    private float _breathClock, _elapsed;
    private float _guardProgress;
    private bool _guardMoving;
    private Vector2 _aim = Vector2.Down;
    private Vector2 _restPosition, _restScale;
    public AnimatedSprite2D Sprite => ActiveSprite;
    public string FacingDirection { get; private set; } = "down";
    public string CurrentAction { get; private set; } = "idle";
    public bool UsesHighDetailAppearance => _workshopLpcSprite is null && UseLpcWarrior && HeroAppearanceStyle.IsHighDetail(AppearanceStyleId);
    private bool InAction => CurrentAction is "attack" or "dodge";
    public event Action<string>? ActionCompleted;
    public Vector2 StrikePlaneOffset => _restPosition;
    public float NativeScale => _restScale.X;
    public float WeaponReachScale => _lpcWeaponKind switch
    {
        "dagger" => .60f, "staff" => 1.10f, "greatsword" => 1.16f, _ => 1f,
    };
    public bool HasWeapon => _workshopLpcSprite is not null || (UseLpcWarrior ? _lpcHasWeapon : _equipment?.Weapon.Length > 0);

    public override void _Ready()
    {
        _sprite = GetNodeOrNull<AnimatedSprite2D>(SpritePath) ?? throw new InvalidOperationException($"Missing hero sprite at {SpritePath}");
        _restPosition = _sprite.Position;
        _restScale = _sprite.Scale;
        PixelArtFactory.ApplyPixelRules(_sprite);
        if (UseLpcWarrior)
        {
            AppearanceStyleId = HeroAppearanceStyle.Normalize(AppearanceStyleId);
            ConfigureLpcWarrior();
            ConfigureLpcArmorPalette();
            ConfigureWardrobe();
        }
        else
        {
            _equipment = new HeroEquipmentVisual { Name = "EquipmentVisual" };
            _sprite.AddChild(_equipment);
            LoadAttackGripAnchors();
            Configure(GD.Load<Texture2D>(WalkSheetPath), GD.Load<Texture2D>(AttackSheetPath));
        }
        SetEquipment(StartingWeapon, "");
        RenderPose();
        _controller = GetParent() as PlayerCombatController;
        if (_controller != null)
        {
            _controller.AttackStarted += dir => StartFromCombat("attack", dir);
            _controller.DodgeStarted += dir => StartFromCombat("dodge", dir);
            _controller.AttackEnded += FinishCombatAction;
            _controller.DodgeEnded += FinishCombatAction;
        }
    }

    public void Configure(Texture2D walk, Texture2D attack)
    {
        var roll = GD.Load<Texture2D>(RollSheetPath);
        if (walk.GetHeight() != 192 || walk.GetWidth() is not (144 or 384 or 576) ||
            attack.GetSize() != new Vector2(HeroSwordStroke.AttackFrameCount * 48, 192) || roll.GetSize() != new Vector2(288, 192))
            throw new InvalidOperationException("Invalid 48px four-direction hero sheet.");
        using var frames = new SpriteFrames();
        frames.RemoveAnimation("default");
        bool expanded = walk.GetWidth() >= 384;
        for (int row = 0; row < Directions.Length; row++)
        {
            void Add(string action, Texture2D sheet, int[] cells, float speed, bool loops)
            {
                string name = $"{action}_{Directions[row]}";
                frames.AddAnimation(name);
                frames.SetAnimationSpeed(name, speed);
                frames.SetAnimationLoopMode(name, loops ? SpriteFrames.LoopMode.Linear : SpriteFrames.LoopMode.None);
                foreach (int col in cells)
                {
                    using var region = PixelArtFactory.MakeRegion(sheet, new Vector2I(48, 48), col, row);
                    frames.AddFrame(name, region);
                }
            }
            Add("idle", walk, walk.GetWidth() == 576 ? [8, 9, 10, 11] : [1], 5, true);
            Add("walk", walk, expanded ? [0, 1, 2, 3, 4, 5, 6, 7] : [0, 1, 2, 1], expanded ? Mathf.Max(WalkFps, 12) : WalkFps, true);
            Add("attack", attack, Enumerable.Range(0, HeroSwordStroke.AttackFrameCount).ToArray(), HeroSwordStroke.AttackFps, false);
            Add("dodge", roll, [0, 1, 2, 3, 4, 5], 6 / HeroSwordStroke.RollDuration, false);
        }
        _sprite.SpriteFrames = frames;
        Locomotion();
    }

    private readonly System.Collections.Generic.Dictionary<string, Vector2[]> _elbowAnchors = new();
    private readonly System.Collections.Generic.Dictionary<string, Vector2[]> _walkGripAnchors = new();
    private readonly System.Collections.Generic.Dictionary<string, Vector2[]> _walkElbowAnchors = new();

    private void LoadAttackGripAnchors()
    {
        if (!FileAccess.FileExists(AttackGripPath))
            throw new InvalidOperationException($"Missing sword-motion grip metadata: {AttackGripPath}");
        using var json = new Json();
        var parse = json.Parse(FileAccess.GetFileAsString(AttackGripPath));
        if (parse != Error.Ok || json.Data.VariantType != Variant.Type.Dictionary)
            throw new InvalidOperationException($"Invalid sword-motion grip metadata: {AttackGripPath}");
        var root = json.Data.AsGodotDictionary();
        _walkGripAnchors.Clear();
        _walkElbowAnchors.Clear();
        if (root.ContainsKey("walkGrips"))
        {
            var walkGrips = root["walkGrips"].AsGodotDictionary();
            foreach (string direction in Directions)
            {
                if (!walkGrips.ContainsKey(direction))
                    throw new InvalidOperationException($"Sword-motion metadata has no {direction} walk grip sequence.");
                var points = walkGrips[direction].AsGodotArray();
                if (points.Count != 12)
                    throw new InvalidOperationException($"Expected 12 {direction} walk grips, got {points.Count}.");
                var anchors = new Vector2[points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    var pair = points[i].AsGodotArray();
                    if (pair.Count != 2)
                        throw new InvalidOperationException($"Invalid {direction} walk grip at pose {i}.");
                    anchors[i] = new Vector2((float)pair[0].AsDouble(), (float)pair[1].AsDouble());
                }
                _walkGripAnchors[direction] = anchors;
            }
        }
        if (root.ContainsKey("walkElbows"))
        {
            var walkElbows = root["walkElbows"].AsGodotDictionary();
            foreach (string direction in Directions)
            {
                if (!walkElbows.ContainsKey(direction))
                    throw new InvalidOperationException($"Sword-motion metadata has no {direction} walk elbow sequence.");
                var points = walkElbows[direction].AsGodotArray();
                if (points.Count != 12)
                    throw new InvalidOperationException($"Expected 12 {direction} walk elbows, got {points.Count}.");
                var anchors = new Vector2[points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    var pair = points[i].AsGodotArray();
                    if (pair.Count != 2)
                        throw new InvalidOperationException($"Invalid {direction} walk elbow at pose {i}.");
                    anchors[i] = new Vector2((float)pair[0].AsDouble(), (float)pair[1].AsDouble());
                }
                _walkElbowAnchors[direction] = anchors;
            }
        }
        if (!root.ContainsKey("fps") || !Mathf.IsEqualApprox((float)root["fps"].AsDouble(), HeroSwordStroke.AttackFps))
            throw new InvalidOperationException($"Sword-motion metadata must run at {HeroSwordStroke.AttackFps:0} fps.");
        var grips = root["grips"].AsGodotDictionary();
        var elbows = root["elbows"].AsGodotDictionary();
        foreach (string direction in Directions)
        {
            if (!grips.ContainsKey(direction))
                throw new InvalidOperationException($"Sword-motion metadata has no {direction} grip sequence.");
            var points = grips[direction].AsGodotArray();
            if (points.Count != HeroSwordStroke.AttackFrameCount)
                throw new InvalidOperationException($"Expected {HeroSwordStroke.AttackFrameCount} {direction} grips.");
            var anchors = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                var pair = points[i].AsGodotArray();
                if (pair.Count != 2)
                    throw new InvalidOperationException($"Invalid {direction} grip at frame {i}.");
                anchors[i] = new Vector2((float)pair[0].AsDouble(), (float)pair[1].AsDouble());
            }
            HeroSwordStroke.SetGripAnchors(direction, anchors);
            var joints = elbows[direction].AsGodotArray();
            if (joints.Count != anchors.Length)
                throw new InvalidOperationException($"Expected {anchors.Length} {direction} elbows.");
            var forearm = new Vector2[joints.Count];
            for (int i = 0; i < joints.Count; i++)
            {
                var point = joints[i].AsGodotArray();
                forearm[i] = new Vector2((float)point[0].AsDouble(), (float)point[1].AsDouble());
            }
            _elbowAnchors[direction] = forearm;
        }
        if (!root.ContainsKey("bladeKeys"))
            throw new InvalidOperationException("Sword-motion metadata has no authored bladeKeys.");
        {
            var blades = root["bladeKeys"].AsGodotDictionary();
            foreach (string direction in Directions)
            {
                if (!blades.ContainsKey(direction))
                    throw new InvalidOperationException($"Sword-motion metadata has no {direction} blade keys.");
                var points = blades[direction].AsGodotArray();
                var keys = new HeroSwordStroke.BladeKey[points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    var item = points[i].AsGodotDictionary();
                    var hilt = item["hilt"].AsGodotArray();
                    var tip = item["tip"].AsGodotArray();
                    int frame = (int)item["frame"].AsInt64();
                    var hiltPoint = new Vector2((float)hilt[0].AsDouble(), (float)hilt[1].AsDouble());
                    var tipPoint = new Vector2((float)tip[0].AsDouble(), (float)tip[1].AsDouble());
                    if (hiltPoint.DistanceSquaredTo(tipPoint) < .01f)
                        throw new InvalidOperationException($"Zero-length {direction} blade key at frame {frame}.");
                    keys[i] = new HeroSwordStroke.BladeKey((int)item["frame"].AsInt64(),
                        hiltPoint, tipPoint, item.ContainsKey("projection")
                            ? (float)item["projection"].AsDouble()
                            : HeroSwordStroke.ProjectionForFrame(frame));
                }
                HeroSwordStroke.SetBladeKeys(direction, keys);
            }
        }
    }

    public static Rect2 GetPatternRect(string direction, int pattern)
    {
        int row = Array.IndexOf(Directions, direction);
        if (row < 0 || pattern is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(pattern));
        return new Rect2(pattern * 48, row * 48, 48, 48);
    }

    public void SetMotion(Vector2 velocity)
    {
        _moving = velocity.LengthSquared() > .04f;
        if (InAction) return;
        if (_controller is { } combat && (combat.IsGuarding || ShowCombatAim
            || (UsesHighDetailAppearance && _guardProgress > .001f))) Face(combat.GuardFacing);
        else if (_moving) Face(velocity);
        Locomotion();
    }

    internal void SetGuardPose(float raisedProgress, bool moving)
    {
        if (!UseLpcWarrior) return;
        _guardProgress = Mathf.Clamp(raisedProgress, 0, 1);
        _guardMoving = moving;
    }

    public void Face(Vector2 direction)
    {
        if (direction.LengthSquared() < .01f) return;
        string next = HeroSwordStroke.Facing(direction);
        if (FacingDirection == next) return;
        FacingDirection = next;
        _equipment?.SetFacing(FacingDirection);
        if (!InAction) { Locomotion(); RenderPose(); }
    }

    public bool PlayAttack(Vector2 facing) => PlayAction("attack", facing);
    public bool PlayAction(string action) => PlayAction(action, Vector2.Zero);

    public bool PlayAction(string action, Vector2 facing)
    {
        if (action == "hit") return true; // Taking damage does not cancel a committed stroke.
        if (action == "death") { _moving = false; Locomotion(); RenderPose(); return true; }
        if (action is not ("attack" or "dodge")) return false;
        if (facing.LengthSquared() > .01f) Face(facing);
        _aim = facing.LengthSquared() > .01f ? facing.Normalized() : FacingDirection switch
        {
            "up" => Vector2.Up, "left" => Vector2.Left, "right" => Vector2.Right, _ => Vector2.Down
        };
        CurrentAction = action;
        _drivenByCombat = false;
        _elapsed = 0;
        string pose = UseLpcWarrior && action == "attack" && !HasWeapon ? "unarmed" : action;
        var sprite = ActiveSprite;
        sprite.Animation = $"{pose}_{FacingDirection}";
        sprite.Pause();
        RenderPose();
        return true;
    }

    public void SetEquipment(string weapon, string armor)
    {
        if (UseLpcWarrior)
        {
            _lpcHasWeapon = !string.IsNullOrWhiteSpace(weapon);
            if (_lpcWeapon != weapon)
            {
                _lpcWeapon = weapon;
                _lpcWeaponKind = WeaponAffixes.GetWeaponBase(weapon)?.Kind ?? "sword";
                InstallLpcWeaponLook(Colors.White);
            }
            _lpcArmor = armor?.Trim() ?? "";
            ApplyLpcArmorPalette();
        }
        else
            _equipment?.SetEquipment(weapon, armor);
    }

    public void SetAppearanceStyle(string styleId)
    {
        string style = HeroAppearanceStyle.Normalize(styleId);
        if (style == AppearanceStyleId) return;
        foreach (var key in LpcBladePalettes.Keys.Where(k => k.Style == HeroAppearanceStyle.CustomBase).ToArray())
            LpcBladePalettes.Remove(key);
        AppearanceStyleId = style;
        if (!IsInsideTree() || !UseLpcWarrior) return;

        // Rebuild only the sprite frames. Combat controller, equipment modules,
        // wardrobe state, facing, motion timing and save data remain untouched.
        string action = CurrentAction;
        string animation = _sprite.Animation.ToString();
        int frame = _sprite.Frame;
        float frameProgress = _sprite.FrameProgress;
        bool wasPlaying = _sprite.IsPlaying();
        float actionClock = _elapsed;
        ConfigureLpcWarrior();
        CurrentAction = action;
        _elapsed = actionClock;
        if (_sprite.SpriteFrames.HasAnimation(animation))
        {
            if (_sprite.Animation != animation) _sprite.Animation = animation;
            int last = _sprite.SpriteFrames.GetFrameCount(animation) - 1;
            if (wasPlaying) _sprite.Play(animation);
            else _sprite.Pause();
            _sprite.SetFrameAndProgress(Mathf.Clamp(frame, 0, last), frameProgress);
        }
        ApplyLpcArmorPalette();
        _renderedWeaponKind = "";
        InstallLpcWeaponLook(_lpcBladeAccent);
        UpdateWardrobePortrait();
        if (!InAction) RenderPose();
    }

    private void ConfigureLpcArmorPalette()
    {
        var shader = GD.Load<Shader>(EquipmentPaletteShaderPath);
        if (shader is null)
        {
            GD.PushWarning($"LPC armor palette shader missing: {EquipmentPaletteShaderPath}");
            return;
        }
        _lpcArmorMaterial = new ShaderMaterial { Shader = shader };
        _sprite.Material = _lpcArmorMaterial;
        _lpcArmorMaterial.SetShaderParameter("palette_enabled", false);
        ApplyLpcArmorPalette();
    }

    private void ApplyLpcArmorPalette()
    {
        if (_lpcArmorMaterial is null) return;
        _lpcArmorMaterial.SetShaderParameter("lpc_armor_enabled",
            !_wardrobePieces.ContainsKey("chest") && !string.IsNullOrWhiteSpace(_lpcArmor));
        _lpcArmorMaterial.SetShaderParameter("lpc_armor_tint", LpcArmorTint(_lpcArmor));
    }

    private static Color LpcArmorTint(string armor)
    {
        if (armor.Contains("wayfarer", StringComparison.OrdinalIgnoreCase)) return new Color("#4e91b5");
        if (armor.Contains("chitin", StringComparison.OrdinalIgnoreCase) || armor.Contains("iron", StringComparison.OrdinalIgnoreCase)
            || armor.Contains("plate", StringComparison.OrdinalIgnoreCase)) return new Color("#82939c");
        if (armor.Contains("bone", StringComparison.OrdinalIgnoreCase)) return new Color("#c6b48d");
        if (armor.Contains("hide", StringComparison.OrdinalIgnoreCase) || armor.Contains("leather", StringComparison.OrdinalIgnoreCase)
            || armor.Contains("goblin", StringComparison.OrdinalIgnoreCase)) return new Color("#a56842");
        if (armor.Contains("abyss", StringComparison.OrdinalIgnoreCase) || armor.Contains("crystal", StringComparison.OrdinalIgnoreCase)) return new Color("#469b9c");
        if (armor.Contains("robe", StringComparison.OrdinalIgnoreCase) || armor.Contains("cloth", StringComparison.OrdinalIgnoreCase)) return new Color("#88739e");
        return new Color("#7c8993");
    }

    public void SetBladeAccent(Color accent)
    {
        if (!UseLpcWarrior) return;
        if (accent == Colors.White)
        {
            accent = _lpcWeapon switch
            {
                "Rat Fang" => new Color("#c8be84"), "Echo Fang" => new Color("#a281aa"),
                "Ironbound Blade" => new Color("#9daeb9"), "Moonlit Blade" => new Color("#8baddf"),
                "Ashen Blade" => new Color("#c58b67"), "Wayfarer Blade" => new Color("#93ae9e"),
                "Deepstone Blade" => new Color("#a79581"), "Stormworn Blade" => new Color("#78bac3"),
                _ => Colors.White,
            };
        }
        InstallLpcWeaponLook(accent);
    }

    private void InstallLpcWeaponLook(Color accent)
    {
        if (_lpcBladeAccent == accent && _renderedWeaponKind == _lpcWeaponKind) return;
        _lpcBladeAccent = accent;
        _renderedWeaponKind = _lpcWeaponKind;
        var sheet = LpcSlashPalette(AppearanceStyleId, _lpcWeaponKind, accent);
        var frames = _sprite.SpriteFrames;
        for (int row = 0; row < Directions.Length; row++)
        {
            string animation = $"attack_{Directions[row]}";
            string file = (_lpcWeaponKind == "sword" ? "slash" : _lpcWeaponKind) + "_attack.png";
            for (int frame = 0; frame < frames.GetFrameCount(animation); frame++)
            {
                if (HeroAppearanceStyle.TryGetPackedCel(AppearanceStyleId, file, animation, frame, out var cel))
                    frames.SetFrame(animation, frame, HeroAppearanceStyle.MakePackedFrame(sheet, cel));
                else if (HeroAppearanceStyle.IsHighDetail(AppearanceStyleId))
                    throw new InvalidOperationException($"High-detail hero weapon atlas has no packed frame: {file} / {animation} / {frame}");
                else
                    frames.SetFrame(animation, frame, PixelArtFactory.MakeRegion(sheet, new Vector2I(LpcCell, LpcCell), frame, row));
            }
        }
    }

    private static Texture2D LpcSlashPalette(string styleId, string kind, Color accent)
    {
        string variantPrefix = kind == "sword" ? "slash" : kind;
        Texture2D original = GD.Load<Texture2D>(HeroAppearanceStyle.TexturePath(styleId, variantPrefix + "_attack.png"));
        if (accent == Colors.White) return original;
        var key = (Style: HeroAppearanceStyle.Normalize(styleId), Kind: kind, Accent: accent);
        if (LpcBladePalettes.TryGetValue(key, out var cached)) return cached;

        using var image = original.GetImage();
        var maskTexture = GD.Load<Texture2D>(HeroAppearanceStyle.TexturePath(styleId, variantPrefix + "_blade_mask.png"));
        using var mask = maskTexture.GetImage();
        image.Convert(Image.Format.Rgba8);
        mask.Convert(Image.Format.Rgba8);
        if (mask.GetSize() != image.GetSize())
        {
            if (HeroAppearanceStyle.IsHighDetail(styleId))
                throw new InvalidOperationException($"High-detail hero weapon mask does not match its atlas: {variantPrefix}");
            return original;
        }
        int width = image.GetWidth();
        byte[] maskPixels = mask.GetData();
        for (int i = 3; i < maskPixels.Length; i += 4)
        {
            if (maskPixels[i] == 0) continue;
            int pixel = i / 4;
            int x = pixel % width, y = pixel / width;
            Color steel = image.GetPixel(x, y);
            float light = steel.Luminance;
            Color dyed = light < .72f
                ? new Color("#252638").Lerp(accent, light / .72f)
                : accent.Lerp(new Color("#fff5d7"), (light - .72f) / .28f);
            image.SetPixel(x, y, steel.Lerp(dyed, .82f));
        }
        var variant = ImageTexture.CreateFromImage(image);
        if (HeroAppearanceStyle.IsHighDetail(styleId))
        {
            // High-density sheets are large. Keep at most the currently required
            // colored atlas in memory; the uncolored source atlas remains reusable.
            foreach (var old in LpcBladePalettes.Keys.Where(k => k.Style == HeroAppearanceStyle.CustomBase && k != key).ToArray())
                LpcBladePalettes.Remove(old);
        }
        LpcBladePalettes.Add(key, variant);
        return variant;
    }

    public void SetThreatened(bool value) => _equipment?.SetThreatened(value);

    private void StartFromCombat(string action, Vector2 direction)
    {
        PlayAction(action, direction);
        _drivenByCombat = true;
    }

    private void FinishCombatAction()
    {
        if (!InAction) return;
        string completed = CurrentAction;
        _moving = _controller is not null && _controller.Velocity.LengthSquared() > .04f;
        Locomotion();
        RenderPose();
        ActionCompleted?.Invoke(completed);
    }

    private void Locomotion()
    {
        CurrentAction = _moving ? "walk" : "idle";
        string name = $"{CurrentAction}_{FacingDirection}";
        var sprite = ActiveSprite;
        sprite.SpeedScale = _moving && _controller?.IsSprinting == true ? PlayerCombatController.SprintMultiplier : 1f;
        if (TryPlayWorkshopLpcGuard()) return;
        if (UsesHighDetailAppearance && _guardProgress > .001f)
        {
            bool guardWalking = _guardProgress >= .999f && _moving && _guardMoving;
            string guardName = $"{(guardWalking ? "guardwalk" : "guard")}_{FacingDirection}";
            if (_sprite.Animation != guardName)
            {
                _sprite.Animation = guardName;
                if (guardWalking) _sprite.Play(guardName);
                else _sprite.Pause();
            }
            if (guardWalking)
            {
                if (!_sprite.IsPlaying()) _sprite.Play(guardName);
            }
            else
            {
                if (_sprite.IsPlaying()) _sprite.Pause();
                int progressFrame = Mathf.Clamp(Mathf.RoundToInt(_guardProgress * 4), 0, 4);
                if (_sprite.Frame != progressFrame) _sprite.SetFrameAndProgress(progressFrame, 0);
            }
            return;
        }
        if (UseCampRhythm && _workshopLpcSprite is null && !_moving)
        {
            if (_sprite.Animation != name) _sprite.Animation = name;
            if (_sprite.IsPlaying()) _sprite.Pause();
            _campAtmosphere ??= GetParent().GetParent()?.GetNodeOrNull<Node>("CampAtmosphere");
            _sprite.SetFrameAndProgress(CampVisualBeat.FrameAt(CampVisualBeat.Read(_campAtmosphere), 2), 0);
            return;
        }
        if (sprite.Animation != name || !sprite.IsPlaying()) sprite.Play(name);
    }

    public override void _Process(double delta)
    {
        _breathClock += (float)delta;
        if (_controller != null && !InAction) SetMotion(_controller.Velocity);
        if (InAction)
        {
            if (_drivenByCombat && _controller != null)
                _elapsed = CurrentAction == "attack" ? _controller.AttackElapsed : _controller.RollElapsed;
            else
            {
                _elapsed += (float)delta;
                float attackDuration = _workshopLpcSprite is not null
                    ? WorkshopLpcAttackDuration : UseLpcWarrior ? LpcWarriorStroke.Duration : HeroSwordStroke.Duration;
                float duration = CurrentAction == "attack" ? attackDuration : HeroSwordStroke.RollDuration;
                if (_elapsed >= duration) FinishCombatAction();
            }
        }
        RenderPose();
        if (UseLpcWarrior && _controller?.WorldUnit == Main.SurfaceActorUnit) PublishForegroundPose();
    }

    private static readonly StringName PoseUniform = "campaign_pose";
    private static readonly StringName CelsUniform = "campaign_cels";
    private static readonly StringName CellSizeUniform = "campaign_cell_size";
    private static readonly StringName CellBoundsUniform = "campaign_cell_bounds";
    private AtlasTexture? _revealedFrame;

    internal static void ResetForegroundPose()
    {
        RenderingServer.GlobalShaderParameterSet(PoseUniform, Vector4.Zero);
        RenderingServer.GlobalShaderParameterSet(CelsUniform, default(Variant));
        RenderingServer.GlobalShaderParameterSet(CellSizeUniform, new Vector2(LpcCell, LpcCell));
        RenderingServer.GlobalShaderParameterSet(CellBoundsUniform, Vector4.Zero);
    }

    // Run after RenderPose, including on the frame combat returns to idle.
    private void PublishForegroundPose()
    {
        var frame = InAction ? _sprite.SpriteFrames.GetFrameTexture(_sprite.Animation, _sprite.Frame) as AtlasTexture : null;
        if (frame == _revealedFrame) return;
        if (frame == null)
            ResetForegroundPose();
        else
        {
            if (frame.Atlas != _revealedFrame?.Atlas)
                RenderingServer.GlobalShaderParameterSet(CelsUniform, frame.Atlas.GetRid());
            var bounds = frame.Margin;
            RenderingServer.GlobalShaderParameterSet(CellSizeUniform, new Vector2(LpcVirtualCell, LpcVirtualCell));
            RenderingServer.GlobalShaderParameterSet(CellBoundsUniform,
                new Vector4(bounds.Position.X, bounds.Position.Y, frame.Region.Size.X, frame.Region.Size.Y));
            var corner = frame.Region.Position;
            RenderingServer.GlobalShaderParameterSet(PoseUniform, new Vector4(corner.X, corner.Y,
                (CurrentAction == "dodge" ? -1f : 1f) / _sprite.Scale.X, 1f / _sprite.Scale.Y));
        }
        _revealedFrame = frame;
    }

    private void ConfigureLpcWarrior()
    {
        HeroAppearanceStyle.EnsureAssetsReady(AppearanceStyleId);
        const int baseline = 96;
        int density = Mathf.Max(1, (int)LpcTextureDensity);
        int virtualCell = LpcVirtualCell;
        var frames = new SpriteFrames();
        frames.RemoveAnimation("default");
        var actions = new List<(string Action, string Resource, bool Loop)>
        {
            ("idle", "lpc_idle.png", true), ("walk", "lpc_walk.png", true),
            ("attack", "slash_attack.png", false), ("unarmed", "lpc_unarmed_attack.png", false),
            ("dodge", LpcRollAnimation.FileName, false)
        };
        if (HeroAppearanceStyle.IsHighDetail(AppearanceStyleId))
        {
            actions.Add(("guard", "lpc_guard.png", false));
            actions.Add(("guardwalk", "lpc_guard.png", true));
        }
        foreach (var (action, resource, loop) in actions)
        {
            string sheetPath = HeroAppearanceStyle.TexturePath(AppearanceStyleId, resource);
            var sheet = GD.Load<Texture2D>(sheetPath);
            if (action == "dodge" && density == 1 && sheet.GetSize() != new Vector2(LpcCell * LpcRollAnimation.FrameCount, LpcCell * Directions.Length))
                throw new InvalidOperationException("Invalid LPC roll atlas dimensions.");
            for (int row = 0; row < Directions.Length; row++)
            {
                string name = $"{action}_{Directions[row]}";
                frames.AddAnimation(name);
                frames.SetAnimationSpeed(name, 1 / CampVisualBeat.CelSeconds);
                frames.SetAnimationLoopMode(name, loop ? SpriteFrames.LoopMode.Linear : SpriteFrames.LoopMode.None);
                string metadataAction = action == "unarmed" ? "unarmed" : action;
                string metadataKey = $"{metadataAction}_{Directions[row]}";
                bool packed = HeroAppearanceStyle.TryGetPackedCel(AppearanceStyleId, resource, metadataKey, 0, out _);
                if (density > 1 && !packed)
                    throw new InvalidOperationException($"High-detail hero atlas has no packed frames for {resource} / {metadataKey}.");
                int frameCount = packed
                    ? GetPackedFrameCount(AppearanceStyleId, resource, metadataKey)
                    : sheet.GetWidth() / LpcCell;
                if (density > 1 && action == "guard" && frameCount != 5)
                    throw new InvalidOperationException($"Expected five guard progress frames for {Directions[row]}, got {frameCount}.");
                if (density > 1 && (action is "walk" or "guardwalk") && frameCount != 9)
                    throw new InvalidOperationException($"Expected nine locomotion frames for {Directions[row]}, got {frameCount}.");
                if (action == "dodge" && frameCount != LpcRollAnimation.FrameCount)
                    throw new InvalidOperationException($"Expected {LpcRollAnimation.FrameCount} roll frames for {Directions[row]}, got {frameCount}.");
                for (int column = 0; column < frameCount; column++)
                {
                    float duration = density > 1 && (action is "walk" or "guardwalk") && (column == 0 || column == 8)
                        ? .5f : 1f;
                    if (HeroAppearanceStyle.TryGetPackedCel(AppearanceStyleId, resource, metadataKey, column, out var cel))
                        frames.AddFrame(name, HeroAppearanceStyle.MakePackedFrame(sheet, cel), duration);
                    else
                        frames.AddFrame(name, PixelArtFactory.MakeRegion(sheet, new Vector2I(LpcCell, LpcCell), column, row), duration);
                }
            }
        }
        _sprite.SpriteFrames = frames;
        _lpcNativeOffset = new Vector2(-_restPosition.X / _restScale.X,
            LpcCell * .5f - baseline - _restPosition.Y / _restScale.Y);
        _sprite.Scale = _restScale / density;
        _sprite.Offset = _lpcNativeOffset * density;
        RefreshWardrobeScale();
        if (_workshopLpcSprite is null) Locomotion();
    }

    private static int GetPackedFrameCount(string styleId, string resource, string animation)
    {
        int count = 0;
        while (HeroAppearanceStyle.TryGetPackedCel(styleId, resource, animation, count, out _)) count++;
        return count;
    }

    private void RenderLpcPose()
    {
        if (!InAction) return;
        if (CurrentAction == "dodge")
        {
            _sprite.Frame = LpcRollAnimation.FrameAt(_elapsed);
            return;
        }
        int count = _sprite.SpriteFrames.GetFrameCount(_sprite.Animation);
        _sprite.Frame = Mathf.Clamp((int)(_elapsed / LpcWarriorStroke.Duration * count), 0, count - 1);
    }

    private void RenderPose()
    {
        if (_workshopLpcSprite is not null)
        {
            RenderWorkshopLpcPose();
            return;
        }
        if (UseLpcWarrior)
        {
            RenderLpcPose();
            return;
        }
        _sprite.Scale = _restScale;
        _sprite.Position = _restPosition;
        int step = _sprite.Frame;
        int poseIndex = CurrentAction == "idle" ? step + 8 : step;
        var restPose = HeroSwordStroke.RestPose(FacingDirection);
        int fallbackWalkPose = CurrentAction == "idle" ? 1 : step / 2;
        var grip = CurrentAction is "walk" or "idle"
            ? _walkGripAnchors.TryGetValue(FacingDirection, out var walkGrips) && poseIndex < walkGrips.Length
                ? walkGrips[poseIndex]
                : HeroSwordStroke.RestGrip(FacingDirection, fallbackWalkPose != 3 ? fallbackWalkPose : 1)
            : restPose.BladeHilt;
        float angle = restPose.Angle;
        float bladeLengthScale = restPose.LengthScale;
        bool sweeping = false;
        int attackFrame = -1;
        switch (CurrentAction)
        {
            case "attack":
                var stroke = HeroSwordStroke.Sample(_aim, _elapsed);
                attackFrame = stroke.Frame;
                string bodyAnimation = $"attack_{FacingDirection}";
                if (_sprite.Animation != bodyAnimation)
                {
                    _sprite.Animation = bodyAnimation;
                    _sprite.Pause();
                }
                _sprite.Frame = stroke.Frame;
                grip = stroke.BladeHilt;
                angle = stroke.Angle;
                bladeLengthScale = stroke.LengthScale;
                sweeping = _elapsed >= HeroSwordStroke.TrailStart && _elapsed <= HeroSwordStroke.TrailEnd;
                break;
            case "dodge":
                float t = Mathf.Clamp(_elapsed / HeroSwordStroke.RollDuration, 0, 1);
                _sprite.Frame = Mathf.Min(5, (int)(t * 6));
                // The authored silhouettes tumble around the foot anchor. Lift only the airborne middle poses.
                _sprite.Position += Vector2.Up * (Mathf.Sin(t * Mathf.Pi) * 2.5f * _restScale.Y);
                break;
            case "idle":
                float breath = .011f * Mathf.Sin(_breathClock * 2.15f);
                _sprite.Scale = new Vector2(_restScale.X, _restScale.Y * (1 + breath));
                _sprite.Position -= new Vector2(0, 21 * _restScale.Y * breath);
                break;
        }
        bool rearHand = CurrentAction == "attack" && (attackFrame < 10 || attackFrame >= 20);
        var forearmPose = (CurrentAction is "walk" or "idle") && _walkElbowAnchors.TryGetValue(FacingDirection, out var walkElbows) && poseIndex < walkElbows.Length
            ? walkElbows[poseIndex]
            : _elbowAnchors[FacingDirection][Mathf.Max(0, attackFrame)];
        var forearm = forearmPose - grip;
        _equipment!.PlaceBlade(grip, forearm, angle, _restScale.X, bladeLengthScale, CurrentAction == "dodge", sweeping, rearHand);
        _equipment.SetLivingPose(_breathClock, _moving ? 1 : 0, _restScale.X > 1.5f);
    }
}
