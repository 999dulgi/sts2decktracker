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

        // 배경판은 별도 레이어가 아니라 카드 아트 셰이더 안에서 아트와 한 번에 합성한다.
        // 아트 위에 반투명 판을 따로 깔면 Modulate 알파가 레이어마다 곱해져서 유휴 상태에서 아트가 판 뒤로 비친다.
        // 셰이더에서는 mix(아트, 판색, 그라디언트)를 먼저 계산하고 그 결과 전체에 알파(Modulate)가 걸린다.
        private const string RowArtShaderCode = @"
shader_type canvas_item;

uniform vec4 plate_color;
uniform float plate_opacity = 0.85;
uniform float solid = 0.55;
uniform float fade = 0.45;
uniform float row_width = 200.0;

varying float vx;

void vertex() {
    vx = VERTEX.x;
}

void fragment() {
    float t = clamp(vx / row_width, 0.0, 1.0);
    float g = 1.0 - clamp((t - solid) / max(fade, 0.001), 0.0, 1.0);
    float p = plate_opacity * g;
    vec4 c = COLOR;
    c.rgb = mix(c.rgb, plate_color.rgb, p);
    COLOR = c;
}
";

        private static Shader _rowArtShader;
        private static ShaderMaterial _rowArtMaterial;
        private static string _rowArtMaterialKey;

        // 모든 행이 공유하는 머티리얼. 설정이 바뀔 때만 다시 만든다. (알파는 행의 Modulate로 전달된다.)
        private static ShaderMaterial GetRowArtMaterial(ModSettings settings)
        {
            var color = settings.RowBackgroundColor;
            float opacity = Mathf.Clamp(settings.RowBackgroundOpacity, 0f, 1f);
            float solid = Mathf.Clamp(settings.RowBackgroundSolidPercent / 100f, 0f, 0.999f);
            float fade = Mathf.Clamp(settings.RowBackgroundFadePercent / 100f, 0f, 1f);
            int width = settings.CardImageWidth;

            string key = $"{color.ToHtml(false)}|{opacity:F3}|{solid:F3}|{fade:F3}|{width}";
            if (_rowArtMaterial != null && GodotObject.IsInstanceValid(_rowArtMaterial) && key == _rowArtMaterialKey)
                return _rowArtMaterial;

            if (_rowArtShader == null || !GodotObject.IsInstanceValid(_rowArtShader))
                _rowArtShader = new Shader { Code = RowArtShaderCode };

            var material = new ShaderMaterial { Shader = _rowArtShader };
            material.SetShaderParameter("plate_color", color);
            material.SetShaderParameter("plate_opacity", opacity);
            material.SetShaderParameter("solid", solid);
            material.SetShaderParameter("fade", fade);
            material.SetShaderParameter("row_width", (float)width);
            _rowArtMaterial = material;
            _rowArtMaterialKey = key;
            return material;
        }

        // 배경이 켜져 있으면 아트에 배경 합성 셰이더를 붙인다.
        public static void ApplyRowBackground(TextureRect art, ModSettings settings)
        {
            if (art == null || settings == null || !settings.RowBackgroundEnabled) return;
            art.Material = GetRowArtMaterial(settings);
        }

        // 행은 [아트(+배경 합성)] < [텍스트 레이어] 순으로 쌓인다. 알파는 레이어마다 직접 건다 (ApplyRowAlpha).
        internal sealed class CardRowParts
        {
            public HBoxContainer Root;
            public Control Clip;
            public Label CountLabel;
            public Control Art;
            public Control Text;
        }

        // 아트 위에 텍스트/배지/효과가 들어갈 레이어를 만들어 반환한다.
        public static Control AddTextLayer(Control clip)
        {
            var text = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            text.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            clip.AddChild(text);
            return text;
        }

        // alpha는 OpacityFader의 현재 값. 아트의 Modulate 알파는 셰이더가 읽어 배경 합성 결과 전체에 적용한다.
        public static void ApplyRowAlpha(Control art, Control text, float alpha)
        {
            SetAlpha(art, alpha);
            SetAlpha(text, alpha);
        }

        public static void ApplyRowAlpha(CardRowParts parts, float alpha)
            => ApplyRowAlpha(parts.Art, parts.Text, alpha);

        // 코스트 아이콘 컨테이너(에너지/별)는 행의 아트/텍스트와 달리 컨테이너 자체의 Modulate로 알파를 건다.
        public static void ApplyCostAlpha(Control energy, Control star, float alpha)
        {
            SetAlpha(energy, alpha);
            SetAlpha(star, alpha);
        }

        // null이거나 이미 해제된 노드는 건너뛰고 흰색 + alpha로 Modulate를 설정한다.
        public static void SetAlpha(Control control, float alpha)
        {
            if (control == null || !GodotObject.IsInstanceValid(control)) return;
            control.Modulate = new Color(1, 1, 1, alpha);
        }

        // 카드 아트 + 배경 + 카운트/이름 + 배지가 들어간 행. 코스트 아이콘은 호출 측이 Root에 붙인다.
        // 포트레이트가 없으면 null. showCount가 false면 장수 텍스트만 비우고 자리(폭)는 유지한다.
        public static CardRowParts BuildRowCore(CardModel card, int count, ModSettings settings, string logTag, bool showCount = true)
        {
            var portrait = card.Portrait;
            if (portrait == null) return null;

            int cardHeight = settings?.CardHeight ?? 36;
            int cardWidth = settings?.CardWidth ?? 280;
            int cardImageWidth = settings?.CardImageWidth ?? 202;

            var root = new HBoxContainer { CustomMinimumSize = new Vector2(cardWidth, cardHeight) };
            root.AddThemeConstantOverride("separation", 2);

            var clip = new Control
            {
                CustomMinimumSize = new Vector2(cardImageWidth, cardHeight),
                Size = new Vector2(cardImageWidth, cardHeight),
                ClipContents = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };

            var textureRect = new TextureRect
            {
                Texture = portrait,
                ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            textureRect.SetAnchorsPreset(Control.LayoutPreset.FullRect, true);

            // 음수면 반대로 사각형을 위로 늘려 아트의 더 아래쪽이 보이게 한다.
            float artShift = portrait.GetHeight() * Math.Clamp(settings?.ArtOffsetPercent ?? 40, -100, 100) / 100f;
            if (artShift >= 0) textureRect.OffsetBottom = artShift;
            else textureRect.OffsetTop = artShift;
            ApplyRowBackground(textureRect, settings);
            clip.AddChild(textureRect);

            var textLayer = AddTextLayer(clip);

            var labelRow = new HBoxContainer();
            labelRow.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            labelRow.MouseFilter = Control.MouseFilterEnum.Ignore;
            labelRow.AddThemeConstantOverride("separation", 0);
            textLayer.AddChild(labelRow);

            var countLabel = new Label
            {
                Text = showCount ? count.ToString() : "",
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                CustomMinimumSize = new Vector2(cardHeight, 0),
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            };
            StyleCountLabel(countLabel, settings?.CardCountFontSize ?? 28);
            labelRow.AddChild(countLabel);

            var nameLabel = new Label
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
            };
            StyleNameLabel(nameLabel, card, settings);
            labelRow.AddChild(nameLabel);

            float badgeCursorRight = AddBadges(textLayer, card, cardImageWidth, cardHeight, logTag);
            float reservedForBadges = (cardImageWidth - 4) - badgeCursorRight;
            if (reservedForBadges > 0)
            {
                nameLabel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
                nameLabel.CustomMinimumSize = new Vector2(cardImageWidth - reservedForBadges - cardHeight, 0);
                nameLabel.ClipText = true;
            }

            float nameAvailable = reservedForBadges > 0
                ? cardImageWidth - reservedForBadges - cardHeight
                : cardImageWidth - cardHeight;
            FitNameLabel(nameLabel, nameAvailable, settings);

            // 효과 씬이 위에 그려지지 않도록 텍스트를 맨 위로 올린다.
            if (AddAfflictionEffect(textLayer, card, logTag))
                textLayer.MoveChild(labelRow, textLayer.GetChildCount() - 1);

            root.AddChild(clip);
            return new CardRowParts { Root = root, Clip = clip, CountLabel = countLabel, Art = textureRect, Text = textLayer };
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

        // 이름이 가용 폭을 넘으면 글자 크기를 줄여 맞춘다 (하한: NameMinPercent). 외곽선도 같은 비율로 줄인다.
        // 폭 측정은 행을 만들 때 한 번만 하므로 페이드/카운트 갱신에는 비용이 없다.
        public static void FitNameLabel(Label label, float availableWidth, ModSettings settings)
        {
            if (settings == null || !settings.AutoShrinkName || availableWidth <= 0) return;

            int baseSize = settings.CardNameFontSize;
            int minSize = Math.Max(6, (int)Math.Round(baseSize * Math.Clamp(settings.NameMinPercent, 25, 100) / 100.0));
            var font = label.GetThemeFont("font");
            string text = label.Text;
            if (font == null || string.IsNullOrEmpty(text)) return;

            // 외곽선이 글자 바깥으로 번지는 만큼 여유를 둔다.
            float limit = availableWidth - 4;
            float WidthAt(int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

            float width = WidthAt(baseSize);
            if (width <= limit) return;

            int size = Math.Max(minSize, (int)Math.Floor(baseSize * limit / width));
            while (size > minSize && WidthAt(size) > limit)
                size--;
            if (size >= baseSize) return;

            int outline = Math.Max(1, (int)Math.Round(OutlineSize * size / (float)baseSize));
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeConstantOverride("outline_size", outline);
            label.AddThemeConstantOverride("shadow_outline_size", outline);
        }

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

            // 영구 뱃지(인챈트)와 일회성 뱃지(전투 중 임시 키워드)는 아이콘 경로와 틴트만 다르고 나머지는 같은 경로로 처리한다.
            if (card.Enchantment != null)
                cursor = TryAddBadge(clip, card.Enchantment.IntendedIconPath, cursor, size, EnchantmentTint, logTag, "enchantment");

            string tempPath = null;
            try
            {
                tempPath = TemporaryKeywordInfo.GetIconPath(card);
            }
            catch (Exception ex)
            {
                // 전투 밖(설정 미리보기의 원본 카드 등)에서는 키워드 훅 조회가 실패할 수 있다.
                GD.PrintErr($"[{logTag}] Error reading temporary keyword: {ex.Message}");
            }
            cursor = TryAddBadge(clip, tempPath, cursor, size, null, logTag, "temporary keyword");

            return cursor;
        }

        private static readonly Color EnchantmentTint = new(1.5f, 1.3f, 1.8f, 1.0f);

        // 경로가 비었거나 리소스가 없으면 아무것도 추가하지 않고 cursor를 그대로 반환한다.
        private static float TryAddBadge(Control clip, string path, float cursor, int size, Color? tint, string logTag, string kind)
        {
            if (string.IsNullOrEmpty(path)) return cursor;
            try
            {
                var icon = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
                return icon != null ? AddBadge(clip, icon, cursor, size, tint) : cursor;
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[{logTag}] Error adding {kind} icon: {ex.Message}");
                return cursor;
            }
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

        // res://sts2decktracker/effects/<affliction id>.tscn (예: Hexed -> hexed.tscn)
        // 효과 씬이 없는 affliction도 있으므로 캐시된 null은 정상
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
