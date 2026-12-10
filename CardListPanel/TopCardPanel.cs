using Godot;
using System;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Context;

namespace sts2decktracker
{
    public partial class TopCardPanel : Panel
    {
        private ModSettings _settings;
        private CardPile _currentPile = null;
        private MegaCrit.Sts2.Core.Entities.Players.Player _currentPlayer = null;
        private readonly OpacityFader _fader = new();

        private Label _headerLabel;
        private HBoxContainer _cardRow;
        private CardListPanel _drawPilePanel;

        // 알파를 레이어별로 걸기 위한 현재 행의 핸들 (CardRowFactory.ApplyRowAlpha 참고).
        private Control _rowArt, _rowText, _rowEnergy, _rowStar;

        public override bool _HasPoint(Vector2 point)
        {
            return false;
        }

        public void SetSettings(ModSettings settings)
        {
            _settings = settings;
            _fader.Configure(settings);
            if (_currentPile != null)
                Refresh();
            else
                ApplyFade();
        }

        public void SetDrawPilePanel(CardListPanel panel)
        {
            _drawPilePanel = panel;
        }

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeStyleboxOverride("panel", new StyleBoxEmpty());

            var margin = new MarginContainer();
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            margin.AddThemeConstantOverride("margin_top", 10);
            margin.AddThemeConstantOverride("margin_bottom", 10);
            AddChild(margin);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 5);
            margin.AddChild(vbox);

            _headerLabel = new Label
            {
                Text = "▲ NEXT",
                HorizontalAlignment = HorizontalAlignment.Left,
                MouseFilter = MouseFilterEnum.Ignore
            };
            CardRowFactory.StyleOutlinedLabel(_headerLabel, _settings?.CardNameFontSize ?? 24,
                StsColors.gold, new Color(0f, 0f, 0f, 1f), shadow: false);
            vbox.AddChild(_headerLabel);

            _cardRow = new HBoxContainer();
            _cardRow.AddThemeConstantOverride("separation", 2);
            vbox.AddChild(_cardRow);

            Visible = false;
        }

        private void OnPileContentsChanged()
        {
            if (_currentPile == null) return;
            TopCardTracker.PruneCards(_currentPile);
            Refresh();
            _fader.Activate(_settings);
        }

        private CardModel FindTopCard()
        {
            if (_currentPile == null) return null;
            foreach (var card in _currentPile.Cards)
            {
                if (TopCardTracker.IsIntendedTop(card))
                    return card;
            }
            return null;
        }

        public void Refresh()
        {
            foreach (Node child in _cardRow.GetChildren())
            {
                _cardRow.RemoveChild(child);
                child.QueueFree();
            }

            var topCard = FindTopCard();
            if (topCard == null)
            {
                Visible = false;
                return;
            }

            Visible = true;

            try
            {
                BuildTopCardRow(topCard);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[TopCardPanel] Error building card row: {ex.Message}");
            }

            CardRowFactory.SetMouseIgnoreRecursive(this);
        }

        private void BuildTopCardRow(CardModel topCard)
        {
            int cardHeight = _settings?.CardHeight ?? 32;
            int cardImageWidth = _settings?.CardImageWidth ?? 175;

            var clipContainer = new Control
            {
                CustomMinimumSize = new Vector2(cardImageWidth, cardHeight),
                Size = new Vector2(cardImageWidth, cardHeight),
                ClipContents = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };

            var portrait = topCard.Portrait;
            TextureRect art = null;
            if (portrait != null)
            {
                art = new TextureRect
                {
                    Texture = portrait,
                    Position = new Vector2(0, -portrait.GetHeight() / 4),
                    Size = new Vector2(cardImageWidth, portrait.GetHeight() * (float)cardImageWidth / portrait.GetWidth()),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspect,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                CardRowFactory.ApplyRowBackground(art, _settings);
                clipContainer.AddChild(art);
            }

            var textLayer = CardRowFactory.AddTextLayer(clipContainer);
            CardRowFactory.AddBadges(textLayer, topCard, cardImageWidth, cardHeight, "TopCardPanel");
            CardRowFactory.AddAfflictionEffect(textLayer, topCard, "TopCardPanel");

            int countFontSize = _settings?.CardCountFontSize ?? 28;
            var nameLabel = new Label
            {
                VerticalAlignment = VerticalAlignment.Center,
                Position = new Vector2(countFontSize + 2, 0),
                Size = new Vector2(cardImageWidth, cardHeight)
            };
            CardRowFactory.StyleNameLabel(nameLabel, topCard, _settings);
            textLayer.AddChild(nameLabel);

            _cardRow.AddChild(clipContainer);

            var energy = CardRowFactory.BuildEnergyCostContainer(topCard, _settings);
            if (energy != null) _cardRow.AddChild(energy);

            var star = CardRowFactory.BuildStarCostContainer(topCard, _settings);
            if (star != null) _cardRow.AddChild(star);

            _rowArt = art;
            _rowText = textLayer;
            _rowEnergy = energy;
            _rowStar = star;
            ApplyFade();
        }

        // 패널 전체 Modulate 대신 헤더와 행 레이어에 각각 알파를 건다 (배경판은 유휴 알파 하한을 가짐).
        private void ApplyFade()
        {
            float alpha = _fader.Current;
            var color = new Color(1, 1, 1, alpha);
            if (_headerLabel != null && IsInstanceValid(_headerLabel))
                _headerLabel.Modulate = color;

            CardRowFactory.ApplyRowAlpha(Valid(_rowArt), Valid(_rowText), alpha);
            var energy = Valid(_rowEnergy);
            if (energy != null) energy.Modulate = color;
            var star = Valid(_rowStar);
            if (star != null) star.Modulate = color;
        }

        private static Control Valid(Control c) => c != null && IsInstanceValid(c) ? c : null;

        public override void _Process(double delta)
        {
            if (_drawPilePanel != null && GodotObject.IsInstanceValid(_drawPilePanel))
                GlobalPosition = _drawPilePanel.GlobalPosition + new Vector2(_drawPilePanel.Size.X + 4, 0);

            if (_fader.Step(delta))
                ApplyFade();

            if (CombatManager.Instance == null || !CombatManager.Instance.IsInProgress)
            {
                if (_currentPile != null)
                {
                    _currentPile.ContentsChanged -= OnPileContentsChanged;
                    _currentPile = null;
                }
                _currentPlayer = null;
                Visible = false;
                return;
            }

            if (_currentPlayer == null)
            {
                var combatState = CombatManager.Instance.DebugOnlyGetState();
                if (combatState == null) return;

                _currentPlayer = LocalContext.GetMe(combatState);
                if (_currentPlayer?.PlayerCombatState == null) return;
            }

            var drawPile = _currentPlayer.PlayerCombatState.DrawPile;
            if (drawPile == null) return;

            if (_currentPile != drawPile)
            {
                if (_currentPile != null)
                    _currentPile.ContentsChanged -= OnPileContentsChanged;

                _currentPile = drawPile;
                _currentPile.ContentsChanged += OnPileContentsChanged;
                Refresh();
            }

            _fader.UpdateTarget(_settings, delta, this);
        }
    }
}
