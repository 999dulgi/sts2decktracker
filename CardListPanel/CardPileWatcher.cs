using Godot;
using System;
using System.Collections.Generic;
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
        private bool _combatStartLogged = false;
        private MegaCrit.Sts2.Core.Entities.Players.Player _currentPlayer = null;
        private MegaCrit.Sts2.Core.Entities.Creatures.Creature _subscribedCreature = null;
        private MegaCrit.Sts2.Core.Entities.Players.PlayerCombatState _subscribedCombatState = null;

        private static readonly Dictionary<Type, bool> _overridesHookCache = new();

        public void Start()
        {
            CardStateBridge.CardStateChanged += OnCardStateChanged;
        }

        public void Dispose()
        {
            CardStateBridge.CardStateChanged -= OnCardStateChanged;
            UnsubscribePile();
            UnsubscribeCreaturePowerEvents();
            UnsubscribeEnergyEvents();
        }

        private void SubscribePile(CardPile pile)
        {
            CurrentPile = pile;
            pile.CardAdded += OnCardAdded;
            pile.CardRemoved += OnCardRemoved;
            pile.ContentsChanged += OnPileContentsChanged;
        }

        // CurrentPile 이벤트 구독을 해제한다 (CurrentPile 자체는 유지)
        private void UnsubscribePile()
        {
            if (CurrentPile == null) return;
            CurrentPile.CardAdded -= OnCardAdded;
            CurrentPile.CardRemoved -= OnCardRemoved;
            CurrentPile.ContentsChanged -= OnPileContentsChanged;
        }

        // OnCardAdded/OnCardRemoved가 놓친 게 있어도 여기서 파일 실제 내용과 맞춤(ContentsChanged 발생 시)
        public void ResyncTrackedCards(CardPile pile)
        {
            _pileCardSet.Clear();
            if (pile == null) return;
            foreach (var c in pile.Cards)
                _pileCardSet.Add(c);
            PrimeGroupKeys(pile.Cards);
        }

        // 캐시가 비어 있는 카드(전투 첫 빌드, 파워로 인한 전체 무효화 직후)의 GroupKey를 일괄 계산
        private void PrimeGroupKeys(IEnumerable<CardModel> cards)
        {
            Dictionary<string, string> bySignature = null;
            foreach (var card in cards)
            {
                if (_groupKeyCache.ContainsKey(card)) continue;

                string signature = TryBuildSignature(card);
                if (signature == null)
                {
                    _groupKeyCache[card] = GroupKey(card);
                    continue;
                }

                bySignature ??= new Dictionary<string, string>();
                if (!bySignature.TryGetValue(signature, out var key))
                {
                    key = GroupKey(card);
                    // 실패 키는 카드별로 달라야 하므로 공유하지 않는다.
                    if (!key.Contains("|error|"))
                        bySignature[signature] = key;
                }
                _groupKeyCache[card] = key;
            }
        }

        // 카드 자신이 코스트/키워드 훅을 오버라이드하는 경우(코다(선율에 따라 코스트 줄어듬) 등)는 카드 내부 상태에 따라
        // 결과가 달라지는데 그 상태는 서명으로 알 수 없으므로 공유 대상에서 제외
        private static string TryBuildSignature(CardModel card)
        {
            try
            {
                var type = card.GetType();
                if (OverridesCostOrKeywordHooks(type) || !CardStateBridge.SingleTurnFlagsAvailable)
                    return null;

                int localKeywords = 0;
                foreach (var kw in card.GetKeywordsWithSources(KeywordSources.Local))
                    localKeywords |= 1 << (int)kw;

                var enchantment = card.Enchantment;
                var affliction = card.Affliction;
                int localEnergy = card.EnergyCost.CostsX ? int.MinValue : card.EnergyCost.GetWithModifiers(CostModifiers.Local);

                return string.Join("|",
                    type.FullName,
                    card.Title,
                    card.CurrentUpgradeLevel,
                    enchantment != null ? $"{enchantment.GetType().Name}:{enchantment.Amount}" : "-",
                    affliction != null ? $"{affliction.Id.Entry}:{affliction.Amount}" : "-",
                    localEnergy,
                    card.HasStarCostX ? int.MinValue : card.CurrentStarCost,
                    card.BaseReplayCount,
                    localKeywords,
                    AppliedKeywordTrackerPatch.AppliedMask(card),
                    CardStateBridge.HasSingleTurnRetain(card),
                    CardStateBridge.HasSingleTurnSly(card));
            }
            catch (Exception ex)
            {
                // null이면 서명 공유 없이 카드별 GroupKey로 폴백한다.
                GD.PrintErr($"[CardPileWatcher] TryBuildSignature failed for '{card.Title}': {ex.Message}");
                return null;
            }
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
            if (!LocalCombat.InProgress)
            {
                UnsubscribePile();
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
                _currentPlayer = LocalCombat.TryGetPlayer();
                if (_currentPlayer == null)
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
                UnsubscribePile();
                SubscribePile(pile);

                PileNeedsFullRebuild?.Invoke();
            }
            else if (CurrentPile != null && _pileDirty)
            {
                _pileDirty = false;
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
                _pileDirty = true;
        }

        // 파일 전체를 다시 그려야 할 때 호출
        private void OnPileContentsChanged()
        {
            if (CurrentPile != null && CurrentPile.Cards.Count != _pileCardSet.Count)
                _pileDirty = true;
        }

        // 카드 한 장의 추가/제거를 그 카드가 속한 그룹의 카운트만 증감시키는 방식으로 처리
        private void OnCardAdded(CardModel card)
        {
            _pileCardSet.Add(card);

            if (CurrentPile == null || ShuffledOrder == null || ShuffledOrder.Count == 0)
            {
                _pileDirty = true;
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
                _pileDirty = true;
                return;
            }

            string key = CachedGroupKey(card);
            int idx = FindShuffledOrderIndex(key);
            if (idx < 0)
            {
                _pileDirty = true;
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

        // 코스트/키워드 계산 훅을 오버라이드하는 카드·파워 타입인지 (타입별 캐시)
        private static bool OverridesCostOrKeywordHooks(Type type)
        {
            if (_overridesHookCache.TryGetValue(type, out var cached))
                return cached;

            bool overrides = OverridesAbstractModelMethod(type, nameof(AbstractModel.TryModifyEnergyCostInCombat))
                || OverridesAbstractModelMethod(type, nameof(AbstractModel.TryModifyEnergyCostInCombatLate))
                || OverridesAbstractModelMethod(type, nameof(AbstractModel.TryModifyStarCost))
                || OverridesAbstractModelMethod(type, nameof(AbstractModel.TryModifyKeywordsInCombat));

            _overridesHookCache[type] = overrides;
            return overrides;
        }

        private static bool OverridesAbstractModelMethod(Type type, string methodName)
        {
            var method = type.GetMethod(methodName);
            return method != null && method.DeclaringType != typeof(AbstractModel);
        }

        private void MaybeInvalidateGroupKeyCache(PowerModel power)
        {
            if (!OverridesCostOrKeywordHooks(power.GetType()))
                return; // 이 파워는 카드 코스트/키워드 계산에 영향을 주지 않으므로 캐시를 지울 필요 없음
            _groupKeyCache.Clear();
            _pileDirty = true;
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

        private void OnResourceChanged(int newValue, int oldValue) => _pileDirty = true;

        private static string GroupKey(CardModel card)
        {
            // 이 함수가 예외를 던지면 최소한 카드별로 구분되는 키를 반환해 행이 유령처럼 남지 않게 함
            try
            {
                string enchantmentKey = card.Enchantment != null ? card.Enchantment.GetType().Name : "none";
                string afflictionKey = card.Affliction != null ? card.Affliction.Id.Entry : "none";
                bool hasTemporaryKeyword = TemporaryKeywordInfo.HasTemporaryKeyword(card);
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
