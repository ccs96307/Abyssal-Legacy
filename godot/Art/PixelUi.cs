using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy.Art;

/// <summary>Shared hard-edged trim, textile tones and bilingual type for the campaign UI.</summary>
internal static class PixelUi
{
    private const int Trim = 4;
    private static readonly Dictionary<(Color, Color), Texture2D> Frames = new();
    private static FontFile? _font;

    public static FontFile Font
    {
        get
        {
            if (_font is not null) return _font;
            _font = GD.Load<FontFile>("res://Assets/Fonts/Cubic11.ttf");
            _font.Antialiasing = TextServer.FontAntialiasing.Gray;
            _font.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
            _font.Fallbacks = [GD.Load<FontFile>("res://Assets/Fonts/NotoSansTC-UI.ttf")];
            return _font;
        }
    }

    public static StyleBoxTexture Frame(Color fill, Color edge, int inset = 0)
    {
        if (!Frames.TryGetValue((fill, edge), out var texture))
        {
            using var image = Image.CreateEmpty(9, 9, false, Image.Format.Rgba8);
            var ink = new Color(.035f, .045f, .06f, fill.A);
            image.Fill(fill);
            image.FillRect(new Rect2I(0, 0, 9, 9), ink);
            image.FillRect(new Rect2I(1, 1, 7, 7), edge.Darkened(.30f));
            image.FillRect(new Rect2I(2, 2, 5, 5), fill);
            image.FillRect(new Rect2I(2, 1, 5, 1), edge);
            image.FillRect(new Rect2I(1, 2, 1, 5), edge.Lerp(fill, .26f));
            image.FillRect(new Rect2I(2, 2, 5, 1), fill.Lightened(.09f));
            image.FillRect(new Rect2I(2, 6, 5, 1), fill.Darkened(.22f));
            image.SetPixel(2, 2, edge.Lightened(.24f));
            image.SetPixel(6, 2, edge);
            image.SetPixel(2, 6, edge);
            image.SetPixel(6, 6, edge.Lightened(.12f));
            image.SetPixel(0, 0, Colors.Transparent);
            image.SetPixel(8, 0, Colors.Transparent);
            image.SetPixel(0, 8, Colors.Transparent);
            image.SetPixel(8, 8, Colors.Transparent);
            texture = ImageTexture.CreateFromImage(image);
            Frames[(fill, edge)] = texture;
        }
        var style = new StyleBoxTexture { Texture = texture };
        style.SetTextureMarginAll(Trim);
        foreach (var side in new[] { Side.Left, Side.Top, Side.Right, Side.Bottom })
            style.SetContentMargin(side, inset);
        return style;
    }

    public static Theme CreateTheme()
    {
        var theme = new Theme { DefaultFont = Font, DefaultFontSize = 14 };
        var charcoal = new Color("#252c30");
        var well = new Color("#121a20");
        var brass = new Color("#91734b");
        var focus = new Color("#dcba78");
        var field = Frame(well, brass, 6);
        foreach (string state in new[] { "normal", "read_only" })
            theme.SetStylebox(state, "LineEdit", field);
        theme.SetStylebox("focus", "LineEdit", FocusFrame(well, focus));
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
            theme.SetStylebox(state, "OptionButton", state == "focus"
                ? FocusFrame(charcoal, focus)
                : Frame(state is "hover" or "pressed" ? charcoal.Lightened(.14f) : charcoal, brass, 5));
        theme.SetStylebox("panel", "PopupMenu", Frame(well, brass, 5));
        theme.SetStylebox("hover", "PopupMenu", Frame(charcoal, brass, 5));
        theme.SetStylebox("panel", "TooltipPanel", Frame(well, brass, 5));
        foreach (string type in new[] { "VScrollBar", "HScrollBar" })
        {
            theme.SetStylebox("scroll", type, Frame(well, brass.Darkened(.25f), 4));
            theme.SetStylebox("scroll_focus", type, Frame(well, brass, 4));
            theme.SetStylebox("grabber", type, Frame(charcoal.Lightened(.15f), brass, 4));
            theme.SetStylebox("grabber_highlight", type, Frame(charcoal.Lightened(.24f), focus, 4));
            theme.SetStylebox("grabber_pressed", type, Frame(charcoal.Lightened(.08f), focus, 4));
        }
        return theme;
    }

    private static StyleBoxTexture FocusFrame(Color fill, Color edge)
    {
        var frame = Frame(fill, edge);
        frame.DrawCenter = false;
        return frame;
    }
}
