using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
#if NETFRAMEWORK
using System.Web.Script.Serialization;
#else
using System.Text.Json;
#endif

namespace SixLauncher
{
    internal sealed class NativeSettingEntry
    {
        public string Key;
        public string NativeKey;
        public string Label;
        public string Help;
        public string File;
        public string Section;
        public string DefaultValue;
        public bool FreeText;
        public bool AllowCustom;
        public bool Restart;
        public bool Untested;
        public readonly List<KeyValuePair<string, string>> Choices = new List<KeyValuePair<string, string>>();
    }

    // Derives the editable catalogue from the files supplied with the installed engine.
    // This keeps built-in launcher options, imported builds and user-edited keys in sync.
    internal static class NativeCatalog
    {
        private static readonly Regex Assignment = new Regex(
            @"^[ \t]*(?<key>[A-Za-z_][\w.-]*)[ \t]*=[ \t]*(?<value>.*?)(?:[;#].*)?$",
            RegexOptions.CultureInvariant);
        private static readonly Regex ValuesLine = new Regex(
            @"Values(?:\s*:|\s+are)\s*(?<values>.+?)(?:\.(?:\s|$)|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, Tuple<string, List<NativeSettingEntry>>> Cache =
            new Dictionary<string, Tuple<string, List<NativeSettingEntry>>>(StringComparer.OrdinalIgnoreCase);

        public static List<NativeSettingEntry> Read(LarpPackage package)
        {
            if (package == null || package.IsVodka) return new List<NativeSettingEntry>();
            string root = Path.GetFullPath(package.Root);
            string settings = SettingsFile(package);
            string signature = Signature(root, package.IsLarpCity, settings);
            lock (Cache)
            {
                Tuple<string, List<NativeSettingEntry>> cached;
                if (Cache.TryGetValue(root, out cached) && cached.Item1 == signature) return cached.Item2;
            }
            var entries = Build(package);
            lock (Cache) Cache[root] = Tuple.Create(signature, entries);
            return entries;
        }

        public static NativeSettingEntry Find(LarpPackage package, string key)
        {
            return Read(package).FirstOrDefault(item => String.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase));
        }

        public static string SettingsFile(LarpPackage package)
        {
            string data = Path.Combine(package.Root, "data");
            string preferred = Path.Combine(data, "7952987A", "settings.ini");
            if (File.Exists(preferred)) return Relative(package.Root, preferred);
            if (Directory.Exists(data))
            {
                string found = Directory.GetDirectories(data)
                    .Select(directory => Path.Combine(directory, "settings.ini"))
                    .FirstOrDefault(File.Exists);
                if (found != null) return Relative(package.Root, found);
            }
            return @"data\7952987A\settings.ini";
        }

        private static List<NativeSettingEntry> Build(LarpPackage package)
        {
            var map = new Dictionary<string, NativeSettingEntry>(StringComparer.OrdinalIgnoreCase);
            string settings = SettingsFile(package);
            foreach (NativeSettingEntry entry in ReadIniSchema(Path.Combine(package.Root, settings), settings, false))
                map[entry.Key] = entry;
            if (File.Exists(Path.Combine(package.Root, "options.ini")))
            {
                foreach (NativeSettingEntry entry in ReadIniSchema(Path.Combine(package.Root, "options.ini"), "options.ini", false))
                    if (!map.ContainsKey(entry.Key)) map[entry.Key] = entry;
            }
            if (!package.IsLarpCity && File.Exists(Path.Combine(package.Root, "bin", "launcher-options.json")))
            {
                foreach (NativeSettingEntry entry in ReadJsonSchema(package, map))
                {
                    NativeSettingEntry previous;
                    if (map.TryGetValue(entry.Key, out previous))
                    {
                        entry.Section = entry.Section ?? previous.Section;
                        entry.Untested = entry.Untested || previous.Untested;
                    }
                    map[entry.Key] = entry;
                }
            }
            if (package.IsLarpCity)
            {
                string controls = Path.Combine(package.Root, "controls.ini");
                string template = Path.Combine(package.Root, "controls.example.ini");
                string source = File.Exists(controls) ? controls : template;
                if (File.Exists(source))
                {
                    foreach (NativeSettingEntry entry in ReadIniSchema(source, "controls.ini", true))
                        map[entry.Key] = entry;
                }
                string style = Path.Combine(package.Root, settings.Replace("settings.ini", "menu_style.ini"));
                if (File.Exists(style))
                {
                    foreach (NativeSettingEntry entry in ReadIniSchema(style,
                        Relative(package.Root, style), false))
                    {
                        if (entry.Key == "display_mode") AddChoices(entry, "borderless", "windowed");
                        else if (entry.Key == "recommend_prompt") AddChoices(entry, "done", "pending");
                        entry.FreeText = entry.Choices.Count == 0;
                        map[entry.Key] = entry;
                    }
                }
            }
            AddKnownEntries(map, package);
            return map.Values.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void AddKnownEntries(Dictionary<string, NativeSettingEntry> map, LarpPackage package)
        {
            if (!package.IsLarpCity)
            {
                AddKnown(map, "audio_gain", "Gain audio", "Gain audio de 0 à 4 ; default conserve la valeur du jeu.",
                    null, "options.ini", "default", true, false);
                AddChoicesEntry(map, "audio_reverb", "Réverbération audio", "Active ou coupe la réverbération audio.",
                    "options.ini", "default", "default", "off", "on");
                AddChoicesEntry(map, "byte_views", "Vues d’octets", "Correctif expérimental de traduction des shaders.",
                    "options.ini", "default", "default", "off", "on");
                AddKnown(map, "shader_replace", "Remplacement de shaders", "Liste ou activateur de remplacement des shaders.",
                    null, "options.ini", "default", true, false);
                AddChoicesEntry(map, "mesh_counts", "Comptage des maillages", "Option de diagnostic des compteurs de maillages.",
                    "options.ini", "default", "default", "off", "on");
            }
            AddKnown(map, "advanced", "Variables avancées", "Paires NAME=VALUE séparées par des points-virgules, transmises comme LARP_NAME au lancement.",
                @"launcher.ini", null, "", true, false);
            AddKnown(map, "cache_dir", "Dossier du cache", "Déplace le cache des shaders vers un autre dossier.",
                @"launcher.ini", null, "", true, false);
            foreach (string key in new[] { "leave_out", "heap_nonuniform", "no_live_quads", "amd_leave_out" })
            {
                NativeSettingEntry entry;
                if (map.TryGetValue(key, out entry))
                {
                    entry.FreeText = true;
                    entry.DefaultValue = key == "leave_out" ? "none" : "default";
                    if (entry.Section == null) entry.Section = null;
                }
            }
            foreach (string key in new[] { "defer_discards", "fg_record", "fg_car_fix", "fg_edge_fix" })
            {
                NativeSettingEntry entry;
                if (map.TryGetValue(key, out entry) && entry.Choices.Count == 0)
                {
                    AddChoices(entry, "off", "on");
                    entry.FreeText = false;
                }
            }
            NativeSettingEntry priority;
            if (map.TryGetValue("record_priority", out priority) && priority.Choices.Count == 0)
            {
                AddChoices(priority, "on", "off", "all", "key");
                priority.FreeText = false;
            }
            NativeSettingEntry join;
            if (map.TryGetValue("join_wake", out join) && join.Choices.Count == 0)
            {
                AddChoices(join, "off", "on", "all", "report");
                join.FreeText = false;
            }
        }

        private static void AddKnown(Dictionary<string, NativeSettingEntry> map, string key, string label, string help,
            string file, string section, string defaultValue, bool freeText, bool allowCustom)
        {
            if (map.ContainsKey(key)) return;
            map[key] = new NativeSettingEntry
            {
                Key = key, Label = label, Help = help, File = file ?? @"options.ini", Section = section,
                DefaultValue = defaultValue, FreeText = freeText, AllowCustom = allowCustom
            };
        }

        private static void AddChoicesEntry(Dictionary<string, NativeSettingEntry> map, string key, string label,
            string help, string file, string defaultValue, params string[] choices)
        {
            if (map.ContainsKey(key)) return;
            var entry = new NativeSettingEntry
            {
                Key = key, Label = label, Help = help, File = file, DefaultValue = defaultValue, FreeText = false
            };
            AddChoices(entry, choices);
            map[key] = entry;
        }

        private static List<NativeSettingEntry> ReadIniSchema(string path, string relativeFile, bool controls)
        {
            var result = new List<NativeSettingEntry>();
            if (!File.Exists(path)) return result;
            string[] lines;
            try { lines = File.ReadAllLines(path, Encoding.UTF8); }
            catch (Exception) { return result; }
            string section = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
                {
                    section = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    continue;
                }
                Match match = Assignment.Match(lines[i]);
                if (!match.Success) continue;
                string key = match.Groups["key"].Value;
                string current = match.Groups["value"].Value.Trim();
                var comments = new List<string>();
                for (int j = i - 1; j >= 0; j--)
                {
                    string above = lines[j].Trim();
                    if (!above.StartsWith(";", StringComparison.Ordinal) && !above.StartsWith("#", StringComparison.Ordinal)) break;
                    comments.Insert(0, above.TrimStart(';', '#', ' '));
                }
                string help = String.Join(" ", comments.ToArray()).Trim();
                var entry = new NativeSettingEntry
                {
                    Key = key, Label = LabelFrom(key, comments), Help = help,
                    File = relativeFile.Replace('/', '\\'), Section = section,
                    Untested = String.Equals(section, "untested", StringComparison.OrdinalIgnoreCase)
                };
                string choicesText;
                if (TryChoices(help, out choicesText))
                    foreach (string value in SplitChoices(choicesText)) AddChoice(entry, value, null);
                if (controls)
                {
                    entry.File = "controls.ini";
                    AddControlChoices(entry);
                    if (key == "profile")
                    {
                        entry.Key = "controls_profile";
                        entry.NativeKey = "profile";
                        entry.Label = "Profil de commandes";
                    }
                }
                entry.FreeText = entry.Choices.Count == 0;
                entry.AllowCustom = entry.FreeText;
                if (entry.Choices.Count > 0)
                {
                    var preferred = entry.Choices.FirstOrDefault(item => String.Equals(item.Key, "default", StringComparison.OrdinalIgnoreCase));
                    entry.DefaultValue = preferred.Key ?? entry.Choices[0].Key;
                }
                else entry.DefaultValue = "";
                if (controls && entry.Choices.Count > 0 && entry.Choices.Any(item => item.Key == current))
                    entry.DefaultValue = current;
                result.Add(entry);
            }
            return result;
        }

        private static void AddControlChoices(NativeSettingEntry entry)
        {
            string key = entry.Key.ToLowerInvariant();
            if (entry.Choices.Count != 0) return;
            if (key == "profile") AddChoices(entry, "classic", "modern", "custom");
            else if (key == "invert_y" || key == "wheel_invert" || key == "keyboard_driving" ||
                     key == "lmb_melee" || key == "flight_mouse" || entry.Help.IndexOf("0 =", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     entry.Help.IndexOf("1 =", StringComparison.OrdinalIgnoreCase) >= 0)
                if (key != "sensitivity" && key != "ads_sensitivity" && key != "walk_scale" && key != "stick_drag_range")
                    AddChoices(entry, "0", "1");
        }

        private static void AddChoices(NativeSettingEntry entry, params string[] values)
        {
            entry.Choices.Clear();
            foreach (string value in values) AddChoice(entry, value, null);
        }

        private static void AddChoice(NativeSettingEntry entry, string value, string label)
        {
            value = (value ?? "").Trim();
            if (value.Length == 0) return;
            if (entry.Choices.Any(item => String.Equals(item.Key, value, StringComparison.OrdinalIgnoreCase))) return;
            entry.Choices.Add(new KeyValuePair<string, string>(value, label ?? value));
        }

        private static List<NativeSettingEntry> ReadJsonSchema(LarpPackage package,
            Dictionary<string, NativeSettingEntry> iniEntries)
        {
            string path = Path.Combine(package.Root, "bin", "launcher-options.json");
            var result = new List<NativeSettingEntry>();
            object parsed;
            try { parsed = ParseJson(File.ReadAllText(path, Encoding.UTF8)); }
            catch (Exception) { return result; }
            var root = parsed as Dictionary<string, object>;
            if (root == null) return result;
            var tabs = GetList(root, "tabs");
            var byKey = new Dictionary<string, NativeSettingEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (object tabValue in tabs)
            {
                var tab = tabValue as Dictionary<string, object>;
                if (tab == null) continue;
                bool hidden = GetBool(tab, "hidden");
                foreach (object sectionValue in GetList(tab, "sections"))
                {
                    var section = sectionValue as Dictionary<string, object>;
                    if (section == null) continue;
                    foreach (object rowValue in GetList(section, "rows"))
                    {
                        var row = rowValue as Dictionary<string, object>;
                        if (row == null) continue;
                        string key = GetString(row, "k");
                        if (key.Length == 0) continue;
                        string source = GetString(row, "src");
                        string file = source == "controls" ? "controls.ini" : source == "launcher" ? "launcher.ini" :
                            source == "options" ? "options.ini" : SettingsFile(package);
                        NativeSettingEntry ini;
                        iniEntries.TryGetValue(key, out ini);
                        var entry = new NativeSettingEntry
                        {
                            Key = key, Label = GetString(row, "l"), Help = GetString(row, "a"), File = file,
                            Section = source == "settings" ? (ini == null || ini.File != file ? "picture" : ini.Section) : null,
                            FreeText = GetBool(row, "free"), Restart = GetBool(row, "restart"),
                            Untested = ini != null && ini.Untested
                        };
                        if (entry.Label.Length == 0) entry.Label = ini == null ? Humanize(key) : ini.Label;
                        if (entry.Help.Length == 0 && ini != null) entry.Help = ini.Help;
                        var names = row.ContainsKey("names") ? row["names"] as Dictionary<string, object> : null;
                        foreach (object choiceValue in GetList(row, "c"))
                        {
                            string choice = Convert.ToString(choiceValue, CultureInfo.InvariantCulture) ?? "";
                            string label = null;
                            if (names != null)
                            {
                                object nameValue;
                                if (names.TryGetValue(choice, out nameValue)) label = Convert.ToString(nameValue, CultureInfo.InvariantCulture);
                            }
                            AddChoice(entry, choice, label);
                        }
                        entry.FreeText = entry.FreeText || entry.Choices.Count == 0;
                        entry.AllowCustom = entry.FreeText;
                        string explicitDefault = GetString(row, "dflt");
                        if (explicitDefault.Length == 0 && source == "controls") explicitDefault = GetString(row, "ph");
                        if (explicitDefault.Length > 0) entry.DefaultValue = explicitDefault;
                        else if (entry.Choices.Count > 0) entry.DefaultValue = entry.Choices.Any(c => c.Key == "default") ? "default" : entry.Choices[0].Key;
                        else if (ini != null) entry.DefaultValue = ini.DefaultValue;
                        else entry.DefaultValue = "";
                        NativeSettingEntry existing;
                        if (byKey.TryGetValue(key, out existing) && hidden) continue;
                        byKey[key] = entry;
                    }
                }
            }
            result.AddRange(byKey.Values);
            return result;
        }

        private static object ParseJson(string text)
        {
#if NETFRAMEWORK
            return new JavaScriptSerializer { MaxJsonLength = 8388608 }.DeserializeObject(text);
#else
            using (JsonDocument document = JsonDocument.Parse(text))
                return ConvertJson(document.RootElement);
#endif
        }

#if !NETFRAMEWORK
        private static object ConvertJson(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    var map = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    foreach (JsonProperty property in element.EnumerateObject())
                        map[property.Name] = ConvertJson(property.Value);
                    return map;
                case JsonValueKind.Array:
                    var list = new List<object>();
                    foreach (JsonElement item in element.EnumerateArray()) list.Add(ConvertJson(item));
                    return list;
                case JsonValueKind.String:
                    return element.GetString();
                case JsonValueKind.Number:
                    long integer;
                    return element.TryGetInt64(out integer) ? (object)integer : element.GetDouble();
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                default:
                    return null;
            }
        }
#endif

        private static List<object> GetList(Dictionary<string, object> map, string key)
        {
            object value;
            if (map == null || !map.TryGetValue(key, out value)) return new List<object>();
            var existing = value as List<object>;
            if (existing != null) return existing;
            var enumerable = value as System.Collections.IEnumerable;
            if (enumerable == null || value is string) return new List<object>();
            var list = new List<object>();
            foreach (object item in enumerable) list.Add(item);
            return list;
        }

        private static string GetString(Dictionary<string, object> map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) && value != null
                ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? "" : "";
        }

        private static bool GetBool(Dictionary<string, object> map, string key)
        {
            object value;
            if (map == null || !map.TryGetValue(key, out value) || value == null) return false;
            bool result;
            return value is bool ? (bool)value : Boolean.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result) && result;
        }

        private static bool TryChoices(string help, out string values)
        {
            Match match = ValuesLine.Match(help ?? "");
            values = match.Success ? match.Groups["values"].Value : "";
            return values.Length != 0;
        }

        private static IEnumerable<string> SplitChoices(string value)
        {
            return (value ?? "").Trim().TrimEnd('.').Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim()).Where(item => item.Length != 0);
        }

        private static string LabelFrom(string key, List<string> comments)
        {
            foreach (string comment in comments)
            {
                int period = comment.IndexOf(". ", StringComparison.Ordinal);
                string candidate = period > 0 ? comment.Substring(0, period) : comment;
                if (candidate.Length > 0 && candidate.Length <= 64 && candidate.IndexOf('=') < 0) return candidate.Trim();
            }
            return Humanize(key);
        }

        private static string Humanize(string key)
        {
            string value = (key ?? "").Replace('_', ' ');
            return value.Length == 0 ? "" : Char.ToUpperInvariant(value[0]) + value.Substring(1);
        }

        private static string Signature(string root, bool larpCity, string settings)
        {
            var relatives = new List<string>
            {
                "BUILD.txt", "options.ini", "launcher.ini", "controls.ini", "controls.example.ini",
                @"bin\launcher-options.json", settings, settings.Replace("settings.ini", "menu_style.ini")
            };
            var builder = new StringBuilder(larpCity ? "city|" : "larp|");
            foreach (string relative in relatives)
            {
                var info = new FileInfo(Path.Combine(root, relative));
                builder.Append(info.Exists ? info.LastWriteTimeUtc.Ticks + ":" + info.Length : "-").Append('|');
            }
            return builder.ToString();
        }

        private static string Relative(string root, string path)
        {
            return path.Substring(Path.GetFullPath(root).Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }
}
