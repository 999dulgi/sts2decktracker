using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace sts2decktracker
{
    // 전투 중 후천적으로 얻은 키워드(보존/교활/휘발성/재사용) 판정과 대응 아이콘 경로
    internal static class TemporaryKeywordInfo
    {
        private const string RetainIconPath = "res://images/powers/retain_hand_power.png";
        private const string SlyIconPath = "res://images/packed/combat_ui/discard_pile.png";
        private const string EtherealIconPath = "res://images/powers/slippery_power.png";
        private const string ReplayIconPath = "res://images/packed/modifiers/binary.png";

        // 전투 중 후천적으로 얻은 키워드가 있는지 확인, 인챈트/카드 자체 효과로 붙은 키워드는 여기 포함 안 됨
        internal static bool HasTemporaryKeyword(CardModel card) => GetIconPath(card) != null;

        // 어떤 키워드가 원인인지에 따라 다른 아이콘 경로를 반환. 여러 개가 겹치면 보존 > 교활 > 휘발성 > 재사용 순.
        internal static string GetIconPath(CardModel card)
        {
            // card.Keywords는 호출마다 파워/유물 훅을 전부 순회하는 무거운 연산이라 한 번만 계산해서 재사용한다.
            var local = card.GetKeywordsWithSources(KeywordSources.Local);
            var all = card.Keywords;

            if (card.BaseReplayCount > 0)
                return ReplayIconPath;

            bool grantedByEffect(CardKeyword kw) =>
                (all.Contains(kw) && !local.Contains(kw))                       // Global (파워 등이 전투 중 임시 부여)
                || (local.Contains(kw) && AppliedKeywordTrackerPatch.WasAppliedByEffect(card, kw)); // CardCmd.ApplyKeyword로 부여

            if (card.ShouldRetainThisTurn && !all.Contains(CardKeyword.Retain))
                return RetainIconPath;
            if (grantedByEffect(CardKeyword.Retain))
                return RetainIconPath;

            if (card.IsSlyThisTurn && !all.Contains(CardKeyword.Sly))
                return SlyIconPath;
            if (grantedByEffect(CardKeyword.Sly))
                return SlyIconPath;

            if (grantedByEffect(CardKeyword.Ethereal))
                return EtherealIconPath;

            return null;
        }
    }
}
