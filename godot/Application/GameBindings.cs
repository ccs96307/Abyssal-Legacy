using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy.Application;

public static class GameBindings
{
    public sealed record Definition(string Id, string English, string Chinese, int DefaultCode, bool MouseAllowed = false);
    // Positive values are physical key codes, negative values are mouse button indices.
    public static IReadOnlyList<Definition> Definitions { get; } = new Definition[]
    {
        new("move_left", "Move left", "向左移動", (int)Key.A),
        new("move_right", "Move right", "向右移動", (int)Key.D),
        new("move_up", "Move up", "向上移動", (int)Key.W),
        new("move_down", "Move down", "向下移動", (int)Key.S),
        new("sprint", "Sprint", "衝刺", (int)Key.Shift),
        new("attack", "Attack", "攻擊", -1, true),
        new("guard", "Guard", "防禦", -2, true),
        new("dodge", "Dodge", "翻滾", (int)Key.Space),
        new("interact", "Interact", "互動", (int)Key.E),
        new("toggle_run", "Toggle run", "切換跑步", (int)Key.R),
        new("use_potion", "Use potion", "使用藥水", (int)Key.Q),
        new("ember", "Ember", "餘燼", (int)Key.F),
        new("camp", "Camp", "營地", (int)Key.C),
        new("attributes", "Attributes", "屬性", (int)Key.I),
        new("backpack", "Backpack", "背包", (int)Key.B),
        new("world_map", "World map", "世界地圖", (int)Key.M),
        new("local_map", "Local map", "區域地圖", (int)Key.Tab),
        new("chronicle", "Chronicle", "紀事", (int)Key.J),
        new("advance_time", "Advance time", "推進時間", (int)Key.N),
    };

    private static readonly Dictionary<string, int> Codes = Definitions.ToDictionary(d => d.Id, d => d.DefaultCode);

    public static void Load(ConfigFile config)
    {
        var used = new HashSet<int>();
        var next = new Dictionary<string, int>();
        foreach (var d in Definitions)
        {
            int code = d.DefaultCode;
            if (config.HasSectionKey("bindings", d.Id))
            {
                var value = config.GetValue("bindings", d.Id);
                if (value.VariantType == Variant.Type.Int)
                {
                    long raw = value.AsInt64();
                    if (raw >= int.MinValue && raw <= int.MaxValue && Valid(d, (int)raw))
                        code = (int)raw;
                }
            }
            next[d.Id] = code;
            used.Add(code);
        }
        // A damaged or manually edited configuration must never produce duplicate bindings.
        if (used.Count != Definitions.Count)
            foreach (var d in Definitions) next[d.Id] = d.DefaultCode;
        foreach (var d in Definitions) Codes[d.Id] = next[d.Id];
        ApplyAll();
    }

    public static bool TryBind(string action, InputEvent input, ConfigFile config, out string? conflict)
    {
        conflict = null;
        var d = Definitions.FirstOrDefault(x => x.Id == action);
        if (d is null) return false;
        int code;
        if (input is InputEventKey key)
        {
            var physical = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
            if (key.Echo || (key.AltPressed && physical != Key.Alt) ||
                (key.CtrlPressed && physical != Key.Ctrl) ||
                (key.MetaPressed && physical != Key.Meta) ||
                (key.ShiftPressed && physical != Key.Shift))
                return false;
            code = (int)(key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode);
        }
        else if (input is InputEventMouseButton mouse)
        {
            if (mouse.AltPressed || mouse.CtrlPressed || mouse.MetaPressed || mouse.ShiftPressed) return false;
            code = -(int)mouse.ButtonIndex;
        }
        else return false;
        if (!Valid(d, code)) return false;
        foreach (var pair in Codes)
            if (pair.Key != action && pair.Value == code)
            {
                conflict = pair.Key;
                return false;
            }
        Codes[action] = code;
        ApplyAll();
        config.SetValue("bindings", action, code);
        return true;
    }

    public static void Reset(ConfigFile config)
    {
        if (config.HasSection("bindings")) config.EraseSection("bindings");
        foreach (var d in Definitions) Codes[d.Id] = d.DefaultCode;
        ApplyAll();
    }

    public static string KeyLabel(string action)
    {
        if (!Codes.TryGetValue(action, out int code)) return "—";
        return code switch
        {
            -1 => "LMB", -2 => "RMB", -3 => "MMB", -8 => "Mouse 4", -9 => "Mouse 5", (int)Key.Space => "Space",
            (int)Key.Shift => "Shift", (int)Key.Ctrl => "Ctrl",
            (int)Key.Tab => "Tab", (int)Key.Alt => "Alt",
            _ => OS.GetKeycodeString((Key)code)
        };
    }

    public static bool Matches(InputEvent input, string action)
    {
        if (!Codes.TryGetValue(action, out int code)) return false;
        if (input is InputEventKey key)
        {
            Key physical = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
            if (physical == Key.None) return false;
            if ((int)physical == code) return true;
            return physical == ArrowFor(action) && !Codes.Values.Contains((int)physical);
        }
        return input is InputEventMouseButton mouse && -(int)mouse.ButtonIndex == code;
    }

    private static Key ArrowFor(string action) => action switch
    {
        "move_left" => Key.Left, "move_right" => Key.Right,
        "move_up" => Key.Up, "move_down" => Key.Down, _ => Key.None
    };

    private static bool Valid(Definition d, int code)
    {
        if (code < 0) return d.MouseAllowed && (code is -1 or -2 or -3 or -8 or -9);
        if (code == 0 || code == (int)Key.Escape || code == (int)Key.Meta ||
            code == (int)Key.F6 || (code >= (int)Key.Key1 && code <= (int)Key.Key4)) return false;
        return Enum.IsDefined(typeof(Key), (Key)code);
    }

    private static void ApplyAll()
    {
        foreach (var d in Definitions) Apply(d.Id, Codes[d.Id]);
    }

    private static void Apply(string action, int code)
    {
        Codes[action] = code;
        if (!InputMap.HasAction(action)) InputMap.AddAction(action);
        else Input.ActionRelease(action);
        var preserved = InputMap.ActionGetEvents(action)
            .Where(e => e is not InputEventKey && e is not InputEventMouseButton).ToArray();
        InputMap.ActionEraseEvents(action);
        foreach (var e in preserved) InputMap.ActionAddEvent(action, e);
        InputEvent binding = code < 0
            ? new InputEventMouseButton { ButtonIndex = (MouseButton)(-code) }
            : new InputEventKey { PhysicalKeycode = (Key)code };
        InputMap.ActionAddEvent(action, binding);
        // Arrow keys are secondary movement controls unless explicitly bound elsewhere.
        Key arrow = ArrowFor(action);
        if (arrow != Key.None && !Codes.Values.Contains((int)arrow))
            InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = arrow });
    }
}
