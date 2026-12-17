using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
#if NETFRAMEWORK
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
#endif

namespace SixLauncher
{
    internal sealed partial class Launcher
    {
        private Dictionary<string,Setting[]> Sections()
        {
            var groups=new Dictionary<string,Setting[]>();
            if(Engine==1)
            {
                groups.Add("Lancement",MenuSettings.Start.Concat(MenuSettings.Display).Concat(MenuSettings.Expert)
                    .Where(s=>s.Key=="profile"||s.Key=="rate"||s.Key=="fsr_fg_version").ToArray());
            }
            else if(package.IsVodka)
            {
                groups.Add("Graphismes",LarpPackage.VodkaGame.Concat(LarpPackage.VodkaGraphics).ToArray());
                groups.Add("Commandes",LarpPackage.VodkaControls);
                groups.Add("Correctifs",package.VodkaFixes);
            }
            else
            {
                bool legacy=package.Version()=="4.5.1";
                groups.Add("Graphismes",MenuSettings.Start.Concat(MenuSettings.Display).Concat(MenuSettings.Image).Concat(MenuSettings.Detail).ToArray());
                groups.Add("Commandes",MenuSettings.Controls.Where(s=>!legacy||s.Key!="prompts"&&s.Key!="bindings_only").ToArray());
                groups.Add("Correctifs",MenuSettings.Fixes);
                groups.Add("Avancé",MenuSettings.Expert);
            }
            return groups;
        }
        private void Option(Setting s)
        {
            string k=s.Key;
            if((k=="upscaler_mode"||k=="upscaler_sharpening")&&(package.IsVodka?Get("upscaler")!="fsr":Get("upscaler")=="off"))return;
            if(k=="hdr_paper_white"&&Get("hdr")=="0"||k=="bindings_only"&&Get("mouse")!="on")return;
            if(Engine==0&&(k=="fg_proxy"||k=="fsr_fg_version")&&!Get("fg").StartsWith("fsr"))return;
            var choices=s.Choices.Where(x=>card.Offers(k,x.Key)).ToList();
            Cycle(s.Label,s.LabelFor(Get(k)),s.Help,choices.FindIndex(x=>x.Key==Get(k)),choices.Count,d=>{
                profile.Values[k]=s.Step(Get(k),d,card);
                if(Engine==0)
                {
                    var note=MenuSettings.ResolveGraphics(profile.Values,k,card);
                    if(note.Length!=0)Note(note);
                }
                store.Save();
            });
        }

        private void EngineRow()
        {
            Cycle("Moteur de jeu",EngineCatalog.Names[Engine],"Chaque moteur conserve ses profils et sa version active.",Engine,4,d=>Choose((Engine+d+4)%4));
        }
        private void ProfileRow()
        {
            var list=Profiles.ToList();
            int i=list.IndexOf(profile);
            Cycle("Profil de jeu",profile.Name,hardware+"\n\nLes modifications sont mémorisées dans SixLauncher. Applique-les au moteur avec Ctrl+S ou en lançant le jeu.",
                i,list.Count,d=>SelectProfile(list[(i+d+list.Count)%list.Count]));
        }
        private void BuildPage()
        {
            switch(page)
            {
                case 0:
                    EngineRow();ProfileRow();
                    var items=Sections().First().Value;
                    Option(items.First(x=>x.Key==(Engine==1?"profile":"resolution")));
                    Option(items.First(x=>x.Key=="rate"));
                    Tool("Gérer les profils",()=>Go(1));Tool("Réglages avancés",()=>Go(2));Tool("Dossier du jeu",Browse);
                    break;
                case 1:
                    EngineRow();
                    Row("Configuration",screen,hardware+"\n\nLe profil est retrouvé automatiquement pour ce moteur et ce matériel.",()=>Go(3));
                    ProfileRow();
                    Row("Dupliquer le profil","Créer","Copie les réglages et les touches du profil actif.",()=>EditName(false));
                    Row("Renommer",profile.Name,"Choisis un nom distinct.",()=>EditName(true));
                    Row("Reprendre les réglages du moteur","Importer","Crée un profil à partir des fichiers actuels, sans remplacer tes profils.",()=>{AddProfile(FromDisk("Importé"));Go(1);});
                    Tool("Modifier",()=>Go(2));Tool("Appliquer au moteur",Apply);Tool("Sauvegarder",Backup);
                    break;
                case 2:
                    var groups=Sections().ToArray();
                    for(int i=0;i<groups.Length;i++){int j=i;Tab(groups[i].Key,j==group,()=>ChangeGroup(j),false);}
                    foreach(var option in groups[group].Value) Option(option);
                    if(Engine==1)Row("Autres paramètres","F10 en jeu","Le menu de LarpCity gère les autres paramètres graphiques et les commandes.");
                    if(groups[group].Key=="Commandes"&&Get("mouse")=="on")
                        for(int j=0;j<MenuSettings.BindingKeys.Length;j++)
                        {
                            string k=MenuSettings.BindingKeys[j],label=MenuSettings.BindingLabels[j],value;
                            if(!profile.Keys.TryGetValue(k,out value))value="";
                            Row(label,String.IsNullOrEmpty(value)?"Par défaut":value,"Sépare les touches avec des virgules. Efface la valeur pour revenir au comportement du moteur.",()=>EditBinding(k,label,value));
                        }
                    Tool("Appliquer • Ctrl+S",Apply);Tool("Dupliquer",()=>EditName(false));
                    if(Engine==0)Tool("Réinitialiser les correctifs",()=>{store.Snapshot(profile);MenuSettings.ResetFixes(profile.Values,package.Version()=="4.5.1",package.UsesNewDefaults());store.Save();Render();Note("Correctifs rétablis. Profil précédent sauvegardé.");});
                    break;
                case 3:
                    var recommendation=profile.Copy("Conseillé");Recommend(recommendation,0);
                    var v=recommendation.Values;
                    var desc="Series "+v["profile"].ToUpperInvariant()+" · 60 i/s visées"+(Engine==1?"":"\n"+v["resolution"]+" · "+v["upscaler"].ToUpperInvariant()+" Qualité")+
                        "\n\nPoint de départ à tester en jeu. Si la cadence varie trop, essaie Series S à 40 i/s.";
                    Row("Carte graphique",card.Name,desc);
                    Row("Mémoire vidéo",card.MemoryGB>0?card.MemoryGB+" Go":"Inconnue","Capacité indiquée par le pilote. Le profil recommandé tient compte de la mémoire disponible.");
                    Row("Pilote graphique",String.IsNullOrEmpty(card.Driver)?"Inconnu":card.Driver,"Version du pilote détectée au démarrage.");
                    Row("Écran principal",screen,"Résolution utilisée pour rattacher les profils à cet écran.");
                    Row("Créer un profil conseillé",Engine==1?"Series "+v["profile"].ToUpperInvariant():v["upscaler"].ToUpperInvariant(),desc,()=>{AddProfile(recommendation);Go(1);});
                    Tool("Créer le profil conseillé",()=>{AddProfile(recommendation);Go(1);});
                    break;
                case 4:
                    for(int i=0;i<4;i++)
                    {
                        int j=i;var ids=catalog.Installed(i);
                        string id=catalog.Active(i);var p=catalog.Get(i,id);
                        if(ids.Count>1)
                            Cycle(EngineCatalog.Names[i],EngineCatalog.VersionOf(p),p.Root+"\n\nChoisis la version avec les flèches. Les données du jeu et caches locaux restent dans leur dossier de version.",ids.IndexOf(id),ids.Count,
                                d=>Activate(j,ids[(ids.IndexOf(id)+d+ids.Count)%ids.Count]));
                        else Row(EngineCatalog.Names[i],EngineCatalog.VersionOf(p),p.Root+"\n\nSélectionne Utiliser pour jouer avec ce moteur ou importe une version depuis une archive ZIP de confiance.");
                    }
                    Tool("Utiliser",()=>{Choose(selected);Go(0);});Tool("Importer un ZIP",Install);Tool("Version initiale",()=>{Activate(selected,"");Render();});
                    Tool("Dossier",()=>OpenFolder(catalog.Get(selected,catalog.Active(selected)).Root));
                    break;
                case 5:
                    if(!LaunchSupported)
                        Row("Lancement sur ce système","À valider","Les contrôles ci-dessous vérifient les fichiers du paquet. La compatibilité du moteur avec ce système doit être validée en jeu.");
                    foreach(var c in checks)
                        Row(c.Title,c.Ok?"✓   Présent":"!   À vérifier",c.Info,c==checks[0]?(Action)Browse:null);
                    Row("Dossier du moteur",EngineCatalog.Names[Engine],package.Root,()=>OpenFolder(package.Root));
                    Tool("Vérifier à nouveau",()=>{Go(5);Note(checks.All(c=>c.Ok)?"Contrôles réussis.":"Anomalie détectée.");});Tool("Dossier du jeu",Browse);
                    if(LaunchSupported&&!package.IsVodka&&package.HasOriginalScript)Tool("Outil du moteur",()=>{EnsureClosed();using(package.StartOriginal()){}});
                    break;
                case 6:
                    if(State.History.Count==0)Row("Aucun lancement","", "Les tentatives et les erreurs seront consignées ici. Les journaux existants du moteur restent accessibles.");
                    foreach(var run in State.History)
                        Row(run.Date+"   "+run.Engine,run.Result,run.Profile+"\n"+run.Detail+"\n\n"+run.Folder,()=>OpenLog(store.LogPath(run)));
                    Tool("Journaux du moteur",()=>OpenFolder(package.LogsDirectory));
                    Tool("Dernier journal",()=>OpenLog(package.PlayLog));Tool("Exporter les logs",()=>Export(true));
                    break;
                case 7:
                    Row("Nouvelle sauvegarde","Créer","Copie les réglages et les raccourcis du profil actif. La progression du jeu reste séparée.",Backup);
                    foreach(string path in store.Backups())
                    {
                        PlayerProfile saved;
                        try{saved=store.Restore(path);}catch(Exception ex){Row(Path.GetFileName(path),"Illisible",ex.Message);continue;}
                        Row(saved.Name,EngineCatalog.Names[saved.Engine]+" · "+File.GetLastWriteTime(path).ToString("dd/MM HH:mm"),
                            saved.Hardware+"\n\nRestaure une copie sur cette configuration, sans écraser les profils actuels.",()=>Restore(path));
                    }
                    Tool("Importer un profil",ImportProfile);Tool("Dossier",()=>OpenFolder(Path.Combine(store.Root,"backups")));
                    if(Engine==0){Tool("Exporter ZIP",()=>Export(false));Tool("Importer ZIP",ImportArchive);}
                    break;
            }
        }
#if NETFRAMEWORK
        private void EditBinding(string key,string label,string value)
        {
            var entry=Prompt(label,value,100);
            if(entry==null)return;
            profile.Keys[key]=LarpPackage.ValidateBindings(new Dictionary<string,string>{{key,entry}})[key];
            store.Save();Render();
        }

        private string Prompt(string caption,string initial,int max)
        {
            var window=new Window{Owner=View,Title=caption,Width=490,Height=210,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=new SolidColorBrush(Color.FromRgb(78,40,94)),Foreground=Brushes.White};
            var stack=new StackPanel{Margin=new Thickness(22)};
            var input=new TextBox{Text=initial,FontSize=18,Padding=new Thickness(6),MaxLength=max,Margin=new Thickness(0,12,0,14)};
            var save=new Button{IsDefault=true,Content="Valider",Background=new SolidColorBrush(Color.FromRgb(255,169,217)),Foreground=Dark,Padding=new Thickness(16,6,16,6),FontSize=16,HorizontalAlignment=HorizontalAlignment.Right};
            save.Click+=(s,e)=>window.DialogResult=true;
            window.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)window.Close();};
            stack.Children.Add(Label(caption,18));stack.Children.Add(input);stack.Children.Add(save);
            window.Content=stack;window.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
            return window.ShowDialog()==true?input.Text.Trim():null;
        }
        private void EditName(bool rename)
        {
            var name=Prompt(rename?"Renommer le profil":"Nom du nouveau profil",rename?profile.Name:Unique("Copie"),36);
            if(name==null)return;
            if(name.Length==0||Profiles.Any(p=>(!rename||p!=profile)&&String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Choisis un nom non vide et distinct.");
            if(rename){profile.Name=name;SelectProfile(profile);}else AddProfile(profile.Copy(name));
            Go(1);
        }
#endif
    }
}
