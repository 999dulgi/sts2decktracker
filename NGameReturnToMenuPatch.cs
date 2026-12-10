using HarmonyLib;

namespace sts2decktracker
{
    [HarmonyPatch]
    public static class NGameReturnToMenuPatch
    {
        static System.Reflection.MethodInfo TargetMethod()
        {
            var type = AccessTools.TypeByName("MegaCrit.Sts2.Core.Nodes.NGame");
            return AccessTools.Method(type, "ReturnToMainMenu");
        }

        static void Prefix()
        {
            DeckTrackerInjectionPatch.OnReturnToMainMenu();
        }
    }
}
