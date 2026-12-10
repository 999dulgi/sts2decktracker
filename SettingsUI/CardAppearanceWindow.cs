using System;
using Godot;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;

namespace sts2decktracker
{
    // 카드 행 외형(크기, 글자 크기, 색, 행 배경)을 미리보기와 함께 편집하는 오버레이 창
    public partial class CardAppearanceWindow : CanvasLayer
    {
        private static CardAppearanceWindow _instance;

        private const string BackdropTexturePath = "res://sts2decktracker/texture/card_settings_background.png";
        private static readonly Color BackdropFallbackColor = new(0.10f, 0.12f, 0.16f);

        // 미리보기에 쓰는 카드 목록
        private sealed class PreviewSpec
        {
            public string Name;
            public int Count;
            public Func<CardModel> Create;
        }

        private static readonly PreviewSpec[] PreviewSpecs =
        {
            new() { Name = "Strike", Count = 5, Create = () => ModelDb.Card<StrikeIronclad>() },
            new() { Name = "Strike+", Count = 3, Create = () => MakeStrike(c => { c.UpgradeInternal(); c.FinalizeUpgradeInternal(); }) },
            new() { Name = "Strike (Sharp 2)", Count = 2, Create = () => MakeStrike(c => c.EnchantInternal(ModelDb.Enchantment<Sharp>().ToMutable(), 2m)) },
            new() { Name = "Strike (temporary)", Count = 1, Create = () => MakeStrike(c => c.GiveSingleTurnRetain()) },
            new() { Name = "Devastate (Uncommon)", Count = 2, Create = () => ModelDb.Card<Devastate>() },
            new() { Name = "Dying Star (Rare)", Count = 1, Create = () => ModelDb.Card<DyingStar>() },
            new() { Name = "Ascender's Bane (long name)", Count = 1, Create = () => ModelDb.Card<AscendersBane>() },
        };

        private static CardModel MakeStrike(Action<CardModel> mutate)
        {
            var card = ModelDb.Card<StrikeIronclad>().ToMutable();
            mutate(card);
            return card;
        }

        private Node _opener;
        private ModSettings _target;
        private ModSettings _draft;
        private Action _onApplied;

        private ArrowInputRow _cardWidth, _cardHeight, _nameFont, _countFont, _costFont;
        private OptionButton _colorMode;
        private TextureButton _bgEnabled;
        private ColorPickerButton _bgColor;
        private TextureButton _shrinkEnabled;
        private ArrowInputRow _artOffset;
        private NSlider _shrinkMin;
        private Control _shrinkMinRow;
        private NSlider _bgOpacity, _solidSlider, _fadeSlider, _idleOpacity, _activeOpacity;
        private Control _bgColorRow, _bgOpacityRow, _solidRow, _fadeRow;

        private VBoxContainer _previewRows;
        private CardModel[] _previewCards;
        private bool _syncing;

        public static void Open(Node opener, ModSettings target, Action onApplied)
        {
            if (_instance != null && IsInstanceValid(_instance))
                _instance.QueueFree();

            var window = new CardAppearanceWindow
            {
                _opener = opener,
                _target = target,
                _draft = target.Clone(),
                _onApplied = onApplied,
                Layer = 100
            };
            _instance = window;
            opener.GetTree().Root.AddChild(window);
        }

        public override void _Ready()
        {
            if (_opener != null)
                _opener.TreeExiting += OnOpenerExiting;

            var dim = new ColorRect { Color = new Color(0, 0, 0, 0.6f), MouseFilter = Control.MouseFilterEnum.Stop };
            dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            AddChild(dim);

            var viewSize = GetViewport().GetVisibleRect().Size;
            var size = new Vector2(Mathf.Min(1500f, viewSize.X * 0.92f), Mathf.Min(900f, viewSize.Y * 0.9f));

            var frame = new StyleBoxFlat
            {
                BgColor = new Color(0.09f, 0.10f, 0.13f, 0.98f),
                BorderColor = new Color(0.92f, 0.78f, 0.35f),
                CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8
            };
            frame.SetBorderWidthAll(2);

            var panel = new PanelContainer { Position = (viewSize - size) / 2f, CustomMinimumSize = size, Size = size };
            panel.AddThemeStyleboxOverride("panel", frame);
            dim.AddChild(panel);

            var margin = new MarginContainer();
            foreach (var side in new[] { "left", "right", "top", "bottom" })
                margin.AddThemeConstantOverride($"margin_{side}", 16);
            panel.AddChild(margin);

            var root = new VBoxContainer();
            root.AddThemeConstantOverride("separation", 10);
            margin.AddChild(root);

            var title = new Label { Text = "Card Appearance", HorizontalAlignment = HorizontalAlignment.Center };
            title.AddThemeFontSizeOverride("font_size", 28);
            root.AddChild(title);
            title.ApplyLocaleFontSubstitution(FontType.Regular, "font");
            root.AddChild(new HSeparator());

            var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            body.AddThemeConstantOverride("separation", 16);
            root.AddChild(body);

            BuildSettingsColumn(body);
            BuildPreviewColumn(body);

            root.AddChild(new HSeparator());
            BuildButtons(root);

            SyncControls();
            RebuildPreview();
        }

        public override void _ExitTree()
        {
            if (_opener != null && IsInstanceValid(_opener))
                _opener.TreeExiting -= OnOpenerExiting;
            if (_instance == this)
                _instance = null;
        }

        // ESC 가로채기
        public override void _Input(InputEvent @event)
        {
            if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } || @event.IsActionPressed("ui_cancel"))
            {
                GetViewport().SetInputAsHandled();
                QueueFree();
            }
        }

        private void OnOpenerExiting() => QueueFree();

        // ───────────── 설정 컬럼 ─────────────

        private void BuildSettingsColumn(Container body)
        {
            var scroll = new ScrollContainer
            {
                CustomMinimumSize = new Vector2(540, 0),
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
            };
            body.AddChild(scroll);

            var vbox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            vbox.AddThemeConstantOverride("separation", 8);
            scroll.AddChild(vbox);

            SettingsWidgets.AddSectionLabel(vbox, "Size");
            _cardWidth = AddArrowRow(vbox, "Card Width", 50, 800, 1, v => _draft.CardWidthInt = (int)v);
            _cardHeight = AddArrowRow(vbox, "Card Height", 16, 120, 1, v => _draft.CardHeightInt = (int)v);
            _artOffset = AddArrowRow(vbox, "Art Position %", -100, 100, 5, v => _draft.ArtOffsetPercent = (int)v);

            SettingsWidgets.AddSectionLabel(vbox, "Font Size (% of auto)");
            _nameFont = AddArrowRow(vbox, "Name Font %", 50, 200, 5, v => _draft.NameFontPercent = (int)v);
            _countFont = AddArrowRow(vbox, "Count Font %", 50, 200, 5, v => _draft.CountFontPercent = (int)v);
            _costFont = AddArrowRow(vbox, "Cost Font %", 50, 200, 5, v => _draft.CostFontPercent = (int)v);

            var shrinkSliderScene = GD.Load<PackedScene>("res://scenes/ui/volume_slider.tscn");
            _shrinkEnabled = SettingsWidgets.AddTickboxRow(vbox, "Shrink Long Names");
            _shrinkMin = SettingsWidgets.AddSliderRow(vbox, "Min Name Size %", shrinkSliderScene);
            _shrinkMinRow = _shrinkMin.GetParent<Control>();
            _shrinkEnabled.Toggled += v => Edit(() => _draft.AutoShrinkName = v);
            _shrinkMin.ValueChanged += v => Edit(() => _draft.NameMinPercent = (int)Math.Round(v));

            SettingsWidgets.AddSectionLabel(vbox, "Color");
            _colorMode = SettingsWidgets.AddDropdownRow(vbox, "Card Name Color", new[] { "None", "Upgrade & Enchant", "Full (Rarity)" });
            _colorMode.ItemSelected += i => Edit(() => _draft.CardColorMode = (CardColorMode)i);

            SettingsWidgets.AddSectionLabel(vbox, "Row Background");
            var sliderScene = GD.Load<PackedScene>("res://scenes/ui/volume_slider.tscn");
            _bgEnabled = SettingsWidgets.AddTickboxRow(vbox, "Row Background");
            _bgColor = SettingsWidgets.AddColorRow(vbox, "Color");
            _bgOpacity = SettingsWidgets.AddSliderRow(vbox, "Opacity %", sliderScene);
            _solidSlider = SettingsWidgets.AddSliderRow(vbox, "Solid Width %", sliderScene);
            _fadeSlider = SettingsWidgets.AddSliderRow(vbox, "Fade Width %", sliderScene);
            _solidRow = _solidSlider.GetParent<Control>();
            _fadeRow = _fadeSlider.GetParent<Control>();
            _bgColorRow = _bgColor.GetParent<Control>();
            _bgOpacityRow = _bgOpacity.GetParent<Control>();

            _bgEnabled.Toggled += v => Edit(() => _draft.RowBackgroundEnabled = v);
            _bgColor.ColorChanged += c => Edit(() => _draft.RowBackgroundColor = c);
            _bgOpacity.ValueChanged += v => Edit(() => _draft.RowBackgroundOpacity = (float)v / 100f);
            _solidSlider.ValueChanged += v => Edit(() => _draft.RowBackgroundSolidPercent = (int)Math.Round(v));
            _fadeSlider.ValueChanged += v => Edit(() => _draft.RowBackgroundFadePercent = (int)Math.Round(v));

            SettingsWidgets.AddSectionLabel(vbox, "Opacity");
            _idleOpacity = SettingsWidgets.AddSliderRow(vbox, "Idle Opacity %", sliderScene);
            _activeOpacity = SettingsWidgets.AddSliderRow(vbox, "Active Opacity %", sliderScene);
            _idleOpacity.ValueChanged += v => Edit(() => _draft.IdleOpacity = (float)v / 100f);
            _activeOpacity.ValueChanged += v => Edit(() => _draft.ActiveOpacity = (float)v / 100f);
        }

        private ArrowInputRow AddArrowRow(Container parent, string label, float min, float max, float step, Action<float> apply)
        {
            var row = new ArrowInputRow();
            parent.AddChild(row);
            row.Setup(label, min, min, max, step);
            row.ValueChanged += v => Edit(() => apply(v));
            return row;
        }

        private void Edit(Action mutate)
        {
            if (_syncing) return;
            mutate();
            UpdateBackgroundRowsVisibility();
            RebuildPreview();
        }

        private void SyncControls()
        {
            _syncing = true;
            try
            {
                _cardWidth.Setup("Card Width", _draft.CardWidthInt, 50, 800);
                _cardHeight.Setup("Card Height", _draft.CardHeightInt, 16, 120);
                _artOffset.Setup("Art Position %", _draft.ArtOffsetPercent, -100, 100, 5);
                _nameFont.Setup("Name Font %", _draft.NameFontPercent, 50, 200, 5);
                _countFont.Setup("Count Font %", _draft.CountFontPercent, 50, 200, 5);
                _costFont.Setup("Cost Font %", _draft.CostFontPercent, 50, 200, 5);
                _shrinkEnabled.ButtonPressed = _draft.AutoShrinkName;
                _shrinkMin.Value = _draft.NameMinPercent;
                _colorMode.Selected = _draft.CardColorModeInt;
                _bgEnabled.ButtonPressed = _draft.RowBackgroundEnabled;
                _bgColor.Color = _draft.RowBackgroundColor;
                _bgOpacity.Value = _draft.RowBackgroundOpacity * 100;
                _solidSlider.Value = _draft.RowBackgroundSolidPercent;
                _fadeSlider.Value = _draft.RowBackgroundFadePercent;
                _idleOpacity.Value = _draft.IdleOpacity * 100;
                _activeOpacity.Value = _draft.ActiveOpacity * 100;
            }
            finally
            {
                _syncing = false;
            }
            UpdateBackgroundRowsVisibility();
        }

        private void UpdateBackgroundRowsVisibility()
        {
            _shrinkMinRow.Visible = _draft.AutoShrinkName;
            bool on = _draft.RowBackgroundEnabled;
            _bgColorRow.Visible = on;
            _bgOpacityRow.Visible = on;
            _solidRow.Visible = on;
            _fadeRow.Visible = on;
        }

        // ───────────── 미리보기 컬럼 ─────────────

        private void BuildPreviewColumn(Container body)
        {
            var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            column.AddThemeConstantOverride("separation", 8);
            body.AddChild(column);

            var label = new Label { Text = "Preview" };
            label.AddThemeFontSizeOverride("font_size", 22);
            label.AddThemeColorOverride("font_color", new Color(0.92f, 0.78f, 0.35f));
            column.AddChild(label);
            label.ApplyLocaleFontSubstitution(FontType.Regular, "font");

            var backdrop = new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, ClipContents = true };
            column.AddChild(backdrop);
            AddBackdrop(backdrop);

            var scroll = new ScrollContainer();
            scroll.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            backdrop.AddChild(scroll);

            var padding = new MarginContainer();
            foreach (var side in new[] { "left", "right", "top", "bottom" })
                padding.AddThemeConstantOverride($"margin_{side}", 20);
            scroll.AddChild(padding);

            _previewRows = new VBoxContainer();
            _previewRows.AddThemeConstantOverride("separation", 3);
            padding.AddChild(_previewRows);
        }

        private static void AddBackdrop(Control parent)
        {
            Texture2D texture = null;
            try
            {
                if (ResourceLoader.Exists(BackdropTexturePath))
                    texture = ResourceLoader.Load<Texture2D>(BackdropTexturePath);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[CardAppearanceWindow] Failed to load backdrop: {ex.Message}");
            }

            Control backdrop = texture != null
                ? new TextureRect
                {
                    Texture = texture,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                }
                : new ColorRect { Color = BackdropFallbackColor, MouseFilter = Control.MouseFilterEnum.Ignore };
            backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            parent.AddChild(backdrop);
        }

        private void RebuildPreview()
        {
            foreach (var child in _previewRows.GetChildren())
            {
                _previewRows.RemoveChild(child);
                child.QueueFree();
            }

            _previewCards ??= CreatePreviewCards();

            for (int i = 0; i < PreviewSpecs.Length; i++)
            {
                var card = _previewCards[i];
                if (card == null)
                {
                    AddPreviewMessage($"{PreviewSpecs[i].Name}: unavailable");
                    continue;
                }

                try
                {
                    var parts = CardRowFactory.BuildRowCore(card, PreviewSpecs[i].Count, _draft, "CardAppearanceWindow");
                    if (parts == null)
                    {
                        AddPreviewMessage($"{PreviewSpecs[i].Name}: no portrait");
                        continue;
                    }

                    var energy = CardRowFactory.BuildEnergyCostContainer(card, _draft);
                    if (energy != null) parts.Root.AddChild(energy);
                    var star = CardRowFactory.BuildStarCostContainer(card, _draft);
                    if (star != null) parts.Root.AddChild(star);

                    float alpha = _draft.ActiveOpacity;
                    CardRowFactory.ApplyRowAlpha(parts, alpha);
                    CardRowFactory.ApplyCostAlpha(energy, star, alpha);

                    parts.Root.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
                    CardRowFactory.SetMouseIgnoreRecursive(parts.Root);
                    _previewRows.AddChild(parts.Root);
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[CardAppearanceWindow] Error building preview row '{PreviewSpecs[i].Name}': {ex}");
                    AddPreviewMessage($"{PreviewSpecs[i].Name}: {ex.Message}");
                }
            }
        }

        private static CardModel[] CreatePreviewCards()
        {
            var cards = new CardModel[PreviewSpecs.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                try
                {
                    cards[i] = PreviewSpecs[i].Create();
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[CardAppearanceWindow] Failed to create preview card '{PreviewSpecs[i].Name}': {ex}");
                }
            }
            return cards;
        }

        private void AddPreviewMessage(string text)
        {
            var label = new Label { Text = text };
            label.ApplyLocaleFontSubstitution(FontType.Regular, "font");
            _previewRows.AddChild(label);
        }

        // ───────────── 하단 버튼 ─────────────

        private void BuildButtons(Container root)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            root.AddChild(row);

            var apply = SettingsWidgets.BuildGameButton("Apply");
            var reset = SettingsWidgets.BuildGameButton("Reset");
            var close = SettingsWidgets.BuildGameButton("Close");
            foreach (var button in new[] { apply, reset, close })
            {
                button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                row.AddChild(button);
            }

            apply.Released += _ =>
            {
                _target.CopyAppearanceFrom(_draft);
                _onApplied?.Invoke();
            };
            reset.Released += _ =>
            {
                _draft.ResetAppearanceToDefaults();
                SyncControls();
                RebuildPreview();
            };
            close.Released += _ => QueueFree();
        }
    }
}
