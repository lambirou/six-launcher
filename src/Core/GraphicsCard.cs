using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SixLauncher
{
    internal sealed class GraphicsCard
    {
        public readonly string Name;
        public readonly int MemoryGB;
        public readonly string Driver;
        private readonly bool amd, nvidia, intel, arc, rtx50;

        public GraphicsCard(string name, int memoryGB, string driver)
        {
            Name = name;
            MemoryGB = memoryGB;
            Driver = driver;
            amd = Match(name, "AMD|Radeon");
            nvidia = Match(name, "NVIDIA|GeForce|RTX|GTX");
            intel = Match(name, "Intel|Arc");
            arc = Match(name, "Arc");
            rtx50 = Match(name, @"RTX\s*50\d\d");
        }

        public string Upscaler { get { return nvidia ? "dlss" : "fsr"; } }
        public string Latency { get { return nvidia ? "reflex" : amd ? "antilag2" : "off"; } }
        public string Profile { get { return MemoryGB > 0 && MemoryGB < 11 ? "s" : "x"; } }

        public bool Offers(string setting, string value)
        {
            if ((value == "dlss" || value == "dlss2" || value == "reflex" || value == "boost") && (amd || intel)) return false;
            if ((value == "dlss3" || value == "dlss4") && (amd || intel || (nvidia && !rtx50))) return false;
            if (value == "antilag2" && (nvidia || intel)) return false;
            if ((value == "xess3" || value == "xess4") && !arc && (amd || intel || nvidia)) return false;
            return true;
        }

#if !NETFRAMEWORK
        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
#endif
        public static GraphicsCard Detect()
        {
            var cards = new List<GraphicsCard>();
            try
            {
                using (var adapters = new ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController"))
                using (var results = adapters.Get())
                {
                    foreach (var row in results)
                    using (row)
                    {
                        var name = Convert.ToString(row["Name"]);
                        if (!String.IsNullOrWhiteSpace(name) && !Match(name, "Basic|Virtual|Remote"))
                            cards.Add(new GraphicsCard(name, ReadMemory(name), Convert.ToString(row["DriverVersion"])));
                    }
                }
            }
            catch (ManagementException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Runtime.InteropServices.COMException) { }

            return cards.FirstOrDefault(card => !Match(card.Name, @"^AMD Radeon Graphics$|Radeon\(TM\) Graphics$|Vega \d+ Graphics|Intel\(R\) (UHD|HD|Iris|Graphics)"))
                ?? cards.FirstOrDefault() ?? new GraphicsCard("Carte graphique non détectée", 0, "");
        }

#if !NETFRAMEWORK
        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
#endif
        private static int ReadMemory(string name)
        {
            const string key = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
            using (var display = Registry.LocalMachine.OpenSubKey(key))
            {
                if (display == null) return 0;
                foreach (string id in display.GetSubKeyNames().Where(id => Match(id, @"^\d{4}$")))
                using (var card = display.OpenSubKey(id))
                {
                    if (card == null || !String.Equals(Convert.ToString(card.GetValue("DriverDesc")), name, StringComparison.OrdinalIgnoreCase)) continue;
                    object memory = card.GetValue("HardwareInformation.qwMemorySize");
                    if (memory is long) return (int)Math.Round((long)memory / 1073741824.0);
                    var bytes = memory as byte[];
                    if (bytes != null && bytes.Length >= 8) return (int)Math.Round(BitConverter.ToUInt64(bytes, 0) / 1073741824.0);
                }
            }
            return 0;
        }

        private static bool Match(string value, string pattern) { return Regex.IsMatch(value, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
    }
}
