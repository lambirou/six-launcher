using System;
using System.Collections.Generic;
using System.Linq;

namespace SixLauncher
{
    internal sealed class SettingSection
    {
        public readonly string TitleKey;
        public readonly Setting[] Settings;
        public SettingSection(string titleKey, params Setting[] settings)
        {
            TitleKey = titleKey;
            Settings = settings;
        }
    }

    internal static class SettingCatalog
    {
        private static readonly HashSet<string> RdnaUnsupported = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "hide_pad_cursor", "hdr_refresh", "hdr_peak_brightness", "hdr_black_level", "hdr_brightness",
            "neural_rendering", "neural_rendering_scale", "frame_warp_reach", "first_person_fov",
            "rain_fix", "panel_scale", "perf_alerts", "left_stick_sensitivity", "right_stick_sensitivity",
            "left_stick_curve", "right_stick_curve", "binding_auto_pad_layout", "binding_horn",
            "binding_aircraft_pitch_forward", "binding_aircraft_pitch_back", "binding_aircraft_gear"
        };
        private static readonly HashSet<string> ClassicUnsupported = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "pipeline_workers", "overlay_language", "diagnostic_mode", "script_hooks"
        };
        public static List<SettingSection> Sections(int engine, LarpPackage package)
        {
            var result = new List<SettingSection>();
            if (engine == 1)
            {
                result.Add(new SettingSection("section.launch",
                    Pick(MenuSettings.Start, "profile")[0],
                    Pick(MenuSettings.Display, "rate")[0],
                    Pick(MenuSettings.Display, "stream_budget")[0],
                    Pick(MenuSettings.Expert, "fsr_fg_version")[0]));
                result.Add(new SettingSection("section.graphics",
                    Pick(MenuSettings.Start, "language")[0],
                    Pick(MenuSettings.Display, "resolution")[0],
                    Pick(MenuSettings.Image, "upscaler")[0],
                    Pick(MenuSettings.Image, "upscaler_mode")[0],
                    Pick(MenuSettings.Image, "upscaler_sharpening")[0],
                    Pick(MenuSettings.Image, "fg")[0],
                    Pick(MenuSettings.Image, "latency")[0],
                    Pick(MenuSettings.Detail, "texture_detail")[0],
                    Pick(MenuSettings.Detail, "motion_blur")[0],
                    Pick(MenuSettings.Display, "hdr")[0],
                    Pick(MenuSettings.Display, "hdr_paper_white")[0]));
                result.Add(new SettingSection("section.controls",
                    Pick(MenuSettings.Controls, "prompts")[0],
                    Pick(MenuSettings.Controls, "first_person")[0]));
                EnrichFromNative(result, engine, package);
                return result;
            }
            if (package.IsVodka)
            {
                var vodkaGraphics = LarpPackage.VodkaGraphics.Where(item => item.Key != "resolution")
                    .Concat(new[] { package.VodkaResolution() })
                    .Concat(package.NativeGraphicsForVersion()).Concat(LarpPackage.VodkaUltrawide).ToArray();
                result.Add(new SettingSection("section.graphics", package.VodkaGameForVersion().Concat(vodkaGraphics).Concat(LarpPackage.VodkaLauncher).ToArray()));
                result.Add(new SettingSection("section.controls", LarpPackage.VodkaControls.Concat(LarpPackage.VodkaBindings).ToArray()));
                result.Add(new SettingSection("section.fixes", package.VodkaFixes));
                result.Add(new SettingSection("section.advanced", LarpPackage.VodkaAdvanced));
                return result;
            }
            result.Add(new SettingSection("section.graphics", MenuSettings.Start.Concat(MenuSettings.Display).Concat(MenuSettings.Image).Concat(MenuSettings.Detail).ToArray()));
            result.Add(new SettingSection("section.controls", MenuSettings.Controls));
            result.Add(new SettingSection("section.fixes", MenuSettings.Fixes));
            result.Add(new SettingSection("section.advanced", MenuSettings.Expert));
            EnrichFromNative(result, engine, package);
            return result;
        }

        private static void EnrichFromNative(List<SettingSection> sections, int engine, LarpPackage package)
        {
            List<NativeSettingEntry> entries = NativeCatalog.Read(package);
            if (entries.Count == 0) return;
            var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "frame_rate", "rate" }, { "darner_mouse", "mouse" }, { "xess_fg", "fg" },
                { "frame_generation", "fg" }, { "frame_generator", "fg" },
                { "antilag2", "latency" }, { "reflex", "latency" }
            };
            foreach (NativeSettingEntry entry in entries)
            {
                string targetKey = entry.Key;
                string alias;
                if (aliases.TryGetValue(entry.Key, out alias)) targetKey = alias;
                Setting existing = null;
                int existingSection = -1, existingIndex = -1;
                for (int s = 0; s < sections.Count && existing == null; s++)
                    for (int i = 0; i < sections[s].Settings.Length; i++)
                        if (String.Equals(sections[s].Settings[i].Key, targetKey, StringComparison.OrdinalIgnoreCase))
                        {
                            existing = sections[s].Settings[i]; existingSection = s; existingIndex = i; break;
                        }
                if (existing != null)
                {
                    if (alias != null && (targetKey == "fg" || targetKey == "latency")) continue;
                    bool restrictToNative = package.IsLarpCity && entry.Choices.Count > 0 &&
                        entry.File.EndsWith("settings.ini", StringComparison.OrdinalIgnoreCase) &&
                        existing.Key != "fg" && existing.Key != "latency" && existing.Key != "mouse" && existing.Key != "profile";
                    var merged = restrictToNative ? existing.Choices.Where(choice =>
                        String.Equals(choice.Key, "default", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(choice.Key, "auto", StringComparison.OrdinalIgnoreCase) ||
                        entry.Choices.Any(item => String.Equals(item.Key, choice.Key, StringComparison.OrdinalIgnoreCase))).ToList()
                        : existing.Choices.ToList();
                    foreach (KeyValuePair<string, string> choice in entry.Choices)
                    {
                        string value = choice.Key;
                        if (String.Equals(value, "default", StringComparison.OrdinalIgnoreCase) &&
                            merged.Any(item => String.Equals(item.Key, "auto", StringComparison.OrdinalIgnoreCase)))
                            value = "auto";
                        if (String.Equals(value, "auto", StringComparison.OrdinalIgnoreCase) &&
                            merged.Any(item => String.Equals(item.Key, "default", StringComparison.OrdinalIgnoreCase)))
                            value = "default";
                        if (!merged.Any(item => String.Equals(item.Key, value, StringComparison.OrdinalIgnoreCase)))
                            merged.Add(new KeyValuePair<string, string>(value, choice.Value));
                    }
                    string defaultValue = entry.DefaultValue ?? (existing.HasKnownDefault ? existing.DefaultValue : null);
                    if (String.Equals(existing.Key, "rate", StringComparison.OrdinalIgnoreCase) || String.Equals(existing.Key, "profile", StringComparison.OrdinalIgnoreCase))
                        defaultValue = existing.DefaultValue;
                    else if (String.Equals(defaultValue, "default", StringComparison.OrdinalIgnoreCase) &&
                        existing.Choices.Any(item => String.Equals(item.Key, "auto", StringComparison.OrdinalIgnoreCase)))
                        defaultValue = "auto";
                    Setting enriched = existing.WithCatalog(merged, defaultValue, entry.AllowCustom, entry.File, entry.Section,
                        entry.NativeKey ?? entry.Key, entry.Restart, entry.Untested);
                    var updated = sections[existingSection].Settings.ToArray();
                    updated[existingIndex] = enriched;
                    sections[existingSection] = new SettingSection(sections[existingSection].TitleKey, updated);
                    continue;
                }
                string title = SectionFor(entry);
                Setting created = Setting.Native(entry.Key, entry.Label, entry.Help, entry.Choices, entry.DefaultValue,
                    entry.FreeText, entry.AllowCustom, entry.File, entry.Section, entry.NativeKey ?? entry.Key, entry.Restart, entry.Untested);
                SettingSection target = sections.FirstOrDefault(section => section.TitleKey == title);
                if (target == null)
                {
                    target = new SettingSection(title, new Setting[0]);
                    sections.Add(target);
                }
                var expanded = target.Settings.ToList();
                expanded.Add(created);
                int index = sections.IndexOf(target);
                sections[index] = new SettingSection(title, expanded.ToArray());
            }
        }

        private static string SectionFor(NativeSettingEntry entry)
        {
            if (String.Equals(entry.File, "controls.ini", StringComparison.OrdinalIgnoreCase)) return "section.controls";
            if (entry.Untested || String.Equals(entry.Section, "layer", StringComparison.OrdinalIgnoreCase)) return "section.advanced";
            if (entry.File.EndsWith("settings.ini", StringComparison.OrdinalIgnoreCase)) return "section.graphics";
            if (entry.File.EndsWith("menu_style.ini", StringComparison.OrdinalIgnoreCase)) return "section.graphics";
            return "section.advanced";
        }

        public static bool IsAvailable(Setting setting, int engine, LarpPackage package)
        {
            if (engine == 3 && RdnaUnsupported.Contains(setting.Key)) return false;
            if ((engine == 2 || engine == 6) && setting.Key == "anti_lag") return false;
            if ((engine == 2 || engine == 6) && ClassicUnsupported.Contains(setting.Key)) return false;
            if (!EngineCatalog.IsLarpAmdOrScl(engine) || package == null || package.IsVodka) return true;
            return !((setting.Key == "prompts" || setting.Key == "bindings_only") && package.Version() == "4.5.1");
        }

        public static string UnavailableReason(Setting setting, int engine, LarpPackage package)
        {
            if (setting.Key == "prompts") return Localization.T("setting.prompts.unavailableLegacy");
            if ((engine == 3 && RdnaUnsupported.Contains(setting.Key)) || ((engine == 2 || engine == 6) && setting.Key == "anti_lag"))
                return Localization.T("setting.unavailableVariant");
            if ((engine == 2 || engine == 6) && ClassicUnsupported.Contains(setting.Key)) return Localization.T("setting.unavailableVariant");
            return Localization.T("setting.unavailableLegacy");
        }

        public static void ResetDefaults(IEnumerable<Setting> settings, int engine, LarpPackage package,
            IDictionary<string, string> values)
        {
            foreach (Setting option in settings)
                if (option.HasKnownDefault && IsAvailable(option, engine, package)) values[option.Key] = option.DefaultValue;
            if (EngineCatalog.IsLarpAmdOrScl(engine) && package != null && !package.IsVodka && !package.IsLarpCity)
                MenuSettings.ResetFixes(values, package.Version() == "4.5.1", package.UsesNewDefaults());
            if (EngineCatalog.IsLarpAmdOrScl(engine))
            {
                values["perf_overlay"] = "off";
                values["defer_lists"] = "on";
                values["list_priority"] = "above";
                values["unpack_threads"] = "default";
                values["pipeline_wait"] = "full";
                values["pipeline_hold"] = "all";
                values["cpu_cores"] = "fast";
                values["fg_proxy"] = package != null && (package.Version() == "4.5.1" || package.UsesNewDefaults()) ? "off" : "on";
                values["fg_hudless"] = package != null && package.Version() == "4.5.1" ? "off" : "on";
                values["game_taa"] = package != null && (package.Version() == "4.5.1" || package.UsesNewDefaults()) ? "auto" : "keep";
                values["gpu_debug"] = "on";
                values["compile_threads"] = package != null && package.Version() == "4.5.1" ? "default" : "max";
            }
        }

        private static Setting[] Pick(Setting[] source, params string[] keys)
        {
            var picked = new List<Setting>();
            foreach (string key in keys)
            {
                Setting setting = source.FirstOrDefault(item => item.Key == key);
                if (setting != null) picked.Add(setting);
            }
            return picked.ToArray();
        }
    }
}
