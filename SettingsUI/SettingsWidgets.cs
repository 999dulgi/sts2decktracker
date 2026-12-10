using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace sts2decktracker
{
    // 모드 설정창과 카드 외형 설정창이 공유하는 설정 행 빌더.
    internal static class SettingsWidgets
    {
        private const int LabelWidth = 150;
        private const int LabelFontSize = 18;

        public static NButton BuildGameButton(string text)
        {
            var shader = GD.Load<Shader>("res://shaders/hsv.gdshader");
            var mat = new ShaderMaterial();
            mat.Shader = shader;
            mat.SetShaderParameter("h", 1.0f);
            mat.SetShaderParameter("s", 1.0f);
            mat.SetShaderParameter("v", 0.8f);

            var bg = new TextureRect();
            bg.Texture = GD.Load<Texture2D>("res://images/ui/reward_screen/reward_item_button.png");
            bg.Material = mat;
            bg.AnchorRight = 1.0f;
            bg.AnchorBottom = 1.0f;
            bg.GrowHorizontal = Control.GrowDirection.Both;
            bg.GrowVertical = Control.GrowDirection.Both;
            bg.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
            bg.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
            bg.MouseFilter = Control.MouseFilterEnum.Ignore;

            var lbl = new Label();
            lbl.AnchorRight = 1.0f;
            lbl.AnchorBottom = 1.0f;
            lbl.GrowHorizontal = Control.GrowDirection.Both;
            lbl.GrowVertical = Control.GrowDirection.Both;
            lbl.HorizontalAlignment = HorizontalAlignment.Center;
            lbl.VerticalAlignment = VerticalAlignment.Center;
            lbl.AddThemeFontSizeOverride("font_size", 24);
            lbl.AddThemeColorOverride("font_color", new Color(1f, 0.965f, 0.886f, 1f));
            lbl.AddThemeColorOverride("font_outline_color", new Color(0.135f, 0.316f, 0.342f, 1f));
            lbl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.063f));
            lbl.AddThemeConstantOverride("outline_size", 12);
            lbl.AddThemeConstantOverride("shadow_offset_x", 4);
            lbl.AddThemeConstantOverride("shadow_offset_y", 4);
            lbl.MouseFilter = Control.MouseFilterEnum.Ignore;
            lbl.Text = text;
            lbl.ApplyLocaleFontSubstitution(FontType.Regular, "font");

            var btn = new NButton();
            btn.CustomMinimumSize = new Vector2(0, 50);
            btn.FocusMode = Control.FocusModeEnum.Click;
            btn.AddChild(bg);
            btn.AddChild(lbl);

            btn.MouseEntered += () => mat.SetShaderParameter("v", 1.0f);
            btn.MouseExited += () => mat.SetShaderParameter("v", 0.8f);

            return btn;
        }

        private static void AttachTooltip(Label lbl, string label, string tooltip)
        {
            if (string.IsNullOrEmpty(tooltip)) return;
            var tip = new HoverTip();
            object box = tip;
            AccessTools.Property(typeof(HoverTip), nameof(HoverTip.Title)).SetValue(box, label);
            AccessTools.Property(typeof(HoverTip), nameof(HoverTip.Description)).SetValue(box, tooltip);
            lbl.MouseEntered += () =>
            {
                var nHoverTipSet = NHoverTipSet.CreateAndShow(lbl, (HoverTip)box);
                nHoverTipSet.GlobalPosition = lbl.GlobalPosition + new Vector2(100.0f, 0.0f);
            };
            lbl.MouseExited += () => NHoverTipSet.Remove(lbl);
        }

        public static NSlider AddSliderRow(Container parent, string label, PackedScene sliderScene, string tooltip = "")
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);

            var lbl = new Label();
            lbl.CustomMinimumSize = new Vector2(LabelWidth, 0);
            lbl.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            lbl.AddThemeFontSizeOverride("font_size", LabelFontSize);
            lbl.Text = label;
            lbl.MouseFilter = Control.MouseFilterEnum.Stop;
            row.AddChild(lbl);
            lbl.ApplyLocaleFontSubstitution(FontType.Regular, "font");
            AttachTooltip(lbl, label, tooltip);

            var slider = sliderScene.Instantiate<NSlider>();
            slider.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            slider.MinValue = 0;
            slider.MaxValue = 100;
            row.AddChild(slider);

            var valueLbl = new Label();
            valueLbl.CustomMinimumSize = new Vector2(40, 0);
            valueLbl.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            valueLbl.AddThemeFontSizeOverride("font_size", LabelFontSize);
            valueLbl.HorizontalAlignment = HorizontalAlignment.Right;
            valueLbl.Text = "0%";
            row.AddChild(valueLbl);
            valueLbl.ApplyLocaleFontSubstitution(FontType.Regular, "font");

            slider.ValueChanged += v => valueLbl.Text = $"{(int)v}%";

            parent.AddChild(row);
            return slider;
        }

        public static TextureButton AddTickboxRow(Container parent, string label, string tooltip = "")
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);

            var ticked = GD.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/checkbox_ticked.tres");
            var unticked = GD.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/checkbox_unticked.tres");

            var tickbox = new TextureButton();
            tickbox.ToggleMode = true;
            tickbox.TextureNormal = unticked;
            tickbox.TexturePressed = ticked;
            tickbox.TextureHover = unticked;
            tickbox.IgnoreTextureSize = true;
            tickbox.StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered;
            tickbox.CustomMinimumSize = new Vector2(40, 40);
            tickbox.Modulate = new Color(1.0f, 1.0f, 1.0f, 1f);
            tickbox.FocusMode = Control.FocusModeEnum.None;
            row.AddChild(tickbox);

            var lbl = new Label { Text = label };
            lbl.VerticalAlignment = VerticalAlignment.Center;
            lbl.AddThemeFontSizeOverride("font_size", LabelFontSize);
            lbl.ApplyLocaleFontSubstitution(FontType.Regular, "font");
            lbl.MouseFilter = Control.MouseFilterEnum.Stop;
            row.AddChild(lbl);
            AttachTooltip(lbl, label, tooltip);

            parent.AddChild(row);
            return tickbox;
        }

        public static OptionButton AddDropdownRow(Container parent, string label, string[] options)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);

            var lbl = new Label { Text = label };
            lbl.CustomMinimumSize = new Vector2(LabelWidth, 0);
            lbl.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            lbl.AddThemeFontSizeOverride("font_size", LabelFontSize);
            lbl.ApplyLocaleFontSubstitution(FontType.Regular, "font");
            row.AddChild(lbl);

            var dropdown = new OptionButton();
            dropdown.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            dropdown.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            foreach (var option in options)
                dropdown.AddItem(option);
            row.AddChild(dropdown);

            parent.AddChild(row);
            return dropdown;
        }

        public static ColorPickerButton AddColorRow(Container parent, string label)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);

            var lbl = new Label { Text = label };
            lbl.CustomMinimumSize = new Vector2(LabelWidth, 0);
            lbl.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            lbl.AddThemeFontSizeOverride("font_size", LabelFontSize);
            lbl.ApplyLocaleFontSubstitution(FontType.Regular, "font");
            row.AddChild(lbl);

            var button = new ColorPickerButton
            {
                EditAlpha = false,
                CustomMinimumSize = new Vector2(0, 32),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            row.AddChild(button);

            parent.AddChild(row);
            return button;
        }

        public static Label AddSectionLabel(Container parent, string text)
        {
            var lbl = new Label { Text = text };
            lbl.AddThemeFontSizeOverride("font_size", 22);
            lbl.AddThemeColorOverride("font_color", new Color(0.92f, 0.78f, 0.35f));
            lbl.ApplyLocaleFontSubstitution(FontType.Regular, "font");
            parent.AddChild(lbl);
            return lbl;
        }
    }
}
