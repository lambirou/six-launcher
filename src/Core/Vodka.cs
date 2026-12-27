using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SixLauncher
{
    internal sealed partial class LarpPackage
    {
        private const string VodkaOptions = "six-launcher.ini";
        private const string VodkaSettingsFile = @"data\7952987A\settings.ini";
        private const string VodkaUltrawideFile = @"ultrawide\uw-options.ini";
        private const string VodkaBindingsFile = "bindings.ini";
        public bool IsVodka { get; private set; }
        public bool IsVodkaContinued => IsVodka && String.Equals(new DirectoryInfo(Root).Name, "vodka-continued", StringComparison.OrdinalIgnoreCase);
        public string VodkaExecutable => IsVodkaContinued ? "vodka-continued.exe" : "vodka.exe";

        private bool IsRdna
        {
            get { return IsVodka && String.Equals(new DirectoryInfo(Root).Name, "vodka-rdna", StringComparison.OrdinalIgnoreCase); }
        }
        public bool IsRdnaVariant { get { return IsRdna; } }

        private static Setting Switch(string key, string title, string help)
        {
            return new Setting(key, title, help, "default", "Automatique", "1", "Activé", "0", "Désactivé");
        }

        private static Setting NativeChoice(string key, string label, string help, string file, string defaultValue,
            bool untested, params string[] choices)
        {
            var pairs = new KeyValuePair<string, string>[choices.Length];
            for (int i = 0; i < choices.Length; i++) pairs[i] = new KeyValuePair<string, string>(choices[i], choices[i]);
            return Setting.Native(key, label, help, pairs, defaultValue, false, false, file, null, null, false, untested);
        }

        private static Setting NativeText(string key, string label, string help, string file, string defaultValue,
            string nativeKey, bool restart)
        {
            return Setting.Native(key, label, help, null, defaultValue, true, true, file, null, nativeKey, restart, false);
        }

        private static Setting NativeBindingChoice(string key, string label, string help, string nativeKey,
            string defaultValue, params string[] choices)
        {
            var pairs = new KeyValuePair<string, string>[choices.Length];
            for (int i = 0; i < choices.Length; i++) pairs[i] = new KeyValuePair<string, string>(choices[i], choices[i]);
            return Setting.Native("binding_" + key, label, help, pairs, defaultValue, false, false,
                VodkaBindingsFile, null, nativeKey, true, false);
        }

        private static string[] Counts(string prefix, params string[] values)
        {
            return values.Select(value => prefix + value).ToArray();
        }

        public static readonly Setting[] VodkaNativeGraphics = {
            NativeChoice("display_mode", "Mode d’affichage", "Choisit le mode fenêtré ou sans bordure.",
                VodkaSettingsFile, "borderless", false, "borderless", "windowed"),
            NativeChoice("hdr_peak_brightness", "Pic HDR", "Luminosité maximale annoncée au rendu HDR, en nits.",
                VodkaSettingsFile, "default", false, "default", "400", "500", "600", "700", "800", "900", "1000", "1100", "1200", "1300", "1400", "1500", "1600", "1700", "1800", "1900", "2000", "2500", "3000", "4000"),
            NativeChoice("hdr_black_level", "Noir HDR", "Niveau de noir du rendu HDR, de 0 à 100 par pas de 5.",
                VodkaSettingsFile, "default", false, "default", "0", "5", "10", "15", "20", "25", "30", "35", "40", "45", "50", "55", "60", "65", "70", "75", "80", "85", "90", "95", "100"),
            NativeChoice("hdr_brightness", "Luminosité HDR", "Luminosité générale du rendu HDR, de 0 à 100 par pas de 5.",
                VodkaSettingsFile, "default", false, "default", "0", "5", "10", "15", "20", "25", "30", "35", "40", "45", "50", "55", "60", "65", "70", "75", "80", "85", "90", "95", "100"),
            NativeChoice("upscaler_sharpener", "Filtre de netteté", "Choisit RCAS ou CAS pour la netteté d’upscaling.",
                VodkaSettingsFile, "default", false, "default", "rcas", "cas"),
            NativeChoice("ray_reconstruction", "Ray reconstruction", "Reconstruction des rayons par DLSS sur cartes NVIDIA compatibles.",
                VodkaSettingsFile, "default", false, "default", "off", "on"),
            NativeChoice("neural_rendering", "Rendu neuronal", "Rendu DLSS 5 expérimental sur cartes et pilotes compatibles.",
                VodkaSettingsFile, "default", true, "default", "off", "on"),
            NativeChoice("neural_rendering_scale", "Échelle du rendu neuronal", "Résolution interne du rendu neuronal expérimental.",
                VodkaSettingsFile, "default", true, "default", "100%", "75%", "50%", "25%"),
            NativeChoice("anti_lag", "AMD Anti-Lag 2", "Réduit la latence sur les cartes Radeon prises en charge.",
                VodkaSettingsFile, "default", false, "default", "off", "on"),
            NativeChoice("frame_warp", "Reflex Frame Warp", "Déforme la trame avant affichage pour réduire la latence perçue.",
                VodkaSettingsFile, "default", true, "default", "off", "on"),
            NativeChoice("frame_warp_reach", "Portée de Frame Warp", "Angle maximal utilisé par Frame Warp expérimental.",
                VodkaSettingsFile, "default", true, "default", "1.5", "2.5", "3.0"),
            NativeChoice("first_person_fov", "Champ de vision à la première personne", "Angle horizontal de base de 70 à 120 degrés.",
                VodkaSettingsFile, "default", false, "default", "70", "75", "80", "85", "90", "95", "100", "105", "110", "115", "120"),
            NativeChoice("draw_scale", "Échelle de dessin", "Pourcentage de résolution de rendu du titre.",
                VodkaSettingsFile, "default", false, "default", "20", "30", "40", "50", "60", "70", "80", "90", "125", "150"),
            NativeChoice("crowd_density", "Densité de la foule", "Pourcentage de piétons affichés.",
                VodkaSettingsFile, "default", false, "default", "0", "10", "25", "65", "75", "85"),
            NativeChoice("traffic_density", "Densité de circulation", "Pourcentage de véhicules affichés.",
                VodkaSettingsFile, "default", false, "default", "0", "10", "25", "65", "75", "85"),
            NativeChoice("scaling_mode", "Échelle de rendu du titre", "Facteur de résolution interne utilisé par le titre.",
                VodkaSettingsFile, "default", false, "default", "1/1", "1/2", "2/3", "3/4", "4/5", "5/6", "7/8", "9/10", "11/12", "14/15", "29/30"),
            NativeChoice("taa", "Anticrénelage temporel", "0 désactive l’anticrénelage du titre, une valeur positive l’active.",
                VodkaSettingsFile, "default", false, "default", "0", "1", "2"),
            NativeChoice("motion_blur", "Flou de mouvement", "Applique un flou aux mouvements rapides.",
                VodkaSettingsFile, "default", false, "default", "off", "on"),
            NativeChoice("motion_blur_limit", "Limite du flou de mouvement", "Longueur du flou de mouvement.",
                VodkaSettingsFile, "default", false, "default", "4", "8", "12", "16", "24"),
            NativeChoice("motion_blur_scale", "Échelle du flou de mouvement", "Facteur appliqué au flou de mouvement.",
                VodkaSettingsFile, "default", false, "default", "0.25", "0.5", "0.75", "1", "1.5"),
            NativeChoice("gamma", "Gamma", "Courbe de luminosité du titre.",
                VodkaSettingsFile, "default", false, new[] { "default" }.Concat(Enumerable.Range(3, 27).Select(value => value.ToString())).ToArray()),
            NativeChoice("sync_interval", "Intervalle de synchronisation", "Intervalle de synchronisation lorsqu’aucun plafond de cadence n’est actif.",
                VodkaSettingsFile, "default", false, "default", "1", "2", "3", "4"),
            NativeChoice("rain_fix", "Correctif de pluie", "Corrige les pluies saisonnières hors mission.",
                VodkaSettingsFile, "default", false, "default", "off", "on"),
            NativeChoice("panel_scale", "Taille du panneau F9", "Échelle du panneau de performances, de 75 à 200 %.",
                VodkaSettingsFile, "default", false, "default", "75", "100", "125", "150", "175", "200"),
            NativeChoice("perf_alerts", "Alertes de performance", "Choisit quand le panneau signale les baisses de performances.",
                VodkaSettingsFile, "default", false, "default", "auto", "always", "off"),
            NativeChoice("left_stick_sensitivity", "Sensibilité du stick gauche", "Sensibilité de la manette, en pourcentage.",
                VodkaSettingsFile, "default", false, "default", "110", "125", "140", "150", "160", "175"),
            NativeChoice("right_stick_sensitivity", "Sensibilité du stick droit", "Sensibilité de la caméra à la manette, en pourcentage.",
                VodkaSettingsFile, "default", false, "default", "110", "125", "140", "150", "160", "175"),
            NativeChoice("left_stick_curve", "Courbe du stick gauche", "Courbe de réponse du stick gauche.",
                VodkaSettingsFile, "default", false, "default", "linear", "quadratic"),
            NativeChoice("right_stick_curve", "Courbe du stick droit", "Courbe de réponse du stick droit.",
                VodkaSettingsFile, "default", false, "default", "linear", "quadratic"),
            NativeChoice("desired_fps", "Cadence souhaitée", "Valeur informative de cadence désirée ; aucun lecteur confirmé.",
                VodkaSettingsFile, "default", true, "default", "30", "40", "60")
        };

        public static readonly Setting[] VodkaUltrawide = {
            NativeChoice("uw_auto_res", "Résolution automatique", "Utilise la résolution du moniteur si les dimensions sont vides.",
                VodkaUltrawideFile, "true", false, "true", "false"),
            NativeText("uw_res_x", "Largeur ultralarge", "Largeur personnalisée de 640 à 7680 pixels, ou vide.", VodkaUltrawideFile, "", "res_x", true),
            NativeText("uw_res_y", "Hauteur ultralarge", "Hauteur personnalisée de 360 à 4320 pixels, ou vide.", VodkaUltrawideFile, "", "res_y", true),
            NativeChoice("uw_borderless_fullscreen", "Plein écran sans bordure", "Mode du correctif ultralarge.",
                VodkaUltrawideFile, "", false, "", "true", "false", "stretch"),
            NativeChoice("uw_scale_to_fit", "Conserver les proportions", "Ajoute des bandes noires pour conserver les proportions.",
                VodkaUltrawideFile, "", false, "", "true", "false"),
            NativeChoice("uw_stretch_to_fit", "Étirer à l’écran", "Étire l’image sur tout l’écran.",
                VodkaUltrawideFile, "", false, "", "true", "false"),
            NativeText("uw_fov_scale", "Échelle du champ de vision", "Multiplicateur de 0,5 à 2.", VodkaUltrawideFile, "", "fov_scale", true),
            NativeText("uw_hud_scale", "Échelle du HUD ultralarge", "Échelle du HUD de 0,8 à 2.", VodkaUltrawideFile, "", "hud_scale", true),
            NativeChoice("uw_loading_art", "Illustration de chargement", "Ajuste ou remplit l’écran avec l’illustration.",
                VodkaUltrawideFile, "fit", false, "fit", "fill"),
            NativeChoice("uw_disable_upscaling", "Désactiver la mise à l’échelle", "Contrôle le correctif de mise à l’échelle du mode ultralarge.",
                VodkaUltrawideFile, "off", false, "off", "full", "game"),
            NativeChoice("uw_ignore_gamever", "Ignorer la version du jeu", "Force le correctif sur une version non validée.",
                VodkaUltrawideFile, "false", false, "false", "true")
        };

        public static readonly Setting[] VodkaBindings = {
            NativeBindingChoice("enabled", "Clavier et souris actifs", "Active ou désactive les entrées clavier et souris.", "Enabled", "1", "0", "1"),
            NativeBindingChoice("native_aim", "Visée native", "Utilise la visée native du jeu.", "NativeAim", "1", "0", "1"),
            NativeBindingChoice("invert_y", "Inverser Y", "Inverse l’axe vertical de la caméra.", "InvertY", "0", "0", "1"),
            NativeBindingChoice("menu_mouse", "Souris dans les menus", "Active la souris dans les menus du jeu.", "MenuMouse", "1", "0", "1"),
            NativeBindingChoice("auto_pad_layout", "Disposition manette automatique", "Suit la disposition Xbox ou PlayStation de la manette.", "AutoPadLayout", "1", "0", "1"),
            NativeBindingChoice("keyboard_driving", "Conduite au clavier", "Utilise les touches de déplacement pour conduire.", "KeyboardDriving", "1", "0", "1"),
            NativeBindingChoice("vehicle_auto_center", "Recentrage caméra véhicule", "Choisit si la caméra revient automatiquement derrière le véhicule.", "VehicleAutoCenter", "auto", "auto", "off", "on"),
            NativeBindingChoice("native_actions", "Actions natives", "Utilise les actions natives pour certaines commandes.", "NativeActions", "1", "0", "1"),
            NativeBindingChoice("wheel_weapon_switch", "Roue d’armes à la molette", "Utilise la molette de la souris pour changer d’arme.", "WheelWeaponSwitch", "1", "0", "1"),
            NativeBindingChoice("sprint_mode", "Mode de sprint", "Choisit le comportement de la touche de sprint.", "SprintMode", "tap", "tap", "hold", "click", "holda"),
            NativeText("binding_sensitivity", "Sensibilité souris", "Sensibilité de la caméra à la souris.", VodkaBindingsFile, "0.135", "Sensitivity", true),
            NativeText("binding_aim_sensitivity", "Sensibilité en visée", "Sensibilité de la caméra pendant la visée.", VodkaBindingsFile, "0.0015", "AimSensitivity", true),
            NativeText("binding_headlights", "Phares", "Touche des phares en véhicule.", VodkaBindingsFile, "H", "Headlights", false),
            NativeText("binding_quick_throw", "Lancer rapide", "Touche de lancer rapide.", VodkaBindingsFile, "G", "QuickThrow", false),
            NativeText("binding_switch_shoulder", "Changer d’épaule", "Touche de changement d’épaule.", VodkaBindingsFile, "X", "SwitchShoulder", false),
            NativeText("binding_dive", "Plonger", "Touche de plongée.", VodkaBindingsFile, "Ctrl", "Dive", false),
            NativeText("binding_vehicle_aim", "Viser en véhicule", "Touche de visée en véhicule.", VodkaBindingsFile, "Mouse2", "VehicleAim", false),
            NativeText("binding_horn", "Klaxon", "Touche du klaxon.", VodkaBindingsFile, "N", "Horn", false),
            NativeText("binding_handbrake", "Frein à main", "Touche du frein à main.", VodkaBindingsFile, "Space", "Handbrake", false),
            NativeText("binding_aircraft_yaw_left", "Lacet aéronef gauche", "Touche de lacet gauche.", VodkaBindingsFile, "Q", "AircraftYawLeft", false),
            NativeText("binding_aircraft_yaw_right", "Lacet aéronef droit", "Touche de lacet droit.", VodkaBindingsFile, "E", "AircraftYawRight", false),
            NativeText("binding_aircraft_pitch_forward", "Tangage aéronef avant", "Touche de piqué.", VodkaBindingsFile, "Shift", "AircraftPitchForward", false),
            NativeText("binding_aircraft_pitch_back", "Tangage aéronef arrière", "Touche de cabré.", VodkaBindingsFile, "Ctrl", "AircraftPitchBack", false),
            NativeText("binding_aircraft_gear", "Train d’atterrissage", "Touche du train d’atterrissage.", VodkaBindingsFile, "G", "AircraftGear", false),
            NativeText("binding_focus", "Focus", "Touche de focus ou d’action spéciale.", VodkaBindingsFile, "CapsLock, Mouse4", "Focus", false),
            NativeText("binding_right_stick_mouse", "Stick droit à la souris", "Touche activant le stick droit avec la souris.", VodkaBindingsFile, "Alt", "RightStickMouse", false),
            NativeText("binding_sprint", "Sprint", "Touche de sprint.", VodkaBindingsFile, "none", "Sprint", false)
        };

        public static readonly Setting[] VodkaLauncher = {
            NativeChoice("game_language", "Langue du jeu", "Langue transmise au moteur par le lanceur Vodka.", null, "default", false,
                "default", "en", "de", "fr", "es", "it", "pl", "pt-BR", "ru", "tr", "zh-CN", "zh-TW"),
            NativeChoice("stream_budget", "Budget de streaming", "Budget mémoire transmis en argument au moteur.", null, "default", false,
                "default", "1000", "1500", "2000", "2500", "3000", "3500", "4000", "4500", "5000", "5500", "6000"),
            NativeChoice("card_budget", "Budget de la carte", "Budget vidéo transmis en argument au moteur.", null, "default", false,
                "default", "1000", "1500", "2000", "2500", "3000", "3500", "4000", "4500", "5000", "5500", "6000"),
            NativeChoice("skip_intro", "Ignorer l’intro", "Demande au moteur de sauter l’introduction au lancement.", null, "default", false, "default", "0", "1"),
            NativeText("kept_mips_mb", "Mémoire des MIP conservés", "Budget mémoire en Mo laissé pour les niveaux de détail conservés.", null, "", "kept_mips_mb", false),
            NativeText("dlss_preset", "Preset DLSS", "Preset de qualité DLSS transmis au moteur.", null, "", "dlss_preset", false),
            NativeChoice("dlss_int8", "DLSS Int8", "Active les tenseurs Int8 de DLSS lorsque le moteur le permet.", null, "default", false, "default", "0", "1"),
            NativeText("rtmip_bias", "Biais MIP ray tracing", "Biais de sélection des niveaux MIP pour le ray tracing.", null, "", "rtmip_bias", false),
            NativeChoice("subrender_workers", "Threads de sous-rendu", "Nombre de threads de sous-rendu, de 5 à 8.", null, "default", false, "default", "5", "6", "7", "8"),
            NativeChoice("pipeline_workers", "Threads de préparation", "Nombre de threads dédiés à la préparation des pipelines.", null, "default", false, "default", "1", "2", "3", "4", "5", "6", "7", "8"),
            NativeChoice("lazy_pipelines", "Pipelines différés", "Active ou désactive la construction différée des pipelines.", null, "default", false, "default", "0", "1"),
            NativeChoice("perf_overlay", "Panneau de performances", "Affiche le panneau de performances du moteur.", null, "default", false, "default", "0", "1", "small", "large"),
            NativeChoice("hide_pipeline_banner", "Masquer la bannière de pipelines", "Masque la bannière de préparation des pipelines.", null, "default", false, "default", "0", "1"),
            NativeChoice("async_compute", "Calcul asynchrone", "Active le calcul asynchrone des commandes GPU.", null, "default", false, "default", "0", "1"),
            NativeChoice("weather_fix", "Correctif météo", "Active le correctif météo du moteur.", null, "default", false, "default", "0", "1"),
            NativeChoice("gpu_crash_diagnostics", "Diagnostic de crash GPU", "Active DRED et le débogage D3D12 après un incident GPU.", null, "default", false, "default", "0", "1"),
            NativeChoice("ds_triggers", "Gâchettes DualSense", "Active les effets adaptatifs des gâchettes DualSense.", null, "default", false, "default", "0", "1"),
            NativeText("ds_trigger_strength", "Intensité des gâchettes", "Force des effets de gâchettes DualSense.", null, "", "ds_trigger_strength", false),
            NativeChoice("ds_lightbar", "Barre lumineuse DualSense", "Active la barre lumineuse de la manette DualSense.", null, "default", false, "default", "0", "1"),
            NativeChoice("ds_haptics", "Retour haptique DualSense", "Active le retour haptique de la manette DualSense.", null, "default", false, "default", "0", "1"),
            NativeText("dstorage_cache_gb", "Cache DirectStorage", "Taille du cache DirectStorage en Go.", null, "", "dstorage_cache_gb", false),
            NativeChoice("mfg_unlocker", "MFG Unlocker", "Active la génération d’images multi-trame sur les GPU pris en charge.", null, "default", false, "default", "0", "1"),
            NativeChoice("allow_tearing", "Autoriser le tearing", "Autorise l’affichage sans synchronisation lorsque le moteur le permet.", null, "default", false, "default", "0", "1"),
            NativeText("mods_dir", "Dossier des mods", "Chemin du dossier de mods transmis au moteur.", null, "", "mods_dir", false),
            NativeChoice("disable_native_mods", "Désactiver les mods natifs", "Désactive le chargement des mods natifs du jeu.", null, "default", false, "default", "0", "1"),
            NativeChoice("overlay_language", "Langue du panneau", "Langue du panneau de performances et des diagnostics.", null, "default", false, "default", "en", "fr", "es", "de", "pt-BR", "zh-Hans", "ar"),
            NativeChoice("diagnostic_mode", "Mode diagnostic", "Active les journaux et protections de diagnostic RDNA.", null, "default", false, "default", "0", "1"),
            NativeText("script_hooks", "Hooks de scripts", "Chemin ou liste de hooks de scripts transmis au moteur RDNA.", null, "", "script_hooks", false)
        };

        public static readonly Setting[] VodkaAdvanced = BuildVodkaAdvanced();

        private static Setting[] BuildVodkaAdvanced()
        {
            string[] qualityKeys = { "directional_shadow_quality", "global_illumination_quality", "lighting_quality", "local_shadow_quality", "mirror_quality", "particle_quality", "reflection_quality", "subsurface_scatter_quality", "tessellation", "texture_quality", "volumetrics_quality", "water_quality", "bvh_quality", "decal_quality", "fur_display_quality", "hair_simulation_quality", "tree_quality", "imposter_quality", "world_height_shadow_quality", "volumetrics_lighting_quality", "water_lighting_quality", "water_simulation_quality", "water_surface_wave_sim_quality", "water_tessellation_quality", "shadow_alpha_shadow_quality", "pom_quality", "ped_max_texture_quality", "ped_prop_max_texture_quality", "vehicle_max_texture_quality", "weapon_max_texture_quality", "texture_streaming_quality" };
            string[] switchKeys = { "async_compute_enabled", "damage_models_enabled", "transfer_queues_enabled", "tree_tessellation_enabled", "rt_directional_shadows", "rt_local_shadows", "rt_lod_light_shadows", "rt_dynamic_shadows", "shadow_alpha_tinted_shadows", "shadow_grass_shadows", "shadow_long_shadows", "shadow_particle_shadows", "shadow_soft_shadows", "water_reflection_ssr", "vrs_enabled" };
            string[] numericKeys = { "graphics_quality_preset", "alpha_transmission", "grass_lod", "lod_scale", "small_cull_threshold", "vehicle_lod_bias", "hair_gpu_memory_budget", "decoration_resolution_shift", "max_tex_upgrades_per_frame", "manual_mip_bias", "sharpen_intensity", "water_reflection_res_x", "water_reflection_res_y", "ssro_sample_count", "lens_flares_screen_res_div_exponent", "vehicle_hd_count", "map_msaa", "timecycle_quality", "volumetrics_raymarch_resolution_unclamped" };
            string[] texKeys = { "tex_lod_scale_global", "tex_lod_scale_mat_high", "tex_lod_scale_mat_med", "tex_lod_scale_mat_low", "tex_lod_scale_buildings", "tex_lod_scale_objects", "tex_lod_scale_hd", "tex_lod_scale_orphan_hd", "tex_lod_scale_lod", "tex_lod_scale_slod1", "tex_lod_scale_slod2", "tex_lod_scale_slod3", "tex_lod_scale_slod4" };
            var list = new List<Setting>();
            foreach (string key in qualityKeys)
                list.Add(NativeChoice(key, HumanizeSetting(key), "Qualité avancée du titre ; valeur « default » non validée sur cet hôte.", VodkaSettingsFile, "default", true, "default", "low", "medium", "high", "ultra"));
            foreach (string key in switchKeys)
                list.Add(NativeChoice(key, HumanizeSetting(key), "Interrupteur de rendu avancé ; valeur « default » non validée sur cet hôte.", VodkaSettingsFile, "default", true, "default", "off", "on"));
            foreach (string key in numericKeys)
                list.Add(NativeText(key, HumanizeSetting(key), "Valeur numérique ou texte avancée ; laisser « default » en usage normal.", VodkaSettingsFile, "default", key, false));
            foreach (string key in texKeys)
                list.Add(NativeText(key, HumanizeSetting(key), "Échelle de détail des textures ; laisser « default » en usage normal.", VodkaSettingsFile, "default", key, false));
            return list.ToArray();
        }

        private static string HumanizeSetting(string key)
        {
            string value = (key ?? "").Replace('_', ' ');
            return value.Length == 0 ? "" : Char.ToUpperInvariant(value[0]) + value.Substring(1);
        }

        public static readonly Setting[] VodkaGame = {
            MenuSettings.Start.Single(s => s.Key == "profile"),
            new Setting("rate", "Cadence maximale", "Nombre d’images rendues par seconde avant génération.",
                "default", "Automatique", "20", "20 i/s", "30", "30 i/s", "40", "40 i/s", "60", "60 i/s"),
            Switch("first_person_view", "Vue à la première personne", "La touche F7 change de caméra en jeu.")
        };

        internal Setting[] VodkaGameForVersion()
        {
            if (!SupportsVodka08) return VodkaGame;
            return VodkaGame.Select(option => option.Key == "rate"
                ? new Setting("rate", "Cadence maximale", "Nombre d’images rendues par seconde avant génération.",
                    "default", "Automatique", "20", "20 i/s", "30", "30 i/s", "40", "40 i/s", "60", "60 i/s", "120", "120 i/s")
                : option).ToArray();
        }
        public static readonly Setting[] VodkaGraphics = {
            MenuSettings.Display.Single(s => s.Key == "resolution"),
            Switch("vsync", "Synchronisation verticale", "Synchronise les images avec le rafraîchissement de l’écran."),
            Switch("ultrawide", "Écran ultralarge", "Utilise la résolution du moniteur avec VI-Ultrawide."),
            new Setting("upscaler", "Mise à l’échelle", "FidelityFX utilise les bibliothèques du dossier fsr de Vodka.",
                "default", "Automatique", "fsr", "AMD FSR", "dlss", "NVIDIA DLSS", "xess", "Intel XeSS", "off", "Désactivée"),
            new Setting("upscaler_mode", "Qualité FSR", "Réduit la résolution interne pour accélérer le rendu.",
                "default", "Automatique", "native", "Native", "ultra quality", "Ultra qualité", "quality", "Qualité",
                "balanced", "Équilibrée", "performance", "Performance", "ultra performance", "Ultra performance"),
            new Setting("upscaler_sharpening", "Netteté", "Accentue les détails après la mise à l’échelle.",
                "default", "Automatique", "off", "Désactivée", "0.1", "0,1", "0.2", "0,2", "0.3", "0,3",
                "0.4", "0,4", "0.5", "0,5", "0.6", "0,6", "0.7", "0,7", "0.8", "0,8", "0.9", "0,9", "1", "1,0"),
            new Setting("frame_generation", "Génération d’images", "Ajoute des images calculées entre celles du jeu. Nécessite DLSS, FSR ou XeSS.",
                "default", "Automatique", "off", "Désactivée", "2x", "2×", "3x", "3×", "4x", "4×"),
            new Setting("frame_generator", "Générateur d’images", "Choisit le moteur qui calcule les images intermédiaires.",
                "default", "Automatique", "dlss", "NVIDIA DLSS", "fsr", "AMD FSR", "xess", "Intel XeSS"),
            new Setting("reflex", "NVIDIA Reflex", "Réduit le délai entre les commandes et l’image sur les cartes NVIDIA.",
                "default", "Automatique", "off", "Désactivée", "on", "Activée", "boost", "Reflex + Boost"),
            new Setting("texture_detail", "Détail des textures", "Réduit le détail des textures streamées pour économiser la mémoire vidéo.",
                "default", "Automatique", "full", "Complet", "1 level down", "Réduit d’un niveau", "2 levels down", "Réduit de deux niveaux"),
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
            new Setting("prompts", "Type de touches affichées", "Choisit les symboles de manette ou de clavier affichés dans les indications de commandes.",
                "auto", "Auto", "keys", "Clavier", "xbox", "Xbox", "playstation", "PlayStation"),
            Switch("hide_pad_cursor", "Masquer le pointeur", "Masque le pointeur pendant le jeu à la manette.")
        };
        public static readonly Setting[] VodkaTrouble = {
            Switch("hdr_refresh", "Actualisation HDR", "Corrige une image trop sombre après le chargement du monde."),
            new Setting("amd_glass_prepass", "Vitres sur Radeon", "Désactive cette passe si le pilote se bloque pendant la compilation.",
                "default", "Automatique", "0", "Désactivée")
        };
        private static readonly Setting[] RdnaTrouble = {
            Switch("amd_glass_prepass", "Vitres sur Radeon", "Laisse le choix automatique sur RDNA si le pilote se bloque."),
            Switch("bvh_fences", "Synchronisation du ray tracing", "Synchronise la construction des structures de ray tracing. Conserve le mode automatique en usage normal."),
            Switch("tiles_after_copies", "Synchronisation des textures", "Attend la fin des copies avant de modifier les associations de tuiles mémoire.")
        };

        public Setting[] VodkaFixes { get { return IsRdna ? RdnaTrouble : VodkaTrouble; } }
        private IEnumerable<Setting> VodkaSettings
        {
            get
            {
                return VodkaGameForVersion().Concat(VodkaGraphics).Concat(NativeGraphicsForVersion()).Concat(VodkaUltrawide)
                    .Concat(VodkaLauncher).Concat(VodkaControls).Concat(VodkaBindings).Concat(VodkaAdvanced).Concat(VodkaFixes);
            }
        }

        private bool SupportsVodkaVersion(int major, int minor)
        {
            if (!IsVodka || IsRdna) return false;
            Match match = Regex.Match(EngineCatalog.VersionOf(this), @"\A(?<version>\d+\.\d+(?:\.\d+)?)(?:[-+].*)?\z");
            System.Version version;
            return match.Success && System.Version.TryParse(match.Groups["version"].Value, out version) &&
                version >= new System.Version(major, minor);
        }

        internal bool SupportsVodka08 => SupportsVodkaVersion(0, 8);
        internal bool SupportsVodka09 => SupportsVodkaVersion(0, 9);

        internal IEnumerable<Setting> NativeGraphicsForVersion()
        {
            bool modern = SupportsVodka08;
            bool latest = modern && SupportsVodka09;
            var list = new List<Setting>();
            foreach (Setting option in VodkaNativeGraphics)
            {
                if (modern && option.Key == "upscaler_sharpener")
                {
                    list.Add(NativeChoice(option.Key, "Filtre de netteté", "RCAS et NIS fonctionnent avec DLSS ou FSR. CAS nécessite DLSS.",
                        VodkaSettingsFile, "default", false, "default", "rcas", "cas", "nis"));
                }
                else if (modern && option.Key == "frame_warp_reach")
                {
                    list.Add(NativeChoice(option.Key, "Portée de Frame Warp", "Angle maximal utilisé par Frame Warp expérimental.",
                        VodkaSettingsFile, "default", false, "default", "1.0", "1.5", "1.9", "2.5", "3.0", "4.0"));
                }
                else if (modern && option.Key == "first_person_fov")
                {
                    var modernFov = new List<string> { "default" };
                    for (int fov = 70; fov <= 120; fov++) modernFov.Add(fov.ToString(CultureInfo.InvariantCulture));
                    list.Add(NativeChoice(option.Key, "Champ de vision à la première personne", "Angle horizontal de base de 70 à 120 degrés.",
                        VodkaSettingsFile, "default", false, modernFov.ToArray()));
                }
                else if (modern && option.Key == "draw_scale")
                {
                    list.Add(NativeChoice(option.Key, "Échelle de dessin", "Pourcentage de résolution de rendu du titre.",
                        VodkaSettingsFile, "default", false, "default", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%", "125%", "150%"));
                }
                else if (modern && (option.Key == "crowd_density" || option.Key == "traffic_density"))
                {
                    list.Add(NativeChoice(option.Key, option.Key == "crowd_density" ? "Densité de la foule" : "Densité de circulation",
                        "Pourcentage de population affichée.", VodkaSettingsFile, "default", false,
                        "default", "0%", "10%", "25%", "40%", "50%", "65%", "75%", "85%", "100%", "125%", "150%"));
                }
                else if (modern && option.Key == "panel_scale")
                {
                    list.Add(NativeChoice(option.Key, "Taille du panneau de performances", "Échelle du panneau de performances de 75 à 200 %.",
                        VodkaSettingsFile, "default", false, "default", "75%", "100%", "125%", "150%", "200%"));
                }
                else if (modern && (option.Key == "left_stick_sensitivity" || option.Key == "right_stick_sensitivity"))
                {
                    list.Add(NativeChoice(option.Key, option.Key == "left_stick_sensitivity" ? "Sensibilité du stick gauche" : "Sensibilité du stick droit",
                        "Sensibilité de la manette, en pourcentage.", VodkaSettingsFile, "default", false,
                        "default", "25%", "50%", "60%", "70%", "80%", "90%", "100%", "110%", "120%", "130%", "140%", "150%", "175%", "200%"));
                }
                else list.Add(option);
            }
            if (modern)
            {
                list.Add(NativeChoice("panel_position", "Position du panneau de performances", "Choisit le coin de l’écran où s’affiche le panneau de performances.",
                    VodkaSettingsFile, "default", false, "default", "top-left", "top-right", "bottom-left", "bottom-right"));
                list.Add(NativeChoice("menu_scale", "Taille du menu des réglages", "Redimensionne le menu F10 et son texte.",
                    VodkaSettingsFile, "default", false, "default", "75%", "80%", "85%", "90%", "95%", "100%", "105%", "110%", "115%"));
                list.Add(NativeChoice("overlay_opacity", "Opacité des incrustations", "Opacité du panneau de performances, du menu et des notifications.",
                    VodkaSettingsFile, "default", false, "default", "40%", "45%", "50%", "55%", "60%", "65%", "70%", "75%", "80%", "85%", "90%", "95%", "100%"));
            }
            if (latest)
            {
                list.Add(NativeChoice("frame_pacing", "Cadencement fluide des images", "Espace régulièrement les images quand le jeu tourne sous la limite de cadence ; peut ajouter un léger délai.",
                    VodkaSettingsFile, "default", false, "default", "off", "on"));
                list.Add(NativeChoice("color_filter", "Filtre de couleur", "Réduit la dominante jaune de l’image, de 0 % à 100 %.",
                    VodkaSettingsFile, "default", false, "default", "0%", "25%", "50%", "75%", "100%"));
                list.Add(NativeChoice("panel_key", "Touche du panneau de performances", "Touche qui fait défiler le panneau de performances, ou désactivation.",
                    VodkaSettingsFile, "default", false, "default", "f1", "f2", "f3", "f4", "f5", "f6", "f7", "f8", "f9", "f11", "f12",
                    "insert", "home", "end", "pageup", "pagedown", "pause", "scrolllock", "printscreen", "off"));
                list.Add(NativeChoice("neural_rendering_passes", "Passes du rendu neuronal", "Nombre de passes empilées par image du rendu neuronal expérimental.",
                    VodkaSettingsFile, "default", false, "default", "1x", "2x", "3x"));
                list.Add(NativeChoice("neural_rendering_style", "Style du rendu neuronal", "Style de contraste et d’exposition du rendu neuronal expérimental.",
                    VodkaSettingsFile, "default", false, "default", "natural", "standard", "cinematic"));
                list.Add(NativeChoice("neural_rendering_strength", "Force du rendu neuronal", "Mélange le rendu neuronal avec l’image du jeu en lumière linéaire.",
                    VodkaSettingsFile, "default", false, "default", "100%", "80%", "60%", "40%", "20%"));
                list.Add(NativeChoice("neural_rendering_detail", "Détail du rendu neuronal", "Réglage du détail fin et du micro-contraste ajoutés par le rendu neuronal.",
                    VodkaSettingsFile, "default", false, "default", "100%", "75%", "50%", "25%", "0%"));
                list.Add(NativeChoice("neural_rendering_local_tone", "Tonalité locale du rendu neuronal", "Force du mappage local de contraste et de tonalité.",
                    VodkaSettingsFile, "default", false, "default", "0%", "25%", "50%", "75%", "100%"));
                list.Add(NativeChoice("neural_rendering_skin_detail", "Détail de peau du rendu neuronal", "Force du détail sur la peau des personnages.",
                    VodkaSettingsFile, "default", false, "default", "auto", "0%", "25%", "50%", "75%", "100%"));
                list.Add(NativeChoice("neural_rendering_auto_mask", "Masque automatique du rendu neuronal", "Laisse le rendu neuronal masquer automatiquement les personnages et éléments au premier plan.",
                    VodkaSettingsFile, "default", false, "default", "off", "on"));
                list.Add(NativeChoice("neural_rendering_preset", "Préréglage du rendu neuronal", "Variante du modèle : automatique, A ou B.",
                    VodkaSettingsFile, "default", false, "default", "auto", "A", "B"));
            }
            return list;
        }

        public Setting VodkaResolution()
        {
            var values = new List<string> { "default", "1280x720", "1664x936", "1680x1050", "1920x1080", "1920x1200", "2560x1440", "2560x1600", "3440x1440", "3840x2160", "3840x2400" };
            bool modern = SupportsVodka08;
            if (IsRdna || modern) values.AddRange(new[] { "5120x1440", "3840x1600", "2560x1080" });
            if (modern) values.Add("5120x2160");
            if (SupportsVodka09)
                values.AddRange(new[] { "3840x1080", "2880x1920", "2880x1800", "2160x1440", "1600x1200", "1600x900",
                    "1280x800",
                    "1440x1080", "1440x900", "1280x960" });
            var pairs = new string[values.Count * 2];
            for (int i = 0; i < values.Count; i++)
            {
                pairs[i * 2] = values[i];
                pairs[i * 2 + 1] = values[i] == "default" ? "Par défaut" : values[i].Replace("x", " × ");
            }
            Setting baseSetting = MenuSettings.Display.Single(s => s.Key == "resolution");
            return Setting.Native("resolution", "Résolution", baseSetting.Help,
                Enumerable.Range(0, values.Count).Select(i => new KeyValuePair<string, string>(values[i], pairs[i * 2 + 1])),
                "default", false, false, VodkaSettingsFile, null, "resolution", true, false);
        }

        private static readonly Dictionary<string, KeyValuePair<string, string>> VodkaLegacyNative =
            new Dictionary<string, KeyValuePair<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                { "rate", new KeyValuePair<string, string>(VodkaSettingsFile, "frame_rate") },
                { "first_person_view", new KeyValuePair<string, string>(VodkaSettingsFile, "first_person") },
                { "resolution", new KeyValuePair<string, string>(VodkaSettingsFile, "resolution") },
                { "upscaler", new KeyValuePair<string, string>(VodkaSettingsFile, "upscaler") },
                { "upscaler_mode", new KeyValuePair<string, string>(VodkaSettingsFile, "upscaler_mode") },
                { "upscaler_sharpening", new KeyValuePair<string, string>(VodkaSettingsFile, "upscaler_sharpening") },
                { "frame_generation", new KeyValuePair<string, string>(VodkaSettingsFile, "frame_generation") },
                { "frame_generator", new KeyValuePair<string, string>(VodkaSettingsFile, "frame_generator") },
                { "reflex", new KeyValuePair<string, string>(VodkaSettingsFile, "reflex") },
                { "texture_detail", new KeyValuePair<string, string>(VodkaSettingsFile, "texture_detail") },
                { "hdr", new KeyValuePair<string, string>(VodkaSettingsFile, "hdr") },
                { "hdr_paper_white", new KeyValuePair<string, string>(VodkaSettingsFile, "hdr_paper_white") },
                { "depth_of_field", new KeyValuePair<string, string>(VodkaSettingsFile, "depth_of_field") },
                { "vignette", new KeyValuePair<string, string>(VodkaSettingsFile, "vignette") },
                { "aim_vignette", new KeyValuePair<string, string>(VodkaSettingsFile, "aim_vignette") },
                { "dark_edges", new KeyValuePair<string, string>(VodkaSettingsFile, "dark_edges") },
                { "heat_haze", new KeyValuePair<string, string>(VodkaSettingsFile, "heat_haze") },
                { "mouse", new KeyValuePair<string, string>(VodkaBindingsFile, "Enabled") },
                { "prompts", new KeyValuePair<string, string>(VodkaBindingsFile, "Prompts") }
            };

        private static bool VodkaNativeBinding(Setting option, out string file, out string key)
        {
            KeyValuePair<string, string> mapped;
            if (option.NativeFile != null)
            {
                file = option.NativeFile; key = option.NativeKey ?? option.Key; return true;
            }
            if (VodkaLegacyNative.TryGetValue(option.Key, out mapped))
            {
                file = mapped.Key; key = mapped.Value; return true;
            }
            file = null; key = null; return false;
        }

        private static bool VodkaNativeIsToggle(Setting option, string file)
        {
            return String.Equals(file, VodkaSettingsFile, StringComparison.OrdinalIgnoreCase) &&
                option.Choices.Any(item => item.Key == "1") && option.Choices.Any(item => item.Key == "0");
        }

        private static string VodkaValueToNative(Setting option, string file, string value)
        {
            if (String.Equals(file, VodkaBindingsFile, StringComparison.OrdinalIgnoreCase) && option.Key == "mouse")
                return value == "on" ? "1" : "0";
            if (VodkaNativeIsToggle(option, file))
                return value == "1" ? "on" : value == "0" ? "off" : value;
            return value;
        }

        private static string VodkaValueFromNative(Setting option, string file, string value)
        {
            if (String.Equals(file, VodkaBindingsFile, StringComparison.OrdinalIgnoreCase) && option.Key == "mouse")
                return value == "1" ? "on" : "off";
            if (VodkaNativeIsToggle(option, file))
                return value == "on" ? "1" : value == "off" ? "0" : value;
            return value;
        }

        private string VodkaNativePath(string file)
        {
            return At(file.Replace('/', Path.DirectorySeparatorChar));
        }

        private Dictionary<string, string> PrepareVodkaChanges(IDictionary<string, string> changes, IList<FileEdit> files,
            out Dictionary<string, string> nativeBindingChanges)
        {
            var legacy = new Dictionary<string, string>();
            var grouped = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            nativeBindingChanges = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var settings = VodkaSettings.ToLookup(option => option.Key, StringComparer.OrdinalIgnoreCase);
            foreach (var change in changes)
            {
                Setting option = change.Key.Equals("resolution", StringComparison.OrdinalIgnoreCase)
                    ? VodkaResolution() : settings[change.Key].FirstOrDefault();
                string file, nativeKey;
                if (option == null || !VodkaNativeBinding(option, out file, out nativeKey))
                {
                    legacy[change.Key] = change.Value;
                    continue;
                }
                string value = change.Value ?? "";
                if (value.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0 ||
                    (!option.FreeText && !option.AllowCustom && option.Choices.Length > 0 &&
                     !option.Choices.Any(choice => String.Equals(choice.Key, value, StringComparison.OrdinalIgnoreCase))))
                    throw new ArgumentException(Localization.Format("error.invalidValue", option.Label, value));
                value = VodkaValueToNative(option, file, value);
                if (String.Equals(file, VodkaBindingsFile, StringComparison.OrdinalIgnoreCase))
                {
                    nativeBindingChanges[nativeKey] = value;
                    continue;
                }
                Dictionary<string, string> group;
                if (!grouped.TryGetValue(file, out group))
                {
                    group = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    grouped[file] = group;
                }
                group[nativeKey] = value;
            }
            foreach (var group in grouped)
            {
                string section = String.Equals(group.Key, VodkaSettingsFile, StringComparison.OrdinalIgnoreCase) ? "[picture]" : null;
                files.Add(ConfigFile.Read(VodkaNativePath(group.Key)).Patch(group.Value, section));
            }
            return legacy;
        }

        private IList<string> VodkaMissing()
        {
            var missing = new[] { VodkaExecutable, @"D3D12\D3D12Core.dll" }.Where(f => !File.Exists(At(f))).ToList();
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
                string fallback = option.Choices.Length == 0 ? option.DefaultValue : option.Choices[0].Key;
                string value = file.RawValue(option.Key) != null ? file.LiteralValue(option.Key, fallback) : fallback;
                string nativeFile, nativeKey;
                if (VodkaNativeBinding(option, out nativeFile, out nativeKey))
                {
                    string raw = ConfigFile.Read(VodkaNativePath(nativeFile)).RawValue(nativeKey);
                    if (raw != null) value = VodkaValueFromNative(option, nativeFile, raw);
                }
                var choices = option.Key == "resolution" ? VodkaResolution().Choices : option.Choices;
                if (choices.Length > 0 && !choices.Any(c => String.Equals(c.Key, value, StringComparison.OrdinalIgnoreCase)))
                    value = fallback;
                result.Values[option.Key] = value;
            }
            return LocateGame(result);
        }

        internal ProcessStartInfo VodkaStartInfo(LaunchPreferences preferences)
        {
            if (!HasGame(preferences.GameDirectory)) throw new FileNotFoundException(Localization.T("error.gameNotFound"));
            var game = Path.Combine(preferences.GameDirectory, GameExecutable);
            var info = new ProcessStartInfo(At(VodkaExecutable),
                "run \"" + game + "\" --execute --console series-" + preferences.Values["profile"])
                { WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true };
            var env = info.EnvironmentVariables;
            env["LARP_DATA_DIR"] = At("data");
            env["LARP_CACHE_DIR"] = At("cache");
            env["LARP_LOG_FILE"] = PlayLog;
            env["LARP_SHADER_REPLACE"] = At("shader-replace");
            if (Directory.Exists(At("fsr"))) env["LARP_FSR_PATH"] = At("fsr");
            if (File.Exists(At("SDL3.dll"))) env["LARP_SDL_PATH"] = Root;
            if (File.Exists(BindingsFile)) env["LARP_MNK_BINDINGS"] = BindingsFile;
            string extraArguments = "";
            foreach (var option in VodkaSettings)
            {
                string key = option.Key;
                string value = preferences.Values[key];
                if (key == "profile" || value == "default") continue;
                if (key == "mouse" || (IsRdna && key == "hide_pad_cursor")) continue;
                if (option.NativeFile != null) continue;
                if (key == "upscaler_mode" && (preferences.Values["upscaler"] == "off" || preferences.Values["upscaler"] == "default")) continue;
                if (key == "hdr_paper_white" && preferences.Values["hdr"] != "1") continue;
                if (key == "stream_budget" || key == "card_budget")
                {
                    extraArguments += " --" + key.Replace('_', '-') + " " + value;
                    continue;
                }
                if (key == "gpu_crash_diagnostics")
                {
                    env["LARP_D3D12_DRED"] = value; env["LARP_D3D12_DEBUG"] = value; continue;
                }
                if (key == "skip_intro")
                {
                    env["LARP_SKIP_INTRO"] = value; if (IsRdna) env["LARP_SKIP_BINK"] = value; continue;
                }
                switch (key)
                {
                    case "rate": key = "frame_rate"; break;
                    case "upscaler_mode": key = "upscaler_scale"; break;
                    case "upscaler_sharpening": key = "sharpening"; break;
                    case "first_person_view": key = "first_person"; break;
                    case "mouse": key = "mnk"; value = value == "on" ? "1" : "0"; break;
                    case "rtmip_bias": key = "mip_bias"; break;
                    case "allow_tearing": key = "no_tearing"; value = value == "1" ? "0" : "1"; break;
                    case "disable_native_mods": key = "no_mods"; break;
                    case "overlay_language": key = "overlay_lang"; break;
                }
                env["LARP_" + key.ToUpperInvariant()] = value;
            }
            info.Arguments += extraArguments;
            return info;
        }
    }
}
