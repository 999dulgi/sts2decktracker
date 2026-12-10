using HarmonyLib;
using Godot;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace sts2decktracker
{
    [HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi._Ready))]
    public static class DeckTrackerInjectionPatch
    {
        private static readonly Dictionary<PileType, CardListPanel> _pilePanels = new();
        private static TopCardPanel _topCardPanel;
        // 전투 간(같은 런 안)에 유지되는 임시 드래그 위치. 메인 메뉴 복귀 시 초기화된다.
        private static readonly Dictionary<PileType, Vector2> _savedCustomPos = new();
        internal static bool _isReturningToMainMenu = false;

        public static void Postfix(NCombatUi __instance)
        {
            try
            {
                _isReturningToMainMenu = false;
                var settings = ModSettings.Load();

                var drawPanel = CreatePilePanel(__instance, PileType.Draw, settings);

                _topCardPanel = new TopCardPanel();
                _topCardPanel.SetSettings(settings);
                _topCardPanel.SetDrawPilePanel(drawPanel);
                ApplyPanelSize(_topCardPanel, settings);
                __instance.AddChild(_topCardPanel);

                CreatePilePanel(__instance, PileType.Discard, settings);
            }
            catch (System.Exception ex)
            {
                GD.PrintErr($"[DeckTrackerInjectionPatch] Failed to inject deck tracker: {ex.Message}");
                GD.PrintErr($"[DeckTrackerInjectionPatch] Stack trace: {ex.StackTrace}");
            }
        }

        private static CardListPanel CreatePilePanel(NCombatUi parent, PileType pileType, ModSettings settings)
        {
            var defaultPos = GetDefaultPosition(pileType, settings);
            var panel = new CardListPanel();
            panel.SetPileType(pileType);
            panel.SetSettings(settings);
            panel.SetDefaultPosition(defaultPos);
            ApplyPanelSize(panel, settings);
            panel.Position = defaultPos;
            parent.AddChild(panel);

            if (_savedCustomPos.TryGetValue(pileType, out var saved))
                panel.SetCustomPosition(saved);

            _pilePanels[pileType] = panel;
            return panel;
        }

        private static Vector2 GetDefaultPosition(PileType pileType, ModSettings settings)
            => pileType == PileType.Draw
                ? new Vector2(settings.DrawPileX, settings.DrawPileY)
                : new Vector2(settings.DiscardPileX, settings.DiscardPileY);

        private static void ApplyPanelSize(Control panel, ModSettings settings)
        {
            var size = new Vector2(settings.PanelWidth, settings.PanelHeight);
            panel.CustomMinimumSize = size;
            panel.Size = size;
        }

        public static void ApplySettings(ModSettings settings)
        {
            try
            {
                foreach (var (pileType, panel) in _pilePanels)
                {
                    if (!IsNodeValid(panel)) continue;
                    ApplyPanelSize(panel, settings);
                    panel.SetSettings(settings);
                    panel.SetDefaultPosition(GetDefaultPosition(pileType, settings));
                    Callable.From(panel.UpdatePositionPublic).CallDeferred();
                }

                if (_topCardPanel != null && GodotObject.IsInstanceValid(_topCardPanel))
                {
                    _topCardPanel.SetSettings(settings);
                    ApplyPanelSize(_topCardPanel, settings);
                }
            }
            catch (System.Exception ex)
            {
                GD.PrintErr($"[DeckTrackerInjectionPatch] Failed to apply settings: {ex.Message}");
            }
        }

        internal static void SaveCustomPosition(PileType pileType, Vector2 pos)
            => _savedCustomPos[pileType == PileType.Draw ? PileType.Draw : PileType.Discard] = pos;

        internal static void ClearCustomPosition(PileType pileType)
            => _savedCustomPos.Remove(pileType == PileType.Draw ? PileType.Draw : PileType.Discard);

        internal static void OnReturnToMainMenu()
        {
            try
            {
                _isReturningToMainMenu = true;
                foreach (var panel in _pilePanels.Values)
                    panel?.ResetTemporaryState();

                var settings = ModSettings.Load();
                if (settings.RememberCustomPosition)
                {
                    // Prefix(노드 해제 전)이므로 static 임시 필드가 아니라 패널에서 직접 읽는다.
                    var drawPos = GetPanelCustomPosition(PileType.Draw);
                    var discardPos = GetPanelCustomPosition(PileType.Discard);
                    if (drawPos.HasValue)
                    {
                        settings.DrawPileX = (int)drawPos.Value.X;
                        settings.DrawPileY = (int)drawPos.Value.Y;
                    }
                    if (discardPos.HasValue)
                    {
                        settings.DiscardPileX = (int)discardPos.Value.X;
                        settings.DiscardPileY = (int)discardPos.Value.Y;
                    }
                    settings.Save();
                }
                // 메인 메뉴 복귀 시 임시 위치 초기화 (런 종료)
                _savedCustomPos.Clear();
            }
            catch (System.Exception ex)
            {
                GD.PrintErr($"[DeckTrackerInjectionPatch] OnReturnToMainMenu failed: {ex.Message}");
            }
        }

        private static Vector2? GetPanelCustomPosition(PileType pileType)
            => _pilePanels.TryGetValue(pileType, out var panel) ? panel?.GetCustomPosition() : null;

        private static bool IsNodeValid(CardListPanel panel)
        {
            if (panel == null || !GodotObject.IsInstanceValid(panel))
                return false;
            return panel.IsInsideTree();
        }
    }
}
