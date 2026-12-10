using Godot;
using System;

namespace sts2decktracker
{
    // idle/active 투명도 전환 상태를 관리하는 헬퍼
    internal sealed class OpacityFader
    {
        private const float TransitionSpeed = 5.0f;
        private float _target = 0.3f;
        private float _current = 0.3f;
        private float _timeSinceLastChange = 0f;
        private float _idleDelaySeconds = 2.0f;

        public float Current => _current;

        public void Configure(ModSettings settings)
        {
            _target = settings?.IdleOpacity ?? 0.3f;
            _current = _target;
            _idleDelaySeconds = settings?.IdleDelaySeconds ?? 2.0f;
        }

        // 현재 값을 목표로 보간하고 true를 반환. 이미 목표에 도달했으면 false를 반환
        public bool Step(double delta)
        {
            if (Math.Abs(_current - _target) <= 0.01f) return false;
            _current = Mathf.Lerp(_current, _target, TransitionSpeed * (float)delta);
            return true;
        }

        // 카드 변경이 있었을 때 인텐트 투명도 모드가 아니면 active로 올리고 타이머 리셋
        public void Activate(ModSettings settings)
        {
            if (settings?.IntentTransparency ?? false) return;
            _target = settings?.ActiveOpacity ?? 1.0f;
            _timeSinceLastChange = 0f;
        }

        public void UpdateTarget(ModSettings settings, double delta, Control owner, bool forceIdle = false)
        {
            if (settings?.IntentTransparency ?? false)
            {
                _target = IntentOverlapHelper.IsOverlappingEnemyCreature(owner)
                    ? (settings?.IdleOpacity ?? 0.3f)
                    : (settings?.ActiveOpacity ?? 1.0f);
            }
            else
            {
                _timeSinceLastChange += (float)delta;
                if (_timeSinceLastChange >= _idleDelaySeconds || forceIdle)
                    _target = settings?.IdleOpacity ?? 0.3f;
            }
        }
    }
}
