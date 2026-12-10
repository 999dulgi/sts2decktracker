using Godot;
using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Helpers;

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
                if (!BuildTopCardRow(topCard))
                    Visible = false;
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[TopCardPanel] Error building card row: {ex.Message}");
            }

            CardRowFactory.SetMouseIgnoreRecursive(this);
        }

        // 포트레이트가 없는 카드는 행을 만들지 못하므로 false (호출 측이 패널을 숨긴다).
        private bool BuildTopCardRow(CardModel topCard)
        {
            var parts = CardRowFactory.BuildRowCore(topCard, 1, _settings, "TopCardPanel", showCount: false);
            if (parts == null) return false;

            var energy = CardRowFactory.BuildEnergyCostContainer(topCard, _settings);
            if (energy != null) parts.Root.AddChild(energy);

            var star = CardRowFactory.BuildStarCostContainer(topCard, _settings);
            if (star != null) parts.Root.AddChild(star);

            _cardRow.AddChild(parts.Root);

            _rowArt = parts.Art;
            _rowText = parts.Text;
            _rowEnergy = energy;
            _rowStar = star;
            ApplyFade();
            return true;
        }

        private void ApplyFade()
        {
            float alpha = _fader.Current;
            CardRowFactory.SetAlpha(_headerLabel, alpha);
            CardRowFactory.ApplyRowAlpha(_rowArt, _rowText, alpha);
            CardRowFactory.ApplyCostAlpha(_rowEnergy, _rowStar, alpha);
        }

        public override void _Process(double delta)
        {
            if (_drawPilePanel != null && GodotObject.IsInstanceValid(_drawPilePanel))
                GlobalPosition = _drawPilePanel.GlobalPosition + new Vector2(_drawPilePanel.Size.X + 4, 0);

            if (_fader.Step(delta))
                ApplyFade();

            if (!LocalCombat.InProgress)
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
                _currentPlayer = LocalCombat.TryGetPlayer();
                if (_currentPlayer == null) return;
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
