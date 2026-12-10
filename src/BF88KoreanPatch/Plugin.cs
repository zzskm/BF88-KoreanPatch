using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Client.Game.Data;
using Client.Game.Loc;
using Client.Game.Settings;
using Client.Game.Utils;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BF88KoreanPatch
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "bf88.koreanpatch";
        public const string PluginName = "BF88 Korean Patch";
        public const string PluginVersion = "0.1.0";

        internal static ManualLogSource Log;
        internal static string PluginDir;

        internal static ConfigEntry<int> PixelFontSizeDelta;
        internal static ConfigEntry<float> PixelFontLineSpacing;
        internal static ConfigEntry<int> TmpFontSizeDelta;
        internal static ConfigEntry<bool> DumpTmpAtlas;
        internal static ConfigEntry<bool> TraceText;
        internal static ConfigEntry<bool> AutoJosa;
        internal static ConfigEntry<bool> HotReload;
        internal static ConfigEntry<bool> KoreanSelected;
        internal static ConfigEntry<bool> FirstRunDone;

        private void Awake()
        {
            Log = Logger;
            PluginDir = Path.GetDirectoryName(Info.Location);

            PixelFontSizeDelta = Config.Bind("Font", "PixelFontSizeDelta", -2,
                "픽셀 폰트(visitor) 자리에 들어가는 한글 폰트의 크기 보정값");
            PixelFontLineSpacing = Config.Bind("Font", "PixelFontLineSpacing", 1f,
                "픽셀 폰트 자리의 줄 간격");
            TmpFontSizeDelta = Config.Bind("Font", "TmpFontSizeDelta", -2,
                "대화창 등 TextMeshPro 글자의 한글 폰트 크기 보정값");
            DumpTmpAtlas = Config.Bind("Debug", "DumpTmpAtlas", false,
                "문제 확인용. TextMeshPro 한글 글자판을 플러그인 폴더에 tmp_atlas.png로 저장");
            TraceText = Config.Bind("Debug", "TraceText", false,
                "문제 확인용. 한글이 들어간 UI 글자의 폰트, 크기, 칸 정보를 로그에 남김 (처음 300개)");
            AutoJosa = Config.Bind("Translation", "AutoJosa", true,
                "이(가) 을(를) 은(는) 와(과) (으)로 를 앞 글자 받침에 맞춰 자동 선택");
            HotReload = Config.Bind("Translation", "HotReload", true,
                "게임으로 돌아올 때(알트탭) KO.txt가 바뀌었으면 다시 읽기");
            KoreanSelected = Config.Bind("State", "KoreanSelected", false,
                "내부용. 게임 설정 파일에는 영어로 저장하고 한국어 선택 여부는 여기에 기록한다 (패치를 지워도 게임이 정상 실행되도록)");
            FirstRunDone = Config.Bind("State", "FirstRunDone", false,
                "내부용. 설치 후 첫 실행 때 한국어를 자동으로 고른 뒤 true");

            Translation.Load(Path.Combine(PluginDir, "KO.txt"));

            var harmony = new Harmony(PluginGuid);
            try
            {
                harmony.PatchAll(typeof(Patches));
            }
            catch (Exception e)
            {
                // 게임이 업데이트돼 구조가 바뀐 경우: 패치를 모두 되돌려 영어로라도 정상 실행되게 한다
                harmony.UnpatchSelf();
                Log.LogError("패치 적용 실패 — 게임 버전이 달라졌을 수 있습니다. 한국어 패치를 끕니다.\n" + e);
            }
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus && HotReload.Value) Translation.ReloadIfChanged();
        }

        private void OnApplicationQuit()
        {
            Translation.WriteMissing();
        }
    }

    internal static class Translation
    {
        public static Dictionary<string, string> Ko = new Dictionary<string, string>();
        /// <summary>게임 화면에 실제로 나왔지만 번역이 없는 키 → 영어 원문</summary>
        public static readonly Dictionary<string, string> Missing = new Dictionary<string, string>();

        private static string _path;
        private static DateTime _loadedWriteTime;
        private static readonly FieldInfo LocalizerKeys = AccessTools.Field(typeof(Localizer), "Keys");

        public static string MissingPath => Path.Combine(Plugin.PluginDir, "ko_missing.txt");

        public static void Load(string path)
        {
            _path = path;
            Ko = new Dictionary<string, string>();
            if (!File.Exists(path))
            {
                Plugin.Log.LogWarning("KO.txt를 찾을 수 없습니다: " + path);
                return;
            }
            _loadedWriteTime = File.GetLastWriteTimeUtc(path);
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                // 게임과 같은 규칙: 문자 그대로의 \r 을 줄바꿈으로
                Ko[line.Substring(0, eq)] = line.Substring(eq + 1).Replace("\\r", "\n");
            }
            Plugin.Log.LogInfo($"KO.txt 로드: {Ko.Count}줄");
        }

        public static void ReloadIfChanged()
        {
            if (_path == null || !File.Exists(_path)) return;
            if (File.GetLastWriteTimeUtc(_path) == _loadedWriteTime) return;

            Load(_path);
            foreach (var key in new List<string>(Missing.Keys))
                if (Ko.ContainsKey(key)) Missing.Remove(key);

            var current = Localizer.CurrentLang;
            if (current != null && current.Id == Korean.Id)
            {
                LocalizerKeys?.SetValue(null, null); // 캐시를 비우고 다시 만들게 한다
                Localizer.SetLang(current);
            }
            Plugin.Log.LogInfo("KO.txt가 바뀌어 다시 읽었습니다. 이미 떠 있는 화면은 닫았다 열면 반영됩니다.");
        }

        public static void WriteMissing()
        {
            try
            {
                // 이전 실행에서 모은 목록 중 아직 번역 안 된 것도 유지
                var merged = new SortedDictionary<string, string>(StringComparer.Ordinal);
                if (File.Exists(MissingPath))
                {
                    foreach (var line in File.ReadAllLines(MissingPath, Encoding.UTF8))
                    {
                        if (line.Length == 0 || line[0] == '#') continue;
                        int tab = line.IndexOf('\t');
                        var key = tab > 0 ? line.Substring(0, tab) : line;
                        if (!Ko.ContainsKey(key)) merged[key] = tab > 0 ? line.Substring(tab + 1) : "";
                    }
                }
                foreach (var kv in Missing) merged[kv.Key] = kv.Value.Replace("\n", "\\r");

                if (merged.Count == 0)
                {
                    if (File.Exists(MissingPath)) File.Delete(MissingPath);
                    return;
                }
                var lines = new List<string>
                {
                    "# 게임에서 영어로 나온 문구 목록입니다. 제보할 때 이 파일을 첨부해 주세요.",
                    "# 형식: 키<TAB>영어 원문",
                };
                foreach (var kv in merged) lines.Add(kv.Key + "\t" + kv.Value);
                File.WriteAllLines(MissingPath, lines.ToArray(), new UTF8Encoding(true));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("ko_missing.txt 저장 실패: " + e.Message);
            }
        }
    }

    internal static class Korean
    {
        public const int Id = 60; // 공식 언어(0~5)와 겹치지 않게
        public const string NameKey = "lang.korean.name";
        public const string NameText = "한국어";
        public const string IconName = "LangIcons-KO";
        // 게임에 이미 들어 있는 Noto Sans CJK (한글 11,172자 포함)
        public const string FontPath = "Fonts/Noto/NotoSansCJKsc-Regular";

        private static LanguageData _data;
        private static Sprite _icon;

        public static LanguageData Data => _data ?? (_data = Create());
        public static Sprite Icon => _icon ?? (_icon = FlagIcon.Create());
        public static bool IsActive => Localizer.CurrentLang != null && Localizer.CurrentLang.Id == Id;

        private static LanguageData Create()
        {
            var d = new LanguageData
            {
                Id = Id,
                SystemLanguage = SystemLanguage.Korean,
                StringsFile = "EN_us", // 영어를 바탕으로 읽은 뒤 KO.txt로 덮어쓴다 → 미번역은 영어로 표시
                LanguageName = NameKey,
                Icon64XName = IconName,
                VOSubtitles = true,
            };
            var pixel = new LanguageFont(FontPath, Plugin.PixelFontSizeDelta.Value, Plugin.PixelFontLineSpacing.Value, allowBolding: false);
            d.FontReplacements["visitor1"] = pixel;
            d.FontReplacements["visitor2"] = pixel;
            d.FontReplacements["NotoSans-Regular"] = new LanguageFont(FontPath, 0, 1f, allowBolding: false);
            // 설정 화면 등의 제목용 폰트. 한글이 없어 빈칸으로 나온다
            d.FontReplacements["Long_Shot"] = new LanguageFont(FontPath, 0, 1f, allowBolding: false);
            // TextMeshPro(대화창, 어시스트 모드 등): 실행 중에 만든 한글 SDF 폰트 (Fonts.cs)
            d.FontReplacements["visitor1 SDF"] = new LanguageFont(KoreanTmpFont.ResourcePath, Plugin.TmpFontSizeDelta.Value, 0f, allowBolding: false);
            return d;
        }

        public static void Ensure()
        {
            var all = LanguageDataTable._all;
            if (all == null || all.ContainsKey(Id)) return;
            all[Id] = Data;
            // 영어로 되돌릴 때 TMP 글자를 원래 폰트로 (게임이 다른 언어에 대해 하는 것과 같은 방식)
            LanguageData en;
            if (all.TryGetValue(0, out en))
                en.FontReplacements[KoreanTmpFont.AssetName] = new LanguageFont("Fonts/visitor1 SDF", -Plugin.TmpFontSizeDelta.Value);
        }
    }

    [HarmonyPatch]
    internal static class Patches
    {
        // ── 언어 목록에 한국어 추가 ──
        [HarmonyPatch(typeof(LanguageDataTable), nameof(LanguageDataTable.GetAll)), HarmonyPrefix]
        private static void GetAllPrefix() => Korean.Ensure();

        [HarmonyPatch(typeof(LanguageDataTable), nameof(LanguageDataTable.FromId)), HarmonyPrefix]
        private static void FromIdPrefix() => Korean.Ensure();

        [HarmonyPatch(typeof(LanguageDataTable), nameof(LanguageDataTable.FromSystemOrDefault)), HarmonyPrefix]
        private static void FromSystemOrDefaultPrefix() => Korean.Ensure();

        // ── 번역문 덮어쓰기 ──
        [HarmonyPatch(typeof(LocLookup), MethodType.Constructor, new[] { typeof(LanguageData) }), HarmonyPostfix]
        private static void LocLookupPostfix(LocLookup __instance, LanguageData data)
        {
            // 언어 선택 화면은 '현재 언어'로 각 언어 이름을 보여주므로 모든 언어 표에 넣는다
            if (!__instance.ContainsKey(Korean.NameKey)) __instance[Korean.NameKey] = Korean.NameText;
            if (data == null || data.Id != Korean.Id) return;

            int untranslated = 0;
            foreach (var key in __instance.Keys)
                if (!Translation.Ko.ContainsKey(key) && key != Korean.NameKey) untranslated++;
            foreach (var kv in Translation.Ko) __instance[kv.Key] = kv.Value;
            __instance[Korean.NameKey] = Korean.NameText;
            Plugin.Log.LogInfo($"한국어 적용: 번역 {Translation.Ko.Count}줄, 미번역 {untranslated}줄(영어로 표시)");
        }

        // ── 화면에 나온 미번역 문구 수집 (ko_missing.txt) ──
        [HarmonyPatch(typeof(LocLookup), nameof(LocLookup.TryGet)), HarmonyPostfix]
        private static void TryGetPostfix(LocLookup __instance, string key, string __result)
        {
            if (key == null || __instance.Data == null || __instance.Data.Id != Korean.Id) return;
            if (!Translation.Ko.ContainsKey(key) && __instance.ContainsKey(key) && key != Korean.NameKey)
                Translation.Missing[key] = __result;
        }

        // ── 글자를 넣을 때: 조사 자동 선택 + 한글이 없는 폰트 대체 ──
        [HarmonyPatch(typeof(Text), nameof(Text.text), MethodType.Setter), HarmonyPrefix]
        private static void UiTextSetterPrefix(Text __instance, ref string value)
        {
            if (value == null) return;
            if (!Korean.IsActive) { UiFontFallback.Restore(__instance); return; }
            if (Plugin.AutoJosa.Value) value = Josa.Resolve(value);
            UiFontFallback.Apply(__instance, value);
            UiFontFallback.FixClipping(__instance, value);
            UiFontFallback.Trace(__instance, value);
        }

        [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.text), MethodType.Setter), HarmonyPrefix]
        private static void TmpTextSetterPrefix(ref string value)
        {
            if (value == null || !Korean.IsActive) return;
            if (Plugin.AutoJosa.Value) value = Josa.Resolve(value);
            KoreanTmpFont.EnsureChars(value);
        }

        // TMP 폰트 교체 직전에 한글 SDF 폰트를 만들어 ResourceCache에 넣어 둔다
        [HarmonyPatch(typeof(FontLocalizer), nameof(FontLocalizer.LocalizeFont), new[] { typeof(TMP_Text) }), HarmonyPrefix]
        private static void LocalizeTmpFontPrefix()
        {
            if (Korean.IsActive) KoreanTmpFont.Ensure();
        }

        // ── 설정 저장: 파일에는 영어(0)로 기록 → 패치를 지워도 게임이 없는 언어 ID로 튕기지 않는다 ──
        [HarmonyPatch(typeof(SettingsDAO), nameof(SettingsDAO.SaveQuietly)), HarmonyPrefix]
        private static void SavePrefix(SettingsData data, out bool __state)
        {
            __state = data != null && data.LanguageId == Korean.Id;
            if (data == null) return;
            if (Plugin.KoreanSelected.Value != __state) Plugin.KoreanSelected.Value = __state;
            if (__state) data.LanguageId = 0;
        }

        [HarmonyPatch(typeof(SettingsDAO), nameof(SettingsDAO.SaveQuietly)), HarmonyFinalizer]
        private static void SaveFinalizer(SettingsData data, bool __state)
        {
            if (__state && data != null) data.LanguageId = Korean.Id;
        }

        [HarmonyPatch(typeof(SettingsDAO), nameof(SettingsDAO.Get)), HarmonyPostfix]
        private static void SettingsGetPostfix(SettingsData __result)
        {
            if (__result == null) return;
            // 설치 후 첫 실행: 영어 메뉴를 뒤질 필요 없이 바로 한국어로
            if (!Plugin.FirstRunDone.Value)
            {
                Plugin.FirstRunDone.Value = true;
                Plugin.KoreanSelected.Value = true;
            }
            // 저장된 값이 영어이고 한국어를 골라 둔 상태면 한국어로 복원 (그 사이 다른 언어를 골랐다면 존중)
            if (Plugin.KoreanSelected.Value && __result.LanguageId == 0)
                __result.LanguageId = Korean.Id;
        }

        // ── 언어 선택 화면의 국기 아이콘 ──
        [HarmonyPatch(typeof(SpriteUtils), nameof(SpriteUtils.SpriteFromName), new[] { typeof(string) }), HarmonyPostfix]
        private static void SpriteFromNamePostfix(string iconResource64X, ref Sprite __result)
        {
            if (__result == null && iconResource64X == Korean.IconName) __result = Korean.Icon;
        }
    }
}
