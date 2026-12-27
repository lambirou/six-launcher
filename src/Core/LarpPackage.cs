using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;

namespace SixLauncher
{
    internal sealed class LaunchPreferences
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        public string GameDirectory;
        public bool DetectedGameDirectory;
    }

    internal sealed partial class LarpPackage
    {
        private const string GameExecutable = "game_scarlett_master.exe";
        private const string LauncherSettings = "six-launcher.ini";
        private const string SettingsPath = @"data\7952987A\settings.ini";
        private static readonly string[] RequiredFiles =
        {
            "series-s.cmd", "series-x.cmd"
        };

        private static readonly Dictionary<string, string> PictureDefaults = new Dictionary<string, string>
        {
            { "resolution", "default" }, { "borderless", "off" },
            { "upscaler", "auto" }, { "upscaler_mode", "balanced" }, { "upscaler_sharpening", "off" },
            { "texture_detail", "full" }, { "motion_blur", "default" }, { "first_person", "off" },
            { "language", "default" }, { "hdr", "off" }, { "hdr_paper_white", "default" }
        };
        private static readonly Dictionary<string, string> OptionDefaults = new Dictionary<string, string>
        {
            { "stream_budget", "default" }, { "prompts", "auto" }, { "bindings_only", "off" }, { "pipeline_wait", "full" },
            { "pipeline_hold", "all" }, { "cpu_cores", "fast" }, { "fg_proxy", "on" },
            { "fg_hudless", "on" }, { "game_taa", "keep" }, { "gpu_debug", "on" },
            { "heap_first_lane", "default" }, { "fsr_fg_version", "default" },
            { "compile_threads", "max" }, { "wave_lanes", "default" }
        };
        private static readonly Dictionary<string, string> LegacyOptionDefaults = new Dictionary<string, string>
        {
            { "fg_proxy", "off" }, { "fg_hudless", "off" }, { "game_taa", "auto" },
            { "compile_threads", "default" }
        };
        private static readonly Dictionary<string, string> LauncherDefaults = new Dictionary<string, string>
        {
            { "hdr", "off" }, { "hdr_paper_white", "default" }, { "perf_overlay", "off" },
            { "defer_lists", "on" }, { "list_priority", "above" }, { "unpack_threads", "default" }
        };
        private static readonly HashSet<string> BindingControls = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MoveUp", "MoveDown", "MoveLeft", "MoveRight", "RT", "LT", "A", "B", "X", "Y",
            "LB", "RB", "LS", "RS", "Menu", "View", "DpadUp", "DpadDown", "DpadLeft", "DpadRight",
            "LookUp", "LookDown", "LookLeft", "LookRight"
        };
        private static readonly HashSet<string> NativeAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "frame_rate", "darner_mouse", "xess_fg", "frame_generation", "frame_generator", "antilag2", "reflex"
        };
        private static readonly Regex BindingKey = new Regex(
            @"\A(?:[A-Za-z0-9]|Space|Enter|Esc|Tab|Shift|Ctrl|Alt|Backspace|Up|Down|Left|Right|Mouse[1-5])\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public LarpPackage(string root) : this(root, false) { }

        public LarpPackage(string root, bool vodka) : this(root, vodka, false) { }

        public LarpPackage(string root, bool vodka, bool larpMoreBetter)
        {
            IsVodka = vodka;
            IsLarpMoreBetter = larpMoreBetter;
            Root = Path.GetFullPath(root);
            IsLarpCity = Version().StartsWith("v", StringComparison.Ordinal);
        }

        public bool IsLarpCity { get; private set; }
        public bool IsLarpMoreBetter { get; private set; }
        private string OriginalScript { get { return IsLarpCity ? "configure.cmd" : "launcher.cmd"; } }
        public bool HasOriginalScript { get { return IsLarpMoreBetter ? File.Exists(At("larp-launcher.exe")) : File.Exists(At(OriginalScript)); } }

        public string Root { get; private set; }
        public string PlayLog { get { return At(@"logs\play.log"); } }
        public string LogsDirectory { get { return At("logs"); } }
        public string BindingsFile { get { return At("bindings.ini"); } }

        public static string FindRoot(string launcherDirectory)
        {
            var directoryInfo = new DirectoryInfo(Path.GetFullPath(launcherDirectory));
            string directory = directoryInfo.FullName;
            string settingsPath = Path.Combine(directory, LauncherSettings);
            string rootDirectory = directory;
            if (!File.Exists(settingsPath))
            {
                string nested = Path.Combine(directory, "dist", LauncherSettings);
                if (File.Exists(nested)) settingsPath = nested;
            }
            if (File.Exists(settingsPath) &&
                String.Equals(directoryInfo.Name, "dist", StringComparison.OrdinalIgnoreCase))
            {
                DirectoryInfo parentInfo = directoryInfo.Parent;
                string parent = parentInfo == null ? null : parentInfo.FullName;
                if (parent != null && IsProjectRoot(parent)) rootDirectory = parent;
            }
            var file = ConfigFile.Read(settingsPath);
            string folder = file.FirstLine();
            if (folder.Length == 0) folder = "larp-amd";
            if (folder == "." || folder == ".." || folder.IndexOfAny(EngineCatalog.InvalidPortableNameChars) >= 0)
                throw new InvalidDataException(Localization.T("error.invalidAppsFolder"));
            return Path.GetFullPath(Path.Combine(rootDirectory, "apps", folder));
        }

        private static bool IsProjectRoot(string directory)
        {
            string git = Path.Combine(directory, ".git");
            return Directory.Exists(git) || File.Exists(git)
                || File.Exists(Path.Combine(directory, "build.ps1"))
                || File.Exists(Path.Combine(directory, "SixLauncher.csproj"));
        }
        public string Version()
        {
            if (IsLarpMoreBetter) return LarpMoreBetterVersion();
            if (IsVodka) return IsRdna ? "Vodka RDNA" : "Vodka";
            string build = ConfigFile.Read(At("BUILD.txt")).Text;
            if (build.StartsWith("LarpCity ", StringComparison.OrdinalIgnoreCase))
                return Regex.Match(build, @"\bv\d+\.\d+\.\d+-amd-rc\.\d+\b").Value;
            Match sclRelease = Regex.Match(build, @"\ASCL\s+(?<release>\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?)(?:\s|,|$)", RegexOptions.IgnoreCase);
            if (sclRelease.Success) return sclRelease.Groups["release"].Value;
            return Regex.Match(build, @"\bamd-(?<release>\d+(?:\.\d+)+)").Groups["release"].Value;
        }

        private string LarpMoreBetterVersion()
        {
            try
            {
                string path = At(Path.Combine("bin", "version.json"));
                if (!File.Exists(path)) return "";
                using (JsonDocument document = JsonDocument.Parse(File.ReadAllText(path)))
                    return document.RootElement.TryGetProperty("version", out JsonElement version) ? version.GetString() ?? "" : "";
            }
            catch { return ""; }
        }

        public bool UsesNewDefaults()
        {
            System.Version version;
            string release = Version();
            string build = ConfigFile.Read(At("BUILD.txt")).Text;
            if (Regex.IsMatch(build, @"\ASCL\s+\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?(?:\s|,|$)", RegexOptions.IgnoreCase))
                return true;
            return
                (System.Version.TryParse(release, out version) && version >= new System.Version(4, 6, 1));
        }

        public IList<string> MissingFiles()
        {
            if (IsLarpMoreBetter) return File.Exists(At("larp-launcher.exe")) && File.Exists(At(@"bin\larp.exe")) ? new List<string>() : new List<string> { "larp-launcher.exe / bin/larp.exe" };
            if (IsVodka) return VodkaMissing();
            var missing = RequiredFiles.Where(file => !File.Exists(At(file))).ToList();
            if (IsLarpCity ? !File.Exists(At(@"bin\larp.exe")) : !File.Exists(At(@"bin\scl.exe")) && !File.Exists(At(@"bin\larp.exe")))
                missing.Add(IsLarpCity ? @"bin\larp.exe" : @"bin\scl.exe");
            if (!File.Exists(At(@"bin\launch.ps1")) && !File.Exists(At(@"bin\launch2.ps1")))
                missing.Add(@"bin\launch.ps1 / bin\launch2.ps1");
            if (!HasOriginalScript) missing.Add(OriginalScript);
            if (!Directory.Exists(At(@"bin\shader-replace"))) missing.Add(@"bin\shader-replace");
            return missing;
        }

        public static bool HasGame(string directory)
        {
            if (String.IsNullOrWhiteSpace(directory)) return false;
            try { return Path.IsPathRooted(directory) && File.Exists(Path.Combine(directory, GameExecutable)); }
            catch (ArgumentException) { return false; }
        }

        public bool IsRunning()
        {
            var processes = Process.GetProcessesByName("larp").Concat(Process.GetProcessesByName("vodka")).Concat(Process.GetProcessesByName("vodka-continued")).Concat(Process.GetProcessesByName("scl")).ToArray();
            foreach (var process in processes) process.Dispose();
            return processes.Length > 0;
        }

        public LaunchPreferences Read()
        {
            if (IsLarpMoreBetter) return new LaunchPreferences();
            if (IsVodka) return ReadVodka();
            var picture = ConfigFile.Read(At(SettingsPath));
            var options = ConfigFile.Read(At("options.ini"));
            var preferences = new LaunchPreferences();
            var values = preferences.Values;
            values["profile"] = ConfigFile.Read(At("launcher.ini")).FirstLine().ToLowerInvariant() == "s" ? "s" : "x";
            foreach (var setting in PictureDefaults)
                values[setting.Key] = setting.Key == "language"
                    ? picture.RawValue(setting.Key) ?? setting.Value
                    : picture.Value(setting.Key, setting.Value);
            if (!IsLarpCity)
            {
                var launcher = ConfigFile.Read(At("launcher.ini"));
                foreach (var setting in LauncherDefaults)
                {
                    string fallback = setting.Value;
                    if ((setting.Key == "hdr" || setting.Key == "hdr_paper_white") && picture.RawValue(setting.Key) != null)
                        fallback = values[setting.Key];
                    values[setting.Key] = launcher.RawValue(setting.Key) != null
                        ? launcher.LiteralValue(setting.Key, fallback) : fallback;
                }
            }

            bool legacy = Version() == "4.5.1";
            bool newDefaults = UsesNewDefaults();
            foreach (var setting in OptionDefaults)
            {
                string legacyDefault;
                string fallback = legacy && LegacyOptionDefaults.TryGetValue(setting.Key, out legacyDefault)
                    ? legacyDefault : setting.Value;
                if (newDefaults && setting.Key == "fg_proxy") fallback = "off";
                if (newDefaults && setting.Key == "game_taa") fallback = "auto";
                values[setting.Key] = options.LiteralValue(setting.Key, fallback);
            }

            values["rate"] = options.Value("frame_rate", picture.Value("frame_rate", "60"));
            string backend = values["upscaler"];
            values["scale"] = backend == "fsr" || backend == "dlss" ? backend + "/" + values["upscaler_mode"] : backend;
            values["fg"] = ReadGeneration(options, picture, IsLarpCity || newDefaults ? "off" : "2");
            values["latency"] = ReadLatency(options, picture);
            values["mouse"] = options.Value("darner_mouse", picture.Value("darner_mouse", "off"));
            if (IsLarpCity) values["prompts"] = ReadUserEnv("LARP_PROMPTS", values["prompts"]);
            foreach (NativeSettingEntry entry in NativeCatalog.Read(this))
            {
                if (NativeAliases.Contains(entry.Key) || values.ContainsKey(entry.Key)) continue;
                string raw = ReadNativeFile(entry).RawValue(entry.NativeKey ?? entry.Key, entry.Section);
                if (raw != null) values[entry.Key] = raw;
                else if (entry.DefaultValue != null) values[entry.Key] = entry.DefaultValue;
            }
            return LocateGame(preferences);
        }

        private ConfigFile ReadNativeFile(NativeSettingEntry entry)
        {
            string relative = (entry.File ?? "").Replace('\\', Path.DirectorySeparatorChar);
            string target = At(relative);
            if (File.Exists(target)) return ConfigFile.Read(target);
            if (String.Equals(entry.File, "controls.ini", StringComparison.OrdinalIgnoreCase))
            {
                string template = At("controls.example.ini");
                if (File.Exists(template)) return ConfigFile.Read(template).WithPath(target);
            }
            return ConfigFile.Read(target);
        }

        private LaunchPreferences LocateGame(LaunchPreferences preferences)
        {
            preferences.GameDirectory = ConfigFile.Read(At("game-dir.txt")).FirstLine();

            if (preferences.GameDirectory.Length == 0)
            {
                for (var parent = new DirectoryInfo(Root); parent != null; parent = parent.Parent)
                {
                    if (!HasGame(parent.FullName)) continue;
                    preferences.GameDirectory = parent.FullName;
                    preferences.DetectedGameDirectory = true;
                    break;
                }
            }
            return preferences;
        }

        public Dictionary<string, string> ReadBindings(IEnumerable<string> keys)
        {
            var bindings = ConfigFile.Read(BindingsFile);
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in keys)
                values[key] = bindings.RawValue(key) ?? "";
            return values;
        }

        public void Save(string gameDirectory, IDictionary<string, string> changes, IDictionary<string, string> bindingChanges = null)
        {
            if (!HasGame(gameDirectory))
                throw new InvalidOperationException(Localization.T("error.selectGameFolder"));
            if (MissingFiles().Count != 0)
                throw new InvalidOperationException(Localization.T("error.incompletePackage"));

            if (IsLarpCity && bindingChanges != null && bindingChanges.Count > 0)
                throw new InvalidOperationException(Localization.T("error.larpCityBindings"));

            var files = new List<FileEdit>();
            var gameDir = ConfigFile.Read(At("game-dir.txt"));
            var picture = new Dictionary<string, string>();
            var options = new Dictionary<string, string>();
            var launcherChanges = new Dictionary<string, string>();
            string userPrompts = null;
            var nativeEntries = NativeCatalog.Read(this).ToDictionary(item => item.Key, StringComparer.OrdinalIgnoreCase);
            var extraChanges = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var extraSections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var nativeBindingChanges = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (!String.Equals(gameDir.FirstLine(), gameDirectory, StringComparison.OrdinalIgnoreCase))
                files.Add(gameDir.Edit(gameDirectory + "\r\n", new UTF8Encoding(true)));

            if (IsVodka)
            {
                Dictionary<string, string> vodkaBindings;
                changes = PrepareVodkaChanges(changes, files, out vodkaBindings);
                foreach (var pair in vodkaBindings) nativeBindingChanges[pair.Key] = pair.Value;
                if (changes.Count > 0) files.Add(ConfigFile.Read(At(VodkaOptions)).Patch(changes, null));
                changes = new Dictionary<string, string>();
            }

            if ((changes.ContainsKey("prompts") || changes.ContainsKey("bindings_only")) && Version() == "4.5.1")
                throw new ArgumentException(Localization.T("error.larp46Required"));

            string scale;
            if (changes.TryGetValue("scale", out scale))
            {
                var parts = scale.Split('/');
                if (!changes.ContainsKey("upscaler"))
                    TryMapChange("upscaler", parts[0], picture, options, !IsLarpCity);
                if (parts.Length == 2 && !changes.ContainsKey("upscaler_mode"))
                    picture["upscaler_mode"] = parts[1];
            }

            foreach (var change in changes)
            {
                if (change.Key == "scale") continue;
                if (change.Key == "profile")
                {
                    var profile = ConfigFile.Read(At("launcher.ini"));
                    files.Add(profile.PatchFirstLine(change.Value));
                }
                else if (IsLarpCity && change.Key == "prompts")
                    userPrompts = change.Value;
                else if (!IsLarpCity && LauncherDefaults.ContainsKey(change.Key))
                    launcherChanges[change.Key] = change.Value;
                else if (IsLarpCity && change.Key == "rate")
                    options["frame_rate"] = change.Value;
                else if (!TryMapChange(change.Key, change.Value, picture, options, !IsLarpCity))
                {
                    NativeSettingEntry native;
                    if (!nativeEntries.TryGetValue(change.Key, out native))
                        throw new ArgumentException(Localization.Format("error.unknownLarpSetting", change.Key));
                    ValidateNativeValue(native, change.Value);
                    AddNativeChange(native, change.Value, picture, options, launcherChanges, extraChanges, extraSections);
                }
            }

            if (picture.Count != 0)
                files.Add(ConfigFile.Read(At(SettingsPath)).Patch(picture, "[picture]"));
            if (options.Count != 0)
                files.Add(ConfigFile.Read(At("options.ini")).Patch(options, null));
            if (launcherChanges.Count != 0)
                files.Add(ConfigFile.Read(At("launcher.ini")).Patch(launcherChanges, null));
            if (userPrompts != null)
            {
                var env = PatchUserEnv("LARP_PROMPTS", userPrompts);
                if (env != null) files.Add(env);
            }
            foreach (var group in extraChanges)
            {
                string relative = group.Key.Replace('/', Path.DirectorySeparatorChar);
                string target = At(relative);
                ConfigFile source = File.Exists(target) ? ConfigFile.Read(target) :
                    String.Equals(group.Key, "controls.ini", StringComparison.OrdinalIgnoreCase) && File.Exists(At("controls.example.ini"))
                        ? ConfigFile.Read(At("controls.example.ini")).WithPath(target)
                        : ConfigFile.Read(target);
                string section;
                extraSections.TryGetValue(group.Key, out section);
                files.Add(source.Patch(group.Value, section));
            }
            var mergedBindings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (bindingChanges != null) foreach (var pair in bindingChanges) mergedBindings[pair.Key] = pair.Value;
            foreach (var pair in nativeBindingChanges) mergedBindings[pair.Key] = pair.Value;
            if (mergedBindings.Count != 0)
            {
                var bindings = ConfigFile.Read(BindingsFile).PatchBindings(IsVodka ? mergedBindings : ValidateBindings(mergedBindings));
                if (bindings != null) files.Add(bindings);
            }
            FileEdit.ApplyAll(files);
        }

        public Process StartProfile(string profile)
        {
            LaunchAvailability.RequireWindows();
            if (IsLarpMoreBetter) return Process.Start(LarpMoreBetterStartInfo(true));
            if (IsVodka)
            {
                var info = VodkaStartInfo(ReadVodka());
                Directory.CreateDirectory(info.EnvironmentVariables["LARP_DATA_DIR"]);
                Directory.CreateDirectory(info.EnvironmentVariables["LARP_CACHE_DIR"]);
                Directory.CreateDirectory(LogsDirectory);
                return Process.Start(info);
            }
            return Start(profile == "s" ? "series-s.cmd" : "series-x.cmd");
        }

        internal ProcessStartInfo LarpMoreBetterStartInfo(bool play)
        {
            string executable = At("larp-launcher.exe");
            bool configured = File.Exists(At("lmb.toml"));
            return new ProcessStartInfo
            {
                FileName = executable,
                Arguments = play && configured ? "--play" : "",
                WorkingDirectory = Root,
                UseShellExecute = true
            };
        }

        public Process StartOriginal()
        {
            LaunchAvailability.RequireWindows();
            return IsLarpMoreBetter ? Process.Start(LarpMoreBetterStartInfo(false)) : Start(OriginalScript);
        }

        private Process Start(string script)
        {
            return Process.Start(new ProcessStartInfo
            {
                FileName = At(script),
                WorkingDirectory = Root,
                UseShellExecute = true
            });
        }

        private string At(string path) { return Path.Combine(Root, path.Replace('\\', Path.DirectorySeparatorChar)); }

        internal static Dictionary<string, string> ValidateBindings(IDictionary<string, string> changes)
        {
            var validated = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var change in changes)
            {
                if (!BindingControls.Contains(change.Key))
                    throw new ArgumentException(Localization.Format("error.unknownLarpCommand", change.Key), "bindingChanges");

                string value = change.Value ?? "";
                var keys = value.Split(',').Select(key => key.Trim()).Where(key => key.Length != 0).ToArray();
                if (value.IndexOfAny(new[] { '\r', '\n' }) >= 0 || keys.Any(key => !BindingKey.IsMatch(key)))
                    throw new ArgumentException(Localization.Format("error.invalidLarpKey", change.Key), "bindingChanges");

                validated.Add(change.Key, String.Join(", ", keys));
            }
            return validated;
        }

        private static string ReadGeneration(ConfigFile options, ConfigFile picture, string xessDefault)
        {
            var xess = options.Value("xess_fg", xessDefault);
            if (xess == "2" || xess == "3" || xess == "4") return "xess" + xess;
            var count = picture.Value("frame_generation", "off");
            if (count == "2x" || count == "3x" || count == "4x" || count == "5x" || count == "6x")
            {
                string generator = picture.Value("frame_generator", "fsr");
                if (generator != "dlss" && generator != "fsr" && generator != "mvfg" && generator != "ditto") generator = "fsr";
                return generator + count[0];
            }
            return count;
        }

        private static string ReadLatency(ConfigFile options, ConfigFile picture)
        {
            var overrideValue = options.Value("antilag2", "menu");
            var antiLag = picture.Value("antilag2", "");
            var reflex = picture.Value("reflex", "");
            if (overrideValue == "on" || (overrideValue != "off" && antiLag == "on")) return "antilag2";
            if (reflex == "on" || reflex == "boost") return reflex == "on" ? "reflex" : "boost";
            return overrideValue == "off" || antiLag == "off" || reflex == "off" ? "off" : "auto";
        }

        private static bool TryMapChange(string key, string value, IDictionary<string, string> picture, IDictionary<string, string> options, bool writeXess)
        {
            if (PictureDefaults.ContainsKey(key))
            {
                picture[key] = key == "upscaler" && value == "auto" ? "default" : value;
                return true;
            }
            if (OptionDefaults.ContainsKey(key))
            {
                options[key] = value;
                return true;
            }

            switch (key)
            {
                case "rate":
                    options["frame_rate"] = "default";
                    picture["frame_rate"] = value;
                    return true;
                case "fg":
                    var xess = Regex.Match(value, @"^xess([234])$");
                    var generated = Regex.Match(value, @"^(fsr|dlss|mvfg|ditto)([2-6])$");
                    if (writeXess) options["xess_fg"] = xess.Success ? xess.Groups[1].Value : "off";
                    picture["frame_generation"] = generated.Success ? generated.Groups[2].Value + "x" : "off";
                    picture["frame_generator"] = generated.Success ? generated.Groups[1].Value : "fsr";
                    return true;
                case "latency":
                    if (writeXess) options["antilag2"] = "menu";
                    picture["antilag2"] = value == "auto" ? "default" : value == "antilag2" ? "on" : "off";
                    picture["reflex"] = value == "auto" ? "default" : value == "reflex" ? "on" : value == "boost" ? "boost" : "off";
                    return true;
                case "mouse":
                    options["darner_mouse"] = "default";
                    picture["darner_mouse"] = value;
                    return true;
                default:
                    return false;
            }
        }

        private static void ValidateNativeValue(NativeSettingEntry entry, string value)
        {
            if (value == null || value.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
                throw new ArgumentException(Localization.Format("error.invalidValue", entry.Label ?? entry.Key, value ?? ""));
            if (entry.Choices.Count > 0 && !entry.AllowCustom &&
                !entry.Choices.Any(choice => String.Equals(choice.Key, value, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException(Localization.Format("error.invalidValue", entry.Label ?? entry.Key, value));
        }

        private void AddNativeChange(NativeSettingEntry entry, string value, IDictionary<string, string> picture,
            IDictionary<string, string> options, IDictionary<string, string> launcher, IDictionary<string, Dictionary<string, string>> extra,
            IDictionary<string, string> extraSections)
        {
            string file = (entry.File ?? "").Replace('\\', '/');
            string key = entry.NativeKey ?? entry.Key;
            string settings = NativeCatalog.SettingsFile(this).Replace('\\', '/');
            if (String.Equals(file, "options.ini", StringComparison.OrdinalIgnoreCase)) options[key] = value;
            else if (String.Equals(file, "launcher.ini", StringComparison.OrdinalIgnoreCase)) launcher[key] = value;
            else if (String.Equals(file, settings, StringComparison.OrdinalIgnoreCase)) picture[key] = value;
            else
            {
                Dictionary<string, string> group;
                if (!extra.TryGetValue(file, out group))
                {
                    group = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    extra[file] = group;
                }
                group[key] = value;
                if (entry.Section != null && !extraSections.ContainsKey(file)) extraSections[file] = entry.Section;
            }
        }

        private string ReadUserEnv(string name, string fallback)
        {
            var file = ConfigFile.Read(At("user.env"));
            foreach (string raw in file.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = raw.Trim();
                if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith(";", StringComparison.Ordinal)) continue;
                int equal = line.IndexOf('=');
                if (equal < 0) continue;
                if (!String.Equals(line.Substring(0, equal).Trim(), name, StringComparison.OrdinalIgnoreCase)) continue;
                string value = line.Substring(equal + 1).Trim().Trim('"', '\'');
                return String.IsNullOrEmpty(value) ? fallback : value.ToLowerInvariant();
            }
            return fallback;
        }

        private FileEdit PatchUserEnv(string name, string value)
        {
            var file = ConfigFile.Read(At("user.env"));
            string newline = file.Text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = new List<string>(file.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.None));
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            string replacement = name + "=" + value;
            bool found = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith(";", StringComparison.Ordinal)) continue;
                int equal = line.IndexOf('=');
                if (equal < 0 || !String.Equals(line.Substring(0, equal).Trim(), name, StringComparison.OrdinalIgnoreCase)) continue;
                lines[i] = replacement; found = true; break;
            }
            if (!found) lines.Add(replacement);
            string text = String.Join(newline, lines.ToArray()) + newline;
            byte[] before = file.OriginalBytes;
            byte[] after = new UTF8Encoding(false).GetBytes(text);
            if (before != null && before.SequenceEqual(after)) return null;
            return new FileEdit(At("user.env"), before, after);
        }
    }

    internal sealed class ConfigFile
    {
        private static readonly Regex Assignment = new Regex(
            @"^(?<prefix>[ \t]*(?<key>[\w.-]+)[ \t]*=[ \t]*)(?<value>.*?)(?<comment>[ \t]+[;#].*)?$",
            RegexOptions.CultureInvariant);

        private readonly string path;
        private readonly byte[] bytes;
        private readonly Encoding encoding;

        private ConfigFile(string path, byte[] bytes, string text, Encoding encoding)
        {
            this.path = path;
            this.bytes = bytes;
            this.encoding = encoding;
            Text = text;
        }

        public string Text { get; private set; }
        public byte[] OriginalBytes { get { return bytes; } }

        public static ConfigFile Read(string path)
        {
            if (!File.Exists(path)) return new ConfigFile(path, null, "", new UTF8Encoding(false));

            var bytes = File.ReadAllBytes(path);
            try
            {
                using (var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true))
                {
                    string text = reader.ReadToEnd();
                    var encoding = reader.CurrentEncoding;
                    if (bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191)
                        encoding = new UTF8Encoding(true);
                    return new ConfigFile(path, bytes, text, encoding);
                }
            }
            catch (DecoderFallbackException)
            {
                // Windows packages can contain legacy INI files without a BOM.
                // Use a reversible byte mapping when there is no Windows code page.
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                var fallback = OperatingSystem.IsWindows() ? Encoding.GetEncoding(0) : Encoding.Latin1;
                return new ConfigFile(path, bytes, fallback.GetString(bytes), fallback);
            }
        }

        public string FirstLine() { return (new StringReader(Text).ReadLine() ?? "").Trim(); }

        public string Value(string key, string fallback)
        {
            string value = LiteralValue(key, fallback);
            return value == "default" ? fallback : value;
        }

        public string LiteralValue(string key, string fallback)
        {
            string value = RawValue(key);
            return value == null ? fallback : value.ToLowerInvariant();
        }

        public string RawValue(string key)
        {
            return RawValue(key, null);
        }

        public string RawValue(string key, string section)
        {
            string value = null;
            string currentSection = null;
            foreach (var line in Lines(Text))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
                {
                    currentSection = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    continue;
                }
                if (section != null && !String.Equals(currentSection, section, StringComparison.OrdinalIgnoreCase)) continue;
                var match = Assignment.Match(line);
                if (match.Success && String.Equals(match.Groups["key"].Value, key, StringComparison.OrdinalIgnoreCase))
                    value = match.Groups["value"].Value.Trim();
            }
            return String.IsNullOrEmpty(value) ? null : value;
        }

        public ConfigFile WithPath(string target)
        {
            return new ConfigFile(target, bytes, Text, encoding);
        }

        public FileEdit Edit(string text, Encoding targetEncoding)
        {
            var next = targetEncoding.GetPreamble().Concat(targetEncoding.GetBytes(text)).ToArray();
            return new FileEdit(path, bytes, next);
        }

        public FileEdit Patch(IDictionary<string, string> changes, string section)
        {
            return Edit(PatchText(changes, section, false), encoding);
        }

        public FileEdit PatchBindings(IDictionary<string, string> changes)
        {
            if (bytes == null && changes.Values.All(String.IsNullOrEmpty)) return null;
            return Edit(PatchText(changes, null, true), new UTF8Encoding(false));
        }

        public FileEdit PatchFirstLine(string value)
        {
            string newline = Text.Contains("\r\n") ? "\r\n" : Text.Contains("\n") ? "\n" : Text.Contains("\r") ? "\r" : "\r\n";
            var lines = Lines(Text).ToList();
            if (lines.Count > 0 && lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);
            if (lines.Count == 0) lines.Add(value); else lines[0] = value;
            bool endsWithNewline = Text.EndsWith("\n", StringComparison.Ordinal) || Text.EndsWith("\r", StringComparison.Ordinal);
            string text = String.Join(newline, lines) + (endsWithNewline || Text.Length == 0 ? newline : "");
            return Edit(text, Encoding.ASCII);
        }

        private string PatchText(IDictionary<string, string> changes, string section, bool removeEmpty)
        {
            string newline = Text.Contains("\r\n") ? "\r\n" : Text.Contains("\n") ? "\n" : Text.Contains("\r") ? "\r" : "\r\n";
            var lines = Lines(Text).ToList();
            if (lines.Count > 0 && lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);

            var missing = new HashSet<string>(changes.Keys, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Count; i++)
            {
                var match = Assignment.Match(lines[i]);
                string key = match.Groups["key"].Value;
                string newValue;
                if (!match.Success || !changes.TryGetValue(key.ToLowerInvariant(), out newValue)) continue;

                missing.Remove(key);
                string comment = match.Groups["comment"].Value;
                if (removeEmpty && String.IsNullOrEmpty(newValue))
                {
                    if (comment.Length == 0) lines.RemoveAt(i--);
                    else lines[i] = lines[i].Substring(0, match.Groups["key"].Index) + comment;
                    continue;
                }

                string old = match.Groups["value"].Value;
                string trailingSpace = old.Substring(old.TrimEnd().Length);
                lines[i] = match.Groups["prefix"].Value + newValue + trailingSpace + comment;
            }

            if (missing.Count != 0)
            {
                int position = lines.Count;
                if (section != null)
                {
                    int header = lines.FindIndex(line => String.Equals(line.Trim(), section, StringComparison.OrdinalIgnoreCase));
                    if (header < 0) { lines.Insert(0, section); header = 0; }
                    position = header + 1;
                }
                lines.InsertRange(position, changes
                    .Where(pair => missing.Contains(pair.Key) && (!removeEmpty || !String.IsNullOrEmpty(pair.Value)))
                    .Select(pair => pair.Key + " = " + pair.Value));
            }

            bool endsWithNewline = Text.EndsWith("\n", StringComparison.Ordinal) || Text.EndsWith("\r", StringComparison.Ordinal);
            bool appendNewline = !removeEmpty || (lines.Count != 0 && (Text.Length == 0 || endsWithNewline));
            return String.Join(newline, lines) + (appendNewline ? newline : "");
        }

        private static string[] Lines(string text) { return Regex.Split(text, "\r\n|\n|\r"); }
    }

    internal sealed class FileEdit
    {
        private readonly string target;
        private readonly byte[] before;
        private readonly byte[] after;
        private string staged;

        public FileEdit(string target, byte[] before, byte[] after)
        {
            this.target = target;
            this.before = before;
            this.after = after;
        }

        public static void ApplyAll(IEnumerable<FileEdit> edits)
        {
            var pending = edits.Where(edit => edit.before == null || !edit.before.SequenceEqual(edit.after)).ToList();
            var applied = new List<FileEdit>();
            try
            {
                foreach (var edit in pending) edit.Stage();
                foreach (var edit in pending)
                {
                    edit.Commit();
                    applied.Add(edit);
                }
            }
            catch (Exception error)
            {
                var rollbackErrors = new List<Exception>();
                for (int i = applied.Count - 1; i >= 0; i--)
                {
                    try { applied[i].Restore(); }
                    catch (Exception restoreError) { rollbackErrors.Add(restoreError); }
                }
                if (rollbackErrors.Count == 0) throw;
                rollbackErrors.Insert(0, error);
                throw new IOException(Localization.T("error.settingsChangedMeanwhile"), new AggregateException(rollbackErrors));
            }
            finally
            {
                foreach (var edit in pending) edit.Cleanup();
            }
        }

        private void Stage()
        {
            string parent = Path.GetDirectoryName(target);
            Directory.CreateDirectory(parent);
            staged = Path.Combine(parent, ".lge-" + Path.GetRandomFileName());
            using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.Write)) file.Write(after, 0, after.Length);
        }

        private void Commit()
        {
            RequireContent(before);
            if (before == null) File.Move(staged, target);
            else File.Replace(staged, target, null);
        }

        private void Restore()
        {
            RequireContent(after);
            if (before == null)
            {
                File.Delete(target);
                return;
            }
            File.WriteAllBytes(staged, before);
            File.Replace(staged, target, null);
        }

        private void RequireContent(byte[] expected)
        {
            var current = File.Exists(target) ? File.ReadAllBytes(target) : null;
            if (expected == null && current == null) return;
            if (expected != null && current != null && expected.SequenceEqual(current)) return;
            throw new IOException(Localization.Format("error.fileChanged", Path.GetFileName(target)));
        }

        private void Cleanup()
        {
            if (staged == null) return;
            try { File.Delete(staged); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
