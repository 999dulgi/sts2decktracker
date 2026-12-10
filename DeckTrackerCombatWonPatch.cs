using HarmonyLib;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace sts2decktracker
{
    [HarmonyPatch(typeof(NCombatUi), "OnCombatWon")]
    public static class DeckTrackerCombatWonPatch
    {
        public static void Postfix(NCombatUi __instance)
        {
            try
            {
                foreach (Node child in __instance.GetChildren())
                {
                    if (child is CardListPanel || child is TopCardPanel)
                    {
                        ((Control)child).Visible = false;
                        child.QueueFree();
                    }
                }
            }
            catch (System.Exception ex)
            {
                GD.PrintErr($"[DeckTrackerCombatWonPatch] Failed to remove panels: {ex.Message}");
            }
        }
    }
}
