using Godot;
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Helpers.Models;

namespace sts2decktracker
{
    // CardListPanel / TopCardPanel이 공유하는 카드 행 UI 조각 빌더.
    internal static class CardRowFactory
    {
        private static Font _kreonRegularFont;
        public static Font KreonRegular => _kreonRegularFont ??= ResourceLoader.Load<Font>("res://fonts/kreon_regular.ttf");

        private static readonly Dictionary<string, PackedScene> _afflictionEffectCache = new();

        private const int OutlineSize = 10;
        private const int ShadowOffset = 2;
        private static readonly Color ShadowColor = new(0, 0, 0, 0.188f);
        private static readonly Color BlackOutline = new(0, 0, 0, 1);

        public static void SetMouseIgnoreRecursive(Node node)
        {
            if (node is Control control)
                control.MouseFilter = Control.MouseFilterEnum.Ignore;
            foreach (Node child in node.GetChildren())
                SetMouseIgnoreRecursive(child);
        }

        // ClipContents 컨트롤(호버 판정용 clip)은 건드리지 않는다.
        public static void SetMouseIgnoreRecursiveExceptHover(Node node)
        {
            if (node is Control control && !control.ClipContents)
                control.MouseFilter = Control.MouseFilterEnum.Ignore;
            foreach (Node child in node.GetChildren())
                SetMouseIgnoreRecursiveExceptHover(child);
        }

        // 아웃라인(+선택적 그림자)이 있는 STS 스타일 라벨 공통 설정.
        public static void StyleOutlinedLabel(Label label, int fontSize, Color fontColor, Color outlineColor, bool shadow = true)
        {
            label.AddThemeFontSizeOverride("font_size", fontSize);
            label.AddThemeColorOverride("font_color", fontColor);
            label.AddThemeColorOverride("font_outline_color", outlineColor);
            if (shadow)
            {
                label.AddThemeColorOverride("font_shadow_color", ShadowColor);
                label.AddThemeConstantOverride("shadow_offset_x", ShadowOffset);
                label.AddThemeConstantOverride("shadow_offset_y", ShadowOffset);
                label.AddThemeConstantOverride("shadow_outline_size", OutlineSize);
            }
            label.AddThemeConstantOverride("outline_size", OutlineSize);
            label.AddThemeFontOverride("font", KreonRegular);
            label.ApplyLocaleFontSubstitution(FontType.Bold, "font");
        }

        public static void StyleCountLabel(Label label, int fontSize)
            => StyleOutlinedLabel(label, fontSize, StsColors.gold, BlackOutline);

        public static void StyleNameLabel(Label label, CardModel card, ModSettings settings)
        {
            label.Text = card.Title;
            var colorMode = settings?.CardColorMode ?? CardColorMode.Full;
            var (titleColor, titleOutlineColor) = CardColorHelper.GetTitleColors(card, colorMode);
            StyleOutlinedLabel(label, settings?.CardNameFontSize ?? 24, titleColor, titleOutlineColor);
        }

        // 오른쪽 끝부터 인챈트/임시 키워드 배지를 놓고, 다음 배지가 들어갈 오른쪽 커서 X를 반환한다.
        public static float AddBadges(Control clip, CardModel card, int imageWidth, int cardHeight, string logTag)
        {
            float cursor = imageWidth - 4;
            int size = cardHeight - 6;

            if (card.Enchantment != null)
            {
                try
                {
                    string path = card.Enchantment.IntendedIconPath;
                    var icon = string.IsNullOrEmpty(path) ? null : ResourceLoader.Load<Texture2D>(path);
                    if (icon != null)
                        cursor = AddBadge(clip, icon, cursor, size, new Color(1.5f, 1.3f, 1.8f, 1.0f));
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[{logTag}] Error adding enchantment icon: {ex.Message}");
                }
            }

            string tempPath = CardPileWatcher.GetTemporaryKeywordIconPath(card);
            if (tempPath != null)
            {
                try
                {
                    var icon = ResourceLoader.Exists(tempPath) ? ResourceLoader.Load<Texture2D>(tempPath) : null;
                    if (icon != null)
                        cursor = AddBadge(clip, icon, cursor, size, null);
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[{logTag}] Error adding temporary keyword icon: {ex.Message}");
                }
            }

            return cursor;
        }

        private static float AddBadge(Control clip, Texture2D icon, float cursor, int size, Color? tint)
        {
            var rect = new TextureRect
            {
                Texture = icon,
                Position = new Vector2(cursor - size, 2),
                CustomMinimumSize = new Vector2(size, size),
                ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
                StretchMode = TextureRect.StretchModeEnum.KeepAspect,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            if (tint.HasValue) rect.Modulate = tint.Value;
            clip.AddChild(rect);
            return cursor - size - 2;
        }

        // 효과 씬이 추가되면 true.
        public static bool AddAfflictionEffect(Control clip, CardModel card, string logTag)
        {
            if (card.Affliction == null) return false;
            try
            {
                var scene = GetAfflictionEffectScene(card.Affliction);
                if (scene == null) return false;
                var instance = scene.Instantiate<Control>();
                instance.MouseFilter = Control.MouseFilterEnum.Ignore;
                clip.AddChild(instance);
                instance.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                return true;
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[{logTag}] Error adding affliction effect: {ex.Message}");
                return false;
            }
        }

        // res://sts2decktracker/effects/<affliction id>.tscn (예: Hexed -> hexed.tscn).
        // 효과 씬이 없는 affliction도 있으므로 캐시된 null은 정상이다.
        private static PackedScene GetAfflictionEffectScene(AfflictionModel affliction)
        {
            string key = affliction.Id.Entry.ToLowerInvariant();
            if (_afflictionEffectCache.TryGetValue(key, out var cached))
                return cached;

            string path = $"res://sts2decktracker/effects/{key}.tscn";
            PackedScene scene = ResourceLoader.Exists(path) ? ResourceLoader.Load<PackedScene>(path) : null;
            _afflictionEffectCache[key] = scene;
            return scene;
        }

        // CardCostHelper.GetEnergyCostColor는 CanPlay()로 "지금 에너지가 부족한가"부터 확인해서, 부족하면
        // 실제 증가/감소 여부와 무관하게 InsufficientResources를 반환한다. 손패 UI에서는 맞는 동작이지만,
        // 이 패널은 드로우/디스카드 파일 카드(=지금 낼 수 있는지 자체가 무의미)를 보여주므로 그 게이트를
        // 우회하고 "기본 코스트 대비 지금 코스트가 바뀌었는지"만으로 직접 판정한다.
        public static CardCostColor GetPileCostColor(CardModel card)
        {
            if (card.EnergyCost == null || card.EnergyCost.CostsX)
                return CardCostColor.Unmodified;
            int current = card.EnergyCost.GetWithModifiers(CostModifiers.All);
            int baseCost = card.EnergyCost.GetWithModifiers(CostModifiers.None);
            if (current > baseCost) return CardCostColor.Increased;
            if (current < baseCost) return CardCostColor.Decreased;
            return CardCostColor.Unmodified;
        }

        public static Control BuildEnergyCostContainer(CardModel card, ModSettings settings)
        {
            try
            {
                string energyIconPath = card.VisualCardPool?.EnergyIconPath;
                var energyIcon = string.IsNullOrEmpty(energyIconPath) ? card.EnergyIcon : ResourceLoader.Load<Texture2D>(energyIconPath);
                if (energyIcon == null) return null;

                string costText;
                if (card.EnergyCost.CostsX)
                {
                    costText = "X";
                }
                else
                {
                    int cost = card.EnergyCost.GetWithModifiers(CostModifiers.All);
                    if (cost < 0) return null;
                    costText = cost.ToString();
                }

                Color fontColor = StsColors.cream;
                Color outlineColor = card.Pool.EnergyOutlineColor;
                if (card.EnergyCost != null && !card.EnergyCost.CostsX && card.EnergyCost.WasJustUpgraded)
                {
                    fontColor = StsColors.green;
                    outlineColor = StsColors.energyGreenOutline;
                }
                else if (card.CombatState != null)
                {
                    switch (GetPileCostColor(card))
                    {
                        case CardCostColor.Increased:
                            fontColor = StsColors.energyBlue;
                            outlineColor = StsColors.energyBlueOutline;
                            break;
                        case CardCostColor.Decreased:
                            fontColor = StsColors.green;
                            outlineColor = StsColors.energyGreenOutline;
                            break;
                    }
                }

                return BuildIconWithText(energyIcon, costText, settings, fontColor, outlineColor);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[CardRowFactory] Error loading energy icon: {ex.Message}");
                return null;
            }
        }

        public static Control BuildStarCostContainer(CardModel card, ModSettings settings)
        {
            try
            {
                int starCost = card.GetStarCostWithModifiers();
                if (!card.HasStarCostX && starCost < 0) return null;

                var starIcon = ResourceLoader.Load<Texture2D>("res://images/packed/sprite_fonts/star_icon.png");
                if (starIcon == null) return null;

                string text = card.HasStarCostX ? "X" : starCost.ToString();
                return BuildIconWithText(starIcon, text, settings, StsColors.cream, card.Pool.EnergyOutlineColor);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[CardRowFactory] Error loading star icon: {ex.Message}");
                return null;
            }
        }

        private static Control BuildIconWithText(Texture2D icon, string text, ModSettings settings, Color fontColor, Color outlineColor)
        {
            int iconSize = settings?.CostIconSize ?? 30;
            var container = new Control
            {
                CustomMinimumSize = new Vector2(iconSize, iconSize),
                Size = new Vector2(iconSize, iconSize),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };

            container.AddChild(new TextureRect
            {
                Texture = icon,
                CustomMinimumSize = new Vector2(iconSize, iconSize),
                ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
                StretchMode = TextureRect.StretchModeEnum.KeepAspect,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });

            var label = new Label
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Size = new Vector2(iconSize, iconSize)
            };
            StyleOutlinedLabel(label, settings?.EnergyCostFontSize ?? 28, fontColor, outlineColor, shadow: false);
            container.AddChild(label);
            return container;
        }
    }
}
