using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace SixLauncher
{
    internal static class SettingsArchive
    {
        private const int MaxSettingsBytes = 4 * 1024 * 1024;
        private const int MaxArchiveBytes = 32 * 1024 * 1024;
        private const int MaxEntries = 1024;

        private static readonly string[] SettingsNames =
        {
            "options.ini", "bindings.ini", "launcher.ini", "controls.ini", "six-launcher.ini",
            "user.env", "user.ps1", "play.txt", "uw-options.ini", "launcher-config.json",
            "ultrawide/uw-options.ini", "data/7952987A/settings.ini", "data/7952987A/menu_style.ini",
            "data/7952987A/user.env", "data/7952987A/user.ps1", "data/7952987A/title-values.ini",
            "data/7952987A/storage/settings/settings.xml"
        };

        private static readonly char[] InvalidNameChars = EngineCatalog.InvalidPortableNameChars;
        private static readonly Regex DeviceName = new Regex(
            @"^(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[1-9\u00b9\u00b2\u00b3])(?:\.|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static void Export(LarpPackage package, string destination)
        {
            WriteSettings(destination, ReadCurrentSettings(package), true);
        }

        public static string Import(LarpPackage package, string archive)
        {
            var incoming = ReadArchive(archive);
            var current = ReadCurrentSettings(package);
            var edits = new List<FileEdit>();
            foreach (string name in SettingsNames)
            {
                byte[] after;
                if (!incoming.TryGetValue(name, out after)) continue;
                byte[] before;
                current.TryGetValue(name, out before);
                edits.Add(new FileEdit(Path.Combine(package.Root, name), before, after));
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string backup = Path.Combine(package.Root,
                "settings-before-import-" + stamp + "-" + Guid.NewGuid().ToString("N") + ".zip");
            WriteSettings(backup, current, false);
            FileEdit.ApplyAll(edits);
            return backup;
        }

        public static void ZipLogs(LarpPackage package, string destination)
        {
            // The 4.6 report uses flat names and lets the last file with a given name win.
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in ReportChildren(package.LogsDirectory))
            {
                if (File.Exists(file) && String.Equals(Path.GetExtension(file), ".log", StringComparison.OrdinalIgnoreCase))
                    files[Path.GetFileName(file)] = file;
            }

            string options = Path.Combine(package.Root, "options.ini");
            var attributes = Attributes(options);
            if (attributes.HasValue && (attributes.Value & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0)
                files["options.ini"] = options;

            AddDataLogs(Path.Combine(package.Root, "data"), files);
            if (files.Count == 0) throw new InvalidOperationException(Localization.T("error.noLogsOrSettings"));

            string user = Environment.GetEnvironmentVariable("USERNAME");
            if (String.IsNullOrEmpty(user)) user = Environment.UserName;
            var userPath = new Regex(@"([\\/]Users[\\/])" + Regex.Escape(user),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            WriteZip(destination, true, zip =>
            {
                foreach (var file in files)
                {
                    string report;
                    using (var input = new FileStream(file.Value, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(input, Encoding.UTF8, true))
                        report = userPath.Replace(reader.ReadToEnd(), "$1<user>");

                    using (var writer = new StreamWriter(zip.CreateEntry(file.Key).Open(), new UTF8Encoding(false)))
                        writer.Write(report);
                }
            });
        }

        private static Dictionary<string, byte[]> ReadArchive(string path)
        {
            var incoming = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var input = File.OpenRead(path))
            {
                if (input.Length > MaxArchiveBytes) throw new InvalidDataException(Localization.T("error.settingsArchiveTooLarge"));
                using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
                {
                    if (zip.Entries.Count > MaxEntries) throw new InvalidDataException(Localization.T("error.archiveTooManyEntries"));
                    foreach (var entry in zip.Entries)
                    {
                        bool directory;
                        string name = ValidateEntry(entry, out directory);
                        if (!seen.Add(name)) throw new InvalidDataException(Localization.T("error.settingsArchiveDuplicate"));
                        if (directory || Array.FindIndex(SettingsNames, item => String.Equals(item, name, StringComparison.OrdinalIgnoreCase)) < 0)
                            continue;

                        long length = entry.Length;
                        CheckLength(length);
                        using (var content = entry.Open())
                            incoming.Add(name, ReadSettingsBytes(content, (int)length));
                    }
                }
            }

            if (incoming.Count == 0) throw new InvalidDataException(Localization.T("error.noLarpSettings"));
            return incoming;
        }

        private static string ValidateEntry(ZipArchiveEntry entry, out bool directory)
        {
            string path = entry.FullName.Replace('\\', '/');
            int attributes = entry.ExternalAttributes;
            int unixKind = (attributes >> 16) & 0xf000;
            directory = path.EndsWith("/", StringComparison.Ordinal)
                || (attributes & (int)FileAttributes.Directory) != 0 || unixKind == 0x4000;
            if (path.EndsWith("/", StringComparison.Ordinal)) path = path.Substring(0, path.Length - 1);

            if ((attributes & (int)FileAttributes.ReparsePoint) != 0
                || (unixKind != 0 && unixKind != 0x8000 && unixKind != 0x4000)
                || (directory && entry.Length != 0))
                throw new InvalidDataException(Localization.T("error.zipDangerousEntry"));

            foreach (string part in path.Split('/'))
            {
                if (part.Length == 0 || part.EndsWith(".", StringComparison.Ordinal)
                    || part.EndsWith(" ", StringComparison.Ordinal) || part.IndexOfAny(InvalidNameChars) >= 0
                    || DeviceName.IsMatch(part))
                    throw new InvalidDataException(Localization.T("error.zipDangerousPath"));
            }

            return path;
        }

        private static Dictionary<string, byte[]> ReadCurrentSettings(LarpPackage package)
        {
            var current = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in SettingsNames)
            {
                string path = ExistingSettingsPath(package.Root, name);
                if (path == null) continue;
                using (var input = File.OpenRead(path))
                {
                    long length = input.Length;
                    CheckLength(length);
                    current.Add(name, ReadSettingsBytes(input, (int)length));
                }
            }
            return current;
        }

        private static string ExistingSettingsPath(string root, string name)
        {
            string[] parts = name.Split('/');
            string path = root;
            for (int i = 0; i < parts.Length; i++)
            {
                path = Path.Combine(path, parts[i]);
                var attributes = Attributes(path);
                if (!attributes.HasValue) return null;
                bool expectedDirectory = i < parts.Length - 1;
                bool isDirectory = (attributes.Value & FileAttributes.Directory) != 0;
                if ((attributes.Value & FileAttributes.ReparsePoint) != 0 || isDirectory != expectedDirectory)
                    throw new IOException(Localization.Format("error.invalidSettingPath", name));
            }
            return path;
        }

        private static void CheckLength(long length)
        {
            if (length < 0 || length > MaxSettingsBytes)
                throw new InvalidDataException(Localization.T("error.settingTooLarge"));
        }

        private static byte[] ReadSettingsBytes(Stream input, int length)
        {
            var bytes = new byte[length];
            int offset = 0;
            while (offset < length)
            {
                int count = input.Read(bytes, offset, length - offset);
                if (count == 0) throw new InvalidDataException(Localization.T("error.settingIncomplete"));
                offset += count;
            }
            if (input.ReadByte() != -1) throw new InvalidDataException(Localization.T("error.settingWrongSize"));
            return bytes;
        }

        private static void WriteSettings(string destination, Dictionary<string, byte[]> files, bool overwrite)
        {
            WriteZip(destination, overwrite, zip =>
            {
                foreach (string name in SettingsNames)
                {
                    byte[] bytes;
                    if (!files.TryGetValue(name, out bytes)) continue;
                    using (var output = zip.CreateEntry(name).Open())
                        output.Write(bytes, 0, bytes.Length);
                }
            });
        }

        private static void WriteZip(string destination, bool overwrite, Action<ZipArchive> write)
        {
            destination = Path.GetFullPath(destination);
            string temporary = Path.Combine(Path.GetDirectoryName(destination), ".lge-" + Path.GetRandomFileName());
            var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write);
            try
            {
                using (output)
                using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
                    write(zip);

                if (overwrite && File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            }
            finally
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void AddDataLogs(string directory, Dictionary<string, string> files)
        {
            foreach (string path in ReportChildren(directory))
            {
                string name = Path.GetFileName(path);
                if (Directory.Exists(path))
                {
                    if (!String.Equals(name, "saves", StringComparison.OrdinalIgnoreCase)) AddDataLogs(path, files);
                }
                else if (String.Equals(name, "settings.ini", StringComparison.OrdinalIgnoreCase)
                      || String.Equals(name, "crashes.log", StringComparison.OrdinalIgnoreCase))
                    files[name] = path;
            }
        }

        private static IEnumerable<string> ReportChildren(string directory)
        {
            var attributes = Attributes(directory);
            if (!attributes.HasValue || (attributes.Value & FileAttributes.Directory) == 0
                || (attributes.Value & FileAttributes.ReparsePoint) != 0)
                yield break;

            foreach (string path in Directory.EnumerateFileSystemEntries(directory))
            {
                attributes = Attributes(path);
                if (attributes.HasValue && (attributes.Value & (FileAttributes.Hidden | FileAttributes.ReparsePoint)) == 0)
                    yield return path;
            }
        }

        private static FileAttributes? Attributes(string path)
        {
            try { return File.GetAttributes(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }
    }
}
