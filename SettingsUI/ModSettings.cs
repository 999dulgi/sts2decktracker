using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace sts2decktracker
{
    public enum CardColorMode
    {
        None = 0,       // 무색 (모두 cardTitleOutlineCommon)
        UpgradeEnchant = 1, // 강화/인챈트만 색상 표시
        Full = 2        // 원래 설정대로 (희귀도 포함)
    }

    public enum CardSortMode
    {
        Random = 0,        // 무작위
        Alphabetical = 1,  // 이름순
        Cost = 2           // 코스트순 (동일 코스트면 이름순)
    }

    public class ModSettings
    {
        [JsonPropertyName("drawPileX")]
        public int DrawPileX { get; set; } = 0;

        [JsonPropertyName("drawPileY")]
        public int DrawPileY { get; set; } = 140;

        [JsonPropertyName("discardPileX")]
        public int DiscardPileX { get; set; } = 1660;

        [JsonPropertyName("discardPileY")]
        public int DiscardPileY { get; set; } = 140;

        [JsonPropertyName("topCardX")]
        public int TopCardX { get; set; } = -1;

        [JsonPropertyName("topCardY")]
        public int TopCardY { get; set; } = -1;

        [JsonPropertyName("draggable")]
        public bool Draggable { get; set; } = false;

        [JsonPropertyName("cardWidth")]
        public int CardWidthInt { get; set; } = 280;

        [JsonPropertyName("cardHeight")]
        public int CardHeightInt { get; set; } = 36;

        [JsonPropertyName("idleOpacity")]
        public float IdleOpacity { get; set; } = 0.3f;

        [JsonPropertyName("activeOpacity")]
        public float ActiveOpacity { get; set; } = 1.0f;

        [JsonPropertyName("idleDelaySeconds")]
        public float IdleDelaySeconds { get; set; } = 1.0f;

        [JsonPropertyName("intentTransparency")]
        public bool IntentTransparency { get; set; } = false;

        [JsonPropertyName("showCardTooltip")]
        public bool ShowCardTooltip { get; set; } = false;

        [JsonPropertyName("rememberCustomPosition")]
        public bool RememberCustomPosition { get; set; } = false;

        [JsonPropertyName("cardColorMode")]
        public int CardColorModeInt { get; set; } = (int)CardColorMode.Full;

        [JsonIgnore]
        public CardColorMode CardColorMode
        {
            get => (CardColorMode)CardColorModeInt;
            set => CardColorModeInt = (int)value;
        }

        [JsonPropertyName("cardSortMode")]
        public int CardSortModeInt { get; set; } = (int)CardSortMode.Random;

        [JsonIgnore]
        public CardSortMode CardSortMode
        {
            get => (CardSortMode)CardSortModeInt;
            set => CardSortModeInt = (int)value;
        }

        [JsonPropertyName("nameFontPercent")]
        public int NameFontPercent { get; set; } = 100;

        [JsonPropertyName("countFontPercent")]
        public int CountFontPercent { get; set; } = 100;

        [JsonPropertyName("costFontPercent")]
        public int CostFontPercent { get; set; } = 100;

        [JsonPropertyName("artOffsetPercent")]
        public int ArtOffsetPercent { get; set; } = 40;

        [JsonPropertyName("autoShrinkName")]
        public bool AutoShrinkName { get; set; } = true;

        [JsonPropertyName("nameMinPercent")]
        public int NameMinPercent { get; set; } = 60;

        [JsonPropertyName("rowBackgroundEnabled")]
        public bool RowBackgroundEnabled { get; set; } = false;

        [JsonPropertyName("rowBackgroundColor")]
        public string RowBackgroundColorHex { get; set; } = DefaultRowBackgroundColorHex;

        [JsonPropertyName("rowBackgroundOpacity")]
        public float RowBackgroundOpacity { get; set; } = 0.85f;

        [JsonPropertyName("rowBackgroundSolidPercent")]
        public int RowBackgroundSolidPercent { get; set; } = 55;

        [JsonPropertyName("rowBackgroundFadePercent")]
        public int RowBackgroundFadePercent { get; set; } = 45;

        [JsonIgnore]
        public Color RowBackgroundColor
        {
            get => !string.IsNullOrEmpty(RowBackgroundColorHex) && Color.HtmlIsValid(RowBackgroundColorHex)
                ? Color.FromHtml(RowBackgroundColorHex)
                : Color.FromHtml(DefaultRowBackgroundColorHex);
            set => RowBackgroundColorHex = value.ToHtml(false);
        }

        private const string DefaultRowBackgroundColorHex = "#0F0F14";

        [JsonPropertyName("scrollable")]
        public bool Scrollable { get; set; } = false;

        [JsonPropertyName("scrollableAutoHeight")]
        public bool ScrollableAutoHeight { get; set; } = true;

        [JsonPropertyName("scrollableHeight")]
        public int ScrollableHeight { get; set; } = 400;

        public int CardHeight => CardHeightInt;
        public int CardWidth => CardWidthInt;
        public int PanelWidth => CardWidth + 20;
        public int PanelHeight => (CardHeight + 3) * 14 + 17;
        public int CardImageWidth => CardWidth - CostIconSize * 2;
        public int CardCountFontSize => ScaleFont(CardHeight - 4, CountFontPercent);
        public int CardNameFontSize => ScaleFont(CardHeight - 8, NameFontPercent);
        public int EnergyCostFontSize => ScaleFont(CardHeight - 8, CostFontPercent);
        public int CostIconSize => CardHeight;

        private static int ScaleFont(int autoSize, int percent)
            => Math.Max(6, (int)Math.Round(autoSize * Math.Clamp(percent, 25, 400) / 100.0));

        public ModSettings Clone() => (ModSettings)MemberwiseClone();

        // 카드 외형 설정창이 편집하는 항목만 복사
        public void CopyAppearanceFrom(ModSettings o)
        {
            CardWidthInt = o.CardWidthInt;
            CardHeightInt = o.CardHeightInt;
            NameFontPercent = o.NameFontPercent;
            CountFontPercent = o.CountFontPercent;
            CostFontPercent = o.CostFontPercent;
            ArtOffsetPercent = o.ArtOffsetPercent;
            AutoShrinkName = o.AutoShrinkName;
            NameMinPercent = o.NameMinPercent;
            CardColorModeInt = o.CardColorModeInt;
            RowBackgroundEnabled = o.RowBackgroundEnabled;
            RowBackgroundColorHex = o.RowBackgroundColorHex;
            RowBackgroundOpacity = o.RowBackgroundOpacity;
            RowBackgroundSolidPercent = o.RowBackgroundSolidPercent;
            RowBackgroundFadePercent = o.RowBackgroundFadePercent;
            IdleOpacity = o.IdleOpacity;
            ActiveOpacity = o.ActiveOpacity;
        }

        public void ResetAppearanceToDefaults()
        {
            CardWidthInt = 280;
            CardHeightInt = 36;
            NameFontPercent = 100;
            CountFontPercent = 100;
            CostFontPercent = 100;
            ArtOffsetPercent = 40;
            AutoShrinkName = true;
            NameMinPercent = 60;
            CardColorMode = CardColorMode.Full;
            RowBackgroundEnabled = false;
            RowBackgroundColorHex = DefaultRowBackgroundColorHex;
            RowBackgroundOpacity = 0.85f;
            RowBackgroundSolidPercent = 55;
            RowBackgroundFadePercent = 45;
            IdleOpacity = 0.3f;
            ActiveOpacity = 1.0f;
        }

        private static readonly string ConfigPath = Path.Combine(
            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "",
            "DeckTracker.cfg"
        );

        public static ModSettings Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var loaded = JsonSerializer.Deserialize<ModSettings>(json);
                    if (loaded != null)
                        return loaded;
                }
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[ModSettings] Failed to load: {ex.Message}");
            }
            return new ModSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                var saveData = new
                {
                    drawPileX = DrawPileX,
                    drawPileY = DrawPileY,
                    discardPileX = DiscardPileX,
                    discardPileY = DiscardPileY,
                    topCardX = TopCardX,
                    topCardY = TopCardY,
                    draggable = Draggable,
                    showCardTooltip = ShowCardTooltip,
                    rememberCustomPosition = RememberCustomPosition,
                    cardColorMode = CardColorModeInt,
                    cardSortMode = CardSortModeInt,
                    nameFontPercent = NameFontPercent,
                    countFontPercent = CountFontPercent,
                    costFontPercent = CostFontPercent,
                    artOffsetPercent = ArtOffsetPercent,
                    autoShrinkName = AutoShrinkName,
                    nameMinPercent = NameMinPercent,
                    rowBackgroundEnabled = RowBackgroundEnabled,
                    rowBackgroundColor = RowBackgroundColorHex,
                    rowBackgroundOpacity = RowBackgroundOpacity,
                    rowBackgroundSolidPercent = RowBackgroundSolidPercent,
                    rowBackgroundFadePercent = RowBackgroundFadePercent,
                    scrollable = Scrollable,
                    scrollableAutoHeight = ScrollableAutoHeight,
                    scrollableHeight = ScrollableHeight,
                    cardWidth = CardWidthInt,
                    cardHeight = CardHeightInt,
                    idleOpacity = IdleOpacity,
                    activeOpacity = ActiveOpacity,
                    idleDelaySeconds = IdleDelaySeconds,
                    intentTransparency = IntentTransparency
                };
                string json = JsonSerializer.Serialize(saveData, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[ModSettings] Failed to save: {ex.Message}");
            }
        }

        public void ResetToDefaults()
        {
            DrawPileX = 0;
            DrawPileY = 140;
            DiscardPileX = 1670;
            DiscardPileY = 140;
            ResetAppearanceToDefaults();
            IdleDelaySeconds = 1.0f;
            IntentTransparency = false;
            ShowCardTooltip = true;
            Draggable = false;
            RememberCustomPosition = false;
            CardSortMode = CardSortMode.Random;
            Scrollable = false;
            ScrollableAutoHeight = true;
            ScrollableHeight = 400;
        }
    }
}
