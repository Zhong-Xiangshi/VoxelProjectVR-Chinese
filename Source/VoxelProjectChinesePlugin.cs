using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace VoxelProjectChinese
{
    public class RegexRule
    {
        public string pattern;
        public string replace;
        [JsonIgnore] public Regex compiled;
    }

    public class TranslationData
    {
        public Dictionary<string, string> exact = new Dictionary<string, string>();
        public List<RegexRule> regex = new List<RegexRule>();
    }

    [BepInPlugin("com.voxelproject.chineseloc", "Voxel Project VR Chinese Localization", "1.0.0")]
    public class VoxelProjectChinesePlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static VoxelProjectChinesePlugin Instance;

        internal static Dictionary<string, string> ExactMap = new Dictionary<string, string>(StringComparer.Ordinal);
        internal static Dictionary<string, string> ExactMapIgnoreCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal static List<RegexRule> RegexRules = new List<RegexRule>();

        internal static Font OsCjkFont;
        internal static TMP_FontAsset CjkTmpFont;

        private static ConfigEntry<bool> _cfgEnabled;
        private static ConfigEntry<bool> _cfgDumpUntranslated;
        private static ConfigEntry<string> _cfgPreferredFont;

        private static readonly HashSet<string> UntranslatedLogged = new HashSet<string>(StringComparer.Ordinal);
        private static bool _untranslatedDirty;
        private static string _pluginDir;
        private static string _untranslatedPath;
        private static float _nextScanTime;
        private static float _nextDumpTime;
        private static bool _isTranslating;
        private static bool _fontInitialized;
        private static int _fontInitAttempts;

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            _pluginDir = Path.GetDirectoryName(Info.Location);
            _untranslatedPath = Path.Combine(_pluginDir, "untranslated.txt");

            _cfgEnabled = Config.Bind("General", "Enabled", true, "是否启用中文汉化");
            _cfgDumpUntranslated = Config.Bind("General", "DumpUntranslated", true, "是否自动将游戏内遇到的未翻译英文文本记录到 untranslated.txt");
            _cfgPreferredFont = Config.Bind("Font", "PreferredFont", "Microsoft YaHei", "优先使用的 Windows 系统中文字体名称（如 Microsoft YaHei, SimHei, DengXian）");

            if (!_cfgEnabled.Value)
            {
                Log.LogInfo("Voxel Project VR Chinese Localization is disabled by config.");
                return;
            }

            LoadTranslations();
            InitCjkFonts();

            _harmony = new Harmony("com.voxelproject.chineseloc");
            ApplyPatches();

            SceneManager.sceneLoaded += OnSceneLoaded;
            Log.LogInfo($"Voxel Project VR 汉化插件已加载！精确词条: {ExactMap.Count}，正则规则: {RegexRules.Count}");
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            FlushUntranslated();
        }

        private void LoadTranslations()
        {
            ExactMap.Clear();
            ExactMapIgnoreCase.Clear();
            RegexRules.Clear();

            string dictPath = Path.Combine(_pluginDir, "translations.json");
            if (!File.Exists(dictPath))
            {
                Log.LogWarning($"未找到翻译词典文件: {dictPath}");
                return;
            }

            try
            {
                string json = File.ReadAllText(dictPath, Encoding.UTF8);
                var data = JsonConvert.DeserializeObject<TranslationData>(json);
                if (data?.exact != null)
                {
                    foreach (var kv in data.exact)
                    {
                        if (string.IsNullOrEmpty(kv.Key) || string.IsNullOrEmpty(kv.Value)) continue;
                        ExactMap[kv.Key] = kv.Value;
                        string trimmed = kv.Key.Trim();
                        if (!ExactMapIgnoreCase.ContainsKey(trimmed))
                            ExactMapIgnoreCase[trimmed] = kv.Value;
                    }
                }
                if (data?.regex != null)
                {
                    foreach (var rule in data.regex)
                    {
                        if (string.IsNullOrEmpty(rule.pattern) || rule.replace == null) continue;
                        try
                        {
                            rule.compiled = new Regex(rule.pattern, RegexOptions.Compiled | RegexOptions.Singleline);
                            RegexRules.Add(rule);
                        }
                        catch (Exception ex)
                        {
                            Log.LogWarning($"正则规则编译失败 [{rule.pattern}]: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"加载翻译词典失败: {ex}");
            }
        }

        private void InitCjkFonts()
        {
            if (_fontInitialized && CjkTmpFont != null) return;
            _fontInitAttempts++;

            try
            {
                // 1. Legacy UnityEngine.UI.Text OS font
                if (OsCjkFont == null)
                {
                    var fontCandidates = new List<string>();
                    if (!string.IsNullOrWhiteSpace(_cfgPreferredFont.Value))
                        fontCandidates.Add(_cfgPreferredFont.Value);
                    fontCandidates.Add("Microsoft YaHei");
                    fontCandidates.Add("DengXian");
                    fontCandidates.Add("SimHei");
                    fontCandidates.Add("SimSun");

                    OsCjkFont = Font.CreateDynamicFontFromOSFont(fontCandidates.ToArray(), 32);
                    if (OsCjkFont != null)
                        DontDestroyOnLoad(OsCjkFont);
                }

                // 2. Unity 6 TextMeshPro SDF FontAsset directly from system font file path
                if (CjkTmpFont == null)
                {
                    string[] fontFiles = {
                        @"C:\Windows\Fonts\Deng.ttf",
                        @"C:\Windows\Fonts\msyh.ttc",
                        @"C:\Windows\Fonts\simhei.ttf",
                        @"C:\Windows\Fonts\simsun.ttc"
                    };

                    foreach (string fp in fontFiles)
                    {
                        if (!File.Exists(fp)) continue;
                        try
                        {
                            var tmp = TMP_FontAsset.CreateFontAsset(fp, 0, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024);
                            if (tmp != null)
                            {
                                tmp.name = "VoxelProject_CJK_Fallback_SDF";
                                tmp.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                                tmp.isMultiAtlasTexturesEnabled = true;

                                // Verify Chinese glyph rasterization works
                                if (tmp.TryAddCharacters("中文测试设置开始游戏", out _))
                                {
                                    CjkTmpFont = tmp;
                                    DontDestroyOnLoad(CjkTmpFont);
                                    if (CjkTmpFont.material != null)
                                        DontDestroyOnLoad(CjkTmpFont.material);
                                    Log.LogInfo($"TMP 中文字体初始化成功 (文件): {fp}");
                                    break;
                                }
                                else
                                {
                                    Log.LogWarning($"字体加载成功但无法添加中文字符: {fp}");
                                }
                            }
                        }
                        catch (Exception fex)
                        {
                            Log.LogWarning($"尝试加载字体文件 {fp} 失败: {fex.Message}");
                        }
                    }

                    // Fallback: Unity 6 OS family name overload
                    if (CjkTmpFont == null)
                    {
                        string[] families = { "Microsoft YaHei", "DengXian", "SimHei" };
                        foreach (string fam in families)
                        {
                            try
                            {
                                var tmp = TMP_FontAsset.CreateFontAsset(fam, "Regular", 48);
                                if (tmp != null)
                                {
                                    tmp.name = "VoxelProject_CJK_Fallback_SDF";
                                    tmp.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                                    tmp.isMultiAtlasTexturesEnabled = true;
                                    if (tmp.TryAddCharacters("中文测试设置开始游戏", out _))
                                    {
                                        CjkTmpFont = tmp;
                                        DontDestroyOnLoad(CjkTmpFont);
                                        if (CjkTmpFont.material != null)
                                            DontDestroyOnLoad(CjkTmpFont.material);
                                        Log.LogInfo($"TMP 中文字体初始化成功 (OS字体名): {fam}");
                                        break;
                                    }
                                }
                            }
                            catch (Exception fex)
                            {
                                Log.LogWarning($"尝试按字体名加载 {fam} 失败: {fex.Message}");
                            }
                        }
                    }
                }

                if (CjkTmpFont != null)
                {
                    _fontInitialized = true;
                    AttachGlobalTmpFallback();
                }
                else
                {
                    Log.LogWarning($"第 {_fontInitAttempts} 次尝试初始化 TMP 中文字体未成功，将在场景加载后重试。");
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"初始化中文字体异常: {ex}");
            }
        }

        internal static void AttachGlobalTmpFallback()
        {
            if (CjkTmpFont == null) return;
            try
            {
                if (TMP_Settings.fallbackFontAssets == null)
                {
                    var prop = typeof(TMP_Settings).GetField("m_fallbackFontAssets", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (prop != null && TMP_Settings.instance != null)
                        prop.SetValue(TMP_Settings.instance, new List<TMP_FontAsset> { CjkTmpFont });
                }
                else if (!TMP_Settings.fallbackFontAssets.Contains(CjkTmpFont))
                {
                    TMP_Settings.fallbackFontAssets.Add(CjkTmpFont);
                }

                if (TMP_Settings.defaultFontAsset != null)
                    EnsureFontFallback(TMP_Settings.defaultFontAsset);
            }
            catch { }
        }

        internal static bool EnsureFontFallback(TMP_FontAsset fontAsset)
        {
            if (CjkTmpFont == null || fontAsset == null || fontAsset == CjkTmpFont) return false;
            try
            {
                if (fontAsset.fallbackFontAssetTable == null)
                    fontAsset.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (!fontAsset.fallbackFontAssetTable.Contains(CjkTmpFont))
                {
                    fontAsset.fallbackFontAssetTable.Add(CjkTmpFont);
                    return true;
                }
            }
            catch { }
            return false;
        }

        private void ApplyPatches()
        {
            try
            {
                // Hook TMP_Text.text setter
                var tmpTextSetter = AccessTools.PropertySetter(typeof(TMP_Text), "text");
                if (tmpTextSetter != null)
                {
                    _harmony.Patch(tmpTextSetter, prefix: new HarmonyMethod(typeof(TextHooks), nameof(TextHooks.TmpTextSetterPrefix)));
                }

                // Hook TMP_Text.SetText(string, bool)
                var setTextMethod = AccessTools.Method(typeof(TMP_Text), "SetText", new[] { typeof(string), typeof(bool) });
                if (setTextMethod != null)
                {
                    _harmony.Patch(setTextMethod, prefix: new HarmonyMethod(typeof(TextHooks), nameof(TextHooks.TmpSetTextPrefix)));
                }

                // Hook UnityEngine.UI.Text.text setter
                var uiTextSetter = AccessTools.PropertySetter(typeof(Text), "text");
                if (uiTextSetter != null)
                {
                    _harmony.Patch(uiTextSetter, prefix: new HarmonyMethod(typeof(TextHooks), nameof(TextHooks.UiTextSetterPrefix)));
                }

                // Hook TMP_Dropdown.RefreshShownValue
                var tmpDropRefresh = AccessTools.Method(typeof(TMP_Dropdown), "RefreshShownValue");
                if (tmpDropRefresh != null)
                {
                    _harmony.Patch(tmpDropRefresh, prefix: new HarmonyMethod(typeof(TextHooks), nameof(TextHooks.TmpDropdownRefreshPrefix)));
                }

                // Hook UnityEngine.UI.Dropdown.RefreshShownValue
                var uiDropRefresh = AccessTools.Method(typeof(Dropdown), "RefreshShownValue");
                if (uiDropRefresh != null)
                {
                    _harmony.Patch(uiDropRefresh, prefix: new HarmonyMethod(typeof(TextHooks), nameof(TextHooks.UiDropdownRefreshPrefix)));
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"Harmony Hook 挂载失败: {ex}");
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!_fontInitialized || CjkTmpFont == null)
                InitCjkFonts();
            AttachGlobalTmpFallback();
            ScanAndTranslateAll();
            _nextScanTime = Time.unscaledTime + 1.0f;
        }

        private void Update()
        {
            if (!_cfgEnabled.Value) return;

            float now = Time.unscaledTime;
            if (now >= _nextScanTime)
            {
                _nextScanTime = now + 2.0f;
                if ((!_fontInitialized || CjkTmpFont == null) && _fontInitAttempts < 5)
                    InitCjkFonts();
                ScanAndTranslateAll();
            }

            if (_untranslatedDirty && now >= _nextDumpTime)
            {
                _nextDumpTime = now + 10.0f;
                FlushUntranslated();
            }
        }

        internal static void ScanAndTranslateAll()
        {
            if (_isTranslating) return;
            _isTranslating = true;
            try
            {
                AttachGlobalTmpFallback();

                var tmpTexts = Resources.FindObjectsOfTypeAll<TMP_Text>();
                for (int i = 0; i < tmpTexts.Length; i++)
                {
                    var t = tmpTexts[i];
                    if (t == null || !t.gameObject.scene.IsValid()) continue;
                    string orig = t.text;
                    if (string.IsNullOrEmpty(orig)) continue;
                    if (TryTranslate(orig, out string translated))
                    {
                        EnsureFontFallback(t.font);
                        t.text = translated;
                        t.ForceMeshUpdate();
                    }
                    else if (ContainsCjk(orig))
                    {
                        if (EnsureFontFallback(t.font))
                            t.ForceMeshUpdate();
                    }
                }

                var uiTexts = Resources.FindObjectsOfTypeAll<Text>();
                for (int i = 0; i < uiTexts.Length; i++)
                {
                    var t = uiTexts[i];
                    if (t == null || !t.gameObject.scene.IsValid()) continue;
                    string orig = t.text;
                    if (string.IsNullOrEmpty(orig)) continue;
                    if (TryTranslate(orig, out string translated))
                    {
                        EnsureUiFont(t);
                        t.text = translated;
                    }
                    else if (ContainsCjk(orig))
                    {
                        EnsureUiFont(t);
                    }
                }

                var tmpDropdowns = Resources.FindObjectsOfTypeAll<TMP_Dropdown>();
                for (int i = 0; i < tmpDropdowns.Length; i++)
                {
                    var d = tmpDropdowns[i];
                    if (d == null || !d.gameObject.scene.IsValid() || d.options == null) continue;
                    bool changed = false;
                    for (int j = 0; j < d.options.Count; j++)
                    {
                        if (d.options[j] != null && TryTranslate(d.options[j].text, out string tr))
                        {
                            d.options[j].text = tr;
                            changed = true;
                        }
                    }
                    if (changed && d.captionText != null && d.value >= 0 && d.value < d.options.Count)
                    {
                        EnsureFontFallback(d.captionText.font);
                        d.captionText.text = d.options[d.value].text;
                    }
                }

                var uiDropdowns = Resources.FindObjectsOfTypeAll<Dropdown>();
                for (int i = 0; i < uiDropdowns.Length; i++)
                {
                    var d = uiDropdowns[i];
                    if (d == null || !d.gameObject.scene.IsValid() || d.options == null) continue;
                    bool changed = false;
                    for (int j = 0; j < d.options.Count; j++)
                    {
                        if (d.options[j] != null && TryTranslate(d.options[j].text, out string tr))
                        {
                            d.options[j].text = tr;
                            changed = true;
                        }
                    }
                    if (changed && d.captionText != null && d.value >= 0 && d.value < d.options.Count)
                    {
                        EnsureUiFont(d.captionText);
                        d.captionText.text = d.options[d.value].text;
                    }
                }
            }
            catch (Exception ex)
            {
                Log?.LogDebug($"ScanAndTranslateAll 异常: {ex.Message}");
            }
            finally
            {
                _isTranslating = false;
            }
        }

        internal static void EnsureUiFont(Text uiText)
        {
            if (uiText == null || OsCjkFont == null) return;
            try
            {
                if (uiText.font == null || !uiText.font.HasCharacter('中'))
                {
                    uiText.font = OsCjkFont;
                }
            }
            catch { }
        }

        internal static bool ContainsCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 0x4E00 && c <= 0x9FFF) return true;
            }
            return false;
        }

        private static bool HasAsciiLetter(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) return true;
            }
            return false;
        }

        internal static bool TryTranslate(string input, out string output)
        {
            output = input;
            if (string.IsNullOrEmpty(input)) return false;
            if (ContainsCjk(input)) return false;
            if (!HasAsciiLetter(input)) return false;

            // 1. Exact match
            if (ExactMap.TryGetValue(input, out string exactHit))
            {
                output = exactHit;
                return true;
            }

            // Normalize CRLF -> LF
            string normalized = input.IndexOf('\r') >= 0 ? input.Replace("\r\n", "\n").Replace("\r", "\n") : input;
            if (normalized != input && ExactMap.TryGetValue(normalized, out exactHit))
            {
                output = exactHit;
                return true;
            }

            // 2. Trimmed exact / case-insensitive match (preserving leading/trailing whitespace)
            string trimmed = normalized.Trim();
            if (trimmed.Length > 0)
            {
                if (ExactMap.TryGetValue(trimmed, out string trimHit) || ExactMapIgnoreCase.TryGetValue(trimmed, out trimHit))
                {
                    int start = normalized.IndexOf(trimmed, StringComparison.Ordinal);
                    string prefix = start > 0 ? normalized.Substring(0, start) : "";
                    string suffix = (start + trimmed.Length < normalized.Length) ? normalized.Substring(start + trimmed.Length) : "";
                    output = prefix + trimHit + suffix;
                    return true;
                }
            }

            // 3. Regex rules
            for (int i = 0; i < RegexRules.Count; i++)
            {
                var rule = RegexRules[i];
                if (rule.compiled.IsMatch(normalized))
                {
                    string replaced = rule.compiled.Replace(normalized, rule.replace);
                    if (replaced != normalized)
                    {
                        output = replaced;
                        return true;
                    }
                }
            }

            // Record untranslated string for easy future additions
            if (_cfgDumpUntranslated != null && _cfgDumpUntranslated.Value && trimmed.Length >= 2 && trimmed.Length <= 240)
            {
                if (UntranslatedLogged.Add(trimmed))
                    _untranslatedDirty = true;
            }

            return false;
        }

        private static void FlushUntranslated()
        {
            if (!_untranslatedDirty || string.IsNullOrEmpty(_untranslatedPath)) return;
            try
            {
                var list = new List<string>(UntranslatedLogged);
                list.Sort(StringComparer.Ordinal);
                File.WriteAllLines(_untranslatedPath, list, Encoding.UTF8);
                _untranslatedDirty = false;
            }
            catch { }
        }
    }

    internal static class TextHooks
    {
        internal static void TmpTextSetterPrefix(TMP_Text __instance, ref string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            if (VoxelProjectChinesePlugin.TryTranslate(value, out string translated))
            {
                VoxelProjectChinesePlugin.EnsureFontFallback(__instance.font);
                value = translated;
            }
            else if (VoxelProjectChinesePlugin.ContainsCjk(value))
            {
                VoxelProjectChinesePlugin.EnsureFontFallback(__instance.font);
            }
        }

        internal static void TmpSetTextPrefix(TMP_Text __instance, ref string sourceText)
        {
            if (string.IsNullOrEmpty(sourceText)) return;
            if (VoxelProjectChinesePlugin.TryTranslate(sourceText, out string translated))
            {
                VoxelProjectChinesePlugin.EnsureFontFallback(__instance.font);
                sourceText = translated;
            }
            else if (VoxelProjectChinesePlugin.ContainsCjk(sourceText))
            {
                VoxelProjectChinesePlugin.EnsureFontFallback(__instance.font);
            }
        }

        internal static void UiTextSetterPrefix(Text __instance, ref string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            if (VoxelProjectChinesePlugin.TryTranslate(value, out string translated))
            {
                VoxelProjectChinesePlugin.EnsureUiFont(__instance);
                value = translated;
            }
            else if (VoxelProjectChinesePlugin.ContainsCjk(value))
            {
                VoxelProjectChinesePlugin.EnsureUiFont(__instance);
            }
        }

        internal static void TmpDropdownRefreshPrefix(TMP_Dropdown __instance)
        {
            if (__instance == null || __instance.options == null) return;
            for (int i = 0; i < __instance.options.Count; i++)
            {
                var opt = __instance.options[i];
                if (opt != null && VoxelProjectChinesePlugin.TryTranslate(opt.text, out string tr))
                {
                    opt.text = tr;
                }
            }
            if (__instance.captionText != null)
                VoxelProjectChinesePlugin.EnsureFontFallback(__instance.captionText.font);
            if (__instance.itemText != null)
                VoxelProjectChinesePlugin.EnsureFontFallback(__instance.itemText.font);
        }

        internal static void UiDropdownRefreshPrefix(Dropdown __instance)
        {
            if (__instance == null || __instance.options == null) return;
            for (int i = 0; i < __instance.options.Count; i++)
            {
                var opt = __instance.options[i];
                if (opt != null && VoxelProjectChinesePlugin.TryTranslate(opt.text, out string tr))
                {
                    opt.text = tr;
                }
            }
            if (__instance.captionText != null)
                VoxelProjectChinesePlugin.EnsureUiFont(__instance.captionText);
            if (__instance.itemText != null)
                VoxelProjectChinesePlugin.EnsureUiFont(__instance.itemText);
        }
    }
}
