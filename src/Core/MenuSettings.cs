using System;
using System.Collections.Generic;
using System.Linq;

namespace SixLauncher
{
    internal sealed class Setting
    {
        public Setting(string key, string label, string help, params string[] pairs)
        {
            Key = key;
            Label = label;
            Help = help;
            Choices = Enumerable.Range(0, pairs.Length / 2)
                .Select(i => new KeyValuePair<string, string>(pairs[2 * i], pairs[2 * i + 1])).ToArray();
        }

        public readonly string Key;
        public readonly string Label;
        public readonly string Help;
        public readonly KeyValuePair<string, string>[] Choices;
        public bool Toggle { get { return Key == "mouse" || Key == "bindings_only" || Key == "first_person" || Key == "gpu_debug"; } }

        public string LabelFor(string value)
        {
            var choice = Choices.FirstOrDefault(item => String.Equals(item.Key, value, StringComparison.OrdinalIgnoreCase));
            if (choice.Value != null) return choice.Value;
            return Key == "resolution" ? value.Replace("x", " × ") : value;
        }

        public string Step(string value, int direction, GraphicsCard card)
        {
            var choices = Choices.Where(item => card.Offers(Key, item.Key)).ToArray();
            int index = Array.FindIndex(choices, choice => String.Equals(choice.Key, value, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return choices[direction < 0 ? choices.Length - 1 : 0].Key;
            return choices[(index + direction + choices.Length) % choices.Length].Key;
        }
    }

    internal static class MenuSettings
    {
        public static readonly Setting[] Start =
        {
            new Setting("profile", "Profil console", "Series S économise la mémoire vidéo. Series X privilégie les détails graphiques.",
                "s", "Series S", "x", "Series X"),
            new Setting("language", "Langue du jeu", "Langue des menus et des sous-titres.",
                "default", "Anglais", "de", "Allemand", "fr", "Français", "pl", "Polonais", "tr", "Turc",
                "zh-CN", "Chinois simplifié", "zh-TW", "Chinois traditionnel")
        };

        public static readonly Setting[] Display =
        {
            new Setting("resolution", "Résolution", "Taille de l’image affichée. Pour occuper toute la largeur d’un écran ultralarge, choisis Series X et le plein écran sans bordure.",
                "default", "Par défaut", "1280x720", "1280 × 720", "1664x936", "1664 × 936", "1920x1080", "1920 × 1080",
                "2560x1440", "2560 × 1440", "3840x2160", "3840 × 2160", "2560x1080", "2560 × 1080",
                "3440x1440", "3440 × 1440", "3840x1600", "3840 × 1600", "5120x1440", "5120 × 1440"),
            new Setting("borderless", "Mode d’affichage", "Le plein écran sans bordure couvre l’écran. Alt + Tab permet de revenir au bureau.",
                "off", "Fenêtre", "on", "Plein écran sans bordure"),
            new Setting("rate", "Cadence maximale", "Limite la cadence des images rendues par le jeu. La génération d’images peut augmenter la cadence affichée.",
                "30", "30 i/s", "40", "40 i/s", "60", "60 i/s")
        };

        public static readonly Setting[] Image =
        {
            new Setting("upscaler", "Mise à l’échelle", "FSR et DLSS reconstruisent l’image à la taille choisie à partir d’un rendu plus petit.",
                "auto", "Par défaut", "fsr", "AMD FSR", "dlss", "NVIDIA DLSS", "off", "Mise à l’échelle du jeu"),
            new Setting("upscaler_mode", "Qualité de l’image", "Qualité produit une image plus nette, Performance privilégie la fluidité et Natif garde la résolution entière.",
                "native", "Natif", "ultra quality", "Ultra qualité", "quality", "Qualité", "balanced", "Équilibré", "performance", "Performance", "ultra performance", "Ultra performance"),
            new Setting("upscaler_sharpening", "Netteté", "Accentue les détails après mise à l’échelle. Une valeur de 0,2 à 0,4 suffit généralement.",
                "off", "Désactivée", "0.2", "0,2", "0.4", "0,4", "0.6", "0,6", "0.8", "0,8", "1", "1,0"),
            new Setting("fg", "Génération d’images", "Ajoute des images calculées entre celles du jeu. XeSS peut télécharger les fichiers Intel au premier lancement. FSR 3× ou 4× revient à 2× si nécessaire.",
                "off", "Désactivée", "xess2", "XeSS 2×", "xess3", "XeSS 3×", "xess4", "XeSS 4×",
                "fsr2", "FSR 2×", "fsr3", "FSR 3×", "fsr4", "FSR 4×", "dlss2", "DLSS 2×", "dlss3", "DLSS 3×", "dlss4", "DLSS 4×"),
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
                "default", "Auto", "32", "32", "64", "64")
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
                return "Génération d’images désactivée pour ce mode de mise à l’échelle.";
            }
            string effective = up == "auto" ? card.Upscaler : up;
            if (effective != "off" && (needed == null || effective == needed)) return "";
            values["upscaler"] = needed ?? card.Upscaler;
            return "Mise à l’échelle ajustée pour la génération d’images.";
        }
    }
}
