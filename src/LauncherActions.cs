using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
#if NETFRAMEWORK
using System.Windows;
#else
using Avalonia.Controls;
#endif

namespace SixLauncher
{
    internal sealed partial class Launcher
    {
        private bool LaunchSupported { get { return LaunchAvailability.IsSupported(Engine); } }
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
            if(package.IsLarpCity)return;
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
                var original=FromDisk("Actuel");
                State.Profiles.Add(original);
                var names=new[]{"Équilibre","Fluidité","Détails"};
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
                (Engine==0 && Get("upscaler")=="auto" && card.Upscaler=="fsr");
            checks=EngineCatalog.Inspect(Engine,package,State.Game,useFsr);
            if(Get("fg").StartsWith("fsr") &&
                !File.Exists(Path.Combine(package.Root,"bin","fsr","amd_fidelityfx_framegeneration_dx12.dll")))
            {
                checks[2].Ok=false;
                checks[2].Info="Génération FSR indisponible. Vérifie la bibliothèque amd_fidelityfx_framegeneration_dx12.dll.";
            }
        }
        private string Get(string key)
        {
            string value;return profile.Values.TryGetValue(key,out value)?value:"";
        }
        private void EnsureClosed()
        {
            if(package.IsRunning())throw new InvalidOperationException("Ferme le jeu avant de continuer.");
        }
        private void ApplyProfile()
        {
            var data=package.Read();
            var changes=new Dictionary<string,string>();
            foreach(var s in Sections().Values.SelectMany(list=>list))
            {
                string key=s.Key,value;
                if(!profile.Values.TryGetValue(key,out value)||data.Values[key]==value)continue;
                if(value==null||value.IndexOfAny(new[]{'\r','\n','\0'})>=0||
                    !s.Choices.Any(pair=>pair.Key==value))throw new InvalidDataException("Valeur incompatible pour "+s.Label+" : "+value);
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
            EnsureClosed();Inspect();
            if(!checks.All(c=>c.Ok)){Go(5);Note("Vérifie les éléments signalés.");return;}
            store.Save();ApplyProfile();Note("Réglages appliqués au moteur.");
        }
        private void Play()
        {
            if (!LaunchSupported) return;
            EnsureClosed();Inspect();
            var item=new RunRecord{Engine=EngineLabel,Profile=profile.Name,Folder=package.Root};
            if(!checks.All(c=>c.Ok))
            {
                item.Result="Bloqué";item.Detail=String.Join("\n",checks.Where(c=>!c.Ok).Select(c=>c.Info));
                Go(5);Highlight(checks.FindIndex(c=>!c.Ok));store.Record(item);return;
            }
            try
            {
                store.Save();ApplyProfile();
                using(var process=package.StartProfile(Get("profile")))
                {
                    if(process==null)throw new IOException("Le moteur n’a pas démarré.");
                    item.Result="Démarré";
                    item.Detail="PID "+process.Id+" · Series "+Get("profile").ToUpperInvariant()+" · "+Get("rate")+" i/s\n"+State.Game;
                }
            }
            catch(Exception error)
            {
                item.Result="Échec";item.Detail=error.Message;store.Record(item);throw;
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
                throw new InvalidDataException("Version incomplète. Vérifie le dossier "+next.Root);
            State.Builds[EngineCatalog.Names[i]]=id;
            if(i==Engine)LoadEngine();
            store.Save();Note(EngineCatalog.Names[i]+" · "+EngineCatalog.VersionOf(next)+" sélectionné.");
        }
    }
}
