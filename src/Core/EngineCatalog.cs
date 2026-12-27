using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SixLauncher
{
    internal sealed class Check
    {
        public string Title, Info;
        public bool Ok;
        public Check(string title,bool ok,string info) { Title=title; Ok=ok; Info=info; }
    }

    internal sealed class EngineCatalog
    {
        public static readonly string[] Names = { "LARP AMD", "LarpCity", "Vodka", "Vodka RDNA", "SCL", "LarpMoreBetter", "Vodka Continued" };
        internal static readonly char[] InvalidPortableNameChars =
            Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*").Distinct().ToArray();
        private readonly string[] folders = { "larp-amd", "larpcity-amd", "vodka", "vodka-rdna", "scl", "larp-more-better", "vodka-continued" };
        public static bool IsLarpAmd(int engine) { return engine == 0; }
        public static bool IsLarpCity(int engine) { return engine == 1; }
        public static bool IsVodka(int engine) { return engine == 2 || engine == 3 || engine == 6; }
        public static bool IsScl(int engine) { return engine == 4; }
        public static bool IsLarpMoreBetter(int engine) { return engine == 5; }
        public static bool IsLarpAmdOrScl(int engine) { return engine == 0 || engine == 4; }
        private readonly string apps, versions;
        private readonly SprintState state;

        public EngineCatalog(string fork, SprintStore store)
        {
            apps=Path.GetDirectoryName(fork);
            folders[0]=Path.GetFileName(fork);
            versions=Path.Combine(store.Root,"versions");
            state=store.State;
        }

        public string Active(int i)
        {
            string id;
            return state.Builds.TryGetValue(Names[i],out id) ? id : "";
        }

        private string Base(int i) { return Path.Combine(versions,folders[i]); }
        public LarpPackage Get(int i,string id)
        {
            if (String.IsNullOrEmpty(id)) return new LarpPackage(Path.Combine(apps,folders[i]),IsVodka(i),IsLarpMoreBetter(i));
            if (!Regex.IsMatch(id,@"^[0-9]{8}-[0-9]{6}-[a-f0-9]{8}$")) throw new InvalidDataException(Localization.T("error.invalidVersionId"));
            return new LarpPackage(Path.Combine(Base(i),id,folders[i]),IsVodka(i),IsLarpMoreBetter(i));
        }

        public List<string> Installed(int i)
        {
            var ids=new List<string>{""};
            if (Directory.Exists(Base(i)))
                foreach(var path in Directory.GetDirectories(Base(i)).OrderByDescending(p=>p))
                    if(File.Exists(Path.Combine(path,"installed.txt"))) ids.Add(Path.GetFileName(path));
            return ids;
        }

        public static string VersionOf(LarpPackage p)
        {
            if (!Directory.Exists(p.Root)) return Localization.T("version.absent");
            string version=p.Version();
            if (p.IsVodka)
            {
                version=ReadVodkaVersion(p.Root, p.IsVodkaContinued);
            }
            return String.IsNullOrEmpty(version) ? Localization.T("version.unknown") : version;
        }

        private static readonly Regex ChangelogVersion = new Regex(
            @"^##\s+\[?[vV]?(?<version>\d+(?:\.\d+){1,3}(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?)\]?",
            RegexOptions.CultureInvariant);
        private static readonly Regex ExecutableVersion = new Regex(
            @"\A\s*[vV]?(?<version>\d+\.\d+(?:\.\d+){0,2}(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?)\s*\z",
            RegexOptions.CultureInvariant);
        private static readonly Regex EmbeddedVersionSuffix = new Regex(
            @"(?<version>\d+\.\d+(?:\.\d+)?(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?)\z",
            RegexOptions.CultureInvariant);
        private static readonly byte[] EmbeddedMarker = Encoding.ASCII.GetBytes("VODKA-CPU:");
        private static readonly ConcurrentDictionary<string, EmbeddedVersionCache> EmbeddedVersions =
            new ConcurrentDictionary<string, EmbeddedVersionCache>(StringComparer.OrdinalIgnoreCase);

        private sealed class EmbeddedVersionCache
        {
            public long Length;
            public long ModifiedTicks;
            public string Version;
        }

        private static string ReadVodkaVersion(string root, bool continued)
        {
            string launcher=Path.Combine(root,continued?"vodka-continued-launcher.exe":"vodka-launcher.exe");
            string executable=Path.Combine(root,continued?"vodka-continued.exe":"vodka.exe");
            string version=ReadFileVersion(launcher);
            if (version == null) version=ReadEmbeddedVersion(executable);
            if (version == null)
            {
                string changelog=Path.Combine(root,"CHANGELOG.md");
                if (File.Exists(changelog))
                    version=File.ReadLines(changelog).Take(30).Select(line=>
                        ChangelogVersion.Match(line)).Where(match=>match.Success)
                        .Select(match=>match.Groups["version"].Value).FirstOrDefault(value=>value.Length>0);
            }
            if (version == null) version=ReadFileVersion(executable);
            return version;
        }

        private static string ReadFileVersion(string path)
        {
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length == 0) return null;
                FileVersionInfo info=FileVersionInfo.GetVersionInfo(path);
                string raw=info.ProductVersion;
                if (String.IsNullOrWhiteSpace(raw)) raw=info.FileVersion;
                Match match=ExecutableVersion.Match(raw ?? "");
                return match.Success ? match.Groups["version"].Value : null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is NotSupportedException || error is FormatException)
            {
                return null;
            }
        }

        private static string ReadEmbeddedVersion(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists) return null;
                string key = info.FullName;
                long modified = info.LastWriteTimeUtc.Ticks;
                EmbeddedVersionCache cached;
                if (EmbeddedVersions.TryGetValue(key, out cached) && cached.Length == info.Length && cached.ModifiedTicks == modified)
                    return cached.Version;
                string version = FindEmbeddedVersion(path);
                EmbeddedVersions[key] = new EmbeddedVersionCache { Length = info.Length, ModifiedTicks = modified, Version = version };
                return version;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is NotSupportedException)
            {
                return null;
            }
        }

        private static string FindEmbeddedVersion(string path)
        {
            try
            {
                const int chunkSize = 65536;
                const int overlap = 96;
                byte[] buffer = new byte[chunkSize + overlap];
                int carry = 0;
                using (var stream = File.OpenRead(path))
                {
                    while (true)
                    {
                        int read = stream.Read(buffer, carry, buffer.Length - carry);
                        if (read == 0) break;
                        int total = carry + read;
                        int marker = buffer.AsSpan(0, total).IndexOf(EmbeddedMarker);
                        if (marker > 0)
                        {
                            int start = Math.Max(0, marker - 96);
                            string prefix = Encoding.ASCII.GetString(buffer, start, marker - start);
                            Match match = EmbeddedVersionSuffix.Match(prefix);
                            if (match.Success) return match.Groups["version"].Value;
                        }
                        carry = Math.Min(overlap, total);
                        Array.Copy(buffer, total - carry, buffer, 0, carry);
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is NotSupportedException)
            {
            }
            return null;
        }

        private static bool Present(string path)
        {
            var info=new FileInfo(path);
            return info.Exists && info.Length>0;
        }
        public static List<Check> Inspect(int i,LarpPackage p,string game,bool fsr)
        {
            var list=new List<Check>();
            bool gameOk=LarpPackage.HasGame(game) && Present(Path.Combine(game,"game_scarlett_master.exe"));
            list.Add(new Check(Localization.T("check.gameFolder.title"),gameOk,gameOk ? game : Localization.T("check.gameFolder.missing")));
            var exe=Path.Combine(p.Root,IsVodka(i)?p.VodkaExecutable:IsLarpMoreBetter(i)?"larp-launcher.exe":Path.Combine("bin",IsScl(i)?"scl.exe":"larp.exe"));
            bool family=IsLarpMoreBetter(i) ? File.Exists(Path.Combine(p.Root,"larp-launcher.exe")) : IsVodka(i) ? File.Exists(Path.Combine(p.Root,Path.Combine("scripts","shader-pack.sha256")))==(i==3) : p.IsLarpCity==(i==1);
            list.Add(new Check(Localization.T("check.executable.title"),Present(exe)&&family,family?exe:Localization.T("check.executable.mismatch")));
            string bin=IsVodka(i)?p.Root:Path.Combine(p.Root,"bin");
            var needs=new List<string>();
            needs.Add(Path.Combine("D3D12","D3D12Core.dll"));
            if(IsLarpMoreBetter(i)) needs.AddRange(new[]{"larp.exe","version.json"});
            if (fsr || i==3) needs.AddRange(new[]{Path.Combine("fsr","amd_fidelityfx_loader_dx12.dll"),Path.Combine("fsr","amd_fidelityfx_upscaler_dx12.dll")});
            var missing=needs.Where(n=>!Present(Path.Combine(bin,n))).ToList();
            missing.AddRange(p.MissingFiles().Where(n=>!n.Contains("shader-replace") && !n.EndsWith(".exe")));
            if(!IsVodka(i)&&!IsLarpMoreBetter(i))
            {
                foreach(var file in new[]{"series-s.cmd","series-x.cmd"})
                {
                    string script=Path.Combine(p.Root,file);
                    if(!Present(script)) { missing.Add(file); continue; }
                    foreach(Match m in Regex.Matches(File.ReadAllText(script),@"(?i)bin[\\/](launch2?\.ps1)"))
                        if(!Present(Path.Combine(bin,m.Groups[1].Value))) missing.Add(m.Value);
                }
            }
            list.Add(new Check(Localization.T("check.dependencies.title"),missing.Count==0,missing.Count==0 ?
                Localization.Format("check.dependencies.present",bin) : Localization.Format("check.dependencies.missing",String.Join(", ",missing.Distinct()))));
            var path=Path.Combine(bin,"shader-replace");
            if (IsLarpMoreBetter(i))
            {
                string manifest = Path.Combine(path, "MANIFEST.json");
                list.Add(new Check(Localization.T("check.shaders.title"), Present(manifest), manifest));
                return list;
            }
            list.Add(new Check(Localization.T("check.shaders.title"),Directory.Exists(path)&&Directory.EnumerateFiles(path,"*.dxil").Any(Present),Localization.Format("check.shaders.info",path)));
            return list;
        }

        // Install into a fresh private directory. A build becomes selectable only after validation.
        public string Install(int i,string archive)
        {
            string id=DateTime.Now.ToString("yyyyMMdd-HHmmss-")+Guid.NewGuid().ToString("N").Substring(0,8);
            string parent=Path.GetFullPath(Base(i))+Path.DirectorySeparatorChar;
            string target=Path.GetFullPath(Path.Combine(parent,id));
            if(!target.StartsWith(parent,StringComparison.OrdinalIgnoreCase)||Directory.Exists(target))
                throw new IOException(Localization.T("error.versionFolderInvalid"));
            Directory.CreateDirectory(target);
            try { return Extract(i,archive,id); }
            catch
            {
                // Only remove incomplete files in the unique directory created above.
                if(Directory.Exists(target) && !File.Exists(Path.Combine(target,"installed.txt")) &&
                    (File.GetAttributes(target)&FileAttributes.ReparsePoint)==0)
                    Directory.Delete(target,true);
                throw;
            }
        }

        private string Extract(int i,string archive,string id)
        {
            var p=Get(i,id);
            string root=p.Root+Path.DirectorySeparatorChar;
            using(var zip=ZipFile.OpenRead(archive))
            {
                string[] markers=IsVodka(i)?new[]{p.VodkaExecutable}:IsScl(i)?new[]{"bin/scl.exe"}:IsLarpMoreBetter(i)?new[]{"larp-launcher.exe"}:new[]{"bin/larp.exe"};
                var matches=zip.Entries.Select(e=>e.FullName.Replace('\\','/')).Where(n=>markers.Any(m=>n==m||n.EndsWith("/"+m,StringComparison.OrdinalIgnoreCase))).ToArray();
                if(matches.Length!=1||zip.Entries.Count>20000) throw new InvalidDataException(Localization.T("error.archiveIncompatible"));
                string marker=markers.First(m=>matches[0]==m||matches[0].EndsWith("/"+m,StringComparison.OrdinalIgnoreCase));
                string prefix=matches[0].Substring(0,matches[0].Length-marker.Length);
                long total=0;
                if(Directory.Exists(p.Root)) throw new IOException(Localization.T("error.versionFolderExists"));
                Directory.CreateDirectory(root);
                foreach(var e in zip.Entries)
                {
                    string name=e.FullName.Replace('\\','/');
                    if(!name.StartsWith(prefix,StringComparison.Ordinal)||name.EndsWith("/")) continue;
                    name=name.Substring(prefix.Length);
                    if(name.Length==0 || name.Split('/').Any(part=>part.Length==0||part=="."||part==".."||part.EndsWith(".")||part.EndsWith(" ")||
                        part.IndexOfAny(InvalidPortableNameChars)>=0||Regex.IsMatch(part,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase)))
                        throw new InvalidDataException(Localization.T("error.archiveForbiddenPath"));
                    string target=Path.GetFullPath(Path.Combine(root,name));
                    if(!target.StartsWith(root,StringComparison.OrdinalIgnoreCase)||e.Length>2147483648L||(total+=e.Length)>4294967296L)
                        throw new InvalidDataException(Localization.T("error.archiveInvalidSize"));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using(var input=e.Open())
                    using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write))
                    {
                        byte[] buffer=new byte[65536];
                        int n;
                        while((n=input.Read(buffer,0,buffer.Length))>0)
                        {
                            if(output.Position+n>e.Length) throw new InvalidDataException(Localization.T("error.extractedSizeIncorrect"));
                            output.Write(buffer,0,n);
                        }
                        if(output.Length!=e.Length) throw new InvalidDataException(Localization.T("error.fileIncomplete"));
                    }
                }
            }
            p=Get(i,id);
            if(IsVodka(i)) SupplyRuntimes(i,id);
            var errors=Inspect(i,p,null,false).Skip(1).Where(c=>!c.Ok).Select(c=>c.Info).ToList();
            if(errors.Count>0) throw new InvalidDataException(Localization.Format("error.versionNotActivated",String.Join("\n",errors),p.Root));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(p.Root),"installed.txt"),Path.GetFileName(archive));
            return id;
        }

        private void SupplyRuntimes(int engine,string id)
        {
            var target=Get(engine,id);
            var original=Get(engine,"");
            var script=Path.Combine(target.Root,Path.Combine("scripts","get-runtimes.ps1"));
            string manifest=File.Exists(script)?File.ReadAllText(script):"";
            if(manifest.Length>0)
            {
                var candidates=new List<string>();
                AddRuntimeCandidate(candidates,original.Root,target.Root);
                foreach(string previous in Installed(engine))
                {
                    if(previous.Length==0) continue;
                    AddRuntimeCandidate(candidates,Get(engine,previous).Root,target.Root);
                }
                foreach(var file in new[]{Path.Combine("D3D12","D3D12Core.dll"),"SDL3.dll",Path.Combine("fsr","amd_fidelityfx_loader_dx12.dll"),
                    Path.Combine("fsr","amd_fidelityfx_upscaler_dx12.dll"),Path.Combine("fsr","amd_fidelityfx_framegeneration_dx12.dll")})
                {
                    string dst=Path.Combine(target.Root,file);
                    if(File.Exists(dst)) continue;
                    foreach(string candidate in candidates)
                    {
                        string src=Path.Combine(candidate,file);
                        if(!File.Exists(src)) continue;
                        string digest;
                        try
                        {
                            using(var hash=SHA256.Create())
                            using(var stream=File.OpenRead(src))
                                digest=BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
                        }
                        catch(IOException) { continue; }
                        catch(UnauthorizedAccessException) { continue; }
                        if(manifest.IndexOf("'"+Path.GetFileName(file)+"' '"+digest+"'",StringComparison.OrdinalIgnoreCase)<0) continue;
                        try
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(dst));
                            File.Copy(src,dst);
                        }
                        catch(IOException) { continue; }
                        catch(UnauthorizedAccessException) { continue; }
                        break;
                    }
                }
            }
            string shaders=Path.Combine(original.Root,"shader-replace"),dest=Path.Combine(target.Root,"shader-replace");
            if(!Directory.Exists(dest)&&Directory.Exists(shaders))
            {
                Directory.CreateDirectory(dest);
                foreach(string src in Directory.GetFiles(shaders))
                    if(new[]{".dxil",".views",".interface"}.Contains(Path.GetExtension(src))) File.Copy(src,Path.Combine(dest,Path.GetFileName(src)));
            }
        }

        private static void AddRuntimeCandidate(ICollection<string> candidates,string root,string excluded)
        {
            try
            {
                string full=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
                string skip=Path.GetFullPath(excluded).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
                if(!Directory.Exists(full)||String.Equals(full,skip,StringComparison.OrdinalIgnoreCase)) return;
                if(candidates.Any(item=>String.Equals(item,full,StringComparison.OrdinalIgnoreCase))) return;
                candidates.Add(full);
            }
            catch(ArgumentException) { }
            catch(NotSupportedException) { }
        }
    }
}
