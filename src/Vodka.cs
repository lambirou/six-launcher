using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace SixLauncher
{
    internal sealed partial class LarpPackage
    {
        private const string VodkaOptions = "six-launcher.ini";
        public bool IsVodka { get; private set; }

        private bool IsRdna
        {
            get { return IsVodka && String.Equals(new DirectoryInfo(Root).Name, "vodka-rdna", StringComparison.OrdinalIgnoreCase); }
        }

        private static Setting Switch(string key, string title, string help)
        {
            return new Setting(key, title, help, "default", "Automatique", "1", "Activé", "0", "Désactivé");
        }

        public static readonly Setting[] VodkaGame = {
            MenuSettings.Start.Single(s => s.Key == "profile"),
            new Setting("rate", "Cadence maximale", "Nombre d’images rendues par seconde avant génération.",
                "60", "60 i/s", "30", "30 i/s", "40", "40 i/s"),
            Switch("first_person_view", "Vue à la première personne", "La touche F7 change de caméra en jeu.")
        };
        public static readonly Setting[] VodkaGraphics = {
            MenuSettings.Display.Single(s => s.Key == "resolution"),
            Switch("vsync", "Synchronisation verticale", "Synchronise les images avec le rafraîchissement de l’écran."),
            Switch("ultrawide", "Écran ultralarge", "Utilise la résolution du moniteur avec VI-Ultrawide."),
            new Setting("upscaler", "Mise à l’échelle", "FidelityFX utilise les bibliothèques du dossier fsr de Vodka.",
                "default", "Automatique", "fsr", "AMD FSR", "off", "Désactivée"),
            new Setting("upscaler_mode", "Qualité FSR", "Réduit la résolution interne pour accélérer le rendu.",
                "default", "Automatique", "native", "Native", "quality", "Qualité", "balanced", "Équilibrée", "performance", "Performance"),
            Switch("hdr", "HDR10", "Active aussi le HDR dans Windows sur un écran compatible."),
            new Setting("hdr_paper_white", "Luminosité de l’interface HDR", "Luminosité des menus et indicateurs en nits.",
                "default", "Automatique", "80", "80", "100", "100", "120", "120", "150", "150", "180", "180",
                "203", "203", "250", "250", "300", "300", "400", "400", "500", "500"),
            Switch("depth_of_field", "Profondeur de champ", "Contrôle le flou de profondeur expérimental."),
            Switch("vignette", "Vignettage", "Contrôle l’assombrissement des coins de l’image."),
            Switch("aim_vignette", "Vignettage en visée", "Effet expérimental lors de la visée et des accélérations."),
            Switch("dark_edges", "Bords sombres", "Le retrait des bandes sombres est expérimental et partiel."),
            Switch("heat_haze", "Ondes de chaleur", "Contrôle la distorsion de l’air chaud.")
        };
        public static readonly Setting[] VodkaControls = {
            MenuSettings.Controls.Single(s => s.Key == "mouse"),
            Switch("hide_pad_cursor", "Masquer le pointeur", "Masque le pointeur pendant le jeu à la manette.")
        };
        public static readonly Setting[] VodkaTrouble = {
            Switch("hdr_refresh", "Actualisation HDR", "Corrige une image trop sombre après le chargement du monde."),
            new Setting("amd_glass_prepass", "Vitres sur Radeon", "Désactive cette passe si le pilote se bloque pendant la compilation.",
                "default", "Automatique", "0", "Désactivée")
        };
        private static readonly Setting[] RdnaTrouble = {
            VodkaTrouble[0],
            Switch("amd_glass_prepass", "Vitres sur Radeon", "Laisse le choix automatique sur RDNA si le pilote se bloque."),
            Switch("bvh_fences", "Synchronisation du ray tracing", "Synchronise la construction des structures de ray tracing. Conserve le mode automatique en usage normal."),
            Switch("tiles_after_copies", "Synchronisation des textures", "Attend la fin des copies avant de modifier les associations de tuiles mémoire.")
        };

        public Setting[] VodkaFixes { get { return IsRdna ? RdnaTrouble : VodkaTrouble; } }
        private IEnumerable<Setting> VodkaSettings
        {
            get { return VodkaGame.Concat(VodkaGraphics).Concat(VodkaControls).Concat(VodkaFixes); }
        }

        private IList<string> VodkaMissing()
        {
            var missing = new[] { "vodka.exe", @"D3D12\D3D12Core.dll" }.Where(f => !File.Exists(At(f))).ToList();
            if (!Directory.Exists(At("shader-replace")) || !Directory.EnumerateFiles(At("shader-replace"), "*.dxil").Any())
                missing.Add(@"shader-replace\*.dxil");
            if (IsRdna && !File.Exists(At(@"fsr\amd_fidelityfx_loader_dx12.dll")))
                missing.Add(@"fsr\amd_fidelityfx_loader_dx12.dll");
            return missing;
        }

        private LaunchPreferences ReadVodka()
        {
            var file = ConfigFile.Read(At(VodkaOptions));
            var result = new LaunchPreferences();
            foreach (var option in VodkaSettings)
            {
                var fallback = option.Choices[0].Key;
                string value = file.LiteralValue(option.Key, fallback);
                result.Values[option.Key] = option.Choices.Any(c => c.Key == value) ? value : fallback;
            }
            return LocateGame(result);
        }

        internal ProcessStartInfo VodkaStartInfo(LaunchPreferences preferences)
        {
            if (!HasGame(preferences.GameDirectory)) throw new FileNotFoundException("Jeu introuvable.");
            var game = Path.Combine(preferences.GameDirectory, GameExecutable);
            var info = new ProcessStartInfo(At("vodka.exe"),
                "run \"" + game + "\" --execute --console series-" + preferences.Values["profile"])
                { WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true };
            var env = info.EnvironmentVariables;
            if (IsRdna)
            {
                env["LARP_DATA_DIR"] = At("data");
                env["LARP_CACHE_DIR"] = At("cache");
            }
            env["LARP_LOG_FILE"] = PlayLog;
            env["LARP_SHADER_REPLACE"] = At("shader-replace");
            if (Directory.Exists(At("fsr"))) env["LARP_FSR_PATH"] = At("fsr");
            if (File.Exists(At("SDL3.dll"))) env["LARP_SDL_PATH"] = Root;
            if (File.Exists(BindingsFile)) env["LARP_MNK_BINDINGS"] = BindingsFile;
            foreach (var option in VodkaSettings)
            {
                string key = option.Key;
                string value = preferences.Values[key];
                if (key == "profile" || value == "default") continue;
                if (key == "upscaler_mode" && preferences.Values["upscaler"] != "fsr") continue;
                if (key == "hdr_paper_white" && preferences.Values["hdr"] == "0") continue;
                switch (key)
                {
                    case "rate": key = "frame_rate"; break;
                    case "upscaler_mode": key = "upscaler_scale"; break;
                    case "first_person_view": key = "first_person"; break;
                    case "mouse": key = "mnk"; value = value == "on" ? "1" : "0"; break;
                }
                env["LARP_" + key.ToUpperInvariant()] = value;
            }
            return info;
        }
    }
}
