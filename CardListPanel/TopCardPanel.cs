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

        public override bool _HasPoint(Vector2 point)
        {
            return false;
        }

        public void SetSettings(ModSettings settings)
        {
            _settings = settings;
            _fader.Configure(settings);
            Modulate = new Color(1, 1, 1, _fader.Current);
            if (_currentPile != null)
                Refresh();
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
            if (portrait != null)
            {
                clipContainer.AddChild(new TextureRect
                {
                    Texture = portrait,
                    Position = new Vector2(0, -portrait.GetHeight() / 4),
                    Size = new Vector2(cardImageWidth, portrait.GetHeight() * (float)cardImageWidth / portrait.GetWidth()),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspect,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                });
            }

            CardRowFactory.AddBadges(clipContainer, topCard, cardImageWidth, cardHeight, "TopCardPanel");
            CardRowFactory.AddAfflictionEffect(clipContainer, topCard, "TopCardPanel");

            int countFontSize = _settings?.CardCountFontSize ?? 28;
            var nameLabel = new Label
            {
                VerticalAlignment = VerticalAlignment.Center,
                Position = new Vector2(countFontSize + 2, 0),
                Size = new Vector2(cardImageWidth, cardHeight)
            };
            CardRowFactory.StyleNameLabel(nameLabel, topCard, _settings);
            clipContainer.AddChild(nameLabel);

            _cardRow.AddChild(clipContainer);

            var energy = CardRowFactory.BuildEnergyCostContainer(topCard, _settings);
            if (energy != null) _cardRow.AddChild(energy);

            var star = CardRowFactory.BuildStarCostContainer(topCard, _settings);
            if (star != null) _cardRow.AddChild(star);
        }

        public override void _Process(double delta)
        {
            if (_drawPilePanel != null && GodotObject.IsInstanceValid(_drawPilePanel))
                GlobalPosition = _drawPilePanel.GlobalPosition + new Vector2(_drawPilePanel.Size.X + 4, 0);

            if (_fader.Step(delta))
                Modulate = new Color(1, 1, 1, _fader.Current);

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
