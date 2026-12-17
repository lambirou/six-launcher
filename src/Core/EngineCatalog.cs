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
        public static readonly string[] Names = { "LARP AMD", "LarpCity", "Vodka", "Vodka RDNA" };
        internal static readonly char[] InvalidPortableNameChars =
            Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*").Distinct().ToArray();
        private readonly string[] folders = { "larp-amd", "larpcity-amd", "vodka", "vodka-rdna" };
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
            if (String.IsNullOrEmpty(id)) return new LarpPackage(Path.Combine(apps,folders[i]),i>=2);
            if (!Regex.IsMatch(id,@"^[0-9]{8}-[0-9]{6}-[a-f0-9]{8}$")) throw new InvalidDataException("Identifiant de version invalide.");
            return new LarpPackage(Path.Combine(Base(i),id,folders[i]),i>=2);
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
            if (!Directory.Exists(p.Root)) return "Absent";
            string version=p.Version();
            if (p.IsVodka)
            {
                string changelog=Path.Combine(p.Root,"CHANGELOG.md");
                version=File.Exists(changelog) ? File.ReadLines(changelog).Take(30).Select(line=>
                    Regex.Match(line,@"^##\s+\[?v?(\d+(\.\d+){1,3})").Groups[1].Value).FirstOrDefault(v=>v.Length>0) : null;
            }
            return String.IsNullOrEmpty(version) ? "Version inconnue" : version;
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
            list.Add(new Check("Dossier du jeu",gameOk,gameOk ? game : "Choisis le dossier contenant game_scarlett_master.exe."));
            var exe=Path.Combine(p.Root,i>=2?"vodka.exe":Path.Combine("bin","larp.exe"));
            bool family=i>=2 ? File.Exists(Path.Combine(p.Root,Path.Combine("scripts","shader-pack.sha256")))==(i==3) : p.IsLarpCity==(i==1);
            list.Add(new Check("Exécutable",Present(exe)&&family,family?exe:"La variante du paquet ne correspond pas au moteur choisi."));
            string bin=i>=2?p.Root:Path.Combine(p.Root,"bin");
            var needs=new List<string>{Path.Combine("D3D12","D3D12Core.dll")};
            if (fsr || i==3) needs.AddRange(new[]{Path.Combine("fsr","amd_fidelityfx_loader_dx12.dll"),Path.Combine("fsr","amd_fidelityfx_upscaler_dx12.dll")});
            var missing=needs.Where(n=>!Present(Path.Combine(bin,n))).ToList();
            missing.AddRange(p.MissingFiles().Where(n=>!n.Contains("shader-replace") && !n.EndsWith(".exe")));
            if(i<2)
            {
                foreach(var file in new[]{"series-s.cmd","series-x.cmd"})
                {
                    string script=Path.Combine(p.Root,file);
                    if(!Present(script)) { missing.Add(file); continue; }
                    foreach(Match m in Regex.Matches(File.ReadAllText(script),@"(?i)bin[\\/](launch2?\.ps1)"))
                        if(!Present(Path.Combine(bin,m.Groups[1].Value))) missing.Add(m.Value);
                }
            }
            list.Add(new Check("Dépendances et scripts",missing.Count==0,missing.Count==0 ?
                "Fichiers requis présents dans "+bin : "Fichiers manquants : "+String.Join(", ",missing.Distinct())));
            var path=Path.Combine(bin,"shader-replace");
            list.Add(new Check("Shaders",Directory.Exists(path)&&Directory.EnumerateFiles(path,"*.dxil").Any(Present),path+" · Présence de shaders DXIL, sans test de rendu."));
            return list;
        }

        // Install into a fresh private directory. A build becomes selectable only after validation.
        public string Install(int i,string archive)
        {
            string id=DateTime.Now.ToString("yyyyMMdd-HHmmss-")+Guid.NewGuid().ToString("N").Substring(0,8);
            string parent=Path.GetFullPath(Base(i))+Path.DirectorySeparatorChar;
            string target=Path.GetFullPath(Path.Combine(parent,id));
            if(!target.StartsWith(parent,StringComparison.OrdinalIgnoreCase)||Directory.Exists(target))
                throw new IOException("Dossier de version déjà présent ou incorrect.");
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
                string marker=i>=2?"vodka.exe":"bin/larp.exe";
                var matches=zip.Entries.Select(e=>e.FullName.Replace('\\','/')).Where(n=>n==marker||n.EndsWith("/"+marker,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(matches.Length!=1||zip.Entries.Count>20000) throw new InvalidDataException("Archive incompatible ou ambiguë.");
                string prefix=matches[0].Substring(0,matches[0].Length-marker.Length);
                long total=0;
                if(Directory.Exists(p.Root)) throw new IOException("Dossier de version déjà présent.");
                Directory.CreateDirectory(root);
                foreach(var e in zip.Entries)
                {
                    string name=e.FullName.Replace('\\','/');
                    if(!name.StartsWith(prefix,StringComparison.Ordinal)||name.EndsWith("/")) continue;
                    name=name.Substring(prefix.Length);
                    if(name.Length==0 || name.Split('/').Any(part=>part.Length==0||part=="."||part==".."||part.EndsWith(".")||part.EndsWith(" ")||
                        part.IndexOfAny(InvalidPortableNameChars)>=0||Regex.IsMatch(part,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase)))
                        throw new InvalidDataException("Chemin interdit dans l’archive.");
                    string target=Path.GetFullPath(Path.Combine(root,name));
                    if(!target.StartsWith(root,StringComparison.OrdinalIgnoreCase)||e.Length>2147483648L||(total+=e.Length)>4294967296L)
                        throw new InvalidDataException("Chemin ou taille de version invalide.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using(var input=e.Open())
                    using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write))
                    {
                        byte[] buffer=new byte[65536];
                        int n;
                        while((n=input.Read(buffer,0,buffer.Length))>0)
                        {
                            if(output.Position+n>e.Length) throw new InvalidDataException("Taille extraite incorrecte.");
                            output.Write(buffer,0,n);
                        }
                        if(output.Length!=e.Length) throw new InvalidDataException("Fichier incomplet.");
                    }
                }
            }
            p=Get(i,id);
            if(i>=2) SupplyRuntimes(Get(i,""),p);
            var errors=Inspect(i,p,null,false).Skip(1).Where(c=>!c.Ok).Select(c=>c.Info).ToList();
            if(errors.Count>0) throw new InvalidDataException("Version non activée. "+String.Join("\n",errors)+"\n"+p.Root);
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
