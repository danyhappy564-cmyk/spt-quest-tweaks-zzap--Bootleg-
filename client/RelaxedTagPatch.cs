using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using EFT;
using EFT.Quests;
using HarmonyLib;

namespace QuestTweaksLive
{
    /// <summary>
    /// Appends "[퀘스트 완화됨: ...]" to relaxed objectives at display time, in two places:
    /// 1. LocalizationManager.TryGetLocalization — every "id".Localized() lookup ends here, so normal
    ///    quest objectives are tagged even if the texts sent with the quest list lack the server-side tag.
    /// 2. Condition.FormattedDescription overrides — repeatable (daily/weekly) objectives use
    ///    DynamicLocale, i.e. the game builds their text itself without looking up the objective id.
    /// The tag uses TextMeshPro rich text. Mods that draw objectives with the legacy uGUI Text
    /// (e.g. DrakiaXYZ QuestTracker) read "&lt;size=90%&gt;" as 90 pixels, so LegacyTextPrefix rewrites
    /// the tag for them.
    /// </summary>
    internal static class RelaxedTagPatch
    {
        private const string TagLocale = "kr";
        private const string Marker = "[퀘스트 완화됨";

        // objective id -> "부위 무관 · 목표 5→3"; replaced as a whole, never mutated
        public static volatile Dictionary<string, string> Tags = new Dictionary<string, string>();

        // TextMeshPro rich-text color for the tag, e.g. "#FF4040"; empty = no color
        public static volatile string ColorHex = "#FF4040";

        // put the tag on its own line under the objective text
        public static volatile bool NewLine = true;

        // TextMeshPro size of the tag in percent; 100 = same as the objective text
        public static volatile int SizePercent = 90;

        // horizontal position of the tag line (only when NewLine is on); null = left, the default
        public static volatile string Align;

        public static void Apply(Harmony harmony, ManualLogSource log)
        {
            var self = typeof(RelaxedTagPatch);
            Patch(harmony, log, "quest texts", AccessTools.Method(typeof(LocalizationManager), nameof(LocalizationManager.TryGetLocalization)),
                postfix: new HarmonyMethod(self, nameof(LocalizationPostfix)));

            // the objective types daily/weekly quests are made of; each builds its own text
            foreach (var type in new[] { typeof(ConditionCounterCreator), typeof(ConditionHandoverItem), typeof(ConditionFindItem) })
            {
                Patch(harmony, log, type.Name, AccessTools.DeclaredPropertyGetter(type, nameof(Condition.FormattedDescription)),
                    postfix: new HarmonyMethod(self, nameof(DescriptionPostfix)));
            }

            Patch(harmony, log, "legacy text", AccessTools.PropertySetter(typeof(UnityEngine.UI.Text), nameof(UnityEngine.UI.Text.text)),
                prefix: new HarmonyMethod(self, nameof(LegacyTextPrefix)));
        }

        // one missing target must not take the other tags down
        private static void Patch(Harmony harmony, ManualLogSource log, string what, System.Reflection.MethodBase target,
            HarmonyMethod prefix = null, HarmonyMethod postfix = null)
        {
            try
            {
                if (target == null) throw new MissingMethodException(what);
                harmony.Patch(target, prefix, postfix);
            }
            catch (Exception ex)
            {
                log.LogError($"relaxed-tag patch failed ({what}): {ex.Message}");
            }
        }

        private static void LocalizationPostfix(string id, string locale, ref string localizedValue, bool __result)
        {
            if (!__result || locale != TagLocale || id == null)
            {
                return;
            }
            localizedValue = Decorate(id, localizedValue);
        }

        private static void DescriptionPostfix(Condition __instance, ref string __result)
        {
            if (__instance == null || !IsKorean())
            {
                return;
            }
            __result = Decorate(__instance.id.ToString(), __result);
        }

        private static readonly Regex PercentSize = new Regex(@"<size=(\d+)%>", RegexOptions.Compiled);
        private static readonly Regex AlignTag = new Regex(@"</?align(=[^>]*)?>", RegexOptions.Compiled);
        private static readonly Regex AnyTag = new Regex(@"</?(size|color|align)(=[^>]*)?>", RegexOptions.Compiled);

        // Legacy uGUI Text only knows <size=pixels> and has no <align>: turn "<size=90%>" into pixels
        // of this component's font size and drop <align>, otherwise the tag is drawn huge / as raw text.
        private static void LegacyTextPrefix(UnityEngine.UI.Text __instance, ref string value)
        {
            if (value == null || value.IndexOf(Marker, StringComparison.Ordinal) < 0 || __instance == null)
            {
                return;
            }

            if (!__instance.supportRichText)
            {
                value = AnyTag.Replace(value, "");
                return;
            }

            var fontSize = __instance.fontSize;
            value = AlignTag.Replace(value, "");
            value = PercentSize.Replace(value, m =>
            {
                var pixels = Math.Max(1, (int)Math.Round(fontSize * int.Parse(m.Groups[1].Value) / 100.0));
                return "<size=" + pixels + ">";
            });
        }

        private static bool IsKorean()
        {
            try
            {
                return LocalizationManager.Instance.Culture == TagLocale;
            }
            catch
            {
                return false;
            }
        }

        private static string Decorate(string id, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            var tags = Tags;
            if (tags.Count == 0 || !tags.TryGetValue(id, out var label))
            {
                return text;
            }

            // the server may already have put a plain tag at the end of the locale text: replace it
            var serverTag = text.IndexOf(" " + Marker, StringComparison.Ordinal);
            if (serverTag >= 0)
            {
                text = text.Substring(0, serverTag);
            }
            else if (text.Contains(Marker))
            {
                return text; // already decorated (e.g. base getter went through the locale patch)
            }

            var tag = Marker + ": " + label + "]";
            var color = ColorHex;
            if (!string.IsNullOrEmpty(color))
            {
                tag = "<color=" + color + ">" + tag + "</color>";
            }
            var size = SizePercent;
            if (size != 100)
            {
                tag = "<size=" + size + "%>" + tag + "</size>";
            }
            if (!NewLine)
            {
                return text + " " + tag;
            }

            // <align> applies to the line it starts on, so only the tag line moves
            var align = Align;
            return string.IsNullOrEmpty(align)
                ? text + "\n" + tag
                : text + "\n<align=" + align + ">" + tag + "</align>";
        }
    }
}
