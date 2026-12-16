using Godot;

namespace AIOTweaks.UI.Menu;

public partial class ModSettingsDialog : CanvasLayer
{
    internal static Theme CreateModTheme()
    {
        var theme = new Theme();

        static StyleBoxFlat MakeBox(Color bg, Color border, int radius = 4, int padX = 10, int padY = 5, int borderW = 1) => new()
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthBottom = borderW,
            BorderWidthLeft = borderW,
            BorderWidthRight = borderW,
            BorderWidthTop = borderW,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY
        };

        var panelStyle = MakeBox(new Color(0.06f, 0.07f, 0.10f, 0.96f), new Color(0.22f, 0.30f, 0.44f, 0.9f), radius: 8, padX: 12, padY: 10);
        panelStyle.ShadowColor = new Color(0, 0, 0, 0.65f);
        panelStyle.ShadowSize = 10;
        theme.SetStylebox("panel", "PanelContainer", panelStyle);

        var btnNormal = MakeBox(new Color(0.14f, 0.17f, 0.24f, 0.95f), new Color(0.28f, 0.36f, 0.50f, 0.85f), radius: 4, padX: 10, padY: 5);
        var btnHover = MakeBox(new Color(0.19f, 0.24f, 0.34f, 0.98f), new Color(0.35f, 0.78f, 1.0f, 0.95f), radius: 4, padX: 10, padY: 5);
        var btnPressed = MakeBox(new Color(0.10f, 0.13f, 0.19f, 1.0f), new Color(0.45f, 0.88f, 1.0f, 1.0f), radius: 4, padX: 10, padY: 5);
        var btnDisabled = MakeBox(new Color(0.10f, 0.11f, 0.15f, 0.65f), new Color(0.20f, 0.22f, 0.28f, 0.45f), radius: 4, padX: 10, padY: 5);
        var btnFocus = MakeBox(new Color(0, 0, 0, 0), new Color(0.35f, 0.85f, 1.0f, 0.7f), radius: 4, padX: 10, padY: 5);

        foreach (string controlType in new[] { "Button", "OptionButton", "MenuButton" })
        {
            theme.SetStylebox("normal", controlType, btnNormal);
            theme.SetStylebox("hover", controlType, btnHover);
            theme.SetStylebox("pressed", controlType, btnPressed);
            theme.SetStylebox("disabled", controlType, btnDisabled);
            theme.SetStylebox("focus", controlType, btnFocus);
            theme.SetColor("font_color", controlType, new Color(0.92f, 0.95f, 0.98f, 1f));
            theme.SetColor("font_hover_color", controlType, Colors.White);
            theme.SetColor("font_pressed_color", controlType, new Color(0.55f, 0.90f, 1.0f, 1f));
            theme.SetColor("font_focus_color", controlType, Colors.White);
            theme.SetColor("font_disabled_color", controlType, new Color(0.43f, 0.46f, 0.52f, 0.8f));
        }
        theme.SetConstant("h_separation", "Button", 6);

        var inputNormal = MakeBox(new Color(0.08f, 0.09f, 0.13f, 0.98f), new Color(0.25f, 0.32f, 0.45f, 0.9f), radius: 4, padX: 8, padY: 5);
        var inputFocus = MakeBox(new Color(0.09f, 0.11f, 0.16f, 1.0f), new Color(0.35f, 0.85f, 1.0f, 0.95f), radius: 4, padX: 8, padY: 5);
        var inputReadOnly = MakeBox(new Color(0.07f, 0.08f, 0.11f, 0.75f), new Color(0.18f, 0.21f, 0.28f, 0.6f), radius: 4, padX: 8, padY: 5);
        theme.SetStylebox("normal", "LineEdit", inputNormal);
        theme.SetStylebox("focus", "LineEdit", inputFocus);
        theme.SetStylebox("read_only", "LineEdit", inputReadOnly);
        theme.SetColor("font_color", "LineEdit", new Color(0.93f, 0.96f, 1.0f, 1f));
        theme.SetColor("font_placeholder_color", "LineEdit", new Color(0.50f, 0.55f, 0.65f, 0.8f));
        theme.SetColor("font_uneditable_color", "LineEdit", new Color(0.52f, 0.56f, 0.64f, 0.8f));
        theme.SetColor("caret_color", "LineEdit", new Color(0.40f, 0.88f, 1.0f, 1f));
        theme.SetColor("selection_color", "LineEdit", new Color(0.22f, 0.50f, 0.78f, 0.6f));

        var popupPanel = MakeBox(new Color(0.08f, 0.10f, 0.14f, 0.98f), new Color(0.30f, 0.45f, 0.68f, 0.95f), radius: 5, padX: 6, padY: 6);
        var popupHover = MakeBox(new Color(0.18f, 0.27f, 0.40f, 0.95f), new Color(0.35f, 0.78f, 1.0f, 0.75f), radius: 3, padX: 6, padY: 4);
        theme.SetStylebox("panel", "PopupMenu", popupPanel);
        theme.SetStylebox("hover", "PopupMenu", popupHover);
        theme.SetColor("font_color", "PopupMenu", new Color(0.92f, 0.95f, 0.98f, 1f));
        theme.SetColor("font_hover_color", "PopupMenu", Colors.White);
        theme.SetColor("font_disabled_color", "PopupMenu", new Color(0.45f, 0.48f, 0.55f, 0.75f));

        var tabPanel = MakeBox(new Color(0.07f, 0.08f, 0.12f, 0.90f), new Color(0.20f, 0.26f, 0.36f, 0.85f), radius: 6, padX: 10, padY: 10);
        var tabSelected = MakeBox(new Color(0.13f, 0.17f, 0.25f, 0.98f), new Color(0.30f, 0.50f, 0.75f, 0.9f), radius: 4, padX: 12, padY: 6);
        var tabUnselected = MakeBox(new Color(0.09f, 0.10f, 0.15f, 0.85f), new Color(0.18f, 0.22f, 0.30f, 0.65f), radius: 4, padX: 12, padY: 6);
        var tabHovered = MakeBox(new Color(0.13f, 0.16f, 0.23f, 0.95f), new Color(0.32f, 0.65f, 0.90f, 0.85f), radius: 4, padX: 12, padY: 6);
        var tabDisabled = MakeBox(new Color(0.07f, 0.08f, 0.11f, 0.6f), new Color(0.15f, 0.17f, 0.22f, 0.4f), radius: 4, padX: 12, padY: 6);
        theme.SetStylebox("panel", "TabContainer", tabPanel);
        foreach (string tabType in new[] { "TabContainer", "TabBar" })
        {
            theme.SetStylebox("tab_selected", tabType, tabSelected);
            theme.SetStylebox("tab_unselected", tabType, tabUnselected);
            theme.SetStylebox("tab_hovered", tabType, tabHovered);
            theme.SetStylebox("tab_disabled", tabType, tabDisabled);
            theme.SetStylebox("tab_focus", tabType, btnFocus);
            theme.SetColor("font_selected_color", tabType, Colors.White);
            theme.SetColor("font_unselected_color", tabType, new Color(0.68f, 0.74f, 0.84f, 0.9f));
            theme.SetColor("font_hovered_color", tabType, new Color(0.90f, 0.96f, 1.0f, 1f));
            theme.SetColor("font_disabled_color", tabType, new Color(0.42f, 0.45f, 0.50f, 0.7f));
            theme.SetConstant("icon_max_width", tabType, 16);
        }

        var checkNormal = MakeBox(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), radius: 4, padX: 6, padY: 4, borderW: 0);
        var checkHover = MakeBox(new Color(0.14f, 0.18f, 0.26f, 0.55f), new Color(0.28f, 0.48f, 0.70f, 0.45f), radius: 4, padX: 6, padY: 4);
        theme.SetStylebox("normal", "CheckBox", checkNormal);
        theme.SetStylebox("hover", "CheckBox", checkHover);
        theme.SetStylebox("pressed", "CheckBox", checkNormal);
        theme.SetStylebox("hover_pressed", "CheckBox", checkHover);
        theme.SetStylebox("disabled", "CheckBox", checkNormal);
        theme.SetStylebox("focus", "CheckBox", checkHover);
        theme.SetColor("font_color", "CheckBox", new Color(0.90f, 0.94f, 0.98f, 1f));
        theme.SetColor("font_hover_color", "CheckBox", Colors.White);
        theme.SetColor("font_pressed_color", "CheckBox", new Color(0.65f, 0.94f, 1.0f, 1f));
        theme.SetColor("font_hover_pressed_color", "CheckBox", new Color(0.75f, 0.96f, 1.0f, 1f));
        theme.SetColor("font_disabled_color", "CheckBox", new Color(0.45f, 0.48f, 0.54f, 0.75f));

        static ImageTexture CreateCheckBoxIcon(bool isChecked, bool disabled)
        {
            const int size = 16;
            var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            Color fill = isChecked
                ? (disabled ? new Color(0.14f, 0.30f, 0.40f, 0.65f) : new Color(0.13f, 0.48f, 0.66f, 1f))
                : (disabled ? new Color(0.08f, 0.10f, 0.14f, 0.65f) : new Color(0.09f, 0.11f, 0.15f, 1f));
            Color border = isChecked
                ? (disabled ? new Color(0.26f, 0.46f, 0.58f, 0.65f) : new Color(0.40f, 0.88f, 1.0f, 1f))
                : (disabled ? new Color(0.22f, 0.25f, 0.32f, 0.65f) : new Color(0.33f, 0.42f, 0.55f, 1f));

            img.Fill(fill);
            for (int i = 0; i < size; i++)
            {
                img.SetPixel(i, 0, border);
                img.SetPixel(i, size - 1, border);
                img.SetPixel(0, i, border);
                img.SetPixel(size - 1, i, border);
            }

            if (isChecked)
            {
                Color tick = disabled ? new Color(0.70f, 0.76f, 0.82f, 0.7f) : Colors.White;
                (int X, int Y)[] pts =
                [
                    (3, 8), (4, 9), (5, 10), (6, 11),
                    (7, 10), (8, 9), (9, 8), (10, 7), (11, 6), (12, 5)
                ];
                foreach (var (x, y) in pts)
                {
                    img.SetPixel(x, y, tick);
                    img.SetPixel(x, y - 1, tick);
                }
            }

            return ImageTexture.CreateFromImage(img);
        }

        theme.SetIcon("checked", "CheckBox", CreateCheckBoxIcon(true, false));
        theme.SetIcon("unchecked", "CheckBox", CreateCheckBoxIcon(false, false));
        theme.SetIcon("checked_disabled", "CheckBox", CreateCheckBoxIcon(true, true));
        theme.SetIcon("unchecked_disabled", "CheckBox", CreateCheckBoxIcon(false, true));
        theme.SetConstant("h_separation", "CheckBox", 8);

        var scrollTrack = MakeBox(new Color(0.06f, 0.07f, 0.10f, 0.85f), new Color(0.15f, 0.18f, 0.24f, 0.5f), radius: 4, padX: 2, padY: 2);
        var grabber = MakeBox(new Color(0.26f, 0.34f, 0.48f, 0.85f), new Color(0.35f, 0.46f, 0.64f, 0.9f), radius: 4, padX: 2, padY: 2);
        var grabberHover = MakeBox(new Color(0.34f, 0.58f, 0.82f, 0.95f), new Color(0.45f, 0.82f, 1.0f, 0.95f), radius: 4, padX: 2, padY: 2);
        var grabberPressed = MakeBox(new Color(0.38f, 0.75f, 0.98f, 1.0f), new Color(0.60f, 0.92f, 1.0f, 1.0f), radius: 4, padX: 2, padY: 2);
        foreach (string sbType in new[] { "VScrollBar", "HScrollBar" })
        {
            theme.SetStylebox("scroll", sbType, scrollTrack);
            theme.SetStylebox("grabber", sbType, grabber);
            theme.SetStylebox("grabber_highlight", sbType, grabberHover);
            theme.SetStylebox("grabber_pressed", sbType, grabberPressed);
        }

        var tooltipStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.07f, 0.10f, 0.98f),
            BorderColor = new Color(0.35f, 0.6f, 0.95f, 0.9f),
            BorderWidthBottom = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            ContentMarginBottom = 10,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 10,
            ShadowColor = new Color(0, 0, 0, 0.85f),
            ShadowSize = 6
        };

        theme.SetStylebox("panel", "TooltipPanel", tooltipStyle);
        theme.SetColor("font_color", "TooltipLabel", new Color(0.95f, 0.95f, 0.98f, 1f));
        theme.SetColor("font_shadow_color", "TooltipLabel", new Color(0, 0, 0, 0.95f));
        theme.SetConstant("shadow_offset_x", "TooltipLabel", 1);
        theme.SetConstant("shadow_offset_y", "TooltipLabel", 1);
        theme.SetConstant("font_size", "TooltipLabel", 14);

        return theme;
    }
}

public partial class FormattedTooltipPanel : PanelContainer
{
    public override Control? _MakeCustomTooltip(string forText)
    {
        return ModSettingsDialog.CreateFormattedTooltip(forText);
    }
}

public partial class FormattedTooltipLabel : Label
{
    public override Control? _MakeCustomTooltip(string forText)
    {
        return ModSettingsDialog.CreateFormattedTooltip(forText);
    }
}

public partial class FormattedTooltipCheckBox : CheckBox
{
    public override Control? _MakeCustomTooltip(string forText)
    {
        return ModSettingsDialog.CreateFormattedTooltip(forText);
    }
}
