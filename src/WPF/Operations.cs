using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Forms=System.Windows.Forms;

namespace SixLauncher
{
    internal sealed partial class Launcher
    {
        private void Browse()
        {
            string title=Localization.T("dialog.gameFolder.title");
            using(var picker=new Forms.FolderBrowserDialog{Description=title,ShowNewFolderButton=false})
            {
                if(Directory.Exists(State.Game))picker.SelectedPath=State.Game;
                if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
                if(!LarpPackage.HasGame(picker.SelectedPath))throw new IOException(Localization.T("error.gameMissingInFolder"));
                State.Game=picker.SelectedPath;store.Save();Inspect();Render();
            }
        }
        private void Install()
        {
            EnsureClosed();
            int i=selected;
            var dialog=new Microsoft.Win32.OpenFileDialog { Filter=Localization.T("dialog.engineArchive.title")+" (*.zip)|*.zip" };
            if(dialog.ShowDialog(View)!=true||!Ask(Localization.Format("dialog.install.confirmWpf",EngineCatalog.Names[i])))return;
            InstallPackage(i,dialog.FileName);
        }
        private async void InstallPackage(int i,string path)
        {
            busy=true;View.IsEnabled=false;Note(Localization.T("note.installing"));
            try
            {
                string id=await Task.Run(()=>catalog.Install(i,path));
                View.IsEnabled=true;
                if(Ask(Localization.Format("dialog.install.activateWithPath",catalog.Get(i,id).Root)))Activate(i,id);
                Render();
            }
            catch(Exception ex){View.IsEnabled=true;MessageBox.Show(View,ex.Message,Localization.T("dialog.install.title"),MessageBoxButton.OK,MessageBoxImage.Warning);}
            finally{busy=false;View.IsEnabled=true;}
        }

        private static void OpenFolder(string path)
        {
            Directory.CreateDirectory(path);
            using(Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=false})){}
        }
        private static void OpenLog(string path)
        {
            if(!File.Exists(path))throw new IOException(Localization.Format("error.noLog",path));
            using(Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+path+"\""){UseShellExecute=false})){}
        }
        private void Backup()
        {
            store.Snapshot(profile);Go(7);Note(Localization.T("note.profileSaved"));
        }
        private void Restore(string path)
        {
            var copy=store.Restore(path);
            if(!Ask(Localization.Format("dialog.restore.confirmHardware",copy.Name,EngineCatalog.Names[copy.Engine])+"\n\n"+HardwareDisplay(copy.Hardware)))return;
            Choose(copy.Engine);copy.Hardware=hardware;AddProfile(copy.Copy(copy.Name+Localization.T("profile.restoredSuffix")));Go(1);Note(Localization.T("note.restored"));
        }
        private void ImportProfile()
        {
            var dialog=new Microsoft.Win32.OpenFileDialog{Title=Localization.T("dialog.profileFile.title"),Filter=Localization.T("dialog.profileFile.title")+" (*.json)|*.json"};
            if(dialog.ShowDialog(View)==true)Restore(dialog.FileName);
        }
        private void Export(bool logs)
        {
            var dialog=new Microsoft.Win32.SaveFileDialog{
                FileName=Localization.T(logs?"dialog.export.logsPrefix":"dialog.export.settingsPrefix")+DateTime.Now.ToString("yyyyMMdd-HHmmss"),
                Filter=Localization.T("dialog.fileType.zip")+" (*.zip)|*.zip",DefaultExt=".zip"};
            if(dialog.ShowDialog(View)!=true)return;
            if(logs)SettingsArchive.ZipLogs(package,dialog.FileName);else SettingsArchive.Export(package,dialog.FileName);
            Note(Localization.T("note.archiveCreated"));
        }
        private void ImportArchive()
        {
            EnsureClosed();
            var dialog=new Microsoft.Win32.OpenFileDialog{Title=Localization.T("dialog.importArchive.title"),Filter=Localization.T("dialog.importArchive.title")+" (*.zip)|*.zip"};
            if(dialog.ShowDialog(View)!=true||!Ask(Localization.T("dialog.importArchive.confirm")))return;
            SettingsArchive.Import(package,dialog.FileName);AddProfile(FromDisk(Localization.T("profile.default.importZip")));Go(1);
        }

        private void ConfirmThen(string message,Action action)
        {
            if(Ask(message))action();
        }

        private void ArchiveSelectedSaveDialog()
        {
            Guard(()=>{
                if(currentSave==null){Note(Localization.T("save.none"));return;}
                string name=Prompt(Localization.T("dialog.archive.name"),DefaultArchiveName(),80);
                if(name!=null)ArchiveSelectedSave(name);
            });
        }

        private void ImportSaveArchiveDialog()
        {
            var dialog=new Microsoft.Win32.OpenFileDialog{Title=Localization.T("dialog.saveArchive.title"),Filter=Localization.T("dialog.fileType.zip")+" (*.zip)|*.zip"};
            if(dialog.ShowDialog(View)==true)ImportSaveArchive(dialog.FileName);
        }

        private void ExportSelectedArchiveDialog()
        {
            if(currentArchive==null){Note(Localization.T("save.noArchive"));return;}
            var dialog=new Microsoft.Win32.SaveFileDialog{
                Title=Localization.T("dialog.saveArchive.exportTitle"),
                FileName=currentArchive.ArchiveId+".zip",
                Filter=Localization.T("dialog.fileType.zip")+" (*.zip)|*.zip",DefaultExt=".zip"};
            if(dialog.ShowDialog(View)==true)ExportSelectedArchive(dialog.FileName);
        }

        private void EditSettingValue(Setting setting)
        {
            Guard(()=>{
                string value=Get(setting.Key);
                string entry=Prompt(setting.Label,value,1000);
                if(entry==null)return;
                if(entry.IndexOfAny(new[]{'\r','\n','\0'})>=0||
                    (!setting.FreeText&&!setting.AllowCustom&&!setting.Choices.Any(pair=>String.Equals(pair.Key,entry,StringComparison.OrdinalIgnoreCase))))
                    throw new ArgumentException(Localization.Format("error.invalidValue",setting.Label,entry));
                profile.Values[setting.Key]=entry;
                store.Save();
                Render();
            });
        }
    }
}
