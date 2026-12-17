using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace SixLauncher
{
    internal static class Localization
    {
        public const string SystemPreference = "";
        private static readonly string[] Supported = { "en", "fr", "es", "pt-BR", "zh-Hans", "ar" };
        private static readonly string[] Preferences = { "", "en", "fr", "es", "pt-BR", "zh-Hans", "ar" };
        private static readonly Dictionary<string, string> NativeNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "en", "English" },
            { "fr", "Français" },
            { "es", "Español" },
            { "pt-BR", "Português (Brasil)" },
            { "zh-Hans", "简体中文" },
            { "ar", "العربية" }
        };
        private static Dictionary<string, string> english;
        private static Dictionary<string, string> current;
        private static string currentCode = "en";
        private static CultureInfo currentCulture = CultureInfo.InvariantCulture;

        public static string CurrentCode { get { return currentCode; } }
        public static CultureInfo Culture { get { return currentCulture; } }
        public static bool IsRightToLeft { get { return currentCode == "ar"; } }
        public static bool UsesComplexScript { get { return currentCode == "ar" || currentCode == "zh-Hans"; } }
        public static string[] PreferenceCodes { get { return (string[])Preferences.Clone(); } }
        public static string[] SupportedCodes { get { return (string[])Supported.Clone(); } }
        public static string CurrentNativeName { get { return NativeName(currentCode); } }

        public static string NativeName(string code)
        {
            string canonical = NormalizeCode(code);
            if (canonical != null && NativeNames.ContainsKey(canonical)) return NativeNames[canonical];
            return NativeNames["en"];
        }

        public static string NormalizeCode(string code)
        {
            if (String.IsNullOrWhiteSpace(code)) return null;
            string value = code.Trim().Replace('_', '-').ToLowerInvariant();
            if (value == "system" || value == "auto") return SystemPreference;
            if (value.StartsWith("en", StringComparison.Ordinal)) return "en";
            if (value.StartsWith("fr", StringComparison.Ordinal)) return "fr";
            if (value.StartsWith("es", StringComparison.Ordinal)) return "es";
            if (value.StartsWith("pt", StringComparison.Ordinal)) return "pt-BR";
            if (value.StartsWith("zh", StringComparison.Ordinal)) return "zh-Hans";
            if (value.StartsWith("ar", StringComparison.Ordinal)) return "ar";
            return null;
        }

        public static string PreferenceCode(string saved)
        {
            if (String.IsNullOrWhiteSpace(saved)) return SystemPreference;
            string code = NormalizeCode(saved);
            return code == null ? "en" : code;
        }

        public static string DetectSystemLanguage()
        {
            try
            {
                CultureInfo ui = CultureInfo.CurrentUICulture;
                string code = NormalizeCode(ui.Name);
                if (code == null || code.Length == 0) code = NormalizeCode(ui.TwoLetterISOLanguageName);
                if (code == null || code.Length == 0) code = NormalizeCode(CultureInfo.InstalledUICulture.Name);
                return String.IsNullOrEmpty(code) ? "en" : code;
            }
            catch (Exception)
            {
                return "en";
            }
        }

        public static string ResolveCode(string saved)
        {
            if (String.IsNullOrWhiteSpace(saved) || String.Equals(saved.Trim(), "system", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(saved.Trim(), "auto", StringComparison.OrdinalIgnoreCase)) return DetectSystemLanguage();
            string code = NormalizeCode(saved);
            return String.IsNullOrEmpty(code) ? "en" : code;
        }

        public static void Use(string saved)
        {
            string code = ResolveCode(saved);
            if (!IsSupportedCode(code)) code = "en";
            if (english == null) english = Load("en");
            Dictionary<string, string> selected = code == "en" ? english : Load(code);
            var merged = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in english) merged[pair.Key] = pair.Value;
            foreach (KeyValuePair<string, string> pair in selected) merged[pair.Key] = pair.Value;
            currentCode = code;
            current = merged;
            currentCulture = CultureFor(code);
        }

        private static readonly Lazy<Dictionary<string, string>> ProfileKeys = new(BuildProfileKeys);

        private static Dictionary<string, string> BuildProfileKeys()
        {
            var keys = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string code in Supported)
            {
                var labels = Load(code);
                foreach (string preset in new[] { "current", "balanced", "smooth", "details", "recommended" })
                {
                    string key = "profile.default." + preset;
                    if (labels.TryGetValue(key, out string label)) keys[label] = key;
                }
            }
            return keys;
        }

        public static string ProfileName(string name)
        {
            return name != null && ProfileKeys.Value.TryGetValue(name, out string key) ? T(key) : name;
        }

        public static string LanguageLabel(string preference)
        {
            string code = PreferenceCode(preference);
            if (code == SystemPreference) return Format("language.systemWithLanguage", CurrentNativeName);
            return NativeName(code);
        }

        public static string T(string key, string fallback = null)
        {
            if (current == null) Use(null);
            string value;
            if (current != null && current.TryGetValue(key, out value) && !String.IsNullOrEmpty(value)) return value;
            if (english != null && english.TryGetValue(key, out value) && !String.IsNullOrEmpty(value)) return value;
            return fallback == null ? key : fallback;
        }

        public static string Format(string key, params object[] args)
        {
            return FormatWith(key, T(key), args);
        }

        public static string FormatWith(string key, string fallback, params object[] args)
        {
            string pattern = T(key, fallback);
            try
            {
                return String.Format(currentCulture ?? CultureInfo.CurrentCulture, pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        public static string Choice(string settingKey, string value, string fallback)
        {
            string normalized = NormalizeValue(value);
            string key = "setting." + settingKey + ".choice." + normalized;
            string result;
            if (TryGet(key, out result)) return result;
            key = "choice." + normalized;
            if (TryGet(key, out result)) return result;
            return String.IsNullOrEmpty(fallback) ? value : fallback;
        }

        public static string FormatDate(DateTime value)
        {
            return value.ToString("g", currentCulture ?? CultureInfo.CurrentCulture);
        }

        public static string FormatNumber(double value, string format = null)
        {
            return format == null ? value.ToString(currentCulture ?? CultureInfo.CurrentCulture) : value.ToString(format, currentCulture ?? CultureInfo.CurrentCulture);
        }

        public static List<string> ValidateResources()
        {
            var errors = new List<string>();
            Dictionary<string, string> baseline = Load("en");
            if (baseline.Count == 0) errors.Add("en: resource catalog is empty");
            foreach (string code in Supported)
            {
                Dictionary<string, string> values = Load(code);
                if (values.Count == 0) errors.Add(code + ": resource catalog is empty");
                foreach (string key in baseline.Keys)
                {
                    string value;
                    if (!values.TryGetValue(key, out value) || String.IsNullOrEmpty(value))
                        errors.Add(code + ": missing key " + key);
                }
                foreach (string key in values.Keys)
                {
                    if (!baseline.ContainsKey(key)) errors.Add(code + ": unexpected key " + key);
                }
            }
            return errors;
        }

        private static bool TryGet(string key, out string value)
        {
            if (current == null) Use(null);
            if (current != null && current.TryGetValue(key, out value) && !String.IsNullOrEmpty(value)) return true;
            if (english != null && english.TryGetValue(key, out value) && !String.IsNullOrEmpty(value)) return true;
            value = null;
            return false;
        }

        private static string NormalizeValue(string value)
        {
            return (value ?? "").Trim().ToLowerInvariant();
        }

        private static bool IsSupportedCode(string code)
        {
            foreach (string item in Supported) if (String.Equals(item, code, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static CultureInfo CultureFor(string code)
        {
            string cultureName;
            switch (code)
            {
                case "fr": cultureName = "fr-FR"; break;
                case "es": cultureName = "es-ES"; break;
                case "pt-BR": cultureName = "pt-BR"; break;
                case "zh-Hans": cultureName = "zh-CN"; break;
                case "ar": cultureName = "ar-SA"; break;
                default: cultureName = "en-US"; break;
            }
            try { return CultureInfo.GetCultureInfo(cultureName); }
            catch (Exception) { return CultureInfo.InvariantCulture; }
        }

        private static Dictionary<string, string> Load(string code)
        {
            var empty = new Dictionary<string, string>(StringComparer.Ordinal);
            string resourceName = "SixLauncher.Locales." + code + ".json";
            Stream stream = null;
            try
            {
                stream = typeof(Localization).Assembly.GetManifestResourceStream(resourceName);
                if (stream == null) return empty;
                string text;
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true), true))
                {
                    stream = null;
                    text = reader.ReadToEnd();
                }
                Dictionary<string, string> parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(text);
                return parsed ?? empty;
            }
            catch (Exception)
            {
                return empty;
            }
            finally
            {
                if (stream != null) stream.Dispose();
            }
        }
    }
}
