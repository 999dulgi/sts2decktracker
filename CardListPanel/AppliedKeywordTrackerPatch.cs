using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace sts2decktracker
{
    // CardCmd.ApplyKeyword로 적용한 키워드는 선천적으로 있던 키워드와 구분할 수 없어 키워드가 추가될 때 추적함
    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.ApplyKeyword))]
    public static class AppliedKeywordTrackerPatch
    {
        private static readonly ConditionalWeakTable<CardModel, HashSet<CardKeyword>> _appliedKeywords = new();

        public static void Postfix(CardModel card, CardKeyword[] keywords)
        {
            var set = _appliedKeywords.GetOrCreateValue(card);
            foreach (var keyword in keywords)
                set.Add(keyword);
        }

        public static bool WasAppliedByEffect(CardModel card, CardKeyword keyword)
        {
            return _appliedKeywords.TryGetValue(card, out var set) && set.Contains(keyword);
        }

        // 서명 계산용: 효과로 부여된 키워드 집합을 비트마스크로 (없으면 0)
        internal static int AppliedMask(CardModel card)
        {
            if (!_appliedKeywords.TryGetValue(card, out var set)) return 0;
            int mask = 0;
            foreach (var kw in set)
                mask |= 1 << (int)kw;
            return mask;
        }

        internal static void CarryForward(CardModel oldCard, CardModel newCard)
        {
            if (_appliedKeywords.TryGetValue(oldCard, out var set) && set.Count > 0)
            {
                _appliedKeywords.Remove(newCard);
                _appliedKeywords.Add(newCard, new HashSet<CardKeyword>(set));
            }
        }
    }

    // CardModel은 상태가 바뀔 때마다 MemberwiseClone으로 통째로 새 인스턴스가 되는데
    // ConditionalWeakTable은 참조 기준이라 clone된 새 인스턴스는 추적 정보가 비어있는 채로 시작함
    // MutableClone은 원본과 클론 둘다 확인가능한 유일한 지점이라 여기서 이어붙임
    [HarmonyPatch(typeof(AbstractModel), nameof(AbstractModel.MutableClone))]
    public static class AppliedKeywordCloneCarryPatch
    {
        public static void Postfix(AbstractModel __instance, AbstractModel __result)
        {
            if (__instance is CardModel oldCard && __result is CardModel newCard)
                AppliedKeywordTrackerPatch.CarryForward(oldCard, newCard);
        }
    }
}
