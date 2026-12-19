using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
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
        public static readonly string[] Names = { "LARP AMD", "LarpCity", "Vodka", "Vodka RDNA", "SCL" };
        internal static readonly char[] InvalidPortableNameChars =
            Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*").Distinct().ToArray();
        private readonly string[] folders = { "larp-amd", "larpcity-amd", "vodka", "vodka-rdna", "scl" };
        public static bool IsLarpAmd(int engine) { return engine == 0; }
        public static bool IsLarpCity(int engine) { return engine == 1; }
        public static bool IsVodka(int engine) { return engine == 2 || engine == 3; }
        public static bool IsScl(int engine) { return engine == 4; }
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
            if (String.IsNullOrEmpty(id)) return new LarpPackage(Path.Combine(apps,folders[i]),IsVodka(i));
            if (!Regex.IsMatch(id,@"^[0-9]{8}-[0-9]{6}-[a-f0-9]{8}$")) throw new InvalidDataException(Localization.T("error.invalidVersionId"));
            return new LarpPackage(Path.Combine(Base(i),id,folders[i]),IsVodka(i));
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
                string changelog=Path.Combine(p.Root,"CHANGELOG.md");
                version=File.Exists(changelog) ? File.ReadLines(changelog).Take(30).Select(line=>
                    Regex.Match(line,@"^##\s+\[?v?(\d+(\.\d+){1,3})").Groups[1].Value).FirstOrDefault(v=>v.Length>0) : null;
            }
            return String.IsNullOrEmpty(version) ? Localization.T("version.unknown") : version;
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
            var exe=Path.Combine(p.Root,IsVodka(i)?"vodka.exe":Path.Combine("bin",IsScl(i)?"scl.exe":"larp.exe"));
            bool family=IsVodka(i) ? File.Exists(Path.Combine(p.Root,Path.Combine("scripts","shader-pack.sha256")))==(i==3) : p.IsLarpCity==(i==1);
            list.Add(new Check(Localization.T("check.executable.title"),Present(exe)&&family,family?exe:Localization.T("check.executable.mismatch")));
            string bin=IsVodka(i)?p.Root:Path.Combine(p.Root,"bin");
            var needs=new List<string>{Path.Combine("D3D12","D3D12Core.dll")};
            if (fsr || i==3) needs.AddRange(new[]{Path.Combine("fsr","amd_fidelityfx_loader_dx12.dll"),Path.Combine("fsr","amd_fidelityfx_upscaler_dx12.dll")});
            var missing=needs.Where(n=>!Present(Path.Combine(bin,n))).ToList();
            missing.AddRange(p.MissingFiles().Where(n=>!n.Contains("shader-replace") && !n.EndsWith(".exe")));
            if(!IsVodka(i))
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
                string[] markers=IsVodka(i)?new[]{"vodka.exe"}:IsScl(i)?new[]{"bin/scl.exe"}:new[]{"bin/larp.exe"};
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
            if(IsVodka(i)) SupplyRuntimes(Get(i,""),p);
            var errors=Inspect(i,p,null,false).Skip(1).Where(c=>!c.Ok).Select(c=>c.Info).ToList();
            if(errors.Count>0) throw new InvalidDataException(Localization.Format("error.versionNotActivated",String.Join("\n",errors),p.Root));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(p.Root),"installed.txt"),Path.GetFileName(archive));
            return id;
        }

        private static void SupplyRuntimes(LarpPackage original,LarpPackage target)
        {
            var script=Path.Combine(target.Root,Path.Combine("scripts","get-runtimes.ps1"));
            string manifest=File.Exists(script)?File.ReadAllText(script):"";
            foreach(var file in new[]{Path.Combine("D3D12","D3D12Core.dll"),"SDL3.dll",Path.Combine("fsr","amd_fidelityfx_loader_dx12.dll"),
                Path.Combine("fsr","amd_fidelityfx_upscaler_dx12.dll"),Path.Combine("fsr","amd_fidelityfx_framegeneration_dx12.dll")})
            {
                string src=Path.Combine(original.Root,file),dst=Path.Combine(target.Root,file);
                if(!File.Exists(src)||File.Exists(dst)) continue;
                using(var hash=SHA256.Create())
                using(var stream=File.OpenRead(src))
                {
                    string digest=BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
                    if(manifest.IndexOf("'"+Path.GetFileName(file)+"' '"+digest+"'",StringComparison.OrdinalIgnoreCase)<0) continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(src,dst);
            }
            string shaders=Path.Combine(original.Root,"shader-replace"),dest=Path.Combine(target.Root,"shader-replace");
            if(!Directory.Exists(dest)&&Directory.Exists(shaders))
            {
                Directory.CreateDirectory(dest);
                foreach(string src in Directory.GetFiles(shaders))
                    if(new[]{".dxil",".views",".interface"}.Contains(Path.GetExtension(src))) File.Copy(src,Path.Combine(dest,Path.GetFileName(src)));
            }
        }
    }
}
