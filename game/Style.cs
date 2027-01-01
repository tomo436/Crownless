using Godot;

namespace Crownless;

/// <summary>The look of all displays: dark wood with iron corners and golden edges, drawn by the game itself.</summary>
public static class Style
{
    /// <summary>Both fonts are only sharp at multiples of these sizes.</summary>
    public const int TextSize = 16, TitleSize = 24;

    /// <summary>How many pixels of the screen one drawn pixel covers.</summary>
    public const int Scale = 2;

    public static readonly Color Text = Color.FromHtml("f3e8cf"), Gold = Color.FromHtml("f0c864"), Faint = Color.FromHtml("c9b38c");
    private static readonly Color Outline = Color.FromHtml("150f0c"), DarkGold = Color.FromHtml("8c6224"), BrightGold = Color.FromHtml("d6a445");
    private static readonly Color Wood = Color.FromHtml("35241a"), Grain = Color.FromHtml("2f1f16"), Seam = Color.FromHtml("261812");
    private static readonly Color Iron = Color.FromHtml("55545e"), BrightIron = Color.FromHtml("7e7d89"), DarkIron = Color.FromHtml("33323a");

    public static FontFile TextFont { get; } = LoadFont("text_bold");
    public static FontFile ThinFont { get; } = LoadFont("text");
    public static FontFile TitleFont { get; } = LoadFont("title", TextFont);

    /// <summary>Applies to everything that is created afterwards, tooltips included.</summary>
    public static void Apply()
    {
        Theme theme = ThemeDB.GetDefaultTheme();
        theme.DefaultFont = TextFont;
        theme.DefaultFontSize = TextSize;
        ThemeDB.FallbackFont = TextFont;
        ThemeDB.FallbackFontSize = TextSize;

        theme.SetStylebox("panel", "PanelContainer", CreateFrame());
        theme.SetStylebox("panel", "TooltipPanel", CreateTooltip());
        theme.SetColor("font_color", "TooltipLabel", Text);
        theme.SetFont("font", "TooltipLabel", TextFont);
        theme.SetFontSize("font_size", "TooltipLabel", TextSize);
        theme.SetColor("font_color", "Label", Text);
        theme.SetConstant("line_spacing", "Label", 4);

        foreach (string kind in new[] { "Button", "OptionButton" })
        {
            theme.SetStylebox("normal", kind, CreateButton("5d4029", "7a5637", "3d2919"));
            theme.SetStylebox("hover", kind, CreateButton("70502f", "94693f", "4a321f"));
            theme.SetStylebox("pressed", kind, CreateButton("3b2719", "2a1b11", "54391f", isGolden: true));
            theme.SetStylebox("hover_pressed", kind, CreateButton("4a321f", "2f1f14", "63452a", isGolden: true));
            theme.SetStylebox("disabled", kind, CreateButton("3a2e26", "463930", "2c221b"));
            theme.SetStylebox("focus", kind, new StyleBoxEmpty());
            theme.SetColor("font_color", kind, Text);
            theme.SetColor("font_hover_color", kind, Colors.White);
            theme.SetColor("font_pressed_color", kind, Gold);
            theme.SetColor("font_hover_pressed_color", kind, Gold);
            theme.SetColor("font_disabled_color", kind, Color.FromHtml("94836d"));
            theme.SetColor("icon_disabled_color", kind, new Color(1, 1, 1, 0.45f));
            theme.SetConstant("h_separation", kind, 6);
        }

        theme.SetStylebox("background", "ProgressBar", CreateInset(margin: 0));
        theme.SetStylebox("fill", "ProgressBar", CreateFill(BrightGold));
        theme.SetStylebox("normal", "LineEdit", CreateInset(margin: 6));
        theme.SetStylebox("focus", "LineEdit", CreateInset(margin: 6, isGolden: true));
        theme.SetColor("font_color", "LineEdit", Text);
        foreach (string state in new[] { "normal", "focus", "read_only" }) theme.SetStylebox(state, "TextEdit", CreateInset(margin: 8));
        theme.SetColor("font_readonly_color", "TextEdit", Text);

        foreach (string kind in new[] { "HSeparator", "VSeparator" }) theme.SetStylebox("separator", kind, new StyleBoxLine { Color = DarkGold, Thickness = 2, Vertical = kind == "VSeparator" });
        foreach (string kind in new[] { "VScrollBar", "HScrollBar" })
        {
            theme.SetStylebox("scroll", kind, new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.35f), ContentMarginLeft = 4, ContentMarginRight = 4, ContentMarginTop = 4, ContentMarginBottom = 4 });
            foreach (string state in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) theme.SetStylebox(state, kind, new StyleBoxFlat { BgColor = state == "grabber" ? DarkGold : BrightGold });
        }
        theme.SetStylebox("slider", "HSlider", CreateInset(margin: 3));
        foreach (string state in new[] { "grabber_area", "grabber_area_highlight" }) theme.SetStylebox(state, "HSlider", CreateFill(BrightGold));
        foreach (string state in new[] { "grabber", "grabber_highlight", "grabber_disabled" }) theme.SetIcon(state, "HSlider", CreateKnob());
    }

    /// <summary>A plain bar in any colour, for needs and morale.</summary>
    public static StyleBox CreateFill(Color color)
    {
        Image image = Create(6, 6, color);
        image.FillRect(new Rect2I(0, 0, 6, 1), Outline);
        image.FillRect(new Rect2I(0, 5, 6, 1), Outline);
        image.FillRect(new Rect2I(0, 0, 1, 6), Outline);
        image.FillRect(new Rect2I(5, 0, 1, 6), Outline);
        image.FillRect(new Rect2I(1, 1, 4, 1), color.Lightened(0.3f));
        image.FillRect(new Rect2I(1, 4, 4, 1), color.Darkened(0.25f));
        return CreateBox(image, edge: 2, margin: 0);
    }

    /// <summary>A strip along an edge of the screen: wood without corners, only with a golden line.</summary>
    public static StyleBox CreateStrip()
    {
        Image image = Create(20, 20, Wood);
        DrawGrain(image, 0, 20);
        image.FillRect(new Rect2I(0, 17, 20, 1), DarkGold);
        image.FillRect(new Rect2I(0, 18, 20, 1), BrightGold);
        image.FillRect(new Rect2I(0, 19, 20, 1), Outline);
        StyleBoxTexture box = CreateBox(image, edge: 0, margin: 0);
        box.TextureMarginBottom = 3 * Scale;
        box.ContentMarginLeft = box.ContentMarginRight = 12;
        box.ContentMarginTop = 6;
        box.ContentMarginBottom = 10;
        return box;
    }

    private static FontFile LoadFont(string name, Font? fallback = null)
    {
        var font = GD.Load<FontFile>($"res://assets/fonts/{name}.ttf");
        font.Antialiasing = TextServer.FontAntialiasing.None;
        font.Hinting = TextServer.Hinting.None;
        font.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
        if (fallback is not null) font.Fallbacks = [fallback];
        return font;
    }

    private static StyleBoxTexture CreateFrame()
    {
        const int size = 34, corner = 7;
        Image image = Create(size, size, Wood);
        DrawGrain(image, corner, size - corner);
        DrawEdge(image, 0, Outline);
        DrawEdge(image, 1, DarkGold);
        DrawEdge(image, 2, BrightGold);
        DrawEdge(image, 3, Outline);
        foreach (int x in new[] { 0, size - corner })
        {
            foreach (int y in new[] { 0, size - corner })
            {
                image.FillRect(new Rect2I(x, y, corner, corner), Outline);
                image.FillRect(new Rect2I(x + 1, y + 1, corner - 2, corner - 2), Iron);
                image.FillRect(new Rect2I(x + 1, y + 1, corner - 2, 1), BrightIron);
                image.FillRect(new Rect2I(x + 1, y + corner - 2, corner - 2, 1), DarkIron);
                image.FillRect(new Rect2I(x + 3, y + 3, 1, 1), Gold);
            }
        }
        return CreateBox(image, corner, margin: 8);
    }

    private static StyleBoxTexture CreateTooltip()
    {
        Image image = Create(12, 12, Color.FromHtml("1d1512"));
        DrawEdge(image, 0, Outline);
        DrawEdge(image, 1, DarkGold);
        return CreateBox(image, edge: 3, margin: 10);
    }

    private static StyleBoxTexture CreateButton(string body, string light, string dark, bool isGolden = false)
    {
        Image image = Create(12, 12, Color.FromHtml(body));
        DrawEdge(image, 0, Outline);
        image.FillRect(new Rect2I(1, 1, 10, 1), Color.FromHtml(light));
        image.FillRect(new Rect2I(1, 10, 10, 1), Color.FromHtml(dark));
        if (isGolden) DrawEdge(image, 1, BrightGold);
        // Round the corners by one pixel.
        foreach (int x in new[] { 0, 11 })
        {
            foreach (int y in new[] { 0, 11 }) image.SetPixel(x, y, Colors.Transparent);
        }
        StyleBoxTexture box = CreateBox(image, edge: 3, margin: 5);
        box.ContentMarginLeft = box.ContentMarginRight = 10;
        return box;
    }

    private static StyleBoxTexture CreateInset(float margin, bool isGolden = false)
    {
        Image image = Create(8, 8, Color.FromHtml("1a1210"));
        DrawEdge(image, 0, isGolden ? BrightGold : Outline);
        image.FillRect(new Rect2I(1, 6, 6, 1), Color.FromHtml("3a2a20"));
        return CreateBox(image, edge: 2, margin);
    }

    private static ImageTexture CreateKnob()
    {
        Image image = Create(7, 9, BrightGold);
        DrawEdge(image, 0, Outline);
        image.FillRect(new Rect2I(1, 1, 5, 1), Gold.Lightened(0.3f));
        image.FillRect(new Rect2I(1, 7, 5, 1), DarkGold);
        return ToTexture(image);
    }

    private static Image Create(int width, int height, Color color)
    {
        Image image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        image.Fill(color);
        return image;
    }

    /// <summary>Two planks with a seam between them and a few darker fibres.</summary>
    private static void DrawGrain(Image image, int from, int to)
    {
        int width = image.GetWidth(), middle = (from + to) / 2;
        for (int y = from; y < to; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (y == middle || y == to - 1) image.SetPixel(x, y, Seam);
                else if (((y * 7 + x / 6 * 5) % 11) < 2) image.SetPixel(x, y, Grain);
            }
        }
    }

    private static void DrawEdge(Image image, int distance, Color color)
    {
        int width = image.GetWidth() - 2 * distance, height = image.GetHeight() - 2 * distance;
        image.FillRect(new Rect2I(distance, distance, width, 1), color);
        image.FillRect(new Rect2I(distance, distance + height - 1, width, 1), color);
        image.FillRect(new Rect2I(distance, distance, 1, height), color);
        image.FillRect(new Rect2I(distance + width - 1, distance, 1, height), color);
    }

    private static StyleBoxTexture CreateBox(Image image, int edge, float margin)
    {
        var box = new StyleBoxTexture { Texture = ToTexture(image), AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile, AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Tile };
        box.SetTextureMarginAll(edge * Scale);
        box.SetContentMarginAll(margin);
        return box;
    }

    public static ImageTexture ToTexture(Image image)
    {
        image.Resize(image.GetWidth() * Scale, image.GetHeight() * Scale, Image.Interpolation.Nearest);
        return ImageTexture.CreateFromImage(image);
    }
}
