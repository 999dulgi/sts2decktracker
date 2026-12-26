using System;
using Godot;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;

namespace sts2decktracker
{
    public partial class ModSettingsPanelNode : MarginContainer
    {
        private ArrowInputRow _drawPileX, _drawPileY, _discardPileX, _discardPileY, _fadeDelay;
        private TextureButton _draggableTickbox, _showCardTooltipTickbox, _rememberCustomPositionTickbox, _scrollableTickbox, _scrollableAutoHeightTickbox, _intentTransparencyTickbox;
        private ArrowInputRow _scrollableHeightRow;
        private OptionButton _cardSortModeDropdown;
        private ModSettings _settings;
        private MegaCrit.Sts2.Core.Nodes.GodotExtensions.NButton _deleteLegacyButton;
        private VBoxContainer _vbox;

        public override void _Ready()
        {
            AddThemeConstantOverride("margin_left", 20);
            AddThemeConstantOverride("margin_right", 20);
            AddThemeConstantOverride("margin_top", 16);
            AddThemeConstantOverride("margin_bottom", 16);

            _vbox = new VBoxContainer();
            _vbox.AddThemeConstantOverride("separation", 10);
            AddChild(_vbox);

            var title = new Label();
            title.AddThemeFontSizeOverride("font_size", 28);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Text = "Deck Tracker Settings";
            _vbox.AddChild(title);
            title.ApplyLocaleFontSubstitution(FontType.Regular, "font");

            _vbox.AddChild(new HSeparator());

            var appearanceButton = SettingsWidgets.BuildGameButton("Card Appearance...");
            appearanceButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _vbox.AddChild(appearanceButton);
            appearanceButton.Released += _ => OnAppearancePressed();

            _vbox.AddChild(new HSeparator());

            _drawPileX = new ArrowInputRow();
            _drawPileY = new ArrowInputRow();
            _discardPileX = new ArrowInputRow();
            _discardPileY = new ArrowInputRow();
            _fadeDelay = new ArrowInputRow();
            _vbox.AddChild(_drawPileX);
            _vbox.AddChild(_drawPileY);
            _vbox.AddChild(_discardPileX);
            _vbox.AddChild(_discardPileY);
            _vbox.AddChild(_fadeDelay);

            _vbox.AddChild(new HSeparator());

            _draggableTickbox = SettingsWidgets.AddTickboxRow(_vbox, "Drag CardList", "Set card panel draggable");
            _showCardTooltipTickbox = SettingsWidgets.AddTickboxRow(_vbox, "Show Card", "Show card when you hover the card image");
            _rememberCustomPositionTickbox = SettingsWidgets.AddTickboxRow(_vbox, "Remember CardList Position", "Remember card panel position when you enable Drag CardList.");
            _intentTransparencyTickbox = SettingsWidgets.AddTickboxRow(_vbox, "Fade on Intent Cover", "Fades panel to Idle Opacity (Card Appearance) when it overlaps an enemy's intent icon");
            _scrollableTickbox = SettingsWidgets.AddTickboxRow(_vbox, "Scrollable", "Off: the panel extends to the bottom of the screen (Y=1080) and scrolls when cards overflow. On: choose Auto Height (down to Y=790) or a fixed height");
            _scrollableAutoHeightTickbox = SettingsWidgets.AddTickboxRow(_vbox, "Auto Height", "Auto: height fills down to Y=790. Manual: fixed height value");
            _scrollableHeightRow = new ArrowInputRow();
            _vbox.AddChild(_scrollableHeightRow);

            _cardSortModeDropdown = SettingsWidgets.AddDropdownRow(_vbox, "Initial Sort", new[] { "Random", "Alphabetical", "Cost" });

            _vbox.AddChild(new HSeparator());

            var buttonsRow = new HBoxContainer();
            buttonsRow.AddThemeConstantOverride("separation", 16);
            _vbox.AddChild(buttonsRow);

            var applyButton = SettingsWidgets.BuildGameButton("Apply");
            applyButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            buttonsRow.AddChild(applyButton);

            var resetButton = SettingsWidgets.BuildGameButton("Reset to Defaults");
            resetButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            buttonsRow.AddChild(resetButton);

            _settings = ModSettings.Load();
            RefreshValues();
            AddDeleteLegacyButton();

            _drawPileX.SetupTooltip("X cordinate of draw pile panel");
            _drawPileY.SetupTooltip("Y cordinate of draw pile panel");
            _discardPileX.SetupTooltip("X cordinate of discard pile panel");
            _discardPileY.SetupTooltip("Y cordinate of discard pile panel");
            _fadeDelay.SetupTooltip("Transition time from active to idle state");

            _drawPileX.ValueChanged += v => _settings.DrawPileX = (int)v;
            _drawPileY.ValueChanged += v => _settings.DrawPileY = (int)v;
            _discardPileX.ValueChanged += v => _settings.DiscardPileX = (int)v;
            _discardPileY.ValueChanged += v => _settings.DiscardPileY = (int)v;
            _fadeDelay.ValueChanged += v => _settings.IdleDelaySeconds = v;

            applyButton.Released += _ => OnApplyPressed();
            resetButton.Released += _ => OnResetPressed();

            _draggableTickbox.Toggled += v => _settings.Draggable = v;
            _showCardTooltipTickbox.Toggled += v => _settings.ShowCardTooltip = v;
            _rememberCustomPositionTickbox.Toggled += v => _settings.RememberCustomPosition = v;
            _intentTransparencyTickbox.Toggled += v => _settings.IntentTransparency = v;
            _scrollableTickbox.Toggled += v => { _settings.Scrollable = v; _scrollableAutoHeightTickbox.GetParent<Control>().Visible = v; _scrollableHeightRow.Visible = v && !_settings.ScrollableAutoHeight; };
            _scrollableAutoHeightTickbox.Toggled += v => { _settings.ScrollableAutoHeight = v; _scrollableHeightRow.Visible = !v; };
            _scrollableHeightRow.ValueChanged += v => _settings.ScrollableHeight = (int)v;
            _cardSortModeDropdown.ItemSelected += i => _settings.CardSortMode = (CardSortMode)i;
        }

        // 옛 위치의 설정 파일이 남아 있을 때만 삭제 버튼 표시
        private void AddDeleteLegacyButton()
        {
            _deleteLegacyButton = SettingsWidgets.BuildGameButton("Delete Old Settings Files");
            _deleteLegacyButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _deleteLegacyButton.Visible = SettingsStore.HasDeletableLegacyFiles();
            _vbox.AddChild(_deleteLegacyButton);
            _deleteLegacyButton.Released += _ =>
            {
                SettingsStore.DeleteLegacyFiles();
                _deleteLegacyButton.Visible = SettingsStore.HasDeletableLegacyFiles();
            };
        }

        public void Refresh()
        {
            _settings = ModSettings.Load();
            RefreshValues();
            _deleteLegacyButton.Visible = SettingsStore.HasDeletableLegacyFiles();
        }

        private void RefreshValues()
        {
            var viewSize = GetViewport().GetVisibleRect().Size;
            int maxX = (int)viewSize.X;
            int maxY = (int)viewSize.Y;
            _drawPileX.Setup("Draw Pile X", _settings.DrawPileX, 0, maxX);
            _drawPileY.Setup("Draw Pile Y", _settings.DrawPileY, 0, maxY);
            _discardPileX.Setup("Discard Pile X", _settings.DiscardPileX, 0, maxX);
            _discardPileY.Setup("Discard Pile Y", _settings.DiscardPileY, 0, maxY);
            _fadeDelay.Setup("Fade Time (s)", _settings.IdleDelaySeconds, 0f, 10f, step: 0.1f);
            _draggableTickbox.ButtonPressed = _settings.Draggable;
            _showCardTooltipTickbox.ButtonPressed = _settings.ShowCardTooltip;
            _rememberCustomPositionTickbox.ButtonPressed = _settings.RememberCustomPosition;
            _intentTransparencyTickbox.ButtonPressed = _settings.IntentTransparency;
            _scrollableTickbox.ButtonPressed = _settings.Scrollable;
            _scrollableAutoHeightTickbox.ButtonPressed = _settings.ScrollableAutoHeight;
            _scrollableAutoHeightTickbox.GetParent<Control>().Visible = _settings.Scrollable;
            _scrollableHeightRow.Setup("Scrollable Height", _settings.ScrollableHeight, 100, 1080);
            _scrollableHeightRow.Visible = _settings.Scrollable && !_settings.ScrollableAutoHeight;
            _cardSortModeDropdown.Selected = _settings.CardSortModeInt;
        }

        private void OnAppearancePressed()
        {
            try
            {
                CardAppearanceWindow.Open(this, _settings, OnApplyPressed);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[ModSettingsPanelNode] Failed to open appearance window: {ex.Message}");
                GD.PrintErr(ex.StackTrace);
            }
        }

        private void OnApplyPressed()
        {
            _settings.Save();
            DeckTrackerInjectionPatch.ApplySettings(_settings);
        }

        private void OnResetPressed()
        {
            _settings.ResetToDefaults();
            _settings.Save();
            RefreshValues();
            DeckTrackerInjectionPatch.ApplySettings(_settings);
        }
    }
}
