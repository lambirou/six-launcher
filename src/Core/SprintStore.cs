using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
#if NETFRAMEWORK
using System.Web.Script.Serialization;
#else
using System.Text.Json;
#endif

namespace SixLauncher
{
    internal sealed class PlayerProfile
    {
        public string Name, Hardware;
        public int Engine;
        public Dictionary<string,string> Values = new Dictionary<string,string>();
        public Dictionary<string,string> Keys = new Dictionary<string,string>();

        public PlayerProfile Copy(string name)
        {
            return new PlayerProfile { Name = name, Engine = Engine, Hardware = Hardware,
                Values = new Dictionary<string,string>(Values), Keys = new Dictionary<string,string>(Keys) };
        }
    }

    internal sealed class RunRecord
    {
        public string Date, Engine, Profile, Result, Detail, LogId, Folder;
    }

    internal sealed class SprintState
    {
        public int Engine;
        public string Game;
        public string Language = "";
        public bool AutoArchiveSaves;
        public List<PlayerProfile> Profiles = new List<PlayerProfile>();
        public Dictionary<string,string> Active = new Dictionary<string,string>();
        public Dictionary<string,string> Builds = new Dictionary<string,string>();
        public List<RunRecord> History = new List<RunRecord>();
    }

    // The reference configuration and snapshots never contain save-game files.
    internal sealed class SprintStore
    {
        public readonly string Root;
        public readonly SprintState State;
        private readonly string statePath;
        private byte[] previous;
#if NETFRAMEWORK
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8388608 };
        private T Deserialize<T>(string text) { return json.Deserialize<T>(text); }
        private byte[] Serialize<T>(T item) { return Encoding.UTF8.GetBytes(json.Serialize(item)); }
#else
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { IncludeFields = true };
        private T Deserialize<T>(string text) => JsonSerializer.Deserialize<T>(text.TrimStart('\uFEFF'), JsonOptions);
        private byte[] Serialize<T>(T item) => JsonSerializer.SerializeToUtf8Bytes(item, JsonOptions);
#endif

        public SprintStore(string directory)
        {
            Root = Path.Combine(directory, "data");
            statePath = Path.Combine(Root,"sixlauncher.json");
            if (File.Exists(statePath))
            {
                previous = File.ReadAllBytes(statePath);
                State = Deserialize<SprintState>(Encoding.UTF8.GetString(previous));
                if (State == null || State.Engine < 0 || State.Engine > 3 || State.Profiles == null || State.Active == null ||
                    State.History == null || State.Builds == null)
                    throw new InvalidDataException(Localization.Format("error.configUnreadable", statePath));
            }
            else State = new SprintState();
        }

        public void Save()
        {
            byte[] bytes = Serialize(State);
            FileEdit.ApplyAll(new[] { new FileEdit(statePath,previous,bytes) });
            previous = bytes;
        }

        public string Snapshot(PlayerProfile profile)
        {
            string directory = Path.Combine(Root,"backups");
            string target = Path.Combine(directory, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0,8) + ".json");
            FileEdit.ApplyAll(new[] { new FileEdit(target,null,Serialize(profile)) });
            return target;
        }

        public IEnumerable<string> Backups()
        {
            var dir = Path.Combine(Root,"backups");
            return Directory.Exists(dir) ? Directory.GetFiles(dir,"*.json").OrderByDescending(x=>x).ToArray() : new string[0];
        }

        public PlayerProfile Restore(string file)
        {
            if (new FileInfo(file).Length > 262144) throw new InvalidDataException(Localization.T("error.profileTooLarge"));
            var item = Deserialize<PlayerProfile>(File.ReadAllText(file));
            if (item == null || item.Engine < 0 || item.Engine > 3 || String.IsNullOrWhiteSpace(item.Name) ||
                item.Values == null || item.Keys == null || String.IsNullOrWhiteSpace(item.Hardware) ||
                item.Values.Any(p=>p.Value == null || p.Value.IndexOfAny(new[]{'\r','\n','\0'}) >= 0))
                throw new InvalidDataException(Localization.T("error.invalidProfileBackup"));
            LarpPackage.ValidateBindings(item.Keys.Where(k=>!String.IsNullOrWhiteSpace(k.Value)).ToDictionary(k=>k.Key,k=>k.Value));
            return item;
        }

        public string LogPath(RunRecord run)
        {
            Guid id;
            if (!Guid.TryParseExact(run.LogId,"N",out id)) throw new InvalidDataException(Localization.T("error.unknownLog"));
            return Path.Combine(Root,"logs",id.ToString("N")+".log");
        }

        public void Record(RunRecord item)
        {
            item.LogId = Guid.NewGuid().ToString("N");
            item.Date = Localization.FormatDate(DateTime.Now);
            State.History.Insert(0,item);
            if (State.History.Count > 300) State.History.RemoveAt(300);
            var file = LogPath(item);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllLines(file,new[]{item.Date,item.Engine,item.Profile,item.Result,item.Detail,item.Folder},Encoding.UTF8);
            Save();
        }
    }
}
