using LocalContext = MegaCrit.Sts2.Core.Context.LocalContext;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;

namespace sts2decktracker
{
    // CardPileWatcher와 TopCardPanel이 공유하는 "지금 전투 중인 로컬 플레이어" 조회
    internal static class LocalCombat
    {
        public static bool InProgress
            => CombatManager.Instance != null && CombatManager.Instance.IsInProgress;

        // 전투 상태나 PlayerCombatState가 아직 준비되지 않았으면 null
        public static Player TryGetPlayer()
        {
            var combatState = CombatManager.Instance?.DebugOnlyGetState();
            if (combatState == null) return null;

            var player = LocalContext.GetMe(combatState);
            return player?.PlayerCombatState == null ? null : player;
        }
    }
}
