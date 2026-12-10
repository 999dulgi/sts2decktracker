using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Commands;
using System.Collections.Generic;
using System.Linq;

namespace sts2decktracker
{
    [HarmonyPatch]
    public static class CardPileTopTrackPatch
    {
        static bool Prepare() => CompatTargets.Require(TargetMethod(), nameof(CardPileTopTrackPatch));

        static System.Reflection.MethodInfo TargetMethod()
        {
            return typeof(CardPileCmd)
                .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .FirstOrDefault(m =>
                {
                    if (m.Name != nameof(CardPileCmd.Add)) return false;
                    var p = m.GetParameters();
                    return p.Length >= 3
                        && p[0].ParameterType == typeof(IEnumerable<CardModel>)
                        && p[1].ParameterType == typeof(CardPile)
                        && p[2].ParameterType == typeof(CardPilePosition);
                });
        }

        public static void Prefix(IEnumerable<CardModel> cards, CardPile newPile, CardPilePosition position)
        {
            if (newPile?.Type != PileType.Draw || position != CardPilePosition.Top)
                return;
            foreach (var card in cards)
                TopCardTracker.MarkAsIntendedTop(card);
        }
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.RemoveFromCurrentPile))]
    public static class CardRemoveFromPileSnapshotPatch
    {
        internal static readonly HashSet<CardModel> _wasIntendedTopAtRemoval = new();

        public static void Prefix(CardModel __instance)
        {
            if (__instance != null && TopCardTracker.IsIntendedTop(__instance))
                _wasIntendedTopAtRemoval.Add(__instance);
        }
    }

    [HarmonyPatch]
    public static class CardTransformFromTrackPatch
    {
        internal static CardModel _pendingTransformSource;

        private static readonly System.Reflection.MethodBase Target = CompatTargets.Find(
            typeof(CardModel), "AfterThisWasTransformedInto", "AfterTransformedFrom");

        static bool Prepare() => CompatTargets.Require(Target, nameof(CardTransformFromTrackPatch));
        static System.Reflection.MethodBase TargetMethod() => Target;

        public static void Prefix(CardModel __instance)
        {
            bool wasTop = __instance != null && CardRemoveFromPileSnapshotPatch._wasIntendedTopAtRemoval.Remove(__instance);
            _pendingTransformSource = wasTop ? __instance : null;
        }
    }

    [HarmonyPatch]
    public static class CardTransformToTrackPatch
    {
        private static readonly System.Reflection.MethodBase Target = CompatTargets.Find(
            typeof(CardModel), "AfterThisWasTransformedFrom", "AfterTransformedTo");

        static bool Prepare() => CompatTargets.Require(Target, nameof(CardTransformToTrackPatch));
        static System.Reflection.MethodBase TargetMethod() => Target;

        public static void Prefix(CardModel __instance)
        {
            if (CardTransformFromTrackPatch._pendingTransformSource == null)
                return;
            TopCardTracker.MarkAsIntendedTop(__instance);
            CardTransformFromTrackPatch._pendingTransformSource = null;
        }
    }
}
