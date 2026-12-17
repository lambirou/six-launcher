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
            using(var picker=new Forms.FolderBrowserDialog{Description="Dossier contenant game_scarlett_master.exe",ShowNewFolderButton=false})
            {
                if(Directory.Exists(State.Game))picker.SelectedPath=State.Game;
                if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
                if(!LarpPackage.HasGame(picker.SelectedPath))throw new IOException("game_scarlett_master.exe introuvable dans ce dossier.");
                State.Game=picker.SelectedPath;store.Save();Inspect();Render();
            }
        }
        private void Install()
        {
            EnsureClosed();
            int i=selected;
            var dialog=new Microsoft.Win32.OpenFileDialog { Filter="Archive moteur (*.zip)|*.zip" };
            if(dialog.ShowDialog(View)!=true||!Ask("Installer cette archive pour "+EngineCatalog.Names[i]+" dans un nouveau dossier ?\n\nUtilise uniquement une source de confiance. Le paquet contient des programmes exécutables. Les données du jeu ne sont pas copiées."))return;
            InstallPackage(i,dialog.FileName);
        }
        private async void InstallPackage(int i,string path)
        {
            busy=true;View.IsEnabled=false;Note("Installation et vérification du paquet…");
            try
            {
                string id=await Task.Run(()=>catalog.Install(i,path));
                View.IsEnabled=true;
                if(Ask("Version installée. L’activer maintenant ?\n"+catalog.Get(i,id).Root))Activate(i,id);
                Render();
            }
            catch(Exception ex){View.IsEnabled=true;MessageBox.Show(View,ex.Message,"Installation",MessageBoxButton.OK,MessageBoxImage.Warning);}
            finally{busy=false;View.IsEnabled=true;}
        }

        private static void OpenFolder(string path)
        {
            Directory.CreateDirectory(path);
            using(Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=false})){}
        }
        private static void OpenLog(string path)
        {
            if(!File.Exists(path))throw new IOException("Aucun journal disponible à cet emplacement.\n"+path);
            using(Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+path+"\""){UseShellExecute=false})){}
        }
        private void Backup()
        {
            store.Snapshot(profile);Go(7);Note("Profil sauvegardé.");
        }
        private void Restore(string path)
        {
            var copy=store.Restore(path);
            if(!Ask("Restaurer une copie de « "+copy.Name+" » pour "+EngineCatalog.Names[copy.Engine]+" sur ce matériel ?\n\n"+copy.Hardware))return;
            Choose(copy.Engine);copy.Hardware=hardware;AddProfile(copy.Copy(copy.Name+" · copie"));Go(1);Note("Copie restaurée. Ctrl+S pour l’appliquer.");
        }
        private void ImportProfile()
        {
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Profil SixLauncher (*.json)|*.json"};
            if(dialog.ShowDialog(View)==true)Restore(dialog.FileName);
        }
        private void Export(bool logs)
        {
            var dialog=new Microsoft.Win32.SaveFileDialog{FileName=(logs?"journaux-":"reglages-moteur-")+DateTime.Now.ToString("yyyyMMdd-HHmmss"),Filter="Archive ZIP (*.zip)|*.zip",DefaultExt=".zip"};
            if(dialog.ShowDialog(View)!=true)return;
            if(logs)SettingsArchive.ZipLogs(package,dialog.FileName);else SettingsArchive.Export(package,dialog.FileName);
            Note("Archive créée.");
        }
        private void ImportArchive()
        {
            EnsureClosed();
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Réglages LARP (*.zip)|*.zip"};
            if(dialog.ShowDialog(View)!=true||!Ask("Importer ces fichiers dans le moteur ? Une copie de secours sera conservée."))return;
            SettingsArchive.Import(package,dialog.FileName);AddProfile(FromDisk("Import ZIP"));Go(1);
        }
    }
}
