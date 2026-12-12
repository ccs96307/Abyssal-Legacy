using AbyssalLegacy.Combat;
using Godot;

namespace AbyssalLegacy.Art;

public partial class RpgMakerCharacterAnimator
{
    private AnimatedSprite2D? _workshopLpcSprite;
    private Texture2D? _workshopLpcPortrait;
    private AnimatedSprite2D ActiveSprite => _workshopLpcSprite ?? _sprite;
    public string? WorkshopLpcId { get; private set; }
    public bool WorkshopLpcUsesBow => WorkshopLpcId == "skeleton_archer";
    internal bool WorkshopLpcHasShield => WorkshopLpcId is "skeleton_guard" or "heavy_knight";
    internal bool WorkshopLpcUsesFishingRod => WorkshopLpcId == "fisher";
    internal float WorkshopLpcAttackDuration => AttackFrameCount * WorkshopLpcVisuals.ActionCelSeconds;
    internal float WorkshopLpcContactStart => WorkshopLpcId switch
    {
        "blacksmith" or "miner" => 5 * WorkshopLpcVisuals.ActionCelSeconds,
        "farmer" => 4 * WorkshopLpcVisuals.ActionCelSeconds,
        _ => LpcWarriorStroke.ContactStart,
    };
    internal float WorkshopLpcReleaseTime => WorkshopLpcUsesBow
        ? 9 * WorkshopLpcVisuals.ActionCelSeconds : WorkshopLpcContactStart;
    internal float WorkshopLpcReachScale => WorkshopLpcId switch
    {
        "blacksmith" => .72f, "miner" => .85f, "farmer" => .92f, _ => 1f,
    };
    private int AttackFrameCount => ActiveSprite.SpriteFrames.GetFrameCount($"attack_{FacingDirection}");

    /// <summary>Selects an isolated workshop actor. Passing null resumes the equipped hero.</summary>
    public void SetWorkshopLpc(string? id)
    {
        if (id == WorkshopLpcId) return;
        SpriteFrames? frames = id is null ? null : WorkshopLpcVisuals.LoadFrames(id);
        _controller?.ResetWorkshopLpcCombat();
        _guardProgress = 0;
        _guardMoving = false;
        WorkshopLpcId = id;
        if (frames is null)
        {
            _workshopLpcPortrait = null;
            if (_workshopLpcSprite is { } previous)
            {
                previous.GetParent().RemoveChild(previous);
                previous.QueueFree();
                _workshopLpcSprite = null;
            }
            _sprite.Show();
        }
        else
        {
            if (_workshopLpcSprite is null)
            {
                _workshopLpcSprite = new AnimatedSprite2D
                {
                    Name = "WorkshopLpcSprite",
                    Offset = WorkshopLpcVisuals.FootOffset,
                    Scale = _restScale,
                    LightMask = _sprite.LightMask,
                    ZIndex = _sprite.ZIndex,
                };
                PixelArtFactory.ApplyPixelRules(_workshopLpcSprite);
                GetParent().AddChild(_workshopLpcSprite);
            }
            _workshopLpcSprite.SpriteFrames = frames;
            var idle = (AtlasTexture)frames.GetFrameTexture("idle_down", 0);
            _workshopLpcPortrait = new AtlasTexture
            {
                Atlas = idle.Atlas,
                Region = new Rect2(idle.Region.Position + new Vector2(69, 71), new Vector2(54, 58)),
                FilterClip = true,
            };
            _sprite.Hide();
        }

        if (_controller?.IsDodging == true) StartFromCombat("dodge", Vector2.Zero);
        else Locomotion();
        RenderPose();
    }

    private void RenderWorkshopLpcPose()
    {
        if (!InAction || _workshopLpcSprite is not { } sprite) return;
        float duration = CurrentAction == "dodge" ? HeroSwordStroke.RollDuration : WorkshopLpcAttackDuration;
        int count = sprite.SpriteFrames.GetFrameCount(sprite.Animation);
        sprite.Frame = Mathf.Clamp((int)(_elapsed / duration * count), 0, count - 1);
    }

    private bool TryPlayWorkshopLpcGuard()
    {
        if (_workshopLpcSprite is not { } sprite || !WorkshopLpcHasShield || _guardProgress <= .001f) return false;
        string guardWalk = $"guardwalk_{FacingDirection}";
        if (_guardProgress >= .999f && _moving && _guardMoving && sprite.SpriteFrames.HasAnimation(guardWalk))
        {
            if (sprite.Animation != guardWalk || !sprite.IsPlaying()) sprite.Play(guardWalk);
            return true;
        }
        string guard = $"guard_{FacingDirection}";
        if (!sprite.SpriteFrames.HasAnimation(guard)) return false;
        if (sprite.Animation != guard) sprite.Animation = guard;
        if (sprite.IsPlaying()) sprite.Pause();
        int frame = Mathf.RoundToInt(_guardProgress * (sprite.SpriteFrames.GetFrameCount(guard) - 1));
        if (sprite.Frame != frame) sprite.SetFrameAndProgress(frame, 0);
        return true;
    }

    internal Vector2 WorkshopLpcBowReleasePosition()
    {
        Vector2 hand = FacingDirection switch
        {
            "up" => new Vector2(-3, -28), "left" => new Vector2(-17, -30),
            "right" => new Vector2(17, -30), _ => new Vector2(1, -29),
        };
        return _workshopLpcSprite!.ToGlobal(hand);
    }
}
