using Godot;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace sts2decktracker
{
    // 카드 행의 clip 컨트롤 위에 마우스가 올라갔는지 직접 판정해 툴팁을 띄운다.
    internal sealed class CardHoverTracker
    {
        private readonly List<(CardModel card, Control clip, List<IHoverTip> tips)> _entries = new();
        private CardModel _hoveredCard;
        private Control _hoveredClip;

        public void Register(CardModel card, Control clip)
        {
            if (clip == null || !GodotObject.IsInstanceValid(clip)) return;
            var tips = new List<IHoverTip> { new CardHoverTip(card) };
            tips.AddRange(card.HoverTips);
            _entries.Add((card, clip, tips));
        }

        public void Unregister(Control clip)
        {
            if (clip != null)
                _entries.RemoveAll(t => t.clip == clip);
        }

        public void ClearEntries() => _entries.Clear();

        public void HideTip()
        {
            if (_hoveredClip != null && GodotObject.IsInstanceValid(_hoveredClip))
                NHoverTipSet.Remove(_hoveredClip);
            _hoveredCard = null;
            _hoveredClip = null;
        }

        public void Update(bool enabled, Vector2 mousePos, Rect2? scrollClip)
        {
            if (!enabled)
            {
                if (_hoveredCard != null) HideTip();
                return;
            }
            if (_entries.Count == 0) return;

            CardModel newHovered = null;
            Control newClip = null;
            List<IHoverTip> newTips = null;
            foreach (var entry in _entries)
            {
                if (!GodotObject.IsInstanceValid(entry.clip)) continue;
                var rect = new Rect2(entry.clip.GlobalPosition, entry.clip.Size);
                if (rect.HasPoint(mousePos) && (scrollClip == null || scrollClip.Value.HasPoint(mousePos)))
                {
                    newHovered = entry.card;
                    newClip = entry.clip;
                    newTips = entry.tips;
                    break;
                }
            }

            if (newHovered == _hoveredCard) return;

            if (_hoveredClip != null && GodotObject.IsInstanceValid(_hoveredClip))
                NHoverTipSet.Remove(_hoveredClip);
            if (newHovered != null)
                NHoverTipSet.CreateAndShow(newClip, newTips, HoverTip.GetHoverTipAlignment(newClip));
            _hoveredCard = newHovered;
            _hoveredClip = newClip;
        }
    }
}
