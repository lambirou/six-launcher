using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SixLauncher
{
    internal enum SaveContainerKind
    {
        Unknown = 0,
        Game = 1,
        Settings = 2,
        Player = 3,
        Photo = 5
    }

    internal sealed class SaveContainerInfo
    {
        public int Engine;
        public string EngineName;
        public string Build;
        public string DataRoot;
        public string SavesRoot;
        public string Account;
        public string TitleId;
        public string ContainerName;
        public string VersionFolder;
        public string ContainerPath;
        public string RelativePath;
        public string DisplayName;
        public SaveContainerKind Kind;
        public int FormatVersion;
        public DateTime? GameDateUtc;
        public DateTime? FileDateUtc;
        public bool DateReliable;
        public bool IntegrityOk;
        public bool IsEstimated;
        public bool IsLatest;
        public bool IsTie;
        public long TotalBytes;
        public string Fingerprint;
        public string ProblemKey;
        public string ProblemDetail;
    }

    internal sealed class SaveScanResult
    {
        public int Engine;
        public string EngineName;
        public string Build;
        public string DataRoot;
        public string SavesRoot;
        public bool RootExists;
        public bool Accessible = true;
        public string Error;
        public readonly List<SaveContainerInfo> Containers = new List<SaveContainerInfo>();
        public readonly List<SaveContainerInfo> Games = new List<SaveContainerInfo>();
        public readonly List<SaveContainerInfo> LatestCandidates = new List<SaveContainerInfo>();
        public SaveContainerInfo Latest;
    }

    internal sealed class SaveFingerprintSnapshot
    {
        public int Engine;
        public string PackageRoot;
        public Dictionary<string, string> Containers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    internal static class SaveRepository
    {
        public static string EngineName(int engine)
        {
            return engine >= 0 && engine < EngineCatalog.Names.Length ? EngineCatalog.Names[engine] : "?";
        }

        public static string DataRoot(int engine, LarpPackage package, string overrideRoot = null)
        {
            if (!String.IsNullOrWhiteSpace(overrideRoot)) return Path.GetFullPath(overrideRoot);
            if (package == null) return null;
            if (engine >= 2)
                return Path.Combine(package.Root, "data");
            return Path.Combine(package.Root, "data");
        }

        public static SaveScanResult Scan(int engine, LarpPackage package, string dataRootOverride = null)
        {
            var result = new SaveScanResult
            {
                Engine = engine,
                EngineName = EngineName(engine),
                Build = package == null ? "" : EngineCatalog.VersionOf(package),
                DataRoot = DataRoot(engine, package, dataRootOverride)
            };
            if (String.IsNullOrWhiteSpace(result.DataRoot))
            {
                result.RootExists = false;
                return result;
            }
            result.SavesRoot = Path.Combine(result.DataRoot, "7952987A", "saves");
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(result.SavesRoot);
                if ((attributes & FileAttributes.Directory) == 0)
                {
                    result.Accessible = false;
                    result.Error = "save.error.notDirectory";
                    return result;
                }
            }
            catch (FileNotFoundException)
            {
                result.RootExists = false;
                return result;
            }
            catch (DirectoryNotFoundException)
            {
                result.RootExists = false;
                return result;
            }
            catch (UnauthorizedAccessException)
            {
                result.Accessible = false;
                result.Error = "save.error.accessDenied";
                return result;
            }
            catch (IOException)
            {
                result.RootExists = false;
                return result;
            }

            result.RootExists = true;
            try
            {
                foreach (string accountDir in Directory.GetDirectories(result.SavesRoot))
                {
                    string account = Path.GetFileName(accountDir);
                    foreach (string titleDir in Directory.GetDirectories(accountDir))
                    {
                        string titleId = Path.GetFileName(titleDir);
                        foreach (string containerDir in Directory.GetDirectories(titleDir))
                        {
                            foreach (string versionDir in Directory.GetDirectories(containerDir))
                            {
                                if (!String.Equals(Path.GetFileName(versionDir), "v", StringComparison.OrdinalIgnoreCase) &&
                                    !Path.GetFileName(versionDir).StartsWith("v", StringComparison.OrdinalIgnoreCase)) continue;
                                SaveContainerInfo info = ReadContainer(engine, package, result, account, titleId, containerDir, versionDir);
                                if (info != null) result.Containers.Add(info);
                            }
                        }
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                result.Accessible = false;
                result.Error = "save.error.accessDenied";
                return result;
            }
            catch (IOException)
            {
                result.Accessible = false;
                result.Error = "save.error.readFailed";
                return result;
            }

            result.Games.AddRange(result.Containers.Where(item => item.Kind == SaveContainerKind.Game));
            MarkLatest(result.Games, result.LatestCandidates);
            result.Latest = result.LatestCandidates.Count == 1 ? result.LatestCandidates[0] : null;
            return result;
        }

        public static SaveFingerprintSnapshot Capture(int engine, LarpPackage package)
        {
            var snapshot = new SaveFingerprintSnapshot
            {
                Engine = engine, PackageRoot = package == null ? "" : package.Root
            };
            SaveScanResult scan = Scan(engine, package);
            foreach (SaveContainerInfo save in scan.Games)
                if (save.IntegrityOk) snapshot.Containers[save.ContainerPath] = save.Fingerprint;
            return snapshot;
        }

        private static SaveContainerInfo ReadContainer(int engine, LarpPackage package, SaveScanResult scan, string account, string titleId, string containerDir, string versionDir)
        {
            var info = new SaveContainerInfo
            {
                Engine = engine,
                EngineName = scan.EngineName,
                Build = scan.Build,
                DataRoot = scan.DataRoot,
                SavesRoot = scan.SavesRoot,
                Account = account,
                TitleId = titleId,
                ContainerName = Path.GetFileName(containerDir),
                VersionFolder = Path.GetFileName(versionDir),
                ContainerPath = containerDir,
                RelativePath = MakeRelative(containerDir, scan.SavesRoot),
                DisplayName = Path.GetFileName(containerDir),
                IntegrityOk = true
            };

            string data = Path.Combine(versionDir, "0");
            string header = Path.Combine(versionDir, "1");
            string manifest = Path.Combine(versionDir, "manifest");
            bool hasData = File.Exists(data), hasHeader = File.Exists(header), hasManifest = File.Exists(manifest);
            info.FileDateUtc = NewestWrite(versionDir);
            info.TotalBytes = DirectorySize(containerDir);
            info.Fingerprint = HashDirectory(containerDir);

            if (!hasData) Fail(info, "save.problem.missingData", "0");
            if (!hasHeader) Fail(info, "save.problem.missingHeader", "1");
            if (!hasManifest) Fail(info, "save.problem.missingManifest", "manifest");

            byte[] head0 = hasData ? ReadPrefix(data, 512) : new byte[0];
            byte[] head1 = hasHeader ? ReadPrefix(header, 296) : new byte[0];
            if (hasData)
            {
                if (head0.Length < 40 || Encoding.ASCII.GetString(head0, 0, 4) != "ASAV")
                    Fail(info, "save.problem.invalidSignature", "0");
                else
                {
                    info.FormatVersion = (int)ReadUInt32(head0, 4);
                    if (info.FormatVersion != 2) Fail(info, "save.problem.unsupportedVersion", info.FormatVersion.ToString(CultureInfo.InvariantCulture));
                    uint kind = ReadUInt32(head0, 8);
                    info.Kind = kind == 1 ? SaveContainerKind.Game : kind == 2 ? SaveContainerKind.Settings :
                        kind == 3 ? SaveContainerKind.Player : kind == 5 ? SaveContainerKind.Photo : SaveContainerKind.Unknown;
                    string name = ReadUtf16(head0, 40, Math.Min(256, head0.Length - 40));
                    if (!String.IsNullOrWhiteSpace(name)) info.DisplayName = name;
                }
            }
            if (hasHeader && head1.Length < 40) Fail(info, "save.problem.invalidHeader", "1");
            if (hasManifest && !ValidManifest(manifest, info.ContainerName)) Fail(info, "save.problem.invalidManifest", "manifest");

            long time0 = hasData && head0.Length >= 40 ? (long)ReadUInt64(head0, 32) : 0;
            long time1 = hasHeader && head1.Length >= 24 ? (long)ReadUInt64(head1, 16) : 0;
            DateTime? dt0 = UnixDate(time0), dt1 = UnixDate(time1);
            if (dt0.HasValue && dt1.HasValue)
            {
                if (Math.Abs((dt0.Value - dt1.Value).TotalSeconds) > 1) Fail(info, "save.problem.timestampMismatch", "");
                else { info.GameDateUtc = dt0.Value; info.DateReliable = true; }
            }
            else if (dt0.HasValue || dt1.HasValue)
            {
                info.GameDateUtc = dt0 ?? dt1;
                info.DateReliable = false;
            }
            else
            {
                info.GameDateUtc = info.FileDateUtc;
                info.DateReliable = false;
            }
            if (!info.DateReliable) info.IsEstimated = true;
            return info;
        }

        private static void Fail(SaveContainerInfo info, string key, string detail)
        {
            info.IntegrityOk = false;
            if (String.IsNullOrEmpty(info.ProblemKey))
            {
                info.ProblemKey = key;
                info.ProblemDetail = detail;
            }
        }

        private static void MarkLatest(List<SaveContainerInfo> games, List<SaveContainerInfo> candidates)
        {
            candidates.Clear();
            foreach (var group in games.GroupBy(item => item.Account + "/" + item.TitleId))
            {
                var valid = group.Where(item => item.IntegrityOk).ToList();
                if (valid.Count == 0) continue;
                var reliable = valid.Where(item => item.DateReliable).ToList();
                if (reliable.Count > 0)
                {
                    DateTime newest = reliable.Max(item => item.GameDateUtc.Value);
                    var winners = reliable.Where(item => item.GameDateUtc.Value == newest).ToList();
                    if (winners.Count == 1) candidates.Add(winners[0]);
                    else foreach (var tie in winners) { tie.IsTie = true; candidates.Add(tie); }
                }
                else
                {
                    var dated = valid.Where(item => (item.GameDateUtc ?? item.FileDateUtc).HasValue).ToList();
                    if (dated.Count == 0) continue;
                    DateTime newest = dated.Max(item => (item.GameDateUtc ?? item.FileDateUtc).Value);
                    var winners = dated.Where(item => (item.GameDateUtc ?? item.FileDateUtc).Value == newest).ToList();
                    if (winners.Count == 1) candidates.Add(winners[0]);
                    else foreach (var tie in winners) { tie.IsTie = true; candidates.Add(tie); }
                }
            }
            // Each account/title pair keeps its own latest save. A different account must not
            // turn two independent latest saves into a tie.
            foreach (var group in candidates.GroupBy(item => item.Account + "/" + item.TitleId))
                if (group.Count() == 1) group.First().IsLatest = true;
        }

        public static string MakeRelative(string path, string root)
        {
            string relative = path.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return relative.Replace('\\', '/');
        }

        public static DateTime? NewestWrite(string directory)
        {
            try
            {
                DateTime? newest = null;
                foreach (string file in Directory.GetFiles(directory))
                {
                    DateTime time = File.GetLastWriteTimeUtc(file);
                    if (!newest.HasValue || time > newest.Value) newest = time;
                }
                return newest;
            }
            catch (Exception) { return null; }
        }

        public static long DirectorySize(string directory)
        {
            long size = 0;
            foreach (string file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            {
                try { size += new FileInfo(file).Length; } catch (IOException) { }
            }
            return size;
        }

        public static string HashDirectory(string directory)
        {
            using (var sha = SHA256.Create())
            {
                var builder = new StringBuilder();
                foreach (string file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories).OrderBy(item => item, StringComparer.OrdinalIgnoreCase))
                {
                    string relative = MakeRelative(file, directory);
                    builder.Append(relative).Append(':').Append(new FileInfo(file).Length).Append(':').Append(FileHash(file)).Append('\n');
                }
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()))).Replace("-", "").ToLowerInvariant();
            }
        }

        public static string FileHash(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static bool ValidManifest(string path, string containerName)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                int offset = 0;
                string logicalName = containerName;
                int suffix = logicalName.IndexOf('~');
                if (suffix >= 0) logicalName = logicalName.Substring(0, suffix);
                for (int index = 0; index < 4; index++)
                {
                    if (offset + 4 > bytes.Length) return false;
                    uint length = ReadUInt32(bytes, offset); offset += 4;
                    if (length > 4096 || offset + length > bytes.Length) return false;
                    string value = Encoding.UTF8.GetString(bytes, offset, (int)length);
                    offset += (int)length;
                    if (index < 2 && !String.Equals(value, logicalName, StringComparison.OrdinalIgnoreCase)) return false;
                }
                return offset == bytes.Length;
            }
            catch (Exception) { return false; }
        }

        private static byte[] ReadPrefix(string path, int count)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] bytes = new byte[Math.Min(count, (int)Math.Min(stream.Length, Int32.MaxValue))];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int read = stream.Read(bytes, offset, bytes.Length - offset);
                        if (read == 0) break;
                        offset += read;
                    }
                    if (offset == bytes.Length) return bytes;
                    byte[] shorter = new byte[offset];
                    Array.Copy(bytes, shorter, offset);
                    return shorter;
                }
            }
            catch (Exception) { return new byte[0]; }
        }

        private static uint ReadUInt32(byte[] bytes, int offset)
        {
            return (uint)(bytes[offset] | bytes[offset + 1] << 8 | bytes[offset + 2] << 16 | bytes[offset + 3] << 24);
        }

        private static ulong ReadUInt64(byte[] bytes, int offset)
        {
            return (ulong)ReadUInt32(bytes, offset) | ((ulong)ReadUInt32(bytes, offset + 4) << 32);
        }

        private static DateTime? UnixDate(long value)
        {
            if (value < 946684800L || value > 4102444800L) return null;
            try { return DateTimeOffset.FromUnixTimeSeconds(value).UtcDateTime; }
            catch (Exception) { return null; }
        }

        private static string ReadUtf16(byte[] bytes, int offset, int count)
        {
            if (count <= 1) return "";
            string value = Encoding.Unicode.GetString(bytes, offset, count - (count % 2));
            int end = value.IndexOf('\0');
            if (end >= 0) value = value.Substring(0, end);
            var clean = new StringBuilder();
            foreach (char ch in value) if (!Char.IsControl(ch)) clean.Append(ch);
            return clean.ToString().Trim();
        }
    }
}
