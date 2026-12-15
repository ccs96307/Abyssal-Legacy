using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private static ShaderMaterial? _caveBatPixelMaterial;
    private static ShaderMaterial? _elderBatPixelMaterial;

    private CreatureAnimationComponent AddCreatureVisual(Node2D host, string assetId, float pixelScale = 1.5f)
    {
        host.GetNodeOrNull<Sprite2D>("Sprite2D")?.QueueFree();
        bool boss = assetId == "jade_colossus";
        bool mimic = assetId == "mimic";
        bool bat = assetId is "cave_bat" or "elder_bat";
        bool goblin = assetId is "goblin_archer" or "goblin_captain";
        // Surface enemies inherit WorldUnit through the actor transform. Use the
        // same hero-relative reference scale for the goblin proportions in both worlds.
        if (goblin && host is EnemyCombatant enemy && _playerCreatureAnimator is { } hero)
            pixelScale = hero.NativeScale / Mathf.Max(.001f, enemy.WorldUnit);
        var sprite = new AnimatedSprite2D
        {
            Name = "CreatureSprite",
            Scale = Vector2.One * pixelScale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Material = boss ? new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/GuardianPatina.gdshader") } : null,
        };
        if (bat)
        {
            sprite.Material = assetId == "elder_bat"
                ? _elderBatPixelMaterial ??= CreateBatPixelMaterial(elder: true)
                : _caveBatPixelMaterial ??= CreateBatPixelMaterial(elder: false);
            var shadowSize = assetId == "elder_bat" ? new Vector2(100, 22) : new Vector2(40, 11);
            host.AddChild(GroundedPropArt.CreateShadow(shadowSize, .36f));
        }
        host.AddChild(sprite);
        var animator = new CreatureAnimationComponent
        {
            Name = "CreatureAnimator",
            AssetId = assetId,
            TexturePath = $"res://Assets/Art/CreaturesV3/{assetId}_actions.png",
            SpritePath = new NodePath("../CreatureSprite"),
        };
        host.AddChild(animator);
        if (host is not EnemyCombatant combatant) return animator;

        _creatureAnimators[host] = animator;
        if (host.GetNodeOrNull<EnemyFeedbackVisuals>("EnemyFeedbackVisuals") is { } feedback)
        {
            int clearance = assetId switch { "jade_colossus" => 122, "giant_rat" => 49, "cave_spider" => 71,
                "goblin_archer" or "goblin_captain" => 83,
                "mimic" => 75, "amber_slime" => 61, "stone_gargoyle" => 88, "basilisk" => 76,
                "cave_troll" => 108, "will_o_wisp" => 76, "harpy" => 96, "giant_burrower" => 82,
                "cave_bat" => 67, "elder_bat" => 143, _ => 85 };
            feedback.HealthBarOffset = Vector2.Up * (goblin
                ? clearance * pixelScale / 1.5f : clearance);
            if (assetId == "elder_bat") feedback.HealthBarSize = new Vector2(48, 4);
            if (mimic)
            {
                feedback.Hide();
                combatant.MimicWoke += _ => feedback.Show();
            }
        }
        if (mimic)
        {
            combatant.MimicWoke += _ =>
            {
                if (animator.HasAction("active_idle")) animator.RestAction = "active_idle";
                _audio.Sound("ChestOpen");
            };
        }
        if (assetId == "will_o_wisp") combatant.WispSiphonedPlayer += DrainWispMana;
        if (assetId == "giant_burrower") combatant.BurrowerErupted += (_, _) => _audio.Sound("BurrowerBurst");
        combatant.TelegraphStarted += (target, duration, pattern) =>
        {
            string action = pattern switch
            {
                "ground_slam" when boss => "slam",
                "rift_wave" when boss => "rift",
                "charge_line" when animator.HasAction("charge") => "charge",
                "mimic_lunge" => "charge",
                EnemyCombatant.AmberRipplePattern => "charge",
                EnemyCombatant.GargoyleDivePattern => "charge",
                EnemyCombatant.BasiliskGazePattern => "charge",
                EnemyCombatant.WispSiphonPattern => "charge",
                EnemyCombatant.HarpyFeatherPattern => "charge",
                EnemyCombatant.BurrowerPattern => "charge",
                EnemyCombatant.BatDivePattern or EnemyCombatant.ElderBatDivePattern => "charge",
                EnemyCombatant.TrollMendPattern => "mend",
                _ => boss ? "melee" : "attack",
            };
            float windup = pattern == EnemyCombatant.GargoyleDivePattern
                ? EnemyCombatant.GargoyleCrouchDuration : duration;
            animator.WindUpCombatAction(action, target - host.GlobalPosition, windup);
            if (pattern == EnemyCombatant.BasiliskGazePattern) _audio.Sound("BasiliskGaze");
            else if (pattern == EnemyCombatant.TrollMendPattern) _audio.Sound("TrollMend");
            else if (pattern == EnemyCombatant.WispSiphonPattern) _audio.Sound("WispLink");
        };
        combatant.AttackCommitted += (direction, pattern) =>
        {
            if (pattern is "mimic_lunge" or EnemyCombatant.GargoyleDivePattern or EnemyCombatant.BurrowerPattern
                or EnemyCombatant.BatDivePattern or EnemyCombatant.ElderBatDivePattern)
                animator.PlayCommittedAction("attack", direction, startAtImpact: false);
            else if (pattern is "contact_bite" or EnemyCombatant.AmberRipplePattern
                or EnemyCombatant.BasiliskGazePattern or EnemyCombatant.WispSiphonPattern or EnemyCombatant.HarpyFeatherPattern)
                animator.PlayCommittedAction("attack", direction, startAtImpact: true);
            else animator.CommitCombatAction(pattern == "charge_line");
            if (pattern == EnemyCombatant.AmberRipplePattern) _audio.Sound("AmberRipple");
            else if (pattern == EnemyCombatant.TrollClubPattern) _audio.Sound("StoneLanding");
            else if (pattern == EnemyCombatant.HarpyFeatherPattern) _audio.Sound("HarpyFeather");
            else if (pattern == EnemyCombatant.BurrowerPattern) _audio.Sound("BurrowerDig");
        };
        combatant.AttackResolved += (succeeded, _, pattern) =>
        {
            if (pattern == "charge_line") animator.FinishChargeAnimation();
            else if (pattern == EnemyCombatant.AmberRipplePattern) animator.PlayAction("recovery");
            else if (pattern == EnemyCombatant.BasiliskGazePattern)
            {
                if (combatant.State != EnemyCombatant.CombatState.Recovery) animator.PlayAction("idle");
            }
            else if (pattern == EnemyCombatant.TrollMendPattern)
            {
                if (succeeded) _audio.Sound("TrollHealed");
                else animator.PlayAction(combatant.State == EnemyCombatant.CombatState.Recovery ? "recovery" : "idle");
            }
            else if (pattern == EnemyCombatant.WispSiphonPattern)
            {
                if (succeeded) _audio.Sound("WispDrain");
                else if (animator.CurrentAction != "attack") animator.PlayAction("recovery");
            }
            else if (pattern == EnemyCombatant.HarpyFeatherPattern && combatant.State != EnemyCombatant.CombatState.Dead
                && animator.CurrentAction != "attack") animator.PlayAction("recovery");
            else if (pattern == EnemyCombatant.BurrowerPattern && combatant.State != EnemyCombatant.CombatState.Dead)
                animator.PlayAction(combatant.State == EnemyCombatant.CombatState.Recovery ? "recovery" : "idle");
            else if (pattern == EnemyCombatant.GargoyleDivePattern)
            {
                bool landed = combatant.State == EnemyCombatant.CombatState.Recovery;
                animator.PlayAction(landed ? "recovery" : "idle");
                if (landed) _audio.Sound("StoneLanding");
            }
            else if (pattern is EnemyCombatant.BatDivePattern or EnemyCombatant.ElderBatDivePattern)
            {
                if (combatant.State != EnemyCombatant.CombatState.Dead)
                    animator.PlayAction(combatant.State == EnemyCombatant.CombatState.Recovery ? "recovery" : "idle");
            }
            else if (pattern == "mimic_lunge" && combatant.MimicPhase == EnemyCombatant.MimicCombatPhase.Recovery)
                animator.PlayAction("recovery");
        };
        combatant.Staggered += _ => animator.PlayAction("hit");
        combatant.EnemyDied += _ => animator.PlayAction("death");
        if (host.GetNodeOrNull<HealthComponent>("Health") is { } health)
            health.Damaged += (_, kind, _, current) =>
            {
                if (kind == "shield_blocked")
                {
                    if (current > 0)
                    {
                        animator.PlayAction("guard");
                        _audio.Sound("ShieldBlock");
                    }
                    return;
                }
                if (current > 0 && !combatant.IsTelegraphing && !combatant.IsCharging
                    && !combatant.IsAmberRippleActive && !combatant.IsGargoyleAirborne && !combatant.IsBatDiving
                    && combatant.MimicPhase != EnemyCombatant.MimicCombatPhase.Recovery)
                    animator.PlayAction("hit");
            };
        if (combatant is AbyssalGuardian guardian)
            guardian.PhaseChanged += _ =>
            {
                if (!combatant.IsTelegraphing) animator.PlayAction("phase_shift");
            };
        return animator;
    }

    private static ShaderMaterial CreateBatPixelMaterial(bool elder)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/BatPixelMaterial.gdshader") };
        material.SetShaderParameter("elder_bat", elder);
        material.SetShaderParameter("hero_texel_size", DungeonHeroPixelScale);
        return material;
    }

    private static float EnemyNoticeRange(int floor) => floor == 0 ? 278f : 660f + 36f * floor;

    private static void ConfigureDungeonEnemyBaseline(EnemyCombatant enemy, int floor)
    {
        enemy.MoveSpeed = 58 + floor * 4;
        enemy.AttackDamage = 9.5f + floor * 3.25f;
        enemy.NoticeRange = EnemyNoticeRange(floor);
        enemy.TelegraphDuration = Mathf.Max(.32f, .54f - floor * .035f);
        enemy.RecoveryDuration = .56f - floor * .025f;
        enemy.Cooldown = Mathf.Max(.18f, .30f - floor * .018f);
    }
}
