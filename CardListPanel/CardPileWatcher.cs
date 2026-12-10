using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace sts2decktracker
{
    // Draw/Discard 파일을 지켜보는 감지 클래스
    public sealed class CardPileWatcher
    {
        public PileType PileType { get; set; } = PileType.Draw;

        public List<(CardModel card, int count)> ShuffledOrder { get; set; }
        public CardPile CurrentPile { get; private set; }

        // 파일 전체를 다시 그려야 할 때 호출
        public Action PileNeedsFullRebuild;
        // 기존 그룹의 카운트가 바뀌었을 때 (key, card, newCount) 호출, card는 그룹 대표 카드 인스턴스
        public Action<string, CardModel, int> GroupCountChanged;
        // 새 그룹이 카운트 1로 생겼을 때 (key, card)
        public Action<string, CardModel> GroupCreated;
        // 기존 그룹의 카운트가 감소했을 때 (key, newCount)
        public Action<string, int> GroupCountDecreased;
        // 그룹이 완전히 사라졌을 때 (key)
        public Action<string> GroupRemoved;

        private readonly HashSet<CardModel> _pileCardSet = new();
        // GroupKey(card) 결과를 카드별로 캐싱
        private readonly Dictionary<CardModel, string> _groupKeyCache = new();
        private bool _pileDirty = false;

        // [PERF] 계측: 전체 재구성이 왜 일어났는지 이유별로 센다. 진단이 끝나면 지울 것.
        private readonly Dictionary<string, int> _dirtyReasons = new();
        private readonly Dictionary<string, int> _dirtyReasonsTotal = new();
        public string LastRebuildReasons { get; private set; } = "";
        public string TotalRebuildReasons => string.Join(", ", _dirtyReasonsTotal.Select(kv => $"{kv.Key}={kv.Value}"));

        private void MarkDirty(string reason)
        {
            _pileDirty = true;
            _dirtyReasons[reason] = _dirtyReasons.GetValueOrDefault(reason) + 1;
            _dirtyReasonsTotal[reason] = _dirtyReasonsTotal.GetValueOrDefault(reason) + 1;
        }
        private bool _combatStartLogged = false;
        private MegaCrit.Sts2.Core.Entities.Players.Player _currentPlayer = null;
        private MegaCrit.Sts2.Core.Entities.Creatures.Creature _subscribedCreature = null;
        private MegaCrit.Sts2.Core.Entities.Players.PlayerCombatState _subscribedCombatState = null;

        private static readonly Dictionary<Type, bool> _powerAffectsGroupKeyCache = new();

        public void Start()
        {
            CardStateBridge.CardStateChanged += OnCardStateChanged;
        }

        public void Dispose()
        {
            CardStateBridge.CardStateChanged -= OnCardStateChanged;
            if (CurrentPile != null)
            {
                CurrentPile.CardAdded -= OnCardAdded;
                CurrentPile.CardRemoved -= OnCardRemoved;
                CurrentPile.ContentsChanged -= OnPileContentsChanged;
            }
            UnsubscribeCreaturePowerEvents();
            UnsubscribeEnergyEvents();
        }

        // OnCardAdded/OnCardRemoved가 놓친 게 있어도 여기서 파일 실제 내용과 맞춤(ContentsChanged 발생 시)
        public void ResyncTrackedCards(CardPile pile)
        {
            _pileCardSet.Clear();
            if (pile == null) return;
            foreach (var c in pile.Cards)
                _pileCardSet.Add(c);
        }

        public string CachedGroupKey(CardModel card)
        {
            if (_groupKeyCache.TryGetValue(card, out var cached))
                return cached;
            string key = GroupKey(card);
            _groupKeyCache[card] = key;
            return key;
        }

        // CardListPanel._Process에서 매 프레임 호출
        // 파일 전환이나 갱신 누락(dirty)이 있으면 PileNeedsFullRebuild를 호출해 CardListPanel이 전체 재구성
        // 반환값이 false면 이번 프레임에는 파일을 확정하지 못한 것이므로 그 이후의 파일 관련 로직을 건너뜀
        public bool Tick()
        {
            if (CombatManager.Instance == null || !CombatManager.Instance.IsInProgress)
            {
                if (CurrentPile != null)
                {
                    CurrentPile.CardAdded -= OnCardAdded;
                    CurrentPile.CardRemoved -= OnCardRemoved;
                    CurrentPile.ContentsChanged -= OnPileContentsChanged;
                }
                UnsubscribeCreaturePowerEvents();
                UnsubscribeEnergyEvents();
                _pileCardSet.Clear();
                _groupKeyCache.Clear();
                CurrentPile = null;
                _currentPlayer = null;
                _combatStartLogged = false;
                return false;
            }

            if (_currentPlayer == null)
            {
                var combatState = CombatManager.Instance.DebugOnlyGetState();
                if (combatState == null)
                    return false;

                _currentPlayer = LocalContext.GetMe(combatState);
                if (_currentPlayer?.PlayerCombatState == null)
                    return false;

                SubscribeCreaturePowerEvents(_currentPlayer.Creature);
                SubscribeEnergyEvents(_currentPlayer.PlayerCombatState);
            }

            var drawPile = _currentPlayer.PlayerCombatState.DrawPile;
            if (drawPile == null)
            {
                if (!_combatStartLogged)
                {
                    GD.PrintErr("[CardPileWatcher] DrawPile is null!");
                    _combatStartLogged = true;
                }
                return false;
            }

            var pile = PileType == PileType.Draw ? drawPile : _currentPlayer.PlayerCombatState.DiscardPile;
            if (pile == null)
                return false;

            if (!_combatStartLogged)
                _combatStartLogged = true;

            if (CurrentPile != pile)
            {
                if (CurrentPile != null)
                {
                    CurrentPile.CardAdded -= OnCardAdded;
                    CurrentPile.CardRemoved -= OnCardRemoved;
                    CurrentPile.ContentsChanged -= OnPileContentsChanged;
                }

                CurrentPile = pile;
                CurrentPile.CardAdded += OnCardAdded;
                CurrentPile.CardRemoved += OnCardRemoved;
                CurrentPile.ContentsChanged += OnPileContentsChanged;

                PileNeedsFullRebuild?.Invoke();
            }
            else if (CurrentPile != null && _pileDirty)
            {
                _pileDirty = false;
                LastRebuildReasons = string.Join(", ", _dirtyReasons.Select(kv => $"{kv.Key}={kv.Value}"));
                _dirtyReasons.Clear();
                if (PileType == PileType.Draw)
                    TopCardTracker.PruneCards(CurrentPile);
                PileNeedsFullRebuild?.Invoke();
            }

            return true;
        }

        private void OnCardStateChanged(CardModel card)
        {
            _groupKeyCache.Remove(card);

            if (_pileCardSet.Contains(card) || (CurrentPile != null && card.Pile == CurrentPile))
                MarkDirty("CardStateChanged");
        }

        // 파일 전체를 다시 그려야 할 때 호출
        private void OnPileContentsChanged()
        {
            if (CurrentPile != null && CurrentPile.Cards.Count != _pileCardSet.Count)
                MarkDirty("ContentsChanged");
        }

        // 카드 한 장의 추가/제거를 그 카드가 속한 그룹의 카운트만 증감시키는 방식으로 처리
        private void OnCardAdded(CardModel card)
        {
            _pileCardSet.Add(card);

            if (CurrentPile == null || ShuffledOrder == null || ShuffledOrder.Count == 0)
            {
                MarkDirty("AddNoOrder");
                return;
            }

            string key = CachedGroupKey(card);
            int idx = FindShuffledOrderIndex(key);
            if (idx >= 0)
            {
                var (existingCard, count) = ShuffledOrder[idx];
                int newCount = count + 1;
                ShuffledOrder[idx] = (existingCard, newCount);
                GroupCountChanged?.Invoke(key, existingCard, newCount);
            }
            else
            {
                ShuffledOrder.Add((card, 1));
                GroupCreated?.Invoke(key, card);
            }
        }

        private void OnCardRemoved(CardModel card)
        {
            _pileCardSet.Remove(card);

            if (PileType == PileType.Draw)
                TopCardTracker.Untrack(card);

            if (CurrentPile == null || ShuffledOrder == null || ShuffledOrder.Count == 0)
            {
                MarkDirty("RemoveNoOrder");
                return;
            }

            string key = CachedGroupKey(card);
            int idx = FindShuffledOrderIndex(key);
            if (idx < 0)
            {
                MarkDirty("RemoveKeyMissing");
                return;
            }

            var (existingCard, count) = ShuffledOrder[idx];
            if (count <= 1)
            {
                // 원래 위치를 유지하기 위해 자리를 완전히 지우지 않고 카운트 0으로 남김
                ShuffledOrder[idx] = (existingCard, 0);
                GroupRemoved?.Invoke(key);
            }
            else
            {
                int newCount = count - 1;
                ShuffledOrder[idx] = (existingCard, newCount);
                GroupCountDecreased?.Invoke(key, newCount);
            }
        }

        private int FindShuffledOrderIndex(string key)
        {
            for (int i = 0; i < ShuffledOrder.Count; i++)
                if (CachedGroupKey(ShuffledOrder[i].card) == key)
                    return i;
            return -1;
        }

        // key를 가진 그룹이 화면에 보이는 행들 중 몇 번째 위치에 있어야 하는지 계산
        public int VisibleIndexOf(string key)
        {
            int index = 0;
            foreach (var group in ShuffledOrder)
            {
                if (CachedGroupKey(group.card) == key)
                    return index;
                if (group.count > 0)
                    index++;
            }
            return -1;
        }

        // 파워 감지
        private void SubscribeCreaturePowerEvents(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
        {
            if (creature == null || _subscribedCreature == creature) return;
            UnsubscribeCreaturePowerEvents();
            _subscribedCreature = creature;
            _subscribedCreature.PowerApplied += OnCreaturePowerApplied;
            _subscribedCreature.PowerIncreased += OnCreaturePowerIncreased;
            _subscribedCreature.PowerDecreased += OnCreaturePowerDecreased;
            _subscribedCreature.PowerRemoved += OnCreaturePowerRemoved;
        }

        private void UnsubscribeCreaturePowerEvents()
        {
            if (_subscribedCreature == null) return;
            _subscribedCreature.PowerApplied -= OnCreaturePowerApplied;
            _subscribedCreature.PowerIncreased -= OnCreaturePowerIncreased;
            _subscribedCreature.PowerDecreased -= OnCreaturePowerDecreased;
            _subscribedCreature.PowerRemoved -= OnCreaturePowerRemoved;
            _subscribedCreature = null;
        }

        // 코스트/키워드 계산 훅을 오버라이드하는 파워일 때만 캐시 전체를 삭제
        private void OnCreaturePowerApplied(PowerModel power) => MaybeInvalidateGroupKeyCache(power);
        private void OnCreaturePowerIncreased(PowerModel power, int change, bool silent) => MaybeInvalidateGroupKeyCache(power);
        private void OnCreaturePowerDecreased(PowerModel power, bool silent) => MaybeInvalidateGroupKeyCache(power);
        private void OnCreaturePowerRemoved(PowerModel power) => MaybeInvalidateGroupKeyCache(power);

        private static bool PowerAffectsGroupKey(PowerModel power)
        {
            var type = power.GetType();
            if (_powerAffectsGroupKeyCache.TryGetValue(type, out var cached))
                return cached;

            bool affects = OverridesAbstractModelMethod(type, nameof(AbstractModel.TryModifyEnergyCostInCombat))
                || OverridesAbstractModelMethod(type, nameof(AbstractModel.TryModifyEnergyCostInCombatLate))
                || OverridesAbstractModelMethod(type, nameof(AbstractModel.TryModifyStarCost))
                || OverridesAbstractModelMethod(type, nameof(AbstractModel.TryModifyKeywordsInCombat));

            _powerAffectsGroupKeyCache[type] = affects;
            return affects;
        }

        private static bool OverridesAbstractModelMethod(Type type, string methodName)
        {
            var method = type.GetMethod(methodName);
            return method != null && method.DeclaringType != typeof(AbstractModel);
        }

        private void MaybeInvalidateGroupKeyCache(PowerModel power)
        {
            bool affects = PowerAffectsGroupKey(power);
            if (!affects)
                return; // 이 파워는 카드 코스트/키워드 계산에 영향을 주지 않으므로 캐시를 지울 필요 없음
            _groupKeyCache.Clear();
            MarkDirty("PowerInvalidate");
        }

        // 카드의 원래 상태(코스트, 키워드)와 현재 상태 비교
        private void SubscribeEnergyEvents(MegaCrit.Sts2.Core.Entities.Players.PlayerCombatState combatState)
        {
            if (combatState == null || _subscribedCombatState == combatState) return;
            UnsubscribeEnergyEvents();
            _subscribedCombatState = combatState;
            _subscribedCombatState.EnergyChanged += OnResourceChanged;
            _subscribedCombatState.StarsChanged += OnResourceChanged;
        }

        private void UnsubscribeEnergyEvents()
        {
            if (_subscribedCombatState == null) return;
            _subscribedCombatState.EnergyChanged -= OnResourceChanged;
            _subscribedCombatState.StarsChanged -= OnResourceChanged;
            _subscribedCombatState = null;
        }

        private void OnResourceChanged(int newValue, int oldValue) => MarkDirty("Resource");

        private const string RetainIconPath = "res://images/powers/retain_hand_power.png";
        private const string SlyIconPath = "res://images/packed/combat_ui/discard_pile.png";
        private const string EtherealIconPath = "res://images/powers/slippery_power.png";
        private const string ReplayIconPath = "res://images/packed/modifiers/binary.png";

        // 전투 중 후천적으로 얻은 키워드가 있는지 확인, 인챈트/카드 자체 효과로 붙은 키워드는 여기 포함 안 됨
        internal static bool HasTemporaryKeyword(CardModel card) => GetTemporaryKeywordIconPath(card) != null;

        // 어떤 키워드가 원인인지에 따라 다른 아이콘 경로를 반환. 여러 개가 겹치면 보존 > 교활 > 휘발성 > 재사용 순.
        internal static string GetTemporaryKeywordIconPath(CardModel card)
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

        private static string GroupKey(CardModel card)
        {
            // 이 함수가 예외를 던지면 OnCardAdded/OnCardRemoved가 행 정리 로직에 도달하기 전에 중단되고
            // _pileDirty도 세팅되지 않아, 파일에서 이미 빠진 카드의 행이 패널에 영구히 남는다 (예: 방금
            // 생성된 토큰 카드가 아직 일부 필드가 완전히 준비되지 않은 짧은 순간에 호출되는 경우).
            // 다른 모든 렌더링 헬퍼처럼 여기도 방어적으로 감싸고, 실패 시에도 최소한 카드별로 구분되는
            // 키를 반환해 행이 유령처럼 남지 않게 한다.
            try
            {
                string enchantmentKey = card.Enchantment != null ? card.Enchantment.GetType().Name : "none";
                string afflictionKey = card.Affliction != null ? card.Affliction.Id.Entry : "none";
                bool hasTemporaryKeyword = HasTemporaryKeyword(card);
                int energy = card.EnergyCost.CostsX ? int.MinValue : card.EnergyCost.GetWithModifiers(CostModifiers.All);
                int star = card.HasStarCostX ? int.MinValue : card.GetStarCostWithModifiers();
                return $"{card.Title}|{card.IsUpgraded}|{enchantmentKey}|{afflictionKey}|{hasTemporaryKeyword}|{energy}|{star}";
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[CardPileWatcher] GroupKey failed for '{card.Title}': {ex}");
                return $"{card.Title}|error|{card.GetHashCode()}";
            }
        }
    }
}
