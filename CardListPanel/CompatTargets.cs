using System;
using System.Reflection;
using Godot;
using HarmonyLib;

namespace sts2decktracker
{
    // 게임 버전에 따라 이름이 다른(또는 없는) 패치 대상을 찾음
    internal static class CompatTargets
    {
        // names를 앞에서부터 시도해 처음 발견된 메서드를 반환, 없으면 null
        public static MethodBase Find(Type type, params string[] names)
        {
            if (type == null) return null;
            foreach (var name in names)
            {
                var method = AccessTools.Method(type, name);
                if (method != null) return method;
            }
            return null;
        }

        // 대상이 없으면 로그를 남기고 false (패치 건너뜀)
        public static bool Require(MethodBase target, string patchName)
        {
            if (target != null) return true;
            GD.PrintErr($"[DeckTracker] {patchName}: target method not found in this game version, patch skipped.");
            return false;
        }
    }
}
