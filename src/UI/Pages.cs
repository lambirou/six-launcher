using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SixLauncher
{
    internal sealed partial class Launcher
    {
        private string settingSearch = "";
        private string selectedSavePath = "", selectedArchivePath = "";
        private int saveTarget = -1;
        private string saveTargetAccount = "";
        private SaveContainerInfo currentSave;
        private SaveArchiveInfo currentArchive;
        private List<SettingSection> Sections()
        {
            return SettingCatalog.Sections(Engine, package);
        }
        private void Option(Setting s, bool enabled = true, string context = null)
        {
            if(!enabled){
                Cycle(s.Label,Localization.T("value.unavailable"),SettingCatalog.UnavailableReason(s,Engine,package),0,1,d=>{});
                return;
            }
            string k=s.Key;
            string help=(String.IsNullOrEmpty(context)?"":Localization.T(context)+"\n")+s.Help+
                (s.Restart?"\n"+Localization.T("setting.restartNote"):"")+
                (s.Untested?"\n"+Localization.T("setting.untestedNote"):"");
            if(s.FreeText)
            {
                string current=Get(k);
                Row(s.Label,String.IsNullOrEmpty(current)?Localization.T("binding.default"):current,
                    help,()=>EditSettingValue(s));
                return;
            }
            if((k=="upscaler_mode"||k=="upscaler_sharpening")&&Get("upscaler")=="off")return;
            if(k=="upscaler_mode"&&EngineCatalog.IsVodka(Engine)&&Get("upscaler")=="default")return;
            if(k=="hdr_paper_white"&&Get("hdr")!="on"&&Get("hdr")!="1")return;
            if(k=="bindings_only"&&Get("mouse")!="on")return;
            if(EngineCatalog.IsLarpAmdOrScl(Engine)&&k=="fg_proxy"&&!Get("fg").StartsWith("fsr"))return;
            var choices=s.Choices.Where(x=>card.Offers(k,x.Key)).ToList();
            Cycle(s.Label,s.LabelFor(Get(k)),help,choices.FindIndex(x=>x.Key==Get(k)),choices.Count,d=>{
                profile.Values[k]=s.Step(Get(k),d,card);
                if(EngineCatalog.IsLarpAmdOrScl(Engine))
                {
                    var note=MenuSettings.ResolveGraphics(profile.Values,k,card);
                    if(note.Length!=0)Note(note);
                }
                store.Save();
            });
        }

        private static bool MatchesSearch(Setting s, string query)
        {
            if(String.IsNullOrWhiteSpace(query))return true;
            if(s.Key.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||s.Label.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||
                s.Help.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)return true;
            foreach(var choice in s.Choices)
                if(choice.Key.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||choice.Value.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)return true;
            return false;
        }

        private void ResetSection()
        {
            var sections=Sections();
            if(group<0||group>=sections.Count)return;
            store.Snapshot(profile);
            SettingCatalog.ResetDefaults(sections[group].Settings,Engine,package,profile.Values);
            store.Save();Inspect();Render();Note(Localization.T("note.sectionReset"));
        }

        private SaveManager SaveManagerForApp()
        {
            return new SaveManager(store.Root);
        }

        private void RecoverSaveJournal()
        {
            try
            {
                SaveManager manager=SaveManagerForApp();
                SaveOperationResult result=manager.RecoverInterruptedTransfer();
                if(result!=null)Note(ResultText(result));
                AutoArchiveResult pending=manager.RecoverPendingAutoArchive(package);
                if(pending!=null&&!String.IsNullOrEmpty(pending.MessageKey))
                    Note(Localization.T(pending.MessageKey)+(String.IsNullOrEmpty(pending.Detail)?"":"\n"+pending.Detail));
            }
            catch(Exception error){Note(error.Message);}
        }

        private string SaveDateText(SaveContainerInfo save)
        {
            if(save==null||!save.GameDateUtc.HasValue)return Localization.T("save.dateUnknown");
            string date=Localization.FormatDate(save.GameDateUtc.Value.ToLocalTime());
            return save.IsEstimated?Localization.Format("save.dateEstimated",date):date;
        }

        private string SaveIntegrityText(SaveContainerInfo save)
        {
            if(save==null)return Localization.T("save.dateUnknown");
            if(save.IntegrityOk)return Localization.T("save.integrity.ok");
            string text=Localization.T("save.integrity.broken");
            if(!String.IsNullOrEmpty(save.ProblemKey))text+=" · "+Localization.T(save.ProblemKey);
            return text;
        }

        private static string SaveKindText(SaveContainerKind kind)
        {
            switch(kind)
            {
                case SaveContainerKind.Game:return Localization.T("save.kind.game");
                case SaveContainerKind.Settings:return Localization.T("save.kind.settings");
                case SaveContainerKind.Player:return Localization.T("save.kind.player");
                case SaveContainerKind.Photo:return Localization.T("save.kind.photo");
                default:return Localization.T("save.kind.unknown");
            }
        }

        private string SaveDetails(SaveContainerInfo save)
        {
            if(save==null)return Localization.T("save.none");
            var lines=new List<string>();
            lines.Add(Localization.Format("save.detail.engine",save.EngineName,save.Build));
            lines.Add(Localization.Format("save.detail.account",save.Account,SaveKindText(save.Kind)));
            lines.Add(Localization.Format("save.detail.container",save.ContainerName,save.VersionFolder));
            lines.Add(Localization.Format("save.detail.location",save.ContainerPath));
            lines.Add(Localization.Format("save.detail.date",SaveDateText(save),SaveIntegrityText(save)));
            if(save.IsTie)lines.Add(Localization.T("save.tieHelp"));
            if(!String.IsNullOrEmpty(save.ProblemKey)&&!String.IsNullOrEmpty(save.ProblemDetail))
                lines.Add(Localization.T(save.ProblemKey)+" ("+save.ProblemDetail+")");
            return String.Join("\n",lines.ToArray());
        }

        private string ArchiveDetails(SaveArchiveInfo archive)
        {
            if(archive==null)return Localization.T("save.noArchiveHelp");
            var lines=new List<string>();
            lines.Add(Localization.Format("save.detail.engine",archive.EngineName,archive.SourceBuild));
            lines.Add(Localization.Format("save.detail.account",archive.Account??"",SaveKindText(SaveContainerKind.Game)));
            lines.Add(archive.DisplayName??archive.Name??"");
            if(archive.ArchivedAtUtc.HasValue)lines.Add(Localization.Format("save.archive.archived",Localization.FormatDate(archive.ArchivedAtUtc.Value.ToLocalTime())));
            if(archive.GameDateUtc.HasValue)lines.Add(Localization.Format("save.archive.gameDate",SaveDateText(new SaveContainerInfo{GameDateUtc=archive.GameDateUtc.Value,DateReliable=archive.GameDateReliable,IsEstimated=!archive.GameDateReliable})));
            if(!archive.IsValid)lines.Add(Localization.T("save.integrity.broken")+(String.IsNullOrEmpty(archive.ProblemKey)?"":" · "+Localization.T(archive.ProblemKey))+(String.IsNullOrEmpty(archive.ProblemDetail)?"":" ("+archive.ProblemDetail+")"));
            return String.Join("\n",lines.ToArray());
        }

        private void BuildSavesPage()
        {
            var manager=SaveManagerForApp();
            var scan=SaveRepository.Scan(Engine,package);
            var saves=scan.Games.Where(item=>item.Kind==SaveContainerKind.Game)
                .OrderByDescending(item=>item.GameDateUtc??item.FileDateUtc??DateTime.MinValue).ToList();
            var archives=manager.ListArchives();
            if(saveTarget<0||saveTarget>=EngineCatalog.Names.Length)saveTarget=Engine;
            currentSave=saves.FirstOrDefault(item=>item.ContainerPath==selectedSavePath)??scan.Latest;
            currentArchive=archives.FirstOrDefault(item=>item.FilePath==selectedArchivePath)??archives.FirstOrDefault();
            if(currentArchive!=null)selectedArchivePath=currentArchive.FilePath;

            if(!scan.Accessible)
                Row(Localization.T("save.root.inaccessible"),Localization.T("save.integrity.broken"),
                    Localization.T(scan.Error??"save.error.accessDenied")+"\n"+scan.SavesRoot);
            else if(!scan.RootExists)
                Row(Localization.T("save.root.absent"),Localization.T("save.none"),Localization.T("save.root.absentHelp")+"\n"+scan.SavesRoot);
            else if(saves.Count==0)
                Row(Localization.T("save.noneTitle"),Localization.T("save.none"),Localization.T("save.noneHelp")+"\n"+scan.SavesRoot);
            else if(currentSave==null && saves.Count==1)
                Row(Localization.T("save.source"),saves[0].DisplayName,SaveDetails(saves[0]),
                    ()=>{selectedSavePath=saves[0].ContainerPath;Render();});
            else
            {
                int index=saves.IndexOf(currentSave);
                Cycle(Localization.T("save.source"),currentSave==null?Localization.T("save.none"):currentSave.DisplayName+" · "+SaveDateText(currentSave),
                    currentSave==null?Localization.T("save.tieHelp"):SaveDetails(currentSave),index,saves.Count,
                    direction=>{
                        int next=index<0?(direction<0?saves.Count-1:0):(index+direction+saves.Count)%saves.Count;
                        selectedSavePath=saves[next].ContainerPath;
                    });
                if(currentSave!=null)
                    Row(Localization.T("save.details"),SaveDateText(currentSave)+" · "+SaveIntegrityText(currentSave),SaveDetails(currentSave));
            }

            var latestCandidates=currentSave==null?scan.LatestCandidates:
                scan.LatestCandidates.Where(item=>String.Equals(item.Account,currentSave.Account,StringComparison.OrdinalIgnoreCase)&&
                    String.Equals(item.TitleId,currentSave.TitleId,StringComparison.OrdinalIgnoreCase)).ToList();
            if(latestCandidates.Count>1)
                Row(Localization.T("save.latest"),Localization.T("save.tieValue"),
                    Localization.T("save.tieHelp")+"\n"+String.Join("\n",latestCandidates.Select(item=>item.DisplayName+" · "+SaveDateText(item)).ToArray()));
            else
            {
                SaveContainerInfo latest=latestCandidates.Count==1?latestCandidates[0]:null;
                Row(Localization.T("save.latest"),latest==null?Localization.T("save.none"):latest.DisplayName,
                    latest==null?Localization.T("save.latestNoneHelp"):SaveDetails(latest));
            }

            if(archives.Count>0)
            {
                int archiveIndex=Math.Max(0,archives.IndexOf(currentArchive));
                Cycle(Localization.T("save.archiveSource"),currentArchive.Name+" · "+(currentArchive.IsValid?Localization.T("save.integrity.ok"):Localization.T("save.integrity.broken")),
                    ArchiveDetails(currentArchive),archiveIndex,archives.Count,
                    direction=>{int next=(archiveIndex+direction+archives.Count)%archives.Count;selectedArchivePath=archives[next].FilePath;});
            }
            else Row(Localization.T("save.archiveSource"),Localization.T("save.noArchive"),Localization.T("save.noArchiveHelp"));

            Cycle(Localization.T("save.target"),EngineCatalog.Names[saveTarget],Localization.T("save.targetHelp"),saveTarget,EngineCatalog.Names.Length,
                direction=>saveTarget=(saveTarget+direction+EngineCatalog.Names.Length)%EngineCatalog.Names.Length);
            var targetPackage=catalog.Get(saveTarget,catalog.Active(saveTarget));
            var targetScan=SaveRepository.Scan(saveTarget,targetPackage);
            var targetAccounts=targetScan.Containers.Select(item=>item.Account).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(item=>item,StringComparer.OrdinalIgnoreCase).ToArray();
            string sourceAccount=currentSave!=null?currentSave.Account:currentArchive!=null?currentArchive.Account:"";
            if(targetAccounts.Length==0)
                saveTargetAccount=String.IsNullOrWhiteSpace(saveTargetAccount)?(String.IsNullOrWhiteSpace(sourceAccount)?"7952987A":sourceAccount):saveTargetAccount;
            else if(!targetAccounts.Any(item=>String.Equals(item,saveTargetAccount,StringComparison.OrdinalIgnoreCase)))
                saveTargetAccount=targetAccounts.FirstOrDefault(item=>String.Equals(item,sourceAccount,StringComparison.OrdinalIgnoreCase))??targetAccounts[0];
            if(targetAccounts.Length>1)
            {
                int accountIndex=Array.FindIndex(targetAccounts,item=>String.Equals(item,saveTargetAccount,StringComparison.OrdinalIgnoreCase));
                Cycle(Localization.T("save.targetAccount"),saveTargetAccount,Localization.T("save.targetAccountHelp"),accountIndex,targetAccounts.Length,
                    direction=>saveTargetAccount=targetAccounts[(accountIndex+direction+targetAccounts.Length)%targetAccounts.Length]);
            }
            else Row(Localization.T("save.targetAccount"),saveTargetAccount,Localization.T("save.targetAccountHelp"));
            int routeSourceEngine=currentSave!=null?currentSave.Engine:currentArchive!=null?currentArchive.SourceEngine:-1;
            string routeSourceBuild=currentSave!=null?currentSave.Build:currentArchive!=null?currentArchive.SourceBuild:"";
            int routeFormat=currentSave!=null?currentSave.FormatVersion:currentArchive!=null?currentArchive.SaveFormatVersion:0;
            SaveRouteStatus route=manager.Compatibility.Check(routeSourceEngine,routeSourceBuild,saveTarget,
                EngineCatalog.VersionOf(targetPackage),routeFormat);
            Row(Localization.T("save.compatibility.label"),Localization.T(SaveCompatibilityMatrix.StatusKey(route)),
                Localization.T("save.compatibility.help"));
            Cycle(Localization.T("save.autoArchive"),Localization.T(State.AutoArchiveSaves?"choice.on":"choice.off"),Localization.T("save.autoArchiveHelp"),
                State.AutoArchiveSaves?1:0,2,direction=>{State.AutoArchiveSaves=!State.AutoArchiveSaves;store.Save();});

            Row(Localization.T("save.importZip"),Localization.T("save.chooseZip"),Localization.T("save.importZipHelp"),ImportSaveArchiveDialog);
            Row(Localization.T("save.exportZip"),currentArchive==null?Localization.T("save.noArchive"):currentArchive.Name,
                Localization.T("save.exportZipHelp"),ExportSelectedArchiveDialog);
            Row(Localization.T("action.restoreArchive"),currentArchive==null?Localization.T("save.noArchive"):currentArchive.Name,
                Localization.T("save.restoreHelp"),RestoreSelectedArchive);
            Row(Localization.T("save.verifyArchives"),archives.Count(item=>item.IsValid)+"/"+archives.Count,
                Localization.T("save.verifyArchivesHelp"),VerifySaveArchives);
            Row(Localization.T("save.undo"),manager.CanUndo?Localization.T("save.undoAvailable"):Localization.T("save.undoUnavailable"),
                Localization.T("save.undoHelp"),UndoLastSaveTransfer);

            Tool(Localization.T("action.archiveSave"),ArchiveSelectedSaveDialog,PlusIcon);
            Tool(Localization.T("action.transferSave"),TransferSelectedSave);
        }

        private string DefaultArchiveName()
        {
            if(currentSave==null)return Localization.T("save.archive.defaultName");
            return currentSave.DisplayName+" · "+SaveDateText(currentSave);
        }

        private string ResultText(SaveOperationResult result)
        {
            if(result==null)return Localization.T("save.error.unknown");
            string text=Localization.T(result.MessageKey);
            if(!String.IsNullOrEmpty(result.Detail))text+="\n"+result.Detail;
            if(result.Success&&!String.IsNullOrEmpty(result.BackupPath))text+="\n"+Localization.Format("save.note.backup",result.BackupPath);
            return text;
        }

        private void ArchiveSelectedSave(string name)
        {
            try
            {
                if(currentSave==null){Note(Localization.T("save.none"));return;}
                SaveArchiveInfo archive=SaveManagerForApp().CreateArchive(currentSave,name);
                selectedArchivePath=archive.FilePath;
                Note(Localization.T("save.note.archived"));
                Render();
            }
            catch(Exception error){Note(error.Message);}
        }

        private void ImportSaveArchive(string sourceZip)
        {
            try
            {
                SaveArchiveInfo archive=SaveManagerForApp().ImportArchive(sourceZip);
                selectedArchivePath=archive.FilePath;
                Note(Localization.T("save.note.imported"));
                Render();
            }
            catch(Exception error){Note(error.Message);}
        }

        private void ExportSelectedArchive(string destination)
        {
            try
            {
                if(currentArchive==null)throw new InvalidOperationException(Localization.T("save.noArchive"));
                SaveManagerForApp().ExportArchive(currentArchive,destination);
                Note(Localization.T("save.note.exported"));
            }
            catch(Exception error){Note(error.Message);}
        }

        private void VerifySaveArchives()
        {
            try
            {
                var manager=SaveManagerForApp();
                var archives=manager.ListArchives();
                int invalid=0;
                foreach(var archive in archives)if(!manager.VerifyArchive(archive).IsValid)invalid++;
                Note(Localization.Format("save.note.verified",archives.Count,invalid));
                Render();
            }
            catch(Exception error){Note(error.Message);}
        }

        private void UndoLastSaveTransfer()
        {
            ConfirmThen(Localization.T("save.undo.confirm"),()=>{
                SaveOperationResult result=SaveManagerForApp().UndoLastTransfer();
                Note(ResultText(result));Render();
            });
        }

        private void TransferSelectedSave()
        {
            if(currentSave==null){Note(Localization.T("save.none"));return;}
            if(saveTarget==Engine){Note(Localization.T("save.error.sameTarget"));return;}
            int target=saveTarget;var targetPackage=catalog.Get(target,catalog.Active(target));
            string targetAccount=String.IsNullOrWhiteSpace(saveTargetAccount)?currentSave.Account:saveTargetAccount;
            var targetScan=SaveRepository.Scan(target,targetPackage);
            SaveContainerInfo existing=targetScan.Games.FirstOrDefault(item=>String.Equals(item.Account,targetAccount,StringComparison.OrdinalIgnoreCase)&&
                String.Equals(item.TitleId,currentSave.TitleId,StringComparison.OrdinalIgnoreCase)&&String.Equals(item.ContainerName,currentSave.ContainerName,StringComparison.OrdinalIgnoreCase));
            string message=Localization.Format("save.transfer.confirm",currentSave.DisplayName,SaveDateText(currentSave),EngineCatalog.Names[target]);
            if(existing!=null&&existing.GameDateUtc.HasValue&&currentSave.GameDateUtc.HasValue&&existing.GameDateUtc.Value>currentSave.GameDateUtc.Value)
                message+="\n\n"+Localization.Format("save.transfer.newer",SaveDateText(existing));
            message+=ComparisonDetails(SaveDetails(currentSave),target,targetPackage,targetAccount,existing);
            ConfirmThen(message,()=>{
                SaveOperationResult result=SaveManagerForApp().TransferSaveToAccount(currentSave,target,targetPackage,targetAccount);
                Note(ResultText(result));Render();
            });
        }

        private void RestoreSelectedArchive()
        {
            if(currentArchive==null){Note(Localization.T("save.noArchive"));return;}
            if(!currentArchive.IsValid){Note(Localization.T("save.error.archiveInvalid"));return;}
            int target=saveTarget;var targetPackage=catalog.Get(target,catalog.Active(target));
            string targetAccount=String.IsNullOrWhiteSpace(saveTargetAccount)?currentArchive.Account:saveTargetAccount;
            var targetScan=SaveRepository.Scan(target,targetPackage);
            SaveContainerInfo existing=targetScan.Games.FirstOrDefault(item=>String.Equals(item.Account,targetAccount,StringComparison.OrdinalIgnoreCase)&&
                String.Equals(item.TitleId,currentArchive.TitleId,StringComparison.OrdinalIgnoreCase)&&String.Equals(item.ContainerName,currentArchive.Container,StringComparison.OrdinalIgnoreCase));
            string message=Localization.Format("save.restore.confirm",currentArchive.Name,EngineCatalog.Names[target]);
            if(existing!=null&&existing.GameDateUtc.HasValue&&currentArchive.GameDateUtc.HasValue&&existing.GameDateUtc.Value>currentArchive.GameDateUtc.Value)
                message+="\n\n"+Localization.Format("save.transfer.newer",SaveDateText(existing));
            message+=ComparisonDetails(ArchiveDetails(currentArchive),target,targetPackage,targetAccount,existing);
            ConfirmThen(message,()=>{
                SaveOperationResult result=SaveManagerForApp().RestoreArchiveToAccount(currentArchive,target,targetPackage,targetAccount);
                Note(ResultText(result));Render();
            });
        }

        private string ComparisonDetails(string source, int target, LarpPackage targetPackage, string account, SaveContainerInfo existing)
        {
            return "\n\n"+Localization.T("save.source")+"\n"+source+
                "\n\n"+Localization.T("save.target")+"\n"+
                Localization.Format("save.detail.engine",EngineCatalog.Names[target],EngineCatalog.VersionOf(targetPackage))+"\n"+
                Localization.T("save.targetAccount")+" · "+account+"\n"+
                (existing==null?Localization.T("save.none"):existing.DisplayName+" · "+SaveDateText(existing));
        }

        private void EngineRow()
        {
            Cycle(Localization.T("engine.label"),EngineCatalog.Names[Engine],Localization.T("engine.help"),Engine,EngineCatalog.Names.Length,d=>Choose((Engine+d+EngineCatalog.Names.Length)%EngineCatalog.Names.Length));
        }
        private void ProfileRow()
        {
            var list=Profiles.ToList();
            int i=list.IndexOf(profile);
            Cycle(Localization.T("profile.label"),ProfileLabel,HardwareDisplay(hardware)+"\n\n"+Localization.T("profile.help"),
                i,list.Count,d=>SelectProfile(list[(i+d+list.Count)%list.Count]));
        }
        private void BuildPage()
        {
            if (package.IsLarpMoreBetter && (page == 0 || page == ProfilesPage || page == SettingsPage))
            {
                if (page == SettingsPage) LanguageRow();
                EngineRow();
                if (LaunchSupported && package.HasOriginalScript)
                    Tool(Localization.T("action.engineTool"), () => { EnsureClosed(); using (package.StartOriginal()) { } });
                Tool(Localization.T("action.gameFolder"), Browse);
                return;
            }
            switch(page)
            {
                case 0:
                    EngineRow();ProfileRow();
                    var items=Sections().First().Settings;
                    Option(items.First(x=>x.Key==(Engine==1?"profile":"resolution")));
                    Option(items.First(x=>x.Key=="rate"));
                    Tool(Localization.T("action.manageProfiles"),()=>Go(ProfilesPage),PenIcon);
                    Tool(Localization.T("action.advancedSettings"),()=>Go(SettingsPage));
                    Tool(Localization.T("action.gameFolder"),Browse);
                    break;
                case ProfilesPage:
                    EngineRow();
                    Row(Localization.T("profile.configuration"),HardwareDisplay(screen),Localization.T("profile.configurationHelp"),()=>Go(HardwarePage));
                    ProfileRow();
                    Row(Localization.T("profile.duplicate"),Localization.T("value.create"),Localization.T("profile.duplicateHelp"),()=>EditName(false));
                    Row(Localization.T("profile.rename"),ProfileLabel,Localization.T("profile.renameHelp"),()=>EditName(true));
                    Row(Localization.T("profile.fromEngine"),Localization.T("value.import"),Localization.T("profile.fromEngineHelp"),()=>{AddProfile(FromDisk(Localization.T("profile.default.imported")));Go(ProfilesPage);});
                    Tool(Localization.T("action.edit"),()=>Go(SettingsPage),PenIcon);Tool(Localization.T("action.applyToEngine"),Apply);Tool(Localization.T("action.save"),Backup,SaveIcon);
                    break;
                case SettingsPage:
                    var groups=Sections().ToArray();
                    if(group>=groups.Length)group=0;
                    for(int i=0;i<groups.Length;i++){int j=i;Tab(Localization.T(groups[i].TitleKey),j==group,()=>ChangeGroup(j),false);}
                    string query=(settingSearch??"").Trim();
                    if(query.Length>0)Row(Localization.T("search.active"),query,Localization.T("search.help"),PromptSearch);
                    if(query.Length>0)
                    {
                        var matches=groups.SelectMany(g=>g.Settings.Where(s=>MatchesSearch(s,query))
                            .Select(s=>new{Setting=s,Section=g.TitleKey})).ToArray();
                        bool languageMatch=Localization.T("language.label").Contains(query,StringComparison.OrdinalIgnoreCase);
                        if(languageMatch)LanguageRow();
                        if(matches.Length==0&&!languageMatch)Row(Localization.T("search.noResults"),query,Localization.T("search.noResultsHelp"),PromptSearch);
                        foreach(var match in matches) Option(match.Setting,SettingCatalog.IsAvailable(match.Setting,Engine,package),match.Section);
                    }
                    else
                    {
                        if(group==0)LanguageRow();
                        var options=groups[group].Settings.ToArray();
                        if(options.Length==0)Row(Localization.T("search.noResults"),query,Localization.T("search.noResultsHelp"),PromptSearch);
                        foreach(var option in options) Option(option,SettingCatalog.IsAvailable(option,Engine,package));
                    }
                    if(Engine!=1&&group==1&&Get("mouse")=="on")
                        for(int j=0;j<MenuSettings.BindingKeys.Length;j++)
                        {
                            string k=MenuSettings.BindingKeys[j],label=Localization.T("binding."+k,MenuSettings.BindingLabels[j]),value;
                            if(!profile.Keys.TryGetValue(k,out value))value="";
                            Row(label,String.IsNullOrEmpty(value)?Localization.T("binding.default"):value,Localization.T("binding.help"),()=>EditBinding(k,label,value));
                        }
                    Tool(Localization.T("action.apply")+" • Ctrl+S",Apply,CheckIcon);
                    Tool(Localization.T("action.search"),PromptSearch,ScanIcon);
                    Tool(Localization.T("action.resetSection"),ResetSection,BackIcon);
                    break;
                case HardwarePage:
                    var recommendation=profile.Copy(Localization.T("profile.default.recommended"));Recommend(recommendation,0);
                    var v=recommendation.Values;
                    string extra=Engine==1 || package.IsLarpMoreBetter?"":"\n"+v["resolution"]+" · "+v["upscaler"].ToUpperInvariant()+" "+Localization.Choice("upscaler_mode","quality","Qualité");
                    var desc=package.IsLarpMoreBetter ? EngineLabel : Localization.Format("hardware.recommendedSummary",v["profile"].ToUpperInvariant(),60,extra);
                    Row(Localization.T("hardware.gpu"),HardwareDisplay(card.Name),desc);
                    Row(Localization.T("hardware.videoMemory"),card.MemoryGB>0?Localization.Format("hardware.memoryValue",card.MemoryGB):Localization.T("hardware.unknown"),Localization.T("hardware.videoMemoryHelp"));
                    Row(Localization.T("hardware.driver"),String.IsNullOrEmpty(card.Driver)?Localization.T("hardware.unknown"):card.Driver,Localization.T("hardware.driverHelp"));
                    Row(Localization.T("hardware.display"),HardwareDisplay(screen),Localization.T("hardware.displayHelp"));
                    if (package.IsLarpMoreBetter)
                    {
                        Tool(Localization.T("action.advancedSettings"), () => Go(SettingsPage));
                        break;
                    }
                    Row(Localization.T("hardware.createRecommended"),Engine==1?"Series "+v["profile"].ToUpperInvariant():v["upscaler"].ToUpperInvariant(),desc,()=>{AddProfile(recommendation);Go(ProfilesPage);});
                    Tool(Localization.T("action.createRecommended"),()=>{AddProfile(recommendation);Go(ProfilesPage);},PlusIcon);
                    break;
                case EnginesPage:
                    for(int i=0;i<EngineCatalog.Names.Length;i++)
                    {
                        int j=i;var ids=catalog.Installed(i);
                        string id=catalog.Active(i);var p=catalog.Get(i,id);
                        if(ids.Count>1)
                            Cycle(EngineCatalog.Names[i],EngineCatalog.VersionOf(p),p.Root+"\n\n"+Localization.T("engine.versionHelp"),ids.IndexOf(id),ids.Count,
                                d=>Activate(j,ids[(ids.IndexOf(id)+d+ids.Count)%ids.Count]));
                        else Row(EngineCatalog.Names[i],EngineCatalog.VersionOf(p),p.Root+"\n\n"+Localization.T("engine.useHelp"));
                    }
                    Tool(Localization.T("action.use"),()=>{Choose(selected);Go(0);},CheckIcon);Tool(Localization.T("action.importZip"),Install,PlusIcon);Tool(Localization.T("action.baseVersion"),()=>{Activate(selected,"");Render();},BackIcon);
                    Tool(Localization.T("action.folder"),()=>OpenFolder(catalog.Get(selected,catalog.Active(selected)).Root));
                    break;
                case DiagnosticsPage:
                    if(!LaunchSupported)
                        Row(Localization.T("diagnostics.unsupportedTitle"),Localization.T("diagnostics.unsupportedValue"),Localization.T("diagnostics.unsupportedHelp"));
                    foreach(var c in checks)
                        Row(c.Title,c.Ok?Localization.T("diagnostics.present"):Localization.T("diagnostics.check"),c.Info,c==checks[0]?(Action)Browse:null);
                    Row(Localization.T("diagnostics.engineFolder"),EngineCatalog.Names[Engine],package.Root,()=>OpenFolder(package.Root));
                    Tool(Localization.T("action.recheck"),()=>{Go(DiagnosticsPage);Note(checks.All(c=>c.Ok)?Localization.T("note.checksPassed"):Localization.T("note.issueDetected"));},ScanIcon);Tool(Localization.T("action.gameFolder"),Browse);
                    if(LaunchSupported&&!package.IsVodka&&package.HasOriginalScript)Tool(Localization.T("action.engineTool"),()=>{EnsureClosed();using(package.StartOriginal()){}});
                    break;
                case HistoryPage:
                    if(State.History.Count==0)Row(Localization.T("history.noneTitle"),"",Localization.T("history.noneHelp"));
                    foreach(var run in State.History)
                        Row(run.Date+"   "+run.Engine,RunResultLabel(run.Result),Localization.ProfileName(run.Profile)+"\n"+run.Detail+"\n\n"+run.Folder,()=>OpenLog(store.LogPath(run)));
                    Tool(Localization.T("action.engineLogs"),()=>OpenFolder(package.LogsDirectory),HistoryIcon);
                    Tool(Localization.T("action.latestLog"),()=>OpenLog(package.PlayLog),HistoryIcon);Tool(Localization.T("action.exportLogs"),()=>Export(true),SaveIcon);
                    break;
                case BackupsPage:
                    if(group>1)group=0;
                    Tab(Localization.T("section.gameSaves"),group==0,()=>ChangeGroup(0),false);
                    Tab(Localization.T("section.settingsAndCommands"),group==1,()=>ChangeGroup(1),false);
                    if(group==0){BuildSavesPage();break;}
                    Row(Localization.T("backups.newBackup"),Localization.T("value.create"),Localization.T("backups.newBackupHelp"),Backup);
                    foreach(string path in store.Backups())
                    {
                        PlayerProfile saved;
                        try{saved=store.Restore(path);}catch(Exception ex){Row(Path.GetFileName(path),Localization.T("backups.unreadable"),ex.Message);continue;}
                        Row(Localization.ProfileName(saved.Name),EngineCatalog.Names[saved.Engine]+" · "+Localization.FormatDate(File.GetLastWriteTime(path)),
                            HardwareDisplay(saved.Hardware)+"\n\n"+Localization.T("backups.restoreHelp"),()=>Restore(path));
                    }
                    Tool(Localization.T("action.importProfile"),ImportProfile,CopyIcon);Tool(Localization.T("action.folder"),()=>OpenFolder(Path.Combine(store.Root,"backups")));
                    Row(Localization.T("action.exportZip"),Localization.T("value.create"),Localization.T("backups.exportHelp"),()=>Export(false));
                    Row(Localization.T("action.importZip"),Localization.T("value.import"),Localization.T("backups.importHelp"),ImportArchive);
                    break;
            }
        }
    }
}
