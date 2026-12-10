using Godot;
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Helpers;

namespace sts2decktracker
{
    public partial class CardListPanel : Panel
    {
        private const float ScrollableBottomY = 790f;
        private const float PanelVerticalPadding = 20f;
        private const float ButtonStripWidth = 28f;
        private const float ButtonSize = 24f;

        private VBoxContainer _cardList;
        private PileType _pileType = PileType.Draw;
        private readonly CardPileWatcher _pileWatcher = new();
        private readonly OpacityFader _fader = new();
        private readonly CardHoverTracker _hover = new();
        private ModSettings _settings;
        private Control _contentContainer;
        private Button _resetBtn;
        private bool _isDragging = false;
        private Vector2 _dragOffset;
        private Vector2 _defaultPosition;
        private bool _hasCustomPosition = false;
        private Vector2 _customPosition;
        private readonly Dictionary<string, RowView> _rowsByKey = new();
        private int _perfRebuildCount; // [PERF] 계측용
        private readonly Random _random = new();

        private sealed class RowView
        {
            public HBoxContainer Root;
            public Control ClipContainer;
            public Label CountLabel;
            public CardRowFactory.CardRowParts Parts;
            public Control EnergyCostContainer;
            public Control StarCostContainer;
            public int CostHash;
        }

        private ScrollContainer _scrollContainer;
        private Button _lockBtn;
        private Button _settingsBtn;
        private MiniSettingsPanel _miniSettings;
        private VBoxContainer _buttonStrip;
        private bool _isDraggableLocked = false;

        public CardListPanel()
        {
            _pileWatcher.PileNeedsFullRebuild = OnPileNeedsFullRebuild;
            _pileWatcher.GroupCountChanged = OnGroupCountChanged;
            _pileWatcher.GroupCreated = OnGroupCreated;
            _pileWatcher.GroupCountDecreased = OnGroupCountDecreased;
            _pileWatcher.GroupRemoved = OnGroupRemoved;
        }

        public void SetPileType(PileType pileType)
        {
            _pileType = pileType;
            _pileWatcher.PileType = pileType;
        }

        public void SetSettings(ModSettings settings)
        {
            _settings = settings;
            _fader.Configure(settings);
            ApplyFadeToAllRows();
            ApplyScrollSettings();
            _miniSettings?.Refresh();
            if (_pileWatcher.CurrentPile != null && _cardList != null)
            {
                ClearAllRows();
                UpdateCardList(_pileWatcher.CurrentPile);
                UpdateDynamicHeight();
            }
        }

        public Vector2? GetCustomPosition() => _hasCustomPosition ? _customPosition : null;

        public void SetCustomPosition(Vector2 pos)
        {
            _hasCustomPosition = true;
            _customPosition = pos;
            if (IsInsideTree()) GlobalPosition = pos;
        }

        public void SetDefaultPosition(Vector2 pos)
        {
            _defaultPosition = pos;
            if (IsInsideTree()) UpdatePosition();
        }

        public void UpdatePositionPublic() => UpdatePosition();

        public void ResetTemporaryState()
        {
            _isDraggableLocked = false;
            if (_miniSettings != null) _miniSettings.Visible = false;
        }

        // ───────────── 라이프사이클 ─────────────

        public override void _ExitTree()
        {
            if (_hasCustomPosition && !DeckTrackerInjectionPatch._isReturningToMainMenu)
                DeckTrackerInjectionPatch.SaveCustomPosition(_pileType, _customPosition);

            _pileWatcher.Dispose();
        }

        public override void _Ready()
        {
            _pileWatcher.Start();

            var pw = _settings?.PanelWidth ?? 312;
            CustomMinimumSize = new Vector2(pw, 0);
            Size = new Vector2(pw, 0);
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            SizeFlagsVertical = SizeFlags.ShrinkBegin;
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsPreset(LayoutPreset.TopLeft);
            AddThemeStyleboxOverride("panel", new StyleBoxEmpty());

            var mainContainer = new VBoxContainer();
            mainContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            mainContainer.AddThemeConstantOverride("separation", 5);
            AddChild(mainContainer);

            var marginContainer = new MarginContainer();
            marginContainer.SizeFlagsVertical = SizeFlags.ExpandFill;
            marginContainer.AddThemeConstantOverride("margin_left", 10);
            marginContainer.AddThemeConstantOverride("margin_right", 10);
            marginContainer.AddThemeConstantOverride("margin_top", 10);
            marginContainer.AddThemeConstantOverride("margin_bottom", 10);
            mainContainer.AddChild(marginContainer);

            var innerContainer = new VBoxContainer();
            innerContainer.SizeFlagsVertical = SizeFlags.ExpandFill;
            innerContainer.AddThemeConstantOverride("separation", 8);
            marginContainer.AddChild(innerContainer);

            _scrollContainer = new ScrollContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever,
            };
            innerContainer.AddChild(_scrollContainer);

            _cardList = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                Theme = new Theme()
            };
            _cardList.AddThemeConstantOverride("separation", 3);
            _scrollContainer.AddChild(_cardList);

            _contentContainer = mainContainer;

            CardRowFactory.SetMouseIgnoreRecursive(this);

            _scrollContainer.MouseFilter = MouseFilterEnum.Ignore;
            Callable.From(() => _scrollContainer.GetVScrollBar().Modulate = Colors.Transparent).CallDeferred();

            bool isDiscard = _pileType == PileType.Discard;
            CreateButtonStrip(isDiscard);

            if (!isDiscard)
            {
                _miniSettings = new MiniSettingsPanel(() => _settings);
                AddChild(_miniSettings.Root);
                _miniSettings.Refresh();
            }

            ApplyScrollSettings();
            Callable.From(UpdatePosition).CallDeferred();
        }

        private void CreateButtonStrip(bool isDiscard)
        {
            _buttonStrip = new VBoxContainer();
            _buttonStrip.AnchorTop = 0f; _buttonStrip.AnchorBottom = 0f;
            _buttonStrip.OffsetTop = 4f; _buttonStrip.OffsetBottom = 86f;
            _buttonStrip.ZIndex = 1000;
            _buttonStrip.MouseFilter = MouseFilterEnum.Pass;
            if (isDiscard)
            {
                _buttonStrip.AnchorLeft = 0f; _buttonStrip.AnchorRight = 0f;
                _buttonStrip.OffsetLeft = 0f; _buttonStrip.OffsetRight = ButtonStripWidth;
            }
            else
            {
                _buttonStrip.AnchorLeft = 1f; _buttonStrip.AnchorRight = 1f;
                _buttonStrip.OffsetLeft = -ButtonStripWidth; _buttonStrip.OffsetRight = 0f;

                _settingsBtn = CreateStripButton("⚙");
                _settingsBtn.Pressed += () => _miniSettings?.Toggle();
                _buttonStrip.AddChild(_settingsBtn);
            }

            _lockBtn = CreateStripButton(null);
            _lockBtn.Pressed += () => _isDraggableLocked = !_isDraggableLocked;
            _buttonStrip.AddChild(_lockBtn);

            _resetBtn = CreateStripButton("↺");
            _resetBtn.Pressed += () =>
            {
                _hasCustomPosition = false;
                DeckTrackerInjectionPatch.ClearCustomPosition(_pileType);
                UpdatePosition();
            };
            _buttonStrip.AddChild(_resetBtn);

            AddChild(_buttonStrip);
        }

        private static Button CreateStripButton(string text)
        {
            var btn = new Button { CustomMinimumSize = new Vector2(ButtonSize, ButtonSize), FocusMode = FocusModeEnum.None, Visible = false };
            if (text != null) btn.Text = text;
            return btn;
        }

        // ───────────── 위치/크기 ─────────────

        private void UpdatePosition()
        {
            GlobalPosition = _hasCustomPosition ? _customPosition : _defaultPosition;
        }

        private void ApplyScrollSettings()
        {
            if (_scrollContainer == null) return;
            bool scrollable = _settings?.Scrollable ?? false;
            if (scrollable)
            {
                _scrollContainer.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                if (_cardList != null) _cardList.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            }
            else
            {
                _scrollContainer.CustomMinimumSize = Vector2.Zero;
                _scrollContainer.SizeFlagsVertical = SizeFlags.ExpandFill;
                if (_cardList != null) _cardList.SizeFlagsVertical = SizeFlags.ExpandFill;
            }
        }

        private void UpdateDynamicHeight()
        {
            if (_cardList == null) return;
            float contentH = _cardList.GetMinimumSize().Y;
            float panelH;

            if (_settings?.Scrollable ?? false)
            {
                float maxH = (_settings?.ScrollableAutoHeight ?? true)
                    ? Mathf.Max(50f, ScrollableBottomY - GlobalPosition.Y)
                    : Mathf.Max(50f, _settings?.ScrollableHeight ?? 200f);
                float cappedH = Mathf.Min(contentH, maxH);
                if (_scrollContainer != null)
                    _scrollContainer.CustomMinimumSize = new Vector2(0, cappedH);
                panelH = cappedH;
            }
            else
            {
                panelH = contentH;
            }

            panelH = panelH > 0 ? panelH + PanelVerticalPadding : 0;

            if (!Mathf.IsEqualApprox(CustomMinimumSize.Y, panelH))
            {
                CustomMinimumSize = new Vector2(CustomMinimumSize.X, panelH);
                Size = new Vector2(Size.X, panelH);
            }
        }

        // ───────────── 입력/프레임 처리 ─────────────

        public override void _Input(InputEvent @event)
        {
            if (!(_settings?.Draggable ?? false) || _isDraggableLocked) return;
            if (@event is not InputEventMouseButton mb || mb.ButtonIndex != MouseButton.Left) return;
            if (mb.Pressed)
            {
                if (new Rect2(GlobalPosition, Size).HasPoint(mb.GlobalPosition))
                {
                    _isDragging = true;
                    _dragOffset = mb.GlobalPosition - GlobalPosition;
                }
            }
            else if (_isDragging)
            {
                _isDragging = false;
                _hasCustomPosition = true;
                _customPosition = GlobalPosition;
            }
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (_scrollContainer == null || !(_settings?.Scrollable ?? false)) return;
            if (@event is not InputEventMouseButton mb) return;
            if (mb.ButtonIndex != MouseButton.WheelUp && mb.ButtonIndex != MouseButton.WheelDown) return;
            var rect = new Rect2(_scrollContainer.GlobalPosition, _scrollContainer.Size);
            if (!rect.HasPoint(GetGlobalMousePosition())) return;
            int scrollStep = _settings?.CardHeight ?? 32;
            _scrollContainer.ScrollVertical += mb.ButtonIndex == MouseButton.WheelDown ? scrollStep : -scrollStep;
            GetViewport().SetInputAsHandled();
        }

        public override void _Process(double delta)
        {
            if (_isDragging && (_settings?.Draggable ?? true))
                GlobalPosition = GetGlobalMousePosition() - _dragOffset;

            var mousePos = GetGlobalMousePosition();
            UpdateButtonVisibility(mousePos);
            UpdateHoverTooltip(mousePos);

            if (_fader.Step(delta))
                ApplyFadeToAllRows();

            if (!_pileWatcher.Tick())
                return;

            _fader.UpdateTarget(_settings, delta, this, _pileWatcher.CurrentPile != null && _pileWatcher.CurrentPile.IsEmpty);
        }

        private void UpdateButtonVisibility(Vector2 mousePos)
        {
            bool mouseOver = (_buttonStrip != null && _buttonStrip.GetGlobalRect().HasPoint(mousePos))
                || (_miniSettings?.ContainsPoint(mousePos) ?? false);
            bool draggable = _settings?.Draggable ?? false;
            if (_resetBtn != null)
                _resetBtn.Visible = draggable && _hasCustomPosition && mouseOver;
            if (_lockBtn != null)
            {
                _lockBtn.Visible = draggable && mouseOver;
                _lockBtn.Text = _isDraggableLocked ? "🔒" : "🔓";
            }
            if (_settingsBtn != null)
                _settingsBtn.Visible = mouseOver;
        }

        private void UpdateHoverTooltip(Vector2 mousePos)
        {
            Rect2? scrollClip = _scrollContainer != null
                ? new Rect2(_scrollContainer.GlobalPosition, _scrollContainer.Size)
                : null;
            _hover.Update(_settings?.ShowCardTooltip ?? true, mousePos, scrollClip);
        }

        // ───────────── 파일 감시자 콜백 ─────────────

        // _pileWatcher가 갱신 누락을 감지했을 때 호출
        private void OnPileNeedsFullRebuild()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            UpdateCardList(_pileWatcher.CurrentPile);
            UpdateDynamicHeight();
            _fader.Activate(_settings);
            sw.Stop();
            _perfRebuildCount++;
            GD.Print($"[PERF] {_pileWatcher.PileType} FullRebuild #{_perfRebuildCount} {sw.Elapsed.TotalMilliseconds:F2}ms cards={_pileWatcher.CurrentPile?.Cards.Count} rows={_rowsByKey.Count} reasons=[{_pileWatcher.LastRebuildReasons}] total=[{_pileWatcher.TotalRebuildReasons}]");
        }

        private void OnGroupCountChanged(string key, CardModel card, int newCount)
        {
            if (_rowsByKey.TryGetValue(key, out var row) && row.CountLabel != null)
            {
                row.CountLabel.Text = newCount.ToString();
            }
            else
            {
                // 카드가 파일에서 완전히 빠졌다가(카운트 0인 상태) 다시 들어오는 경우 row를 새로 만들어 붙임
                var newRow = BuildCardRow(card, newCount);
                if (newRow != null)
                {
                    _cardList.AddChild(newRow.Root);
                    int visibleIndex = _pileWatcher.VisibleIndexOf(key);
                    if (visibleIndex >= 0 && newRow.Root.GetIndex() != visibleIndex)
                        _cardList.MoveChild(newRow.Root, visibleIndex);
                    _rowsByKey[key] = newRow;
                    _hover.Register(card, newRow.ClipContainer);
                }
            }
            UpdateDynamicHeight();
        }

        private void OnGroupCreated(string key, CardModel card)
        {
            RemoveRow(key);

            var row = BuildCardRow(card, 1);
            if (row != null)
            {
                _cardList.AddChild(row.Root);
                _rowsByKey[key] = row;
                _hover.Register(card, row.ClipContainer);
            }
            UpdateDynamicHeight();
        }

        private void OnGroupCountDecreased(string key, int newCount)
        {
            if (_rowsByKey.TryGetValue(key, out var row) && row.CountLabel != null)
                row.CountLabel.Text = newCount.ToString();
            UpdateDynamicHeight();
        }

        private void OnGroupRemoved(string key)
        {
            RemoveRow(key);
            UpdateDynamicHeight();
        }

        // ───────────── 행 관리 ─────────────

        private void RemoveRow(string key)
        {
            if (!_rowsByKey.Remove(key, out var row)) return;
            _hover.Unregister(row.ClipContainer);
            if (GodotObject.IsInstanceValid(row.Root))
            {
                if (_cardList != null && row.Root.GetParent() == _cardList)
                    _cardList.RemoveChild(row.Root);
                row.Root.QueueFree();
            }
        }

        private void ClearAllRows()
        {
            foreach (var key in new List<string>(_rowsByKey.Keys))
                RemoveRow(key);
        }

        private void UpdateCardList(CardPile pile)
        {
            if (_cardList == null || pile == null)
                return;

            _hover.HideTip();

            _pileWatcher.ResyncTrackedCards(pile);

            var cardGroups = new Dictionary<string, (CardModel card, int count)>();
            foreach (var card in pile.Cards)
            {
                string key = _pileWatcher.CachedGroupKey(card);
                if (cardGroups.TryGetValue(key, out var existing))
                    cardGroups[key] = (existing.card, existing.count + 1);
                else
                    cardGroups[key] = (card, 1);
            }

            List<(CardModel card, int count)> displayGroups;
            if (_pileWatcher.ShuffledOrder == null || _pileWatcher.ShuffledOrder.Count == 0)
            {
                displayGroups = [.. cardGroups.Values];
                SortGroups(displayGroups, _settings?.CardSortMode ?? CardSortMode.Random);
            }
            else
            {
                displayGroups = new List<(CardModel card, int count)>();
                var remainingCards = new Dictionary<string, (CardModel card, int count)>(cardGroups);

                foreach (var oldGroup in _pileWatcher.ShuffledOrder)
                {
                    string key = _pileWatcher.CachedGroupKey(oldGroup.card);
                    if (remainingCards.Remove(key, out var newGroup))
                        displayGroups.Add(newGroup);
                    else
                        displayGroups.Add((oldGroup.card, 0));
                }

                displayGroups.AddRange(remainingCards.Values);
            }
            _pileWatcher.ShuffledOrder = displayGroups;

            var desiredKeys = new HashSet<string>();
            foreach (var g in displayGroups)
            {
                if (g.count > 0) desiredKeys.Add(_pileWatcher.CachedGroupKey(g.card));
            }

            var toRemove = new List<string>();
            foreach (var key in _rowsByKey.Keys)
            {
                if (!desiredKeys.Contains(key))
                    toRemove.Add(key);
            }
            foreach (var key in toRemove)
                RemoveRow(key);

            _hover.ClearEntries();

            int desiredIndex = 0;
            foreach (var group in displayGroups)
            {
                if (group.count == 0) continue;
                string key = _pileWatcher.CachedGroupKey(group.card);

                if (!_rowsByKey.TryGetValue(key, out var row))
                {
                    row = BuildCardRow(group.card, group.count);
                    if (row == null) continue;
                    _cardList.AddChild(row.Root);
                    _rowsByKey[key] = row;
                }
                else
                {
                    if (row.CountLabel != null)
                        row.CountLabel.Text = group.count.ToString();
                    int newCostHash = GetCostHash(group.card);
                    if (newCostHash != row.CostHash)
                    {
                        RebuildCostContainers(row, group.card);
                        row.CostHash = newCostHash;
                    }
                }

                _hover.Register(group.card, row.ClipContainer);

                if (row.Root.GetIndex() != desiredIndex)
                    _cardList.MoveChild(row.Root, desiredIndex);
                desiredIndex++;
            }
        }

        private void SortGroups(List<(CardModel card, int count)> groups, CardSortMode mode)
        {
            switch (mode)
            {
                case CardSortMode.Alphabetical:
                    groups.Sort((a, b) => string.Compare(a.card.Title, b.card.Title, StringComparison.OrdinalIgnoreCase));
                    break;
                case CardSortMode.Cost:
                    groups.Sort((a, b) =>
                    {
                        int cmp = GetSortEnergy(a.card).CompareTo(GetSortEnergy(b.card));
                        return cmp != 0 ? cmp : string.Compare(a.card.Title, b.card.Title, StringComparison.OrdinalIgnoreCase);
                    });
                    break;
                default:
                    for (int i = groups.Count - 1; i > 0; i--)
                    {
                        int j = _random.Next(i + 1);
                        (groups[i], groups[j]) = (groups[j], groups[i]);
                    }
                    break;
            }
        }

        private static int GetSortEnergy(CardModel card)
        {
            return card.EnergyCost.CostsX ? int.MaxValue : card.EnergyCost.GetWithModifiers(CostModifiers.All);
        }

        private static int GetCostHash(CardModel c)
        {
            int energy = c.EnergyCost.CostsX ? int.MinValue : c.EnergyCost.GetWithModifiers(CostModifiers.All);
            int star = c.HasStarCostX ? int.MinValue : c.GetStarCostWithModifiers();
            int costColor = 0;
            try
            {
                if (c.CombatState != null)
                    costColor = (int)CardRowFactory.GetPileCostColor(c);
            }
            catch { }
            bool justUpgraded = c.EnergyCost != null && !c.EnergyCost.CostsX && c.EnergyCost.WasJustUpgraded;
            return HashCode.Combine(energy, star, costColor, justUpgraded);
        }

        // ───────────── 행 빌드 ─────────────

        private RowView BuildFallbackRow(CardModel card)
        {
            var root = new HBoxContainer();
            var label = new Label { Text = card.Title };
            label.AddThemeFontSizeOverride("font_size", 12);
            root.AddChild(label);
            var view = new RowView { Root = root };
            ApplyRowFade(view);
            return view;
        }

        private RowView BuildCardRow(CardModel card, int count)
        {
            try
            {
                var parts = CardRowFactory.BuildRowCore(card, count, _settings, "CardListPanel");
                if (parts == null)
                    return BuildFallbackRow(card);

                var view = new RowView
                {
                    Root = parts.Root,
                    ClipContainer = parts.Clip,
                    CountLabel = parts.CountLabel,
                    Parts = parts,
                    CostHash = GetCostHash(card)
                };
                AttachCostContainers(view, card);
                ApplyRowFade(view);

                CardRowFactory.SetMouseIgnoreRecursiveExceptHover(parts.Root);
                return view;
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[CardListPanel] Error building card row: {ex.Message}");
                return BuildFallbackRow(card);
            }
        }

        private void ApplyRowFade(RowView row)
        {
            float alpha = _fader.Current;
            if (row.Parts != null)
                CardRowFactory.ApplyRowAlpha(row.Parts, alpha);
            else if (GodotObject.IsInstanceValid(row.Root))
                row.Root.Modulate = new Color(1, 1, 1, alpha);

            var color = new Color(1, 1, 1, alpha);
            if (row.EnergyCostContainer != null && GodotObject.IsInstanceValid(row.EnergyCostContainer))
                row.EnergyCostContainer.Modulate = color;
            if (row.StarCostContainer != null && GodotObject.IsInstanceValid(row.StarCostContainer))
                row.StarCostContainer.Modulate = color;
        }

        private void ApplyFadeToAllRows()
        {
            foreach (var row in _rowsByKey.Values)
                ApplyRowFade(row);
        }

        private void AttachCostContainers(RowView row, CardModel card)
        {
            row.EnergyCostContainer = CardRowFactory.BuildEnergyCostContainer(card, _settings);
            if (row.EnergyCostContainer != null)
                row.Root.AddChild(row.EnergyCostContainer);

            row.StarCostContainer = CardRowFactory.BuildStarCostContainer(card, _settings);
            if (row.StarCostContainer != null)
                row.Root.AddChild(row.StarCostContainer);
        }

        private void RebuildCostContainers(RowView row, CardModel card)
        {
            FreeCostContainer(row, ref row.EnergyCostContainer);
            FreeCostContainer(row, ref row.StarCostContainer);
            AttachCostContainers(row, card);
            CardRowFactory.SetMouseIgnoreRecursiveExceptHover(row.Root);
            ApplyRowFade(row);
        }

        private static void FreeCostContainer(RowView row, ref Control container)
        {
            if (container != null && GodotObject.IsInstanceValid(container))
            {
                if (container.GetParent() == row.Root)
                    row.Root.RemoveChild(container);
                container.QueueFree();
            }
            container = null;
        }
    }
}
