using Godot;
using System;

namespace sts2decktracker
{
    // 드로우 파일 패널의 ⚙ 버튼으로 여는 간이 설정 팝업.
    internal sealed class MiniSettingsPanel
    {
        private readonly Func<ModSettings> _getSettings;
        private Label _cardWidthLabel;
        private Label _cardHeightLabel;
        private Label _idleLabel;
        private Label _activeLabel;

        public Panel Root { get; }

        public MiniSettingsPanel(Func<ModSettings> getSettings)
        {
            _getSettings = getSettings;
            Root = Build();
        }

        public bool Visible
        {
            get => GodotObject.IsInstanceValid(Root) && Root.Visible;
            set { if (GodotObject.IsInstanceValid(Root)) Root.Visible = value; }
        }

        public bool ContainsPoint(Vector2 globalPos)
            => Visible && Root.GetGlobalRect().HasPoint(globalPos);

        public void Toggle()
        {
            Visible = !Visible;
            Refresh();
        }

        public void Refresh()
        {
            var s = _getSettings();
            if (s == null) return;
            _cardWidthLabel.Text = s.CardWidth.ToString();
            _cardHeightLabel.Text = s.CardHeight.ToString();
            _idleLabel.Text = $"{(int)Math.Round(s.IdleOpacity * 100)}%";
            _activeLabel.Text = $"{(int)Math.Round(s.ActiveOpacity * 100)}%";
        }

        private void ChangeSetting(Action<ModSettings> mutate)
        {
            var s = _getSettings();
            if (s == null) return;
            mutate(s);
            s.Save();
            DeckTrackerInjectionPatch.ApplySettings(s);
        }

        private static float StepOpacity(float value, double delta)
            => (float)Math.Round(Math.Clamp(value + delta, 0.0, 1.0), 2);

        private Panel Build()
        {
            var bg = new Panel();
            bg.AnchorLeft = 1f; bg.AnchorRight = 1f;
            bg.AnchorTop = 0f; bg.AnchorBottom = 0f;
            bg.OffsetLeft = 4f; bg.OffsetRight = 204f;
            bg.OffsetTop = 0f; bg.OffsetBottom = 140f;
            bg.ZIndex = 20;
            bg.Visible = false;
            bg.MouseFilter = Control.MouseFilterEnum.Stop;
            var style = new StyleBoxFlat { BgColor = new Color(0.08f, 0.08f, 0.08f, 0.92f) };
            style.SetCornerRadiusAll(4);
            bg.AddThemeStyleboxOverride("panel", style);

            var margin = new MarginContainer();
            margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 8);
            margin.AddThemeConstantOverride("margin_right", 8);
            margin.AddThemeConstantOverride("margin_top", 6);
            margin.AddThemeConstantOverride("margin_bottom", 6);
            margin.MouseFilter = Control.MouseFilterEnum.Pass;
            bg.AddChild(margin);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 4);
            vbox.MouseFilter = Control.MouseFilterEnum.Pass;
            margin.AddChild(vbox);

            (_cardWidthLabel, var widthRow) = MakeRow("Card W",
                () => ChangeSetting(s => s.CardWidthInt = Math.Max(50, s.CardWidth - 10)),
                () => ChangeSetting(s => s.CardWidthInt = Math.Min(800, s.CardWidth + 10)));
            vbox.AddChild(widthRow);

            (_cardHeightLabel, var heightRow) = MakeRow("Card H",
                () => ChangeSetting(s => s.CardHeightInt = Math.Max(16, s.CardHeight - 1)),
                () => ChangeSetting(s => s.CardHeightInt = Math.Min(120, s.CardHeight + 1)));
            vbox.AddChild(heightRow);

            (_idleLabel, var idleRow) = MakeRow("Idle %",
                () => ChangeSetting(s => s.IdleOpacity = StepOpacity(s.IdleOpacity, -0.05)),
                () => ChangeSetting(s => s.IdleOpacity = StepOpacity(s.IdleOpacity, 0.05)));
            vbox.AddChild(idleRow);

            (_activeLabel, var activeRow) = MakeRow("Active %",
                () => ChangeSetting(s => s.ActiveOpacity = StepOpacity(s.ActiveOpacity, -0.05)),
                () => ChangeSetting(s => s.ActiveOpacity = StepOpacity(s.ActiveOpacity, 0.05)));
            vbox.AddChild(activeRow);

            return bg;
        }

        private static (Label, HBoxContainer) MakeRow(string labelText, Action onMinus, Action onPlus)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            row.MouseFilter = Control.MouseFilterEnum.Pass;

            var lbl = new Label { Text = labelText, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            lbl.AddThemeFontSizeOverride("font_size", 14);
            lbl.MouseFilter = Control.MouseFilterEnum.Ignore;
            row.AddChild(lbl);

            var minusBtn = new Button { Text = "−", CustomMinimumSize = new Vector2(24, 22), FocusMode = Control.FocusModeEnum.None };
            minusBtn.AddThemeFontSizeOverride("font_size", 14);
            minusBtn.Pressed += onMinus;
            row.AddChild(minusBtn);

            var valueLabel = new Label
            {
                CustomMinimumSize = new Vector2(44, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            valueLabel.AddThemeFontSizeOverride("font_size", 14);
            valueLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
            row.AddChild(valueLabel);

            var plusBtn = new Button { Text = "+", CustomMinimumSize = new Vector2(24, 22), FocusMode = Control.FocusModeEnum.None };
            plusBtn.AddThemeFontSizeOverride("font_size", 14);
            plusBtn.Pressed += onPlus;
            row.AddChild(plusBtn);

            return (valueLabel, row);
        }
    }
}
