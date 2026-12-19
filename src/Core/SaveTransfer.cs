using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SixLauncher
{
    internal sealed class SaveArchiveFile
    {
        public string Path;
        public long Length;
        public string Sha256;
        public string ModifiedUtc;
    }

    internal sealed class SaveArchiveManifest
    {
        public int FormatVersion = 1;
        public int SaveFormatVersion = 2;
        public int SourceEngine = -1;
        public string ArchiveId;
        public string Name;
        public string EngineName;
        public string SourceBuild;
        public string Account;
        public string TitleId;
        public string Container;
        public string VersionFolder;
        public string DisplayName;
        public string GameDateUtc;
        public bool GameDateReliable;
        public string ArchivedAtUtc;
        public List<SaveArchiveFile> Files = new List<SaveArchiveFile>();
    }

    internal sealed class SaveArchiveInfo
    {
        public string FilePath;
        public string ArchiveId;
        public string Name;
        public string EngineName;
        public int SourceEngine = -1;
        public int SaveFormatVersion;
        public string SourceBuild;
        public string Account;
        public string TitleId;
        public string Container;
        public string VersionFolder;
        public string DisplayName;
        public DateTime? GameDateUtc;
        public bool GameDateReliable;
        public DateTime? ArchivedAtUtc;
        public long TotalBytes;
        public bool IsValid;
        public string ProblemKey;
        public string ProblemDetail;
        public SaveArchiveManifest Manifest;
    }

    internal sealed class SaveTransferJournal
    {
        public string Status;
        public string TargetRoot;
        public string TargetContainer;
        public string BackupPath;
        public string StagePath;
        public string OldPath;
        public string SourceFingerprint;
        public string TargetFingerprint;
        public string OriginalFingerprint;
        public string BackupFingerprint;
        public string UndoTempPath;
        public string DateUtc;
    }

    internal sealed class SaveOperationResult
    {
        public bool Success;
        public string MessageKey;
        public string Detail;
        public string BackupPath;
        public string TargetPath;
        public SaveContainerInfo Save;
        public SaveArchiveInfo Archive;
        public bool CanUndo;
    }

    internal sealed class AutoArchiveResult
    {
        public bool Success;
        public bool Archived;
        public string MessageKey;
        public string Detail;
        public readonly List<SaveArchiveInfo> Archives = new List<SaveArchiveInfo>();
        public readonly List<SaveContainerInfo> Ambiguous = new List<SaveContainerInfo>();
    }

    internal sealed class SaveManager
    {
        private readonly string appDataRoot;
        public readonly string ArchivesDirectory;
        public readonly string BackupsDirectory;
        public readonly string JournalPath;
        public readonly string PendingAutoArchivePath;
        private readonly SaveCompatibilityMatrix compatibility;
        public SaveCompatibilityMatrix Compatibility { get { return compatibility; } }

        public SaveManager(string appDataRoot)
            : this(appDataRoot, null)
        {
        }

        public SaveManager(string appDataRoot, SaveCompatibilityMatrix compatibility)
        {
            this.appDataRoot = Path.GetFullPath(appDataRoot);
            ArchivesDirectory = Path.Combine(this.appDataRoot, "save-archives");
            BackupsDirectory = Path.Combine(this.appDataRoot, "save-backups");
            JournalPath = Path.Combine(this.appDataRoot, "save-transfer-journal.json");
            PendingAutoArchivePath = Path.Combine(this.appDataRoot, "save-auto-archive.json");
            this.compatibility = compatibility ?? new SaveCompatibilityMatrix();
        }

        public void WritePendingAutoArchive(SaveFingerprintSnapshot snapshot)
        {
            if (snapshot == null) return;
            Directory.CreateDirectory(appDataRoot);
            string temporary = PendingAutoArchivePath + ".tmp-" + Guid.NewGuid().ToString("N");
            File.WriteAllText(temporary, Serialize(snapshot), new UTF8Encoding(false));
            if (File.Exists(PendingAutoArchivePath)) File.Replace(temporary, PendingAutoArchivePath, null);
            else File.Move(temporary, PendingAutoArchivePath);
        }

        public AutoArchiveResult ArchiveAfterExit(SaveFingerprintSnapshot before, int engine, LarpPackage package)
        {
            var result = new AutoArchiveResult();
            if (before == null) { result.Success = true; result.MessageKey = "save.auto.noChange"; return result; }
            if (package != null && package.IsRunning())
            {
                result.Success = false; result.MessageKey = "save.error.gameRunning"; return result;
            }
            SaveScanResult scan = SaveRepository.Scan(engine, package);
            if (!scan.Accessible || (!scan.RootExists && before.Containers.Count > 0) ||
                scan.Containers.Any(save => !save.IntegrityOk &&
                    (save.Kind == SaveContainerKind.Game || before.Containers.ContainsKey(save.ContainerPath) ||
                        save.ContainerName.StartsWith("SARC", StringComparison.OrdinalIgnoreCase))))
            {
                result.MessageKey = "save.error.accessDenied";
                return result;
            }
            var changed = new List<SaveContainerInfo>();
            foreach (SaveContainerInfo save in scan.Games)
            {
                if (!save.IntegrityOk) continue;
                string previous;
                if (!before.Containers.TryGetValue(save.ContainerPath, out previous) ||
                    !String.Equals(previous, save.Fingerprint, StringComparison.OrdinalIgnoreCase))
                    changed.Add(save);
            }
            if (changed.Count == 0)
            {
                ClearPendingAutoArchive();
                result.Success = true; result.MessageKey = "save.auto.noChange"; return result;
            }
            foreach (var group in changed.GroupBy(item => item.Account + "/" + item.TitleId))
            {
                var reliable = group.Where(item => item.DateReliable).ToList();
                var candidates = reliable.Count > 0 ? reliable : group.ToList();
                DateTime newest = candidates.Max(item => (item.GameDateUtc ?? item.FileDateUtc ?? DateTime.MinValue));
                var winners = candidates.Where(item => (item.GameDateUtc ?? item.FileDateUtc ?? DateTime.MinValue) == newest).ToList();
                if (winners.Count != 1)
                {
                    foreach (SaveContainerInfo tie in winners) { tie.IsTie = true; result.Ambiguous.Add(tie); }
                    continue;
                }
                result.Archives.Add(CreateArchive(winners[0], null));
            }
            result.Archived = result.Archives.Count > 0;
            result.Success = result.Ambiguous.Count == 0;
            result.MessageKey = result.Ambiguous.Count > 0 ? "save.auto.ambiguous" :
                result.Archived ? "save.auto.archived" : "save.auto.noChange";
            if (result.Success) ClearPendingAutoArchive();
            return result;
        }

        public AutoArchiveResult RecoverPendingAutoArchive(LarpPackage package)
        {
            if (!File.Exists(PendingAutoArchivePath)) return null;
            if (package != null && package.IsRunning()) return null;
            try
            {
                SaveFingerprintSnapshot snapshot = Deserialize<SaveFingerprintSnapshot>(File.ReadAllText(PendingAutoArchivePath, Encoding.UTF8));
                if (snapshot == null || snapshot.Containers == null || snapshot.Engine < 0 || snapshot.Engine >= EngineCatalog.Names.Length)
                {
                    ClearPendingAutoArchive();
                    return new AutoArchiveResult { Success = false, MessageKey = "save.error.recoveryFailed", Detail = "Invalid auto-archive snapshot" };
                }
                LarpPackage scanPackage = package != null && String.Equals(Path.GetFullPath(package.Root), Path.GetFullPath(snapshot.PackageRoot), StringComparison.OrdinalIgnoreCase)
                    ? package : (!String.IsNullOrWhiteSpace(snapshot.PackageRoot) && Directory.Exists(snapshot.PackageRoot)
                        ? new LarpPackage(snapshot.PackageRoot, EngineCatalog.IsVodka(snapshot.Engine)) : null);
                if (scanPackage == null)
                    return new AutoArchiveResult { MessageKey = "save.error.accessDenied" };
                return ArchiveAfterExit(snapshot, snapshot.Engine, scanPackage);
            }
            catch (Exception error)
            {
                return new AutoArchiveResult { Success = false, MessageKey = "save.error.recoveryFailed", Detail = error.Message };
            }
        }

        public void ClearPendingAutoArchive()
        {
            try { if (File.Exists(PendingAutoArchivePath)) File.Delete(PendingAutoArchivePath); }
            catch (Exception) { }
        }

        public SaveArchiveInfo CreateArchive(SaveContainerInfo save, string name = null)
        {
            if (save == null || save.Kind != SaveContainerKind.Game || !save.IntegrityOk)
                throw new InvalidDataException(Localization.T("save.error.incompleteSource"));
            Directory.CreateDirectory(ArchivesDirectory);
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string id = stamp + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string target = Path.Combine(ArchivesDirectory, id + ".zip");
            string temporary = target + ".tmp-" + Guid.NewGuid().ToString("N");
            var manifest = new SaveArchiveManifest
            {
                ArchiveId = id,
                Name = String.IsNullOrWhiteSpace(name) ? save.DisplayName : name.Trim(),
                EngineName = save.EngineName,
                SourceEngine = save.Engine,
                SaveFormatVersion = save.FormatVersion,
                SourceBuild = save.Build,
                Account = save.Account,
                TitleId = save.TitleId,
                Container = save.ContainerName,
                VersionFolder = save.VersionFolder,
                DisplayName = save.DisplayName,
                GameDateUtc = save.GameDateUtc.HasValue ? save.GameDateUtc.Value.ToString("o", CultureInfo.InvariantCulture) : "",
                GameDateReliable = save.DateReliable,
                ArchivedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    foreach (string file in Directory.GetFiles(save.ContainerPath, "*", SearchOption.AllDirectories).OrderBy(item => item, StringComparer.OrdinalIgnoreCase))
                    {
                        string relative = SaveRepository.MakeRelative(file, save.ContainerPath);
                        ValidateRelative(relative);
                        manifest.Files.Add(new SaveArchiveFile
                        {
                            Path = relative, Length = new FileInfo(file).Length, Sha256 = SaveRepository.FileHash(file),
                            ModifiedUtc = File.GetLastWriteTimeUtc(file).ToString("o", CultureInfo.InvariantCulture)
                        });
                        var entry = zip.CreateEntry("payload/" + relative, CompressionLevel.Optimal);
                        using (var output = entry.Open())
                        using (var input = File.OpenRead(file))
                            input.CopyTo(output);
                    }
                    var manifestEntry = zip.CreateEntry("manifest.json", CompressionLevel.Optimal);
                    using (var writer = new StreamWriter(manifestEntry.Open(), new UTF8Encoding(false)))
                        writer.Write(Serialize(manifest));
                }
                File.Move(temporary, target);
            }
            catch (Exception)
            {
                TryDeleteFile(temporary);
                throw;
            }
            return ReadArchive(target, true);
        }

        public List<SaveArchiveInfo> ListArchives()
        {
            var list = new List<SaveArchiveInfo>();
            if (!Directory.Exists(ArchivesDirectory)) return list;
            foreach (string file in Directory.GetFiles(ArchivesDirectory, "*.zip").OrderByDescending(item => item, StringComparer.OrdinalIgnoreCase))
            {
                try { list.Add(ReadArchive(file, true)); }
                catch (Exception error)
                {
                    list.Add(new SaveArchiveInfo { FilePath = file, ArchiveId = Path.GetFileNameWithoutExtension(file), IsValid = false, ProblemKey = "save.problem.archiveUnreadable", ProblemDetail = error.Message });
                }
            }
            return list;
        }

        public SaveArchiveInfo VerifyArchive(SaveArchiveInfo archive)
        {
            if (archive == null || !File.Exists(archive.FilePath))
                throw new FileNotFoundException(Localization.T("save.error.archiveMissing"));
            return ReadArchive(archive.FilePath, true);
        }

        public SaveArchiveInfo ImportArchive(string sourceZip)
        {
            if (String.IsNullOrWhiteSpace(sourceZip) || !File.Exists(sourceZip))
                throw new FileNotFoundException(Localization.T("save.error.archiveMissing"));
            SaveArchiveInfo verified = ReadArchive(sourceZip, true);
            if (!verified.IsValid) throw new InvalidDataException(Localization.T("save.error.archiveInvalid") + " " + (verified.ProblemDetail ?? ""));
            Directory.CreateDirectory(ArchivesDirectory);
            string baseName = Path.GetFileNameWithoutExtension(sourceZip);
            if (String.IsNullOrWhiteSpace(baseName)) baseName = verified.ArchiveId;
            foreach (char ch in Path.GetInvalidFileNameChars()) baseName = baseName.Replace(ch, '_');
            string destination = Path.Combine(ArchivesDirectory, baseName + ".zip");
            if (File.Exists(destination)) destination = Path.Combine(ArchivesDirectory, baseName + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".zip");
            File.Copy(sourceZip, destination);
            return ReadArchive(destination, true);
        }

        public void ExportArchive(SaveArchiveInfo archive, string destination)
        {
            if (archive == null || !File.Exists(archive.FilePath))
                throw new FileNotFoundException(Localization.T("save.error.archiveMissing"));
            SaveArchiveInfo verified = ReadArchive(archive.FilePath, true);
            if (!verified.IsValid) throw new InvalidDataException(Localization.T("save.error.archiveInvalid"));
            string directory = Path.GetDirectoryName(Path.GetFullPath(destination));
            if (!String.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.Copy(archive.FilePath, destination, true);
        }

        public SaveArchiveInfo ReadArchive(string filePath, bool verifyHashes)
        {
            var info = new SaveArchiveInfo { FilePath = Path.GetFullPath(filePath) };
            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                if (zip.Entries.Count > 10000) throw new InvalidDataException(Localization.T("save.error.archiveTooLarge"));
                foreach (var entry in zip.Entries)
                {
                    string entryName = entry.FullName.Replace('\\', '/');
                    if (entryName.EndsWith("/", StringComparison.Ordinal)) continue;
                    ValidateRelative(entryName);
                }
                ZipArchiveEntry manifestEntry = zip.GetEntry("manifest.json");
                if (manifestEntry == null) throw new InvalidDataException(Localization.T("save.error.archiveInvalid"));
                string json;
                using (var reader = new StreamReader(manifestEntry.Open(), Encoding.UTF8, true)) json = reader.ReadToEnd();
                SaveArchiveManifest manifest = Deserialize<SaveArchiveManifest>(json);
                if (manifest == null || manifest.FormatVersion != 1 || String.IsNullOrEmpty(manifest.ArchiveId) ||
                    String.IsNullOrEmpty(manifest.Account) || String.IsNullOrEmpty(manifest.TitleId) ||
                    String.IsNullOrEmpty(manifest.Container) || manifest.Files == null)
                    throw new InvalidDataException(Localization.T("save.error.archiveInvalid"));
                ValidateRelative(manifest.Account + "/" + manifest.TitleId + "/" + manifest.Container);
                var files = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in zip.Entries)
                {
                    string normalized = entry.FullName.Replace('\\', '/');
                    if (normalized.StartsWith("payload/", StringComparison.OrdinalIgnoreCase))
                        files[normalized.Substring("payload/".Length)] = entry;
                }
                info.Manifest = manifest;
                info.ArchiveId = manifest.ArchiveId;
                info.Name = manifest.Name;
                info.EngineName = manifest.EngineName;
                info.SourceEngine = manifest.SourceEngine >= 0 ? manifest.SourceEngine : EngineFromName(manifest.EngineName);
                info.SaveFormatVersion = manifest.SaveFormatVersion;
                info.SourceBuild = manifest.SourceBuild;
                info.Account = manifest.Account;
                info.TitleId = manifest.TitleId;
                info.Container = manifest.Container;
                info.VersionFolder = manifest.VersionFolder;
                info.DisplayName = manifest.DisplayName;
                info.GameDateUtc = ParseDate(manifest.GameDateUtc);
                info.GameDateReliable = manifest.GameDateReliable;
                info.ArchivedAtUtc = ParseDate(manifest.ArchivedAtUtc);
                info.IsValid = true;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in manifest.Files)
                {
                    ValidateRelative(item.Path);
                    if (!seen.Add(item.Path)) { info.IsValid = false; info.ProblemKey = "save.problem.archiveDuplicate"; break; }
                    ZipArchiveEntry entry;
                    if (!files.TryGetValue(item.Path, out entry)) { info.IsValid = false; info.ProblemKey = "save.problem.archiveMissingFile"; info.ProblemDetail = item.Path; break; }
                    info.TotalBytes += item.Length;
                    if (entry.Length != item.Length) { info.IsValid = false; info.ProblemKey = "save.problem.archiveSizeMismatch"; info.ProblemDetail = item.Path; break; }
                    if (verifyHashes)
                    {
                        string actual = HashStream(entry.Open());
                        if (!String.Equals(actual, item.Sha256, StringComparison.OrdinalIgnoreCase)) { info.IsValid = false; info.ProblemKey = "save.problem.archiveHashMismatch"; info.ProblemDetail = item.Path; break; }
                    }
                }
                if (info.IsValid && files.Count != seen.Count)
                {
                    info.IsValid = false;
                    info.ProblemKey = "save.problem.archiveExtraFile";
                }
            }
            return info;
        }

        public SaveOperationResult TransferSave(SaveContainerInfo source, int targetEngine, LarpPackage targetPackage,
            string targetDataRootOverride = null, long? availableBytesOverride = null)
        {
            return TransferSaveToAccount(source, targetEngine, targetPackage, null, targetDataRootOverride, availableBytesOverride);
        }

        public SaveOperationResult TransferSaveToAccount(SaveContainerInfo source, int targetEngine, LarpPackage targetPackage,
            string targetAccount, string targetDataRootOverride = null, long? availableBytesOverride = null)
        {
            if (source == null || source.Kind != SaveContainerKind.Game || !source.IntegrityOk)
                return Failure("save.error.incompleteSource");
            if (targetPackage != null && targetPackage.IsRunning()) return Failure("save.error.gameRunning");
            if (source.FormatVersion != 2) return Failure("save.error.unsupportedFormat");
            string targetBuild = targetPackage == null ? "" : EngineCatalog.VersionOf(targetPackage);
            SaveRouteStatus route = compatibility.Check(source.Engine, source.Build, targetEngine, targetBuild, source.FormatVersion);
            if (route == SaveRouteStatus.Incompatible) return Failure("save.error.unsupportedFormat");
            if (route != SaveRouteStatus.Validated) return Failure("save.error.routeUnverified");
            string targetRoot = SaveRepository.DataRoot(targetEngine, targetPackage, targetDataRootOverride);
            if (String.IsNullOrWhiteSpace(targetRoot)) return Failure("save.error.targetUnavailable");
            string targetSaves = Path.Combine(targetRoot, "7952987A", "saves");
            string destinationAccount = String.IsNullOrWhiteSpace(targetAccount) ? source.Account : targetAccount.Trim();
            string targetContainer = Path.Combine(targetSaves, destinationAccount, source.TitleId, source.ContainerName);
            if (String.Equals(Path.GetFullPath(source.ContainerPath), Path.GetFullPath(targetContainer), StringComparison.OrdinalIgnoreCase))
                return Failure("save.error.sameTarget");
            string accountProblem = AccountConflict(targetSaves, destinationAccount);
            if (accountProblem != null) return Failure(accountProblem);
            long existingBytes = Directory.Exists(targetContainer) ? SaveRepository.DirectorySize(targetContainer) : 0;
            long required = source.TotalBytes * 2 + existingBytes + 1048576;
            string spaceProblem = CheckSpace(targetRoot, required, availableBytesOverride);
            if (spaceProblem != null) return Failure(spaceProblem);

            string titleDir = Path.Combine(targetSaves, destinationAccount, source.TitleId);
            Directory.CreateDirectory(titleDir);
            string stage = Path.Combine(titleDir, ".sixlauncher-stage-" + Guid.NewGuid().ToString("N"));
            try
            {
                CopyDirectory(source.ContainerPath, stage);
                if (!String.Equals(SaveRepository.HashDirectory(stage), source.Fingerprint, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("copied content differs from source");
                return InstallStaged(stage, source.Fingerprint, source.TotalBytes, destinationAccount, source.TitleId, source.ContainerName,
                    targetSaves, targetRoot, targetEngine, source);
            }
            catch (Exception error)
            {
                TryDeleteDirectory(stage);
                return Failure("save.error.transferFailed", error.Message);
            }
        }

        public SaveOperationResult RestoreArchive(SaveArchiveInfo archive, int targetEngine, LarpPackage targetPackage,
            string targetDataRootOverride = null, long? availableBytesOverride = null)
        {
            return RestoreArchiveToAccount(archive, targetEngine, targetPackage, null, targetDataRootOverride, availableBytesOverride);
        }

        public SaveOperationResult RestoreArchiveToAccount(SaveArchiveInfo archive, int targetEngine, LarpPackage targetPackage,
            string targetAccount, string targetDataRootOverride = null, long? availableBytesOverride = null)
        {
            if (archive == null) return Failure("save.error.archiveMissing");
            SaveArchiveInfo verified = VerifyArchive(archive);
            if (!verified.IsValid) return Failure("save.error.archiveInvalid", verified.ProblemDetail);
            if (targetPackage != null && targetPackage.IsRunning()) return Failure("save.error.gameRunning");
            SaveArchiveManifest manifest = verified.Manifest;
            string targetBuild = targetPackage == null ? "" : EngineCatalog.VersionOf(targetPackage);
            int sourceEngine = manifest.SourceEngine >= 0 ? manifest.SourceEngine : EngineFromName(manifest.EngineName);
            if (manifest.SaveFormatVersion != 2) return Failure("save.error.unsupportedFormat");
            SaveRouteStatus route = compatibility.Check(sourceEngine, manifest.SourceBuild, targetEngine, targetBuild, manifest.SaveFormatVersion);
            if (route == SaveRouteStatus.Incompatible) return Failure("save.error.unsupportedFormat");
            if (route != SaveRouteStatus.Validated) return Failure("save.error.routeUnverified");
            string targetRoot = SaveRepository.DataRoot(targetEngine, targetPackage, targetDataRootOverride);
            if (String.IsNullOrWhiteSpace(targetRoot)) return Failure("save.error.targetUnavailable");
            string targetSaves = Path.Combine(targetRoot, "7952987A", "saves");
            string destinationAccount = String.IsNullOrWhiteSpace(targetAccount) ? manifest.Account : targetAccount.Trim();
            string targetContainer = Path.Combine(targetSaves, destinationAccount, manifest.TitleId, manifest.Container);
            string accountProblem = AccountConflict(targetSaves, destinationAccount);
            if (accountProblem != null) return Failure(accountProblem);
            string titleDir = Path.Combine(targetSaves, destinationAccount, manifest.TitleId);
            long existingBytes = Directory.Exists(targetContainer) ? SaveRepository.DirectorySize(targetContainer) : 0;
            long required = verified.TotalBytes * 2 + existingBytes + 1048576;
            string spaceProblem = CheckSpace(targetRoot, required, availableBytesOverride);
            if (spaceProblem != null) return Failure(spaceProblem);
            Directory.CreateDirectory(titleDir);
            string stage = Path.Combine(titleDir, ".sixlauncher-stage-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(stage);
                using (var stream = new FileStream(verified.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    foreach (SaveArchiveFile file in manifest.Files)
                    {
                        ValidateRelative(file.Path);
                        ZipArchiveEntry entry = zip.GetEntry("payload/" + file.Path);
                        if (entry == null) throw new InvalidDataException("missing archive payload " + file.Path);
                        string destination = Path.GetFullPath(Path.Combine(stage, file.Path.Replace('/', Path.DirectorySeparatorChar)));
                        string rootPrefix = Path.GetFullPath(stage) + Path.DirectorySeparatorChar;
                        if (!destination.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("archive path escapes destination");
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        using (var input = entry.Open())
                        using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write))
                            input.CopyTo(output);
                        if (new FileInfo(destination).Length != file.Length || !String.Equals(SaveRepository.FileHash(destination), file.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("archive file verification failed: " + file.Path);
                        DateTime modified;
                        if (DateTime.TryParse(file.ModifiedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out modified))
                            File.SetLastWriteTimeUtc(destination, modified.ToUniversalTime());
                    }
                }
                return InstallStaged(stage, SaveRepository.HashDirectory(stage), verified.TotalBytes, destinationAccount, manifest.TitleId, manifest.Container,
                    targetSaves, targetRoot, targetEngine, null, verified);
            }
            catch (Exception error)
            {
                TryDeleteDirectory(stage);
                return Failure("save.error.restoreFailed", error.Message);
            }
        }

        private SaveOperationResult InstallStaged(string stage, string fingerprint, long totalBytes, string account, string title, string container,
            string targetSaves, string targetRoot, int targetEngine, SaveContainerInfo source = null, SaveArchiveInfo archive = null)
        {
            if (File.Exists(JournalPath))
            {
                SaveTransferJournal pending = DeserializeJournal(File.ReadAllText(JournalPath, Encoding.UTF8));
                if (pending != null && (pending.Status == "prepared" || pending.Status == "verified" ||
                    pending.Status == "needsAttention" || pending.Status == "undoPrepared"))
                    throw new IOException("A save operation is awaiting recovery");
            }
            string targetContainer = Path.Combine(targetSaves, account, title, container);
            string backup = null;
            string oldPath = targetContainer + ".sixlauncher-old-" + Guid.NewGuid().ToString("N");
            string originalFingerprint = Directory.Exists(targetContainer) ? SaveRepository.HashDirectory(targetContainer) : "";
            bool prepared = false;
            bool verified = false;
            bool installed = false;
            bool movedOld = false;
            try
            {
                if (Directory.Exists(targetContainer))
                {
                    string backupRoot = Path.Combine(BackupsDirectory, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    backup = Path.Combine(backupRoot, account, title, container);
                    CopyDirectory(targetContainer, backup);
                    if (!String.Equals(SaveRepository.HashDirectory(backup), originalFingerprint, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("backup verification failed");
                }
                WriteJournal(new SaveTransferJournal
                {
                    Status = "prepared", TargetRoot = targetSaves, TargetContainer = targetContainer, BackupPath = backup,
                    StagePath = stage, OldPath = oldPath, SourceFingerprint = fingerprint,
                    OriginalFingerprint = originalFingerprint,
                    BackupFingerprint = backup == null ? "" : originalFingerprint,
                    DateUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
                });
                prepared = true;
                if (!MatchesDirectory(targetContainer, originalFingerprint))
                    throw new IOException("target changed during transfer");
                if (Directory.Exists(targetContainer))
                {
                    Directory.Move(targetContainer, oldPath);
                    movedOld = true;
                }
                Directory.Move(stage, targetContainer);
                installed = true;
                string actual = SaveRepository.HashDirectory(targetContainer);
                if (!String.Equals(actual, fingerprint, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("target verification failed");
                WriteJournal(new SaveTransferJournal
                {
                    Status = "verified", TargetRoot = targetSaves, TargetContainer = targetContainer, BackupPath = backup,
                    StagePath = "", OldPath = oldPath, SourceFingerprint = fingerprint, TargetFingerprint = actual,
                    OriginalFingerprint = originalFingerprint,
                    BackupFingerprint = backup == null ? "" : originalFingerprint,
                    DateUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
                });
                verified = true;
                WriteJournal(new SaveTransferJournal
                {
                    Status = "completed", TargetRoot = targetSaves, TargetContainer = targetContainer, BackupPath = backup,
                    StagePath = "", OldPath = "", SourceFingerprint = fingerprint, TargetFingerprint = actual,
                    OriginalFingerprint = originalFingerprint,
                    BackupFingerprint = backup == null ? "" : originalFingerprint,
                    DateUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
                });
                TryDeleteDirectory(oldPath);
                return new SaveOperationResult
                {
                    Success = true, MessageKey = "save.note.transferred", BackupPath = backup, TargetPath = targetContainer,
                    CanUndo = true, Save = source, Archive = archive
                };
            }
            catch
            {
                if (verified) throw;
                bool rolledBack = false;
                try
                {
                    if (installed && Directory.Exists(targetContainer)) Directory.Delete(targetContainer, true);
                    if (movedOld && Directory.Exists(oldPath)) Directory.Move(oldPath, targetContainer);
                    rolledBack = !movedOld || Directory.Exists(targetContainer);
                }
                catch (Exception) { }
                try
                {
                    if (prepared) WriteJournal(new SaveTransferJournal
                    {
                        Status = rolledBack ? "rolledBack" : "needsAttention", TargetRoot = targetSaves,
                        TargetContainer = targetContainer, BackupPath = backup, StagePath = stage, OldPath = oldPath,
                        SourceFingerprint = fingerprint, OriginalFingerprint = originalFingerprint,
                        BackupFingerprint = backup == null ? "" : originalFingerprint,
                        DateUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
                    });
                }
                catch (Exception) { }
                if (rolledBack) TryDeleteDirectory(stage);
                throw;
            }
        }

        public SaveOperationResult UndoLastTransfer()
        {
            if (!File.Exists(JournalPath)) return Failure("save.error.noUndo");
            try
            {
                SaveTransferJournal journal = DeserializeJournal(File.ReadAllText(JournalPath, Encoding.UTF8));
                if (journal == null || journal.Status != "completed")
                    return Failure("save.error.noUndo");
                if (!IsWithin(journal.TargetContainer, journal.TargetRoot))
                    return Failure("save.error.noUndo");
                ValidateUndoBackup(journal);
                if (String.IsNullOrEmpty(journal.TargetFingerprint) ||
                    !MatchesDirectory(journal.TargetContainer, journal.TargetFingerprint))
                    return Failure("save.error.undoFailed", "The target has changed since the transfer");
                journal.Status = "undoPrepared";
                journal.UndoTempPath = journal.TargetContainer + ".sixlauncher-undo-" + Guid.NewGuid().ToString("N");
                WriteJournal(journal);
                return FinishUndo(journal, "save.note.undone");
            }
            catch (Exception error) { return Failure("save.error.undoFailed", error.Message); }
        }

        public SaveOperationResult RecoverInterruptedTransfer()
        {
            if (!File.Exists(JournalPath)) return null;
            SaveTransferJournal journal;
            try { journal = DeserializeJournal(File.ReadAllText(JournalPath, Encoding.UTF8)); }
            catch (Exception error) { return Failure("save.error.recoveryFailed", error.Message); }
            if (journal == null) return null;
            if (journal.Status == "verified")
            {
                string verifiedRoot = journal.TargetRoot ?? "";
                string verifiedTarget = journal.TargetContainer ?? "";
                string verifiedOld = journal.OldPath ?? "";
                if (String.IsNullOrWhiteSpace(verifiedRoot) || String.IsNullOrWhiteSpace(verifiedTarget) ||
                    !IsWithin(verifiedTarget, verifiedRoot) ||
                    (verifiedOld.Length != 0 && !IsWithin(verifiedOld, verifiedRoot)))
                    return Failure("save.error.recoveryFailed", "Unsafe verified journal path");
                try
                {
                    if (!MatchesDirectory(verifiedTarget, journal.TargetFingerprint ?? journal.SourceFingerprint) ||
                        !Directory.Exists(verifiedTarget))
                        return Failure("save.error.recoveryFailed", "The verified target has changed");
                    journal.Status = "completed";
                    WriteJournal(journal);
                    TryDeleteDirectory(verifiedOld);
                    return null;
                }
                catch (Exception error) { return Failure("save.error.recoveryFailed", error.Message); }
            }
            if (journal.Status == "undoPrepared")
            {
                try { return FinishUndo(journal, "save.note.recovered"); }
                catch (Exception error) { return Failure("save.error.recoveryFailed", error.Message); }
            }
            if (journal.Status != "prepared" && journal.Status != "needsAttention") return null;
            string targetRoot = journal.TargetRoot ?? "";
            string target = journal.TargetContainer ?? "";
            string stage = journal.StagePath ?? "";
            string oldPath = journal.OldPath ?? "";
            if (String.IsNullOrWhiteSpace(targetRoot) || String.IsNullOrWhiteSpace(target) ||
                !IsWithin(target, targetRoot) || (stage.Length != 0 && !IsWithin(stage, targetRoot)) ||
                (oldPath.Length != 0 && !IsWithin(oldPath, targetRoot)))
                return Failure("save.error.recoveryFailed", "Unsafe transfer journal path");
            string original = journal.OriginalFingerprint ?? "";
            string displaced = target + ".sixlauncher-recover";
            try
            {
                if (!MatchesDirectory(target, original))
                {
                    if (Directory.Exists(target) && (String.IsNullOrEmpty(journal.SourceFingerprint) ||
                        !MatchesDirectory(target, journal.SourceFingerprint) || Directory.Exists(displaced)))
                        return Failure("save.error.recoveryFailed", "The target changed during transfer");
                    if (original.Length > 0 && !MatchesDirectory(oldPath, original))
                        return Failure("save.error.recoveryFailed", "The previous target is missing or has changed");
                    if (Directory.Exists(target)) Directory.Move(target, displaced);
                    if (original.Length > 0) Directory.Move(oldPath, target);
                }
                if (!MatchesDirectory(target, original))
                    return Failure("save.error.recoveryFailed", "Recovery verification failed");
                journal.Status = "recovered";
                WriteJournal(journal);
                TryDeleteDirectory(displaced);
                TryDeleteDirectory(stage);
                return new SaveOperationResult { Success = true, MessageKey = "save.note.recovered", TargetPath = target };
            }
            catch (Exception error) { return Failure("save.error.recoveryFailed", error.Message); }
        }

        private static bool MatchesDirectory(string path, string fingerprint)
        {
            return String.IsNullOrEmpty(fingerprint)
                ? !Directory.Exists(path) && !File.Exists(path)
                : Directory.Exists(path) && String.Equals(SaveRepository.HashDirectory(path), fingerprint, StringComparison.OrdinalIgnoreCase);
        }

        private string ValidateUndoBackup(SaveTransferJournal journal)
        {
            string fingerprint = journal.BackupFingerprint ?? journal.OriginalFingerprint;
            if (String.IsNullOrWhiteSpace(journal.BackupPath))
            {
                if (!String.IsNullOrEmpty(fingerprint) || !String.IsNullOrEmpty(journal.OriginalFingerprint))
                    throw new IOException("The expected backup is missing");
                return "";
            }
            if (!IsWithin(journal.BackupPath, BackupsDirectory) || String.IsNullOrEmpty(fingerprint) ||
                !MatchesDirectory(journal.BackupPath, fingerprint))
                throw new IOException("The backup is missing or does not match its recorded fingerprint");
            return fingerprint;
        }

        private SaveOperationResult FinishUndo(SaveTransferJournal journal, string successKey)
        {
            string target = journal.TargetContainer;
            string temporary = journal.UndoTempPath;
            if (!IsWithin(target, journal.TargetRoot) || String.IsNullOrEmpty(temporary) ||
                !temporary.StartsWith(target + ".sixlauncher-undo-", StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(Path.GetDirectoryName(target), Path.GetDirectoryName(temporary), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Unsafe undo journal path");

            string original = ValidateUndoBackup(journal);
            string stage = temporary + ".stage";
            if (!MatchesDirectory(target, original))
            {
                if (Directory.Exists(target) && (Directory.Exists(temporary) ||
                    String.IsNullOrEmpty(journal.TargetFingerprint) || !MatchesDirectory(target, journal.TargetFingerprint)))
                    throw new IOException("The target changed during undo");
                if (original.Length > 0 && !MatchesDirectory(stage, original))
                {
                    TryDeleteDirectory(stage);
                    CopyDirectory(journal.BackupPath, stage);
                    if (!MatchesDirectory(stage, original)) throw new IOException("Undo verification failed");
                }
                if (Directory.Exists(target))
                {
                    if (!MatchesDirectory(target, journal.TargetFingerprint)) throw new IOException("The target changed during undo");
                    Directory.Move(target, temporary);
                }
                if (original.Length > 0) Directory.Move(stage, target);
            }
            if (!MatchesDirectory(target, original)) throw new IOException("Undo verification failed");
            journal.Status = "undone";
            WriteJournal(journal);
            TryDeleteDirectory(temporary);
            TryDeleteDirectory(stage);
            return new SaveOperationResult { Success = true, MessageKey = successKey, TargetPath = target };
        }

        public bool CanUndo
        {
            get
            {
                try
                {
                    if (!File.Exists(JournalPath)) return false;
                    SaveTransferJournal journal = DeserializeJournal(File.ReadAllText(JournalPath, Encoding.UTF8));
                    return journal != null && journal.Status == "completed" && !String.IsNullOrWhiteSpace(journal.TargetContainer);
                }
                catch (Exception) { return false; }
            }
        }

        private static SaveOperationResult Failure(string key, string detail = null)
        {
            return new SaveOperationResult { Success = false, MessageKey = key, Detail = detail ?? "" };
        }

        private static bool IsWithin(string path, string root)
        {
            try
            {
                string fullPath = Path.GetFullPath(path);
                string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        private static int EngineFromName(string name)
        {
            for (int i = 0; i < EngineCatalog.Names.Length; i++)
                if (String.Equals(EngineCatalog.Names[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        private static string AccountConflict(string targetSaves, string account)
        {
            if (!Directory.Exists(targetSaves)) return null;
            string[] accounts;
            try { accounts = Directory.GetDirectories(targetSaves).Select(Path.GetFileName).ToArray(); }
            catch (Exception) { return "save.error.targetUnavailable"; }
            if (accounts.Length == 0) return null;
            return accounts.Any(item => String.Equals(item, account, StringComparison.OrdinalIgnoreCase)) ? null : "save.error.accountConflict";
        }

        private static string CheckSpace(string targetRoot, long required, long? overrideBytes)
        {
            long available;
            if (overrideBytes.HasValue) available = overrideBytes.Value;
            else
            {
                try
                {
                    string root = Path.GetPathRoot(Path.GetFullPath(targetRoot));
                    if (String.IsNullOrEmpty(root)) return "save.error.diskSpace";
                    available = new DriveInfo(root).AvailableFreeSpace;
                }
                catch (Exception) { return "save.error.diskSpace"; }
            }
            return available < required ? "save.error.diskSpace" : null;
        }

        private static void ValidateRelative(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new InvalidDataException("empty archive path");
            string normalized = path.Replace('\\', '/');
            if (normalized.StartsWith("/", StringComparison.Ordinal) || Path.IsPathRooted(normalized) || normalized.Contains(":"))
                throw new InvalidDataException("absolute archive path");
            foreach (string part in normalized.Split('/'))
            {
                if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(" ", StringComparison.Ordinal) ||
                    part.EndsWith(".", StringComparison.Ordinal) || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    throw new InvalidDataException("unsafe archive path: " + path);
            }
        }

        private static DateTime? ParseDate(string value)
        {
            DateTime parsed;
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed) ? parsed.ToUniversalTime() : (DateTime?)null;
        }

        private static string HashStream(Stream stream)
        {
            using (var input = stream)
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(destination, SaveRepository.MakeRelative(directory, source).Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(target);
            }
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string relative = SaveRepository.MakeRelative(file, source).Replace('/', Path.DirectorySeparatorChar);
                string target = Path.Combine(destination, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target, true);
            }
        }

        private void WriteJournal(SaveTransferJournal journal)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(JournalPath));
            string temporary = JournalPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(Serialize(journal));
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                if (File.Exists(JournalPath)) File.Replace(temporary, JournalPath, null);
                else File.Move(temporary, JournalPath);
            }
            finally { TryDeleteFile(temporary); }
        }

        private static SaveTransferJournal DeserializeJournal(string text)
        {
            return Deserialize<SaveTransferJournal>(text);
        }

        private static void TryDeleteDirectory(string path)
        {
            try { if (!String.IsNullOrEmpty(path) && Directory.Exists(path)) Directory.Delete(path, true); }
            catch (Exception) { }
        }

        private static void TryDeleteFile(string path)
        {
            try { if (!String.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); }
            catch (Exception) { }
        }

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { IncludeFields = true };
        private static string Serialize<T>(T value) { return JsonSerializer.Serialize(value, JsonOptions); }
        private static T Deserialize<T>(string text) where T : class { return JsonSerializer.Deserialize<T>(text.TrimStart('\uFEFF'), JsonOptions); }
    }
}
