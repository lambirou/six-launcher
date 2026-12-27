using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;

namespace SixLauncher
{
    internal sealed partial class Launcher
    {
        private const int EnginesPage = 1;
        private const int ProfilesPage = 2;
        private const int SettingsPage = 3;
        private const int BackupsPage = 4;
        private const int HardwarePage = 5;
        private const int DiagnosticsPage = 6;
        private const int HistoryPage = 7;

        private static readonly string[] PageKeys =
            { "page.home", "page.engines", "page.profiles", "page.settings", "page.backups", "page.hardware", "page.diagnostics", "page.history" };
        private static int PageCount { get { return PageKeys.Length; } }
        private static string PageName(int index) { return Localization.T(PageKeys[index]); }
        private bool LaunchSupported { get { return LaunchAvailability.IsSupported(Engine); } }
        private string HardwareDisplay(string value)
        {
            if (value == null) return "";
            return value.Replace("Carte graphique non détectée", Localization.T("hardware.notDetected"))
                .Replace("Écran inconnu", Localization.T("hardware.screenUnknown"))
                .Replace(" Go", " " + Localization.T("unit.gb"));
        }
        private string RunResultLabel(string value)
        {
            if (value == "blocked" || value == "Bloqué") return Localization.T("history.result.blocked");
            if (value == "started" || value == "Démarré") return Localization.T("history.result.started");
            if (value == "failed" || value == "Échec") return Localization.T("history.result.failed");
            return value;
        }
        private string ProfileLabel
        {
            get
            {
                string label = Localization.ProfileName(profile.Name);
                return label != profile.Name && Profiles.Any(p => p != profile && Localization.ProfileName(p.Name) == label)
                    ? profile.Name : label;
            }
        }

        private void LanguageRow()
        {
            string[] codes = Localization.PreferenceCodes;
            string current = Localization.PreferenceCode(State.Language);
            int index = Array.IndexOf(codes, current);
            if (index < 0) index = 0;
            Cycle(Localization.T("language.label"), Localization.LanguageLabel(State.Language), Localization.T("language.help"),
                index, codes.Length, direction => ChangeLanguage(direction));
        }
        private void ChangeLanguage(int direction)
        {
            string[] codes = Localization.PreferenceCodes;
            string current = Localization.PreferenceCode(State.Language);
            int index = Array.IndexOf(codes, current);
            if (index < 0) index = 0;
            SetLanguage(codes[(index + direction + codes.Length) % codes.Length]);
        }
        private void SetLanguage(string preference)
        {
            State.Language = Localization.PreferenceCode(preference);
            Localization.Use(State.Language);
            store.Save();
            ApplyLanguage();
        }
        private string Unique(string name)
        {
            string candidate=name; int n=2;
            while(Profiles.Any(p=>String.Equals(p.Name,candidate,StringComparison.OrdinalIgnoreCase)))candidate=name+" "+n++;
            return candidate;
        }

        private PlayerProfile FromDisk(string name)
        {
            var current=package.Read();
            if(String.IsNullOrWhiteSpace(State.Game)) State.Game=current.GameDirectory;
            return new PlayerProfile{Name=name,Hardware=hardware,Engine=Engine,Values=current.Values,
                Keys=package.ReadBindings(MenuSettings.BindingKeys)};
        }
        private void Recommend(PlayerProfile target,int mode)
        {
            var v=target.Values;
            bool low=mode==1||mode==0&&card.Profile=="s";
            v["profile"]=low?"s":"x";v["rate"]=mode==2?"30":"60";
            if(package.IsLarpCity || package.IsLarpMoreBetter)return;
            var res=MenuSettings.Display.First(s=>s.Key=="resolution").Choices;
            v["resolution"]=res.Any(c=>c.Key==screen)?screen:"1920x1080";
            v["upscaler"]=package.IsVodka?"fsr":card.Upscaler;
            v["upscaler_mode"]=mode==1?"balanced":mode==2?"native":"quality";
            if(!package.IsVodka)
            {
                v["latency"]=card.Latency;v["fg"]="off";
                v["texture_detail"]=card.MemoryGB>0&&card.MemoryGB<=8?"1 level down":"full";
            }
        }
        private void LoadEngine()
        {
            package=catalog.Get(Engine,catalog.Active(Engine));
            if(!Profiles.Any())
            {
                var original=FromDisk(Localization.T("profile.default.current"));
                State.Profiles.Add(original);
                var names=new[]{
                    Localization.T("profile.default.balanced"),
                    Localization.T("profile.default.smooth"),
                    Localization.T("profile.default.details")
                };
                for(int i=0;i<names.Length;i++)
                {
                    var p=original.Copy(names[i]);Recommend(p,i);State.Profiles.Add(p);
                }
            }
            string name;State.Active.TryGetValue(Scope,out name);
            profile=Profiles.FirstOrDefault(p=>p.Name==name)??Profiles.First();
            group=0;
            Inspect();
        }
        private void Choose(int engine)
        {
            State.Engine=engine;LoadEngine();store.Save();
        }
        private void SelectProfile(PlayerProfile item)
        {
            profile=item;State.Active[Scope]=item.Name;
            store.Save();Inspect();
        }
        private void AddProfile(PlayerProfile item)
        {
            item.Name=Unique(item.Name);State.Profiles.Add(item);SelectProfile(item);
        }
        private void Inspect()
        {
            bool useFsr=Get("upscaler")=="fsr" || Get("fg").StartsWith("fsr") ||
                (EngineCatalog.IsLarpAmdOrScl(Engine) && Get("upscaler")=="auto" && card.Upscaler=="fsr");
            checks=EngineCatalog.Inspect(Engine,package,State.Game,useFsr);
            if(Get("fg").StartsWith("fsr") &&
                !File.Exists(Path.Combine(package.Root,"bin","fsr","amd_fidelityfx_framegeneration_dx12.dll")))
            {
                checks[2].Ok=false;
                checks[2].Info=Localization.T("error.fsrGenerationUnavailable");
            }
        }
        private string Get(string key)
        {
            string value;return profile.Values.TryGetValue(key,out value)?value:"";
        }
        private void EnsureClosed()
        {
            if(package.IsRunning())throw new InvalidOperationException(Localization.T("error.closeGameFirst"));
        }
        private void ApplyProfile()
        {
            if (package.IsLarpMoreBetter) return;
            var data=package.Read();
            var changes=new Dictionary<string,string>();
            foreach(var s in Sections().SelectMany(section=>section.Settings))
            {
                if(!SettingCatalog.IsAvailable(s,Engine,package))continue;
                string key=s.Key,value;
                if(!profile.Values.TryGetValue(key,out value)||data.Values[key]==value)continue;
                if(value==null||value.IndexOfAny(new[]{'\r','\n','\0'})>=0||
                    (!s.FreeText&&!s.AllowCustom&&!s.Choices.Any(pair=>String.Equals(pair.Key,value,StringComparison.OrdinalIgnoreCase))))
                    throw new InvalidDataException(Localization.Format("error.invalidValue",s.Label,value));
                changes[key]=value;
            }
            var keys=package.ReadBindings(MenuSettings.BindingKeys);
            var edits=new Dictionary<string,string>();
            if(Engine!=1)
                foreach(var key in MenuSettings.BindingKeys)
                {
                    string value;
                    if(profile.Keys.TryGetValue(key,out value)&&keys[key]!=value)edits[key]=value;
                }
            package.Save(State.Game,changes,edits);
        }
        private void Apply()
        {
            if (package.IsLarpMoreBetter) { Go(SettingsPage); return; }
            EnsureClosed();Inspect();
            if(!checks.All(c=>c.Ok)){Go(DiagnosticsPage);Note(Localization.T("note.checkIssues"));return;}
            store.Save();ApplyProfile();Note(Localization.T("note.settingsApplied"));
        }
        private void Play()
        {
            if (!LaunchSupported) return;
            EnsureClosed();Inspect();
            var item=new RunRecord{Engine=EngineLabel,Profile=profile.Name,Folder=package.Root};
            if(!checks.All(c=>c.Ok))
            {
                item.Result="blocked";item.Detail=String.Join("\n",checks.Where(c=>!c.Ok).Select(c=>c.Info));
                Go(DiagnosticsPage);Highlight(checks.FindIndex(c=>!c.Ok));store.Record(item);return;
            }
            try
            {
                store.Save();ApplyProfile();
                SaveFingerprintSnapshot saveBefore=null;
                if(State.AutoArchiveSaves)
                {
                    saveBefore=SaveRepository.Capture(Engine,package);
                    new SaveManager(store.Root).WritePendingAutoArchive(saveBefore);
                }
                var process=package.StartProfile(Get("profile"));
                if(process==null)throw new IOException(Localization.T("error.engineNotStarted"));
                item.Result="started";
                item.Detail=Localization.Format("history.detail.started",process.Id,Get("profile").ToUpperInvariant(),Get("rate"),State.Game);
                if(State.AutoArchiveSaves)
                {
                    var archivePackage=package;int archiveEngine=Engine;string appRoot=store.Root;
                    Task.Run(()=>{
                        try
                        {
                            process.WaitForExit();
                            new SaveManager(appRoot).ArchiveAfterExit(saveBefore,archiveEngine,archivePackage);
                        }
                        catch(Exception){}
                        finally{process.Dispose();}
                    });
                }
                else process.Dispose();
            }
            catch(Exception error)
            {
                item.Result="failed";item.Detail=error.Message;store.Record(item);throw;
            }
            store.Record(item);
            View.WindowState=WindowState.Minimized;
        }
        private void Activate(int i,string id)
        {
            EnsureClosed();
            if(id==catalog.Active(i))return;
            var next=catalog.Get(i,id);
            if(id!=""&&EngineCatalog.Inspect(i,next,null,false).Skip(1).Any(c=>!c.Ok))
                throw new InvalidDataException(Localization.Format("error.incompleteVersion",next.Root));
            State.Builds[EngineCatalog.Names[i]]=id;
            if(i==Engine)LoadEngine();
            store.Save();Note(Localization.Format("note.versionSelected",EngineCatalog.Names[i],EngineCatalog.VersionOf(next)));
        }
    }
}
