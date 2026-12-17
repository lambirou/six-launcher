using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SixLauncher
{
    internal sealed class Setting
    {
        public Setting(string key, string label, string help, params string[] pairs)
        {
            Key = key;
            fallbackLabel = label;
            fallbackHelp = help;
            Choices = Enumerable.Range(0, pairs.Length / 2)
                .Select(i => new KeyValuePair<string, string>(pairs[2 * i], pairs[2 * i + 1])).ToArray();
        }

        private Setting(string key, string label, string help, string explicitDefault, string nativeFile,
            string nativeSection, string nativeKey, bool freeText, bool allowCustom, bool restart, bool untested,
            KeyValuePair<string, string>[] choices)
        {
            Key = key;
            fallbackLabel = label;
            fallbackHelp = help;
            this.explicitDefault = explicitDefault;
            NativeFile = nativeFile;
            NativeSection = nativeSection;
            NativeKey = nativeKey;
            FreeText = freeText;
            AllowCustom = allowCustom;
            Restart = restart;
            Untested = untested;
            Choices = choices ?? new KeyValuePair<string, string>[0];
        }

        private readonly string fallbackLabel, fallbackHelp;
        private readonly string explicitDefault;
        public readonly string Key;
        public readonly string NativeFile, NativeSection, NativeKey;
        public readonly bool FreeText, AllowCustom, Restart, Untested;
        public string Label { get { return Localization.T("setting." + Key + ".label", fallbackLabel); } }
        public string Help { get { return Localization.T("setting." + Key + ".help", fallbackHelp); } }
        public bool HasKnownDefault { get { return NativeFile == null || explicitDefault != null; } }
        public string DefaultValue
        {
            get
            {
                if (explicitDefault != null) return explicitDefault;
                if (Key == "rate") return "60";
                if (Key == "profile") return "x";
                return Choices.Length == 0 ? "" : Choices[0].Key;
            }
        }
        public readonly KeyValuePair<string, string>[] Choices;
        public bool Toggle { get { return Key == "mouse" || Key == "bindings_only" || Key == "first_person" || Key == "gpu_debug"; } }

        public string LabelFor(string value)
        {
            if (FreeText) return value ?? "";
            var choice = Choices.FirstOrDefault(item => String.Equals(item.Key, value, StringComparison.OrdinalIgnoreCase));
            string label = choice.Value;
            if (label == null) label = Key == "resolution" ? value.Replace("x", " × ") : value;
            if (Key == "rate") return Localization.Format("unit.fps", value);
            if (Key == "stream_budget" && !String.Equals(value, "default", StringComparison.OrdinalIgnoreCase))
                return Localization.Format("unit.memoryMb", value);
            if (Key == "upscaler_sharpening" && !String.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
            {
                double number;
                if (Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                    label = Localization.FormatNumber(number, "0.##");
            }
            return Localization.Choice(Key, value, label);
        }

        public string Step(string value, int direction, GraphicsCard card)
        {
            var choices = Choices.Where(item => card.Offers(Key, item.Key)).ToArray();
            if (choices.Length == 0) return value;
            int index = Array.FindIndex(choices, choice => String.Equals(choice.Key, value, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return choices[direction < 0 ? choices.Length - 1 : 0].Key;
            return choices[(index + direction + choices.Length) % choices.Length].Key;
        }

        public Setting WithCatalog(IEnumerable<KeyValuePair<string, string>> choices, string defaultValue,
            bool allowCustom, string nativeFile, string nativeSection, string nativeKey, bool restart, bool untested)
        {
            return new Setting(Key, fallbackLabel, fallbackHelp,
                defaultValue ?? explicitDefault, nativeFile ?? NativeFile, nativeSection ?? NativeSection,
                nativeKey ?? NativeKey, FreeText, allowCustom || AllowCustom, restart || Restart, untested || Untested,
                choices == null ? Choices : choices.ToArray());
        }

        public static Setting Native(string key, string label, string help, IEnumerable<KeyValuePair<string, string>> choices,
            string defaultValue, bool freeText, bool allowCustom, string nativeFile, string nativeSection,
            string nativeKey, bool restart, bool untested)
        {
            return new Setting(key, label, help, defaultValue, nativeFile, nativeSection, nativeKey ?? key,
                freeText, allowCustom, restart, untested,
                choices == null ? new KeyValuePair<string, string>[0] : choices.ToArray());
        }
    }

    internal static class MenuSettings
    {
        public static readonly Setting[] Start =
        {
            new Setting("profile", "Profil console", "Series S économise la mémoire vidéo. Series X privilégie les détails graphiques.",
                "s", "Series S", "x", "Series X"),
            new Setting("language", "Langue du jeu", "Langue des menus et des sous-titres.",
                "default", "Anglais", "en", "English", "de", "Allemand", "fr", "Français", "es", "Espagnol",
                "pt-BR", "Portugais (Brésil)", "it", "Italien", "pl", "Polonais", "ru", "Russe", "tr", "Turc",
                "zh-CN", "Chinois simplifié", "zh-TW", "Chinois traditionnel")
        };

        public static readonly Setting[] Display =
        {
            new Setting("resolution", "Résolution", "Taille de l’image affichée. Pour occuper toute la largeur d’un écran ultralarge, choisis Series X et le plein écran sans bordure.",
                "default", "Par défaut", "1280x720", "1280 × 720", "1664x936", "1664 × 936", "1920x1080", "1920 × 1080",
                "2560x1440", "2560 × 1440", "3840x2160", "3840 × 2160", "2560x1080", "2560 × 1080",
                "3440x1440", "3440 × 1440", "3840x1600", "3840 × 1600", "5120x1440", "5120 × 1440",
                "3840x2400", "3840 × 2400", "1680x1050", "1680 × 1050", "1280x800", "1280 × 800"),
            new Setting("borderless", "Mode d’affichage", "Le plein écran sans bordure couvre l’écran. Alt + Tab permet de revenir au bureau.",
                "off", "Fenêtre", "on", "Plein écran sans bordure"),
            new Setting("rate", "Cadence maximale", "Limite la cadence des images rendues par le jeu. La génération d’images peut augmenter la cadence affichée.",
                "30", "30 i/s", "40", "40 i/s", "60", "60 i/s"),
            new Setting("stream_budget", "Budget de streaming", "Mémoire en Mo réservée aux textures et à la géométrie streamées. Une valeur trop basse fait osciller le niveau de détail.",
                "default", "Par défaut", "6000", "6000 Mo", "5500", "5500 Mo", "5000", "5000 Mo", "4500", "4500 Mo",
                "4000", "4000 Mo", "3500", "3500 Mo", "3000", "3000 Mo", "2500", "2500 Mo", "2000", "2000 Mo",
                "1500", "1500 Mo", "1000", "1000 Mo"),
            new Setting("hdr", "Sortie HDR10", "Active HDR10 sur un écran compatible configuré en HDR dans Windows.",
                "off", "Désactivée", "on", "Activée"),
            new Setting("hdr_paper_white", "Luminosité HDR de l’interface", "Luminosité des menus et éléments clairs en nits.",
                "default", "Par défaut", "80", "80", "100", "100", "120", "120", "150", "150", "180", "180",
                "203", "203", "250", "250", "300", "300", "400", "400", "500", "500")
        };

        public static readonly Setting[] Image =
        {
            new Setting("upscaler", "Mise à l’échelle", "FSR et DLSS reconstruisent l’image à la taille choisie à partir d’un rendu plus petit.",
                "auto", "Par défaut", "fsr", "AMD FSR", "dlss", "NVIDIA DLSS", "dittosr", "DittoSR", "off", "Mise à l’échelle du jeu"),
            new Setting("upscaler_mode", "Qualité de l’image", "Qualité produit une image plus nette, Performance privilégie la fluidité et Natif garde la résolution entière.",
                "default", "Automatique", "native", "Natif", "ultra quality", "Ultra qualité", "quality", "Qualité", "balanced", "Équilibré", "performance", "Performance", "ultra performance", "Ultra performance"),
            new Setting("upscaler_sharpening", "Netteté", "Accentue les détails après mise à l’échelle. Une valeur de 0,2 à 0,4 suffit généralement.",
                "default", "Par défaut", "off", "Désactivée", "0.1", "0,1", "0.2", "0,2", "0.3", "0,3", "0.4", "0,4",
                "0.5", "0,5", "0.6", "0,6", "0.7", "0,7", "0.8", "0,8", "0.9", "0,9", "1", "1,0"),
            new Setting("fg", "Génération d’images", "Ajoute des images calculées entre celles du jeu. XeSS peut télécharger les fichiers Intel au premier lancement. FSR 3× ou 4× revient à 2× si nécessaire.",
                "off", "Désactivée", "xess2", "XeSS 2×", "xess3", "XeSS 3×", "xess4", "XeSS 4×",
                "fsr2", "FSR 2×", "fsr3", "FSR 3×", "fsr4", "FSR 4×", "fsr5", "FSR 5×", "fsr6", "FSR 6×",
                "dlss2", "DLSS 2×", "dlss3", "DLSS 3×", "dlss4", "DLSS 4×", "dlss5", "DLSS 5×", "dlss6", "DLSS 6×",
                "mvfg2", "MVFG 2×", "mvfg3", "MVFG 3×", "mvfg4", "MVFG 4×", "mvfg5", "MVFG 5×", "mvfg6", "MVFG 6×",
                "ditto2", "DittoSR 2×", "ditto3", "DittoSR 3×", "ditto4", "DittoSR 4×", "ditto5", "DittoSR 5×", "ditto6", "DittoSR 6×"),
            new Setting("latency", "Réduction de latence", "Réduit le délai entre les commandes et l’image. Choisis Anti-Lag 2 sur AMD ou Reflex sur NVIDIA.",
                "auto", "Par défaut", "antilag2", "AMD Anti-Lag 2", "reflex", "NVIDIA Reflex", "boost", "Reflex + Boost", "off", "Désactivée")
        };

        public static readonly Setting[] Detail =
        {
            new Setting("texture_detail", "Détail des textures", "Réduis le détail pour libérer de la mémoire vidéo.",
                "full", "Complet", "1 level down", "Réduit d’un niveau", "2 levels down", "Réduit de deux niveaux"),
            new Setting("motion_blur", "Flou de mouvement", "Applique un flou aux mouvements rapides.",
                "default", "Par défaut", "off", "Désactivé", "on", "Activé")
        };

        public static readonly Setting[] Controls =
        {
            new Setting("mouse", "Clavier et souris", "Active la caméra à la souris et les raccourcis configurés ci-dessous.",
                "off", "Désactivé", "on", "Activé"),
            new Setting("prompts", "Indications de touches", "Choisit les symboles affichés par le jeu dans ses indications de commandes.",
                "auto", "Auto", "keys", "Clavier", "playstation", "PlayStation", "xbox", "Xbox"),
            new Setting("first_person", "Vue à la première personne", "Place la caméra au niveau des yeux du personnage.",
                "off", "Désactivée", "on", "Activée"),
            new Setting("bindings_only", "Désactiver les touches intégrées", "Le jeu utilise uniquement les touches définies dans le fichier bindings.ini.",
                "off", "Désactivé", "on", "Activé")
        };

        public static readonly Setting[] Fixes =
        {
            new Setting("pipeline_wait", "Attente des pipelines", "Une attente courte peut réduire les saccades en déplacement. Un élément peut manquer pendant une image.",
                "full", "Complète", "8", "8 ms", "4", "4 ms"),
            new Setting("pipeline_hold", "Shaders attendus au démarrage", "Attendre seulement les shaders déjà affichés accélère l’accès au menu. Les autres se compilent pendant le jeu.",
                "all", "Tous", "drawn", "Ceux déjà affichés"),
            new Setting("cpu_cores", "Cœurs du processeur", "Windows peut choisir les cœurs si le mode Cœurs rapides provoque des saccades sur un processeur hybride.",
                "fast", "Cœurs rapides", "free", "Choix de Windows"),
            new Setting("fg_proxy", "Cadencement des images FSR", "Teste le cadencement LARP si FSR provoque des saccades, des scintillements ou des images noires.",
                "on", "AMD", "off", "LARP"),
            new Setting("fg_hudless", "HUD et images générées", "Exclure le HUD évite le flou sur l’interface. Si une cinématique plante, essaie de l’inclure.",
                "on", "HUD exclu", "off", "HUD inclus"),
            new Setting("game_taa", "Anticrénelage du jeu", "Garder l’anticrénelage du jeu réduit le scintillement des détails fins.",
                "keep", "Conserver", "auto", "Auto"),
            new Setting("gpu_debug", "Diagnostic GPU", "Enregistre des informations utiles après un arrêt du pilote graphique.",
                "off", "Désactivé", "on", "Activé")
        };

        public static readonly Setting[] Expert =
        {
            new Setting("heap_first_lane", "Correctif de crash AMD", "Auto sélectionne le correctif selon la carte. Une modification reconstruit les shaders.",
                "default", "Auto", "on", "Activé", "off", "Désactivé"),
            new Setting("fsr_fg_version", "Version de la génération FSR", "Utilisé avec FSR et le cadencement AMD.",
                "default", "Auto", "3.1", "3.1", "4.0", "4.0"),
            new Setting("compile_threads", "Threads de compilation", "Réduis le nombre de threads si le compilateur du pilote s’arrête pendant la construction des shaders.",
                "max", "Maximum", "default", "Réduit"),
            new Setting("wave_lanes", "Largeur des vagues de shaders", "Auto utilise la valeur prévue pour la carte. Une modification reconstruit les shaders.",
                "default", "Auto", "32", "32", "64", "64"),
            new Setting("perf_overlay", "Panneau de performances", "Panneau affiché au lancement. La touche F9 le parcourt aussi en jeu.",
                "off", "Désactivé", "on", "Activé", "small", "Petit", "large", "Grand"),
            new Setting("defer_lists", "Traduction parallèle des listes", "Traduit les listes de dessin sur plusieurs threads. Désactive-le si l’image manque de régularité avec FSR.",
                "on", "Activé", "off", "Désactivé"),
            new Setting("list_priority", "Priorité des threads de traduction", "Priorité relative des threads qui traduisent les listes de dessin.",
                "above", "Au-dessus de la normale", "highest", "Haute", "normal", "Normale"),
            new Setting("unpack_threads", "Threads de décompression", "Nombre de threads qui décompressent les fichiers du jeu.",
                "default", "Par défaut", "4", "4", "6", "6", "8", "8", "12", "12")
        };

        public static readonly string[] BindingKeys = ("MoveUp MoveDown MoveLeft MoveRight RT LT A B X Y LB RB LS RS Menu View " +
            "DpadUp DpadDown DpadLeft DpadRight LookUp LookDown LookLeft LookRight").Split(' ');
        public static readonly string[] BindingLabels = {
            "Avancer", "Reculer", "Aller à gauche", "Aller à droite", "Gâchette droite (RT)", "Gâchette gauche (LT)",
            "Bouton A", "Bouton B", "Bouton X", "Bouton Y", "Bouton LB", "Bouton RB", "Clic stick gauche", "Clic stick droit",
            "Menu", "Carte (View)", "Croix haut", "Croix bas", "Croix gauche", "Croix droite",
            "Regarder en haut", "Regarder en bas", "Regarder à gauche", "Regarder à droite"
        };

        public static void ResetFixes(IDictionary<string,string> values, bool legacy, bool newDefaults)
        {
            var defaults = new Dictionary<string,string> {
                {"pipeline_wait","full"},{"pipeline_hold","all"},{"cpu_cores","fast"},{"fg_proxy",legacy || newDefaults ? "off" : "on"},
                {"fg_hudless",legacy ? "off" : "on"},{"game_taa",legacy || newDefaults ? "auto" : "keep"},{"gpu_debug","on"},
                {"heap_first_lane","default"},{"fsr_fg_version","default"},{"compile_threads",legacy ? "default" : "max"},{"wave_lanes","default"}
            };
            foreach (var entry in defaults) if (values.ContainsKey(entry.Key)) values[entry.Key] = entry.Value;
        }

        public static string ResolveGraphics(IDictionary<string, string> values, string changed, GraphicsCard card)
        {
            var generation = values["fg"];
            if (generation == "off" || (changed != "fg" && changed != "upscaler")) return "";
            var up = values["upscaler"];
            var needed = generation.StartsWith("fsr") ? "fsr" : generation.StartsWith("dlss") ? "dlss" : null;
            if (changed == "upscaler" && (up == "off" || (needed != null && up != needed && up != "auto")))
            {
                values["fg"] = "off";
                return Localization.T("graphics.resolve.fgDisabled");
            }
            string effective = up == "auto" ? card.Upscaler : up;
            if (effective != "off" && (needed == null || effective == needed)) return "";
            values["upscaler"] = needed ?? card.Upscaler;
            return Localization.T("graphics.resolve.upscalerAdjusted");
        }
    }
}
