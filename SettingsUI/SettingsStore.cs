using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace sts2decktracker
{
    internal static class SettingsStore
    {
        private const string ModId = "sts2decktracker";
        private const string FileName = "settings.json";
        private const string LegacyFileName = "DeckTracker.cfg";

        private static readonly bool HasModStorage =
            AccessTools.TypeByName("MegaCrit.Sts2.Core.Modding.ModStorage") != null;

        private static string ModFolderConfigPath => Path.Combine(
            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "",
            LegacyFileName);

        // 2026-04 이전 버전이 쓰던 위치
        private static string AppDataConfigPath => Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
            "SlaytheSpire2",
            "DeckTracker.config.json");

        private static string[] LegacyPaths => new[] { ModFolderConfigPath, AppDataConfigPath };

        // 저장된 설정이 없으면 null
        public static string Read()
        {
            if (HasModStorage)
            {
                try
                {
                    return Storage.Read() ?? Migrate();
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[DeckTracker] ModStorage unavailable: {ex.Message}");
                }
            }
            // 모드 폴더의 파일이 우선, 없거나 깨졌으면 AppData 쪽으로
            return LegacyPaths.Select(ReadFile).FirstOrDefault(IsValidSettings);
        }

        public static void Write(string json)
        {
            if (HasModStorage)
            {
                try
                {
                    if (!Storage.Write(json))
                        GD.PrintErr("[DeckTracker] Failed to save settings to ModStorage");
                    return;
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[DeckTracker] ModStorage unavailable: {ex.Message}");
                }
            }
            File.WriteAllText(ModFolderConfigPath, json);
        }

        public static bool HasDeletableLegacyFiles()
            => HasModStorage && LegacyPaths.Any(File.Exists);


        public static void DeleteLegacyFiles()
        {
            if (!HasModStorage) return;
            try
            {
                if (Storage.Read() == null && Migrate() != null && Storage.Read() == null)
                {
                    GD.PrintErr("[DeckTracker] Migration failed, old settings files are kept");
                    return;
                }
                foreach (var path in LegacyPaths.Where(File.Exists))
                    File.Delete(path);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[DeckTracker] Failed to delete old settings files: {ex.Message}");
            }
        }

        private static string Migrate()
        {
            var json = new[] { Storage.ReadModFolder(LegacyFileName), ReadFile(AppDataConfigPath) }
                .FirstOrDefault(IsValidSettings);
            if (json != null && Storage.Write(json))
                GD.Print("[DeckTracker] Migrated old settings to ModStorage");
            return json;
        }

        private static bool IsValidSettings(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                return JsonSerializer.Deserialize<ModSettings>(json) != null;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static string ReadFile(string path)
            => File.Exists(path) ? File.ReadAllText(path) : null;

        // ModStorage 타입이 없는 게임 버전에서 TypeLoadException이 나지 않도록
        // 타입을 참조하는 코드를 인라인되지 않는 메서드에 격리
        private static class Storage
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static string Read() => ModStorage.For(ModId).ReadText(FileName);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static bool Write(string json) => ModStorage.For(ModId).WriteText(FileName, json);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static string ReadModFolder(string name) => ModStorage.For(ModId).ReadModFolderText(name);
        }
    }
}
