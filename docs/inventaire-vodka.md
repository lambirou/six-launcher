# Inventaire Sprint 1 — Vodka et Vodka RDNA

Date de l’audit : 2026-12-17  
Périmètre : apps/vodka, apps/vodka-rdna et support SixLauncher (src/Core, src/UI).  
Mode : lecture seule. Aucun moteur n’a été lancé. Le seul fichier créé est ce rapport.

## 1. Méthode, preuves et limites

Les niveaux de preuve utilisés dans ce rapport sont les suivants.

- **Doc** : README.md, README.zh-CN.md, CHANGELOG.md, linux/README.md et commentaires de scripts.
- **Source SixLauncher** : Vodka.cs, LarpPackage.cs, EngineCatalog.cs, MenuSettings.cs, SettingsArchive.cs, LauncherActions.cs, Pages.cs, ConfigFile.
- **Binaire** : chaînes ASCII/UTF-8 et métadonnées PE de vodka.exe et vodka-launcher.exe. Les textes d’aide du menu F10, les gabarits de bindings.ini, uw-options.ini et les champs de configuration du lanceur sont intégrés aux binaires.
- **Observé** : inventaire du système de fichiers, sans exécution des moteurs.
- **Incertain** : comportement déduit d’une chaîne ou d’un script, non validé par une exécution réelle.

Limites explicites : les dossiers Vodka et Vodka RDNA ne contiennent actuellement aucun fichier settings.ini, bindings.ini, launcher-config.json, uw-options.ini ni sauvegarde. Les chemins utilisateur testés sont absents. Il n’a donc pas été possible de comparer des fichiers réels avant/après un changement en jeu. Les défauts non écrits dans la documentation sont signalés comme « défaut non vérifié » lorsqu’ils ne sont pas lisibles de façon fiable.

## 2. Builds, binaires et dépendances

| Paquet | Version lue | Preuves binaires | Particularités |
| --- | --- | --- | --- |
| apps/vodka | 0.7.7 | CHANGELOG.md en tête 0.7.7 ; vodka-launcher.exe FileVersion/ProductVersion 0.7.7 ; vodka.exe contient VODKA-BUILD-ID 6a4f304a73eb-20261217013752 | Lignée VODKA amont, Linux expérimental présent, shader-replace fourni dans le paquet |
| apps/vodka-rdna | 1.4.1 | CHANGELOG.md en tête 1.4.1 ; vodka-launcher.exe 1.4.1 ; vodka.exe contient le build 13754aa54e47-20261216185819 ; README indique base VODKA 0.6.1 | Fork AMD Radeon, play.ps1 et README.zh-CN.md présents, pas de dossier linux, pas de shaders embarqués dans le ZIP de release |

Empreintes SHA-256 relevées pour les fichiers structurants :

- apps/vodka/vodka.exe : 185f9c0a669d08fd0c0a15d0c1cee5bc3661d1eeae5aaadb870fb01c43a14185
- apps/vodka/vodka-launcher.exe : 3de59787b161300828cf308d5ca8d303f17d043e82b8997819be0642c9f873ba
- apps/vodka/CHANGELOG.md : c33d0f1262415f4a06650938855f50731173367c034a76690d9e8d545742baef
- apps/vodka-rdna/vodka.exe : e1d68f76caa5a56af31ea7d83c397016ecc397d05855a3f8009aba0fa95278d5
- apps/vodka-rdna/vodka-launcher.exe : 0edcdd7138e589df5af85f936e3479bd1680f138ac58af14ec02384c6619c82c
- apps/vodka-rdna/CHANGELOG.md : 8aa0fd528bb04e4c326af7c9e807fe667503bbe8c837b5b5edcc04de1979156c8
- SDL3.dll est identique dans les deux dossiers : 66844f10251cc1c10619ed5d8e4e3224f564900ee6d69ba87d63de782addaee40

Les deux paquets fournissent D3D12Core.dll 1.620.2 (Agility SDK 1.620.2), SDL3 3.4.20 et les trois DLL FSR SDK 2.4.0 : loader 2.3.0.4555, upscaler 4.1.2.4555, framegeneration 4.0.2.4555. Les scripts get-runtimes.ps1 épinglent aussi DLSS 310.9.16, Streamline 2.14.16, Universal MFG-Unlocker 1.7.3, XeSS SDK 3.0.2 et SDL3 3.4.20.

Différences de dépendances et d’outillage :

- **Vodka 0.7.7** : GPU NVIDIA RTX ou AMD RX 6000+ avec 8 Go de VRAM minimum, Windows 10/11 x64, CPU x86-64-v3 AVX2, Direct3D 12 avec enhanced barriers, Shader Model 6.6, Resource Binding Tier 3 et DXR. Le support AMD est expérimental. Le paquet Linux contient linux/README.md, common.sh, run.sh et setup.sh. get-runtimes.ps1 accepte D3D12, DLSS, DLSSRR, DLSSLATEWARP (Reflex 2 Frame Warp 310.7), DLSSINT8 (0.4.3-bugfix2), Streamline, MFG, FSR, XeSS et SDL3. Ses composants par défaut sont D3D12, DLSS, Streamline, MFG, FSR, XeSS et SDL3. Il ne possède pas de composant Shaders.
- **Vodka RDNA 1.4.1** : carte AMD Radeon avec D3D12, SM 6.6 et ray tracing matériel. Seule une RX 7900 XTX (RDNA 3) a été testée selon le README. Windows 10/11 x64, x86-64-v3 AVX2. Le paquet ajoute play.ps1 et README.zh-CN.md. get-runtimes.ps1 accepte Shaders, D3D12, DLSS, DLSSRR, DLSSINT8, Streamline, MFG, FSR, XeSS et SDL3, sans DLSSLATEWARP. Les composants par défaut incluent Shaders. Le composant Shaders télécharge le dernier paquet de remplacement de skuza-oss/vodka, vérifie vodka-win64.zip avec SHA256SUMS.txt et écrit shader-pack-manifest.json. scripts/shader-pack.sha256 existe uniquement dans RDNA.

Le lanceur 0.7.7 contient un identifiant Tauri app.skuza.vodka. Le lanceur RDNA contient app.vglalala.vodka-rdna. Les deux lanceurs utilisent WebView2.

## 3. Implantation des fichiers de configuration et des sauvegardes

| Élément | Vodka 0.7.7 | Vodka RDNA 1.4.1 |
| --- | --- | --- |
| Données du moteur | README : %LOCALAPPDATA%\\larp\\data par défaut, sinon un dossier data à côté de vodka.exe (portable), ou LARP_DATA_DIR | README : %APPDATA%\\app.vglalala.vodka-rdna\\data, ou data à côté de l’exe du jeu s’il existe. play.ps1 applique : paths.dataDir du launcher-config, sinon data du dossier du jeu s’il existe, sinon base\\data, puis LARP_DATA_DIR s’il est déjà défini |
| Cache | %LOCALAPPDATA%\\larp\\cache, sinon cache à côté de vodka.exe, ou LARP_CACHE_DIR | %APPDATA%\\app.vglalala.vodka-rdna\\cache ou paths.cacheDir, puis LARP_CACHE_DIR |
| Configuration du lanceur | launcher-config.json. Sous Windows, racine probable %APPDATA%\\app.skuza.vodka (déduite de l’identifiant Tauri). Linux documenté : $XDG_CONFIG_HOME/vodka/launcher-config.json. Vodka-portable.txt à côté du lanceur force le mode portable. Le binaire contient aussi <UserData>/larp-launcher sans documentation utilisateur | launcher-config.json dans %APPDATA%\\app.vglalala.vodka-rdna. play.ps1 cherche aussi <UserData>\\vodka-rdna-launcher lorsque <UserData> existe, puis lit le launcher-config.json placé à côté de vodka.exe ou dans cette base |
| settings.ini du moteur | data\\7952987A\\settings.ini dans la racine de données active | data\\7952987A\\settings.ini dans la racine de données active |
| bindings.ini | bindings.ini à côté de vodka.exe, ou chemin LARP_MNK_BINDINGS. Le lanceur expose un champ bindings. Le binaire évoque LOCALAPPDATA pour un emplacement de repli, sans chemin complet lisible | bindings.ini à côté de vodka.exe, LARP_MNK_BINDINGS, ou repli ajouté en 1.4.1. Le binaire du lanceur expose bindings et LARP_MNK_BINDINGS |
| Ultrawide | ultrawide\\uw-options.ini à côté de vodka.exe, créé au premier démarrage avec Ultrawide actif. Les résolutions 16:10 et ultralarge prédéfinies ignorent uw-options.ini | Même fichier ultrawide\\uw-options.ini d’après README et chaînes du binaire |
| play.ps1 / jeu | Pas de play.ps1 dans le paquet | play.txt à côté de vodka.exe mémorise le chemin du jeu |
| SixLauncher | six-launcher.ini et game-dir.txt à la racine du moteur. Aucun de ces fichiers n’est lu par Vodka.exe | Même chose. Aucun de ces fichiers n’est lu par vodka.exe |
| Journaux et crashes | logs\\play.log via LARP_LOG_FILE fixé par SixLauncher. crashes.log sous data\\7952987A. Les captures Photo Mode vont dans screenshots sous la racine de données | crashes.log sous data\\7952987A. Les logs du lanceur sont dans logs\\ de son dossier de configuration. LARP_LOG_FILE peut être défini |
| Mods | Dossier mods à côté de vodka.exe, LARP_MODS_DIR pour un dossier supplémentaire, LARP_NO_MODS=1 pour désactiver | Même principe avec en plus Script Hooks et LARP_SCRIPT_HOOKS |

**Observation du système de fichiers au moment de l’audit**

- apps/vodka et apps/vodka-rdna ne contiennent aucun dossier data, cache, logs, saves, mods, ultrawide ni fichier six-launcher.ini, settings.ini, bindings.ini, launcher-config.json ou uw-options.ini.
- Aucun dossier n’a été trouvé à %LOCALAPPDATA%\\larp, %APPDATA%\\app.vglalala.vodka-rdna, %LOCALAPPDATA%\\SixLauncher ni <UserData>.
- Le seul six-launcher.ini présent est dist\\six-launcher.ini et contient larp-amd. C’est le sélecteur historique de dossier moteur de SixLauncher, pas une configuration Vodka.
- <dossier-jeu>\\data existe et contient uniquement ttdb (ressources du jeu) au niveau inspecté. Il ne contient pas 7952987A.
- Conséquence importante pour RDNA : play.ps1 détecte <dossier-jeu>\\data et choisit ce dossier comme LARP_DATA_DIR. Les sauvegardes et settings.ini RDNA lancés par play.ps1 seraient donc écrits sous <dossier-jeu>\\data\\7952987A\\, au voisinage des données du jeu. Le lanceur RDNA semble utiliser la même heuristique d’après ses chaînes, mais ce point n’a pas été validé par exécution. SixLauncher force de son côté apps\\vodka-rdna\\data et apps\\vodka-rdna\\cache, ce qui crée une racine distincte de celle du lanceur et de play.ps1.

## 4. Réglages natifs du moteur

### 4.1 settings.ini : format, précédence et écriture

Le gabarit injecté dans vodka.exe indique que settings.ini contient les réglages graphiques du titre et les options de la couche. La valeur default laisse la valeur d’origine du titre ou de la couche. Le menu F10 montre les mêmes options et écrit chaque changement immédiatement en conservant les commentaires. Une variable d’environnement qui règle la même option gagne sur le fichier. Les clés inconnues et les valeurs hors liste sont signalées dans le journal et ignorées.

Les chaînes de vodka.exe montrent aussi les garde-fous suivants : refus des octets NUL dans settings.ini, sauvegarde atomique .new et message settings.ini changed while saving, relecture après échec d’écriture. En RDNA 1.4.1, un settings.ini illisible n’est plus écrasé par un simple changement F10 (CHANGELOG 1.0.0). Les deux versions disposent d’une réécriture atomique.

Dans toutes les tables ci-dessous, une valeur default signifie « aucune surcharge ». SixLauncher ne lit ni n’écrit jamais settings.ini pour Vodka : il lit six-launcher.ini et transmet des variables d’environnement au lancement.

### 4.2 Clés principales de settings.ini

| Clé | Variante | Type, choix et défaut | Variable native | Exposé par SixLauncher |
| --- | --- | --- | --- | --- |
| resolution | Deux | Défaut = default. Vodka 0.7.7 propose 1280x720, 1664x936, 1680x1050, 1920x1080, 1920x1200, 2560x1440, 2560x1600, 3440x1440, 3840x2160, 3840x2400. RDNA ajoute 5120x1440, 3840x1600 et 2560x1080 | LARP_RESOLUTION | Oui, liste MenuSettings.Display limitée aux 16:9 et ultralarges historiques |
| display_mode | Deux | Mode de fenêtre : borderless (défaut), windowed. L’aide mentionne aussi un mode Auto | LARP_DISPLAY_MODE | Non. MenuSettings et LarpPackage.Read ont encore borderless, mais VodkaGraphics ne l’expose pas ; il ne faut pas l’ajouter avec LARP_BORDERLESS, absent des binaires |
| hdr | Deux | HDR10 BT.2020 PQ, default/on/off. Dépend du HDR Windows | LARP_HDR | Oui, émet LARP_HDR=1 ou 0 |
| hdr_peak_brightness | Vodka 0.7.7 | Entier/nits. Défaut titre 1000. Choix 400 à 2000 par pas de 100, puis 2500, 3000, 4000. Fourni par README et chaînes | LARP_HDR_MAX_NITS | Non |
| hdr_black_level | Vodka 0.7.7 | Entier 0..100, pas de 5, défaut titre 50 d’après README. L’aide binaire liste aussi une grille de valeurs | Aucune variable dédiée trouvée | Non |
| hdr_brightness | Vodka 0.7.7 | Entier 0..100, pas de 5, défaut titre 50 | Aucune variable dédiée trouvée | Non |
| hdr_paper_white | Deux | Luminosité HUD en nits, default/80/100/120/150/180/203/250/300/400/500. Défaut 150 | LARP_HDR_PAPER_WHITE | Oui, mais valeur envoyée seulement si hdr est actif |
| frame_rate | Deux | Cap de cadence. Défaut du titre 30, play.ps1 60. Documentation et chaînes montrent au moins 20, 30, 40, 60 | LARP_FRAME_RATE | Oui, seulement 30, 40 et 60. Mappé vers LARP_FRAME_RATE |
| upscaler | Deux | default/off/dlss/fsr/xess. En Auto, le moteur choisit selon GPU. Le mode off conserve TAAU/titre | LARP_UPSCALER | Oui, seulement default/fsr/off |
| upscaler_mode | Deux | default/native/ultra quality/quality/balanced/performance/ultra performance. Auto : Quality en Series S, Performance en Series X. RDNA documente les échelles 1.0, 0.77, 0.667, 0.58, 0.5, 0.333. Native DLAA Series S : expérimental dans Vodka 0.7.7, refusé ou ramené à Quality dans RDNA | LARP_UPSCALER_SCALE | Oui, default/native/quality/balanced/performance. Affiché et envoyé seulement si upscaler vaut fsr |
| upscaler_sharpening | Deux | default/off, puis de 0.1 à 1.0. RCAS/CAS selon moteur. RDNA recommande 0.3 | LARP_SHARPENING | Non |
| upscaler_sharpener | Deux | default/rcas/cas. RCAS par défaut avec DLSS | LARP_SHARPENER | Non |
| ray_reconstruction | Deux | default/on/off. Requiert nvngx_dlssd.dll | LARP_RR | Non |
| neural_rendering | Vodka 0.7.7 | default/off/on. DLSS 5 expérimental, désactivé par défaut, natif Windows, upscaler actif, modèle NVIDIA/openNR | Aucune variable directe trouvée | Non |
| neural_rendering_scale | Vodka 0.7.7 | 75 %, 50 %, 25 %, ou défaut 100 % | Aucune variable dédiée trouvée | Non |
| frame_generation | Deux | default/off/2x/3x/4x. FSR 2x, DLSS 2x–4x avec Streamline/MFG, XeSS 2x sur NVIDIA/AMD et 4x sur Arc | LARP_FRAME_GENERATION | Non |
| frame_generator | Deux | default/dlss/fsr/xess | LARP_FRAME_GENERATOR | Non |
| reflex | Deux | default/off/on/boost. GPU NVIDIA | LARP_REFLEX | Non |
| anti_lag | RDNA 1.4.1 | default/off/on. AMD Anti-Lag 2, actif par défaut sur Radeon avec Adrenalin 24+ | LARP_ANTI_LAG | Non |
| frame_warp | Deux | default/off/on. Reflex 2 Frame Warp, expérimental, désactivé par défaut | Variable exacte non établie : présence de LARP_WARP et préfixes FRAME_WARP, sans preuve que LARP_FRAME_WARP nu soit reconnu | Non |
| frame_warp_reach | Vodka 0.7.7 | Degrés, choix visibles 1.5, 2.5, 3.0 | LARP_FRAME_WARP_MAX_DEG | Non |
| texture_detail | Deux | default/full/1 level down/2 levels down. Une baisse peut déclencher une retraduction des shaders | LARP_TEXTURE_DETAIL | Non |
| depth_of_field | Deux | default/on/off, expérimental. Défaut actif selon README Vodka | LARP_DEPTH_OF_FIELD | Oui |
| vignette | Deux | default/on/off, expérimental. Défaut actif | LARP_VIGNETTE | Oui |
| aim_vignette | Deux | default/on/off, build 1.0.2.1. Défaut actif dans Vodka 0.7.7. Dans RDNA 1.4.1, désactivé par défaut via LARP_NO_AIM_VIGNETTE=1, réactivable par aim_vignette=on ou LARP_AIM_VIGNETTE=1 | LARP_AIM_VIGNETTE, LARP_NO_AIM_VIGNETTE en RDNA | Oui, avec le même choix default/1/0 dans les deux variantes. Conséquence : default suit le défaut différent de chaque fork |
| dark_edges | Deux | default/on/off, expérimental partiel | LARP_DARK_EDGES | Oui |
| heat_haze | Deux | default/on/off, expérimental. Désactive la distorsion de chaleur | LARP_HEAT_HAZE | Oui |
| first_person | Deux | default/off/on, F7. Jeu 1.0.2.1 uniquement | LARP_FIRST_PERSON | Oui, via la clé six-launcher first_person_view |
| first_person_fov | Vodka 0.7.7 | default ou angle horizontal de base de 70 à 120 degrés | Aucune variable trouvée | Non |
| draw_scale | Deux | default ou pourcentage. Choix visibles : 20, 30, 40, 60, 70, 80, 90, 125, 150. RDNA ajoute 50 | LARP_DRAW_SCALE | Non |
| crowd_density | Deux | default ou 0..150 %. Choix visibles : 0, 10, 25 (RDNA), 65, 75 (RDNA), 85 | LARP_CROWD_DENSITY | Non |
| traffic_density | Deux | default ou 0..150 %. Même famille de crans | LARP_TRAFFIC_DENSITY | Non |
| scaling_mode | Deux | Échelle de rendu du titre : default, puis 1/1, 1/2, 2/3, 3/4, 4/5, 5/6, 7/8, 9/10, 11/12, 14/15, 29/30 | Aucune variable trouvée | Non |
| taa | Deux | default, 0 désactive, valeur positive active. Le titre utilise 1 par défaut | Aucune variable trouvée | Non |
| motion_blur | Deux | default/off/on. Ce réglage n’a aucune variable LARP_MOTION_BLUR détectée | Aucune | Non exposé dans VodkaGraphics ; LarpPackage.Read lit ce champ commun, mais il ne faut pas l’ajouter avec LARP_MOTION_BLUR, absent des binaires. Le réglage natif settings.ini motion_blur n’est pas écrit |
| motion_blur_limit | Deux | default ou longueur, choix visibles autour de 4, 8, 12, 16, 24. Défaut titre 16 | Aucune | Non |
| motion_blur_scale | Deux | default, facteurs visibles 0.25, 0.5, 0.75, 1, 1.5. Défaut titre 1 | Aucune | Non |
| gamma | Deux | default, valeurs 3..29. Défaut titre 15 pour gamma 2.4 | Aucune | Non |
| sync_interval | Deux | Intervalle de synchronisation, utilisé seulement si frame_rate vaut 0 | Aucune | Non |
| rain_fix | Vodka 0.7.7 | default/off/on. Corrige les pluies saisonnières hors mission. Désactivé par défaut | LARP_RAIN_FIX | Non |
| panel_scale | Vodka 0.7.7 | Taille du panneau F9, 75 à 200 %, défaut 100 % | LARP_PANEL_SCALE | Non |
| perf_alerts | Vodka 0.7.7 | default/auto/always/off. Les alertes automatiques sont le défaut | Aucune variable directe trouvée | Non |
| left_stick_sensitivity, right_stick_sensitivity | Vodka 0.7.7 | Pourcentage, contrôleur uniquement, crans visibles de 110 à 175 % | Aucune | Non |
| left_stick_curve, right_stick_curve | Vodka 0.7.7 | Défaut linéaire, choix quadratique | Aucune | Non |
| desired_fps | Deux | Valeur de cadence désirée. L’aide Vodka précise explicitement « no reader of it was found » | Aucune | Non |

### 4.3 Clés avancées du titre présentes dans settings.ini

Les deux binaires exposent un schéma étendu de réglages du titre dans F10. Toutes ces clés acceptent default pour laisser la valeur du titre. Les niveaux de qualité annoncés par le commentaire du fichier sont low, medium, high, ultra. Certaines aides Vodka indiquent explicitement qu’aucun lecteur n’a été trouvé pour quelques clés, donc leur effet est incertain.

- Présentation et rendu : directional_shadow_quality, global_illumination_quality, graphics_quality_preset, lighting_quality, local_shadow_quality, mirror_quality, particle_quality, reflection_quality, subsurface_scatter_quality, tessellation, texture_quality, volumetrics_quality, water_quality, alpha_transmission, bvh_quality, decal_quality, directional_screen_space_shadow_quality, fur_display_quality, grass_lod, hair_simulation_quality, lod_scale, small_cull_threshold, tree_quality, imposter_quality, vehicle_lod_bias.
- Interrupteurs de rendu : async_compute_enabled, damage_models_enabled, transfer_queues_enabled, tree_tessellation_enabled, rt_directional_shadows, rt_local_shadows, rt_lod_light_shadows, rt_dynamic_shadows, shadow_alpha_shadow_quality, shadow_alpha_tinted_shadows, shadow_grass_shadows, shadow_long_shadows, shadow_particle_shadows, shadow_soft_shadows, water_reflection_ssr, vrs_enabled.
- Distances de détail : tex_lod_scale_global, tex_lod_scale_mat_high, tex_lod_scale_mat_med, tex_lod_scale_mat_low, tex_lod_scale_buildings, tex_lod_scale_objects, tex_lod_scale_hd, tex_lod_scale_orphan_hd, tex_lod_scale_lod, tex_lod_scale_slod1, tex_lod_scale_slod2, tex_lod_scale_slod3, tex_lod_scale_slod4. Exemples de crans visibles : 0.0625, 0.125, 0.1875, 0.375.
- Mémoire et budgets : hair_gpu_memory_budget, decoration_resolution_shift, max_tex_upgrades_per_frame, texture_streaming_quality, small_cull_threshold.
- Ombres et éclairage : shadow_alpha_shadow_quality, shadow_alpha_tinted_shadows, shadow_grass_shadows, shadow_long_shadows, shadow_particle_shadows, shadow_soft_shadows, world_height_shadow_quality, volumetrics_lighting_quality, volumetrics_raymarch_resolution_unclamped, water_lighting_quality.
- Textures et filtrage : ped_max_texture_quality, ped_prop_max_texture_quality, pom_quality, texture_streaming_quality, texture_quality, vehicle_max_texture_quality, weapon_max_texture_quality, manual_mip_bias, sharpen_intensity.
- Réflexions, eau et effets : water_reflection_res_x (256, 512, 1024, 2048), water_reflection_res_y, water_simulation_quality, water_surface_wave_sim_quality, water_tessellation_quality, ssro_sample_count, lens_flares_screen_res_div_exponent.
- Divers : vehicle_hd_count, map_msaa, timecycle_quality, graphics_quality_preset, desired_fps, sharpening strength (sharpen_intensity).

Les clés sans lecteur confirmé selon les chaînes Vodka 0.7.7 incluent desired_fps, graphics_quality_preset, texture_quality et sharpen_intensity. Elles sont listées pour exhaustivité et signalées comme incertaines.

### 4.4 bindings.ini

bindings.ini est distinct de settings.ini. Le moteur le surveille pendant l’exécution et recharge les changements sauvegardés. Le commentaire intégré indique que Enabled, NativeAim, MenuMouse et Prompts nécessitent un redémarrage. Les touches F5 (on-foot), F6 (curseur), F8 (auto-center), [ et ] (sensibilité) sont des raccourcis actifs.

Gabarit par défaut Vodka 0.7.7, lu dans vodka.exe :

    # Save to reload bindings while playing, or use F10 -> Controls.
    # Restart to change Enabled, NativeAim, MenuMouse or prompt icons.
    Sensitivity = 0.135
    NativeAim = 1
    AimSensitivity = 0.0015
    InvertY = 0
    MenuMouse = 1
    Prompts = auto
    AutoPadLayout = 1
    KeyboardDriving = 1
    VehicleAutoCenter = auto
    NativeActions = 1
    WheelWeaponSwitch = 1
    Headlights = H
    QuickThrow = G
    SwitchShoulder = X
    Dive = Ctrl
    VehicleAim = Mouse2
    Horn = N
    Handbrake = Space
    AircraftYawLeft = Q
    AircraftYawRight = E
    AircraftPitchForward = Shift
    AircraftPitchBack = Ctrl
    AircraftGear = G
    Focus = CapsLock, Mouse4
    RightStickMouse = Alt
    MoveUp = W
    MoveDown = S
    MoveLeft = A
    MoveRight = D
    Sprint = none
    SprintMode = tap
    RT = Mouse1
    LT = Mouse2
    A = Shift, Enter
    B = R, Backspace
    X = Space, X
    Y = F
    LB = Tab
    RB = Q, Mouse5
    LS = Ctrl
    RS = C, Mouse3
    Menu = Esc
    View = V
    DpadUp = Up
    DpadDown = Down
    DpadLeft = Left
    DpadRight = E, Right
    LookUp = I
    LookDown = K
    LookLeft = J
    LookRight = L

RDNA 1.4.1 possède le même socle avec ces différences visibles dans son gabarit : pas de AutoPadLayout, pas de Horn, pas de AircraftPitchForward, AircraftPitchBack ni AircraftGear, et View = V, M. Le reste inclut les mêmes contrôles, sensibilités, modes de sprint et touches.

Clés scalaires et options de contrôle : Enabled (0 désactive le clavier/souris), Sensitivity, NativeAim, AimSensitivity, InvertY, MenuMouse, Prompts (auto, keys, xbox, playstation), AutoPadLayout (Vodka), KeyboardDriving, VehicleAutoCenter (auto, off, on), NativeActions, WheelWeaponSwitch, SprintMode (tap, hold, click, holda). Le lanceur valide 1:1 AimSensitivity entre 0.00005 et 0.05 et la sensibilité stick entre 0.005 et 5.0.

SixLauncher ne lit et n’écrit que 24 anciennes clés de touches (MoveUp à LookRight). Il n’expose ni Sensitivity, AimSensitivity, Prompts, KeyboardDriving, VehicleAutoCenter, NativeActions, WheelWeaponSwitch, Sprint, Handbrake, Headlights, QuickThrow, SwitchShoulder, Dive, VehicleAim, RightStickMouse, Focus ni les commandes aéronefs. Sa regex de validation refuse pourtant des touches valides du moteur comme CapsLock. Il peut préserver les lignes inconnues lors d’un patch, mais ne les affiche pas et ne les archive pas de façon fiable.

### 4.5 ultrawide\uw-options.ini

Le gabarit complet est intégré aux deux vodka.exe. Les valeurs laissées vides sont ignorées. Le fichier est créé une fois et les mises à jour ajoutent seulement les options manquantes.

| Clé | Type et domaine | Défaut du gabarit |
| --- | --- | --- |
| auto_res | booléen true/false. Utilise la résolution du moniteur si res_x et res_y sont vides | true |
| res_x, res_y | Entiers pixels, largeur 640..7680, hauteur 360..4320. Définir les deux ou laisser vides | vides |
| borderless_fullscreen | true, false ou stretch | vide |
| scale_to_fit | true/false, conserve les proportions avec bandes noires | vide |
| stretch_to_fit | true/false, étire à l’écran | vide |
| fov_scale | Multiplicateur 0.5..2 | vide |
| hud_scale | Taille HUD 0.8..2, nécessite une résolution | vide, 1 = proportions 4K |
| loading_art | fit ou fill | fit |
| disable_upscaling | full, game ou off | off |
| ignore_gamever | true/false, force le patch sur une version non validée | false |

Ancienne clé disable_fsr migrée automatiquement vers disable_upscaling. Les résolutions 16:10 ou ultralarge prédéfinies dans settings.ini activent les correctifs sans utiliser uw-options.ini. SixLauncher n’expose et ne sauvegarde aucune option uw-options.ini.

## 5. Configuration du lanceur natif

Les champs ci-dessous sont déduits de la sérialisation intégrée aux launcher.exe. Le JSON exact n’a pas pu être comparé à un fichier réel puisque aucun launcher-config.json n’est présent.

### 5.1 Structure générale

Vodka 0.7.7 :

- Chemins : gameDir, larpExe (nom historique conservé pour vodka.exe), dataDir, cacheDir, bindings, shaderReplace, modsDir.
- Réglages de lancement : console, resolution, skipIntro, streamBudget, cardBudget, keptMipsMb, ultimateEdition, viceCityPack, dlssPreset, dlssInt8, rtmipBias, subrenderWorkers, lazyPipelines, prepareMode, perfOverlay, hidePipelineBanner, autoMinimize, gameLanguage, ultrawide, disableNativeMods, allowTearing, vsync, asyncCompute, weatherFix, rainFix, gpuCrashDiagnostics, dsTriggers, dsTriggerStrength, dsLightbar, dsHaptics, dstorageCacheGb, useMfgUnlocker, mfgUnlocker.
- État global : paths, activeProfile, profiles, theme, language, rememberWindowState. Un profil semble contenir un nom et un ensemble de réglages (SettingsProfile à 2 éléments). Les chemins locaux sont conservés séparément des profils, conformément au CHANGELOG 0.7.7 (« preserve local paths and DLC choices across profiles »).
- Mods et option : le champ modsDir est global. Le changement de profil ne doit pas changer les chemins, selon la doc.

Vodka RDNA 1.4.1 ajoute les champs de lancement suivants : pipelineWorkers, overlayLanguage, diagnosticMode, graphicsPreset, graphicsOverride, customEnv. La structure ajoute aussi scriptHooks et des champs de chemins associés. Les réglages de mods/script hooks comprennent des entrées avec nom, chemin, taille, état enabled et métadonnées ViceHook/hostedBy. Le CHANGELOG 1.4.1-pre.2 décrit les presets graphiques Low/Medium/High/Ultra filtrés par VRAM et RAM avec overrides manuels, le Meilleur gestionnaire Mods/Script Hooks et le Mode Diagnostic. 1.4.1-pre.1 ajoute l’interface Custom Environment Variables et des presets de variables de diagnostic.

### 5.2 Correspondance des réglages du lanceur vers le moteur

| Réglage lanceur | Effet / variable ou argument |
| --- | --- |
| console | Argument --console series-x ou series-s |
| resolution, gameLanguage, ultrawide | LARP_RESOLUTION, LARP_GAME_LANGUAGE, LARP_ULTRAWIDE |
| skipIntro | LARP_SKIP_INTRO et LARP_SKIP_BINK (RDNA) |
| streamBudget, cardBudget | Arguments CLI --stream-budget et --card-budget |
| keptMipsMb | LARP_KEPT_MIPS_MB |
| dlssPreset | LARP_DLSS_PRESET |
| dlssInt8 | LARP_DLSS_INT8 et LARP_DLSS_INT8_DIR |
| rtmipBias | LARP_MIP_BIAS |
| subrenderWorkers, pipelineWorkers | LARP_SUBRENDER_WORKERS, LARP_PIPELINE_WORKERS |
| lazyPipelines | LARP_LAZY_PIPELINES |
| prepareMode | Argument de prepare-shaders ou préparation dans le lanceur |
| perfOverlay, hidePipelineBanner | LARP_PERF_OVERLAY, LARP_HIDE_PIPELINE_BANNER |
| allowTearing | LARP_NO_TEARING (le nom du champ est inversé par rapport à la variable) |
| vsync, asyncCompute | LARP_VSYNC, LARP_ASYNC_COMPUTE |
| weatherFix, rainFix | LARP_WEATHER_FIX, LARP_RAIN_FIX |
| gpuCrashDiagnostics | LARP_D3D12_DRED, LARP_D3D12_DEBUG |
| dsTriggers, dsTriggerStrength, dsLightbar, dsHaptics | LARP_DS_TRIGGERS, LARP_DS_TRIGGER_STRENGTH, LARP_DS_LIGHTBAR, LARP_DS_HAPTICS |
| dstorageCacheGb | LARP_DSTORAGE_CACHE_GB |
| useMfgUnlocker, mfgUnlocker | LARP_MFG_UNLOCKER |
| theme / preset / colors | LARP_OVERLAY_THEME |
| overlayLanguage (RDNA) | LARP_OVERLAY_LANG |
| diagnosticMode (RDNA) | LARP_DIAGNOSTIC, LARP_CRASH_LOG, LARP_CRASH_DUMP_DIR, LARP_D3D12_DRED/DEBUG, LARP_STALL_S |
| graphicsPreset, graphicsOverride, customEnv (RDNA) | Presets graphiques et variables d’environnement personnalisées du lanceur |
| scriptHooks (RDNA) | LARP_SCRIPT_HOOKS |
| modsDir, disableNativeMods | LARP_MODS_DIR, LARP_NO_MODS |
| bindings / shaderReplace / dataDir / cacheDir | LARP_MNK_BINDINGS, LARP_SHADER_REPLACE, LARP_DATA_DIR, LARP_CACHE_DIR |

Les valeurs par défaut de plusieurs champs booléens et numériques ne sont pas stockées sous forme lisible dans le binaire et n’ont pas pu être vérifiées sans lancer le lanceur. Les valeurs documentées sont : console series-x par défaut dans play.ps1, Series S ou Series X dans le lanceur ; préparation Full par défaut dans le lanceur Vodka 0.7.7 et Fast en CLI ; Lazy Pipelines désactivé par défaut dans Vodka 0.7.7 et activé par défaut dans RDNA 1.4.1-pre.2 ; subrenderWorkers borné 5..8 avec 8 dans les benchmarks ; preset graphique RDNA auto-détecté par matériel avec override manuel ; CustomEnv et diagnostic RDNA désactivés par défaut sauf activation utilisateur. Les autres défauts sont à confirmer par relevé JSON.

### 5.3 Ligne de commande de vodka.exe

Sous-commandes reconnues dans les binaires : inspect, census, paths, lib-exports, shader-info, validate, translate, prepare-shaders, run, config, nvprofile ou nv-profile, plus des commandes internes de manifeste shader selon la version.

- run <EXE> accepte --unimplemented, --execute, --console <series-x|series-s>, --stream-budget <MB>, --card-budget <MB>, puis -- suivi des arguments du titre.
- prepare-shaders accepte --prepare-mode full|balanced|fast, --pipelines et --jobs. Sans --pipelines ni --prepare-mode, seule la traduction est effectuée. Vodka 0.7.7 documente Full comme défaut du lanceur, Fast comme défaut CLI ; --pipelines est un alias de Full et ne se combine pas avec --prepare-mode.
- config affiche game_dir, cache_dir et data_dir.
- nvprofile écrit le profil NVIDIA shader heap pour vodka.exe.
- RDNA ajoute/ documente les options diagnostiques d’environnement plutôt que des sous-commandes supplémentaires (LARP_FRAMETIMES, LARP_PIPELINE_TRACE, LARP_PREPARE_ONLY, LARP_PREPARE_SAVE).

### 5.4 Scripts fournis

play.ps1 (RDNA uniquement) :

- Paramètres : -Game <dossier ou exe>, -Console series-x|series-s (défaut series-x), -Resolution <largeurxhauteur> (optionnel, défaut résolution du jeu), -FrameRate 20..240 (défaut 60).
- Mémorise le chemin du jeu dans play.txt à côté de vodka.exe.
- Tente de synchroniser les shaders via get-runtimes.ps1 -Destination <dossier> -Components Shaders, puis continue hors ligne si shader-replace contient déjà un .dxil.
- Télécharge D3D12 et FSR au premier lancement s’ils manquent.
- Calcule dataDir et cacheDir selon la précédence décrite en section 3, définit LARP_FSR_PATH si absent, LARP_RESOLUTION si fourni, LARP_FRAME_RATE si fourni ou absent, LARP_DATA_DIR et LARP_CACHE_DIR si absents, puis lance vodka.exe run <jeu> --execute --console <console>. Il restaure les cinq variables à la fin.

get-runtimes.ps1 :

- Paramètres : -Destination, -Components liste, -Help, et -WhatIf via SupportsShouldProcess. Vérifie SHA-256 et signature Authenticode des DLL des éditeurs. Sauvegarde les licences à côté des composants.
- Vodka 0.7.7 : composants D3D12, DLSS, DLSSRR, DLSSLATEWARP, DLSSINT8, Streamline, MFG, FSR, XeSS, SDL3. Télécharge DLSS/Streamline/XeSS/D3D12/FSR/MFG depuis les éditeurs ou dépôts épinglés.
- RDNA : composants Shaders, D3D12, DLSS, DLSSRR, DLSSINT8, Streamline, MFG, FSR, XeSS, SDL3. Le composant Shaders interroge la dernière release skuza-oss/vodka et son miroir, vérifie le ZIP contre SHA256SUMS.txt, extrait shader-replace, conserve les manifestes et supprime les anciens fichiers du pack listés dans l’ancien manifeste.

Linux (Vodka uniquement) :

- common.sh définit VODKA_RUNNER=proton|wine (défaut proton), PROTONPATH, WINEPREFIX, WINE, GAMEID, LARP_LINUX_DATA, LARP_LINUX_CACHE, LARP_DATA_DIR, LARP_CACHE_DIR, LARP_LOG_FILE, LARP_SHADER_REPLACE, LARP_GAME_EXE, LARP_FSR_PATH, LARP_DLSS_PATH, LARP_DLSS_INT8_DIR, LARP_STREAMLINE_DIR, LARP_XESS_PATH, LARP_SDL_PATH, LARP_MODS_DIR, LARP_MNK_BINDINGS, LARP_MFG_UNLOCKER. Ces chemins sont convertis en chemins Z:\\ pour Wine. Un fichier marqueur .larp-root interdit d’y placer les données, le cache ou le préfixe.
- run.sh propose --config, --dry-run, --print-env, --prepare full|balanced|fast, --prepare-shaders, --translate et transfère les options après --. setup.sh propose --check et --install-compiler (D3DCompiler_47 épinglé par SHA-256). Cache par défaut $XDG_CACHE_HOME/vodka, données $XDG_DATA_HOME/vodka/data, préfixe $XDG_DATA_HOME/vodka/proton ou wine.

## 6. Variables d’environnement natives

Le contrat documenté par les README, CHANGELOG et scripts représente 176 variables distinctes : 83 communes, 48 propres à Vodka 0.7.7 et 45 propres à RDNA 1.4.1.

Variables communes documentées :

    LARP_AIM_VIGNETTE LARP_ALIAS_DIRECT LARP_ALIAS_OVERLAP_LIMIT LARP_AMD_FAST_FP
    LARP_AMD_GLASS_PREPASS LARP_ARENA_KEEP LARP_ASYNC_COMPUTE LARP_AUDIO_ASYNC
    LARP_BG_ECORES LARP_BORDERLESS_COMPOSED LARP_BORDERLESS_STRETCH LARP_BURY_LAG
    LARP_CACHE_DIR LARP_CAPTURE LARP_CARD_TIMES LARP_CARD_WAIT LARP_COLD_SKIP
    LARP_COPY_SLAB LARP_CULL_FIRST LARP_DARK_EDGES LARP_DATA_DIR LARP_DENORMALS
    LARP_DEPTH_OF_FIELD LARP_DIRTY_4K LARP_DISPLAY_MODE LARP_DLSS_KEEP_SR
    LARP_DLSS_PATH LARP_DRIVER_CACHE_TRIM LARP_F16_NATIVE LARP_FILLED_LEVELS
    LARP_FIRST_PERSON LARP_FRAME_RATE LARP_FSR_PATH LARP_GAME_LANGUAGE LARP_HDR
    LARP_HDR_PAPER_WHITE LARP_HEAT_HAZE LARP_HIDE_PIPELINE_BANNER LARP_HITCH_MS
    LARP_INTERP_HIGH_HALF LARP_IN_WORLD_PIPELINE_WORKERS LARP_KEEP_GRAPHICS_PIPELINES
    LARP_KEPT_MIPS_MB LARP_KILLS_GO_ON LARP_LAZY_PIPELINES LARP_MESH_EXACT
    LARP_MFG_STREAMLINE_MOST LARP_MFG_UNLOCKER LARP_MIP_BIAS LARP_MODS_DIR
    LARP_MOUSE_RAW_THREAD LARP_NO_MODS LARP_NO_TEARING LARP_OVERLAY_THEME
    LARP_PERF_OVERLAY LARP_PIPELINE_BANNER LARP_PIPELINE_WORKERS LARP_PLACE_MOVE
    LARP_PRELOAD_CPU LARP_PRELOAD_THREADS LARP_PRIORITY_BOOST LARP_REFLEX_WITH_XEFG
    LARP_RESIDENCY_ALIAS_POOL LARP_RESOLUTION LARP_RR_PREWARM_SR LARP_RT_FAST_TRACE
    LARP_SEND_AS_PREPARED LARP_SHARPENER LARP_SLFG_NO_CAMERA LARP_SL_BUFFERS
    LARP_STREAMLINE_DIR LARP_SWEEP LARP_THIN_PRIORITY LARP_TITLE_DENOISERS
    LARP_TURN_LIMIT LARP_ULTRAWIDE LARP_VIEW_SHAPES LARP_VIGNETTE LARP_VSYNC
    LARP_WAIT_PIPELINES LARP_WARM_MANIFEST LARP_WEATHER_FIX LARP_XESS_FG

Variables documentées seulement dans Vodka 0.7.7 :

    LARP_ADAPTIVE_MIP_LIMITS LARP_ALIAS_SHARE LARP_ALLOCATOR_RESETS LARP_AUDIO_CORES
    LARP_AUDIO_MMCSS LARP_AUDIO_PRIORITY LARP_COALESCE_LIST_BARRIERS LARP_COPY_SLAB_REUSE
    LARP_CUT_PSO_PRELOAD LARP_D3D12_DRED LARP_DEFER_CLOSE LARP_DEFER_LISTS
    LARP_DISABLE_ECOQOS LARP_DLSS_INT8_DIR LARP_DSTORAGE_PRIORITY LARP_EARLY_DEPTH_RECOVER
    LARP_FRAME_GENERATION LARP_FRAME_WARP_MAX_DEG LARP_GAME_DIR LARP_GAME_EXE
    LARP_HDR_MAX_NITS LARP_HDR_REFRESH LARP_HEAP_DIRECT LARP_HIDE_PAD_CURSOR
    LARP_HOST_RAM_FLOOR_MB LARP_LINUX_CACHE LARP_LINUX_DATA LARP_LOG_FILE LARP_LOOP_SHAPE
    LARP_MNK_BINDINGS LARP_PANEL_SCALE LARP_PARACHUTE_GUARD LARP_PROMOTED_STAGE_CACHE
    LARP_PROMOTE_BINDINGS LARP_RAIN_FIX LARP_RECORD_PRIORITY LARP_SDL_PATH
    LARP_SHADER_REPLACE LARP_STRIPED_SWEEP LARP_SUN_TILE_PACK LARP_SYNC_LOG
    LARP_TEXTURE_AT_CACHE LARP_THIN_STREAM_YIELD LARP_TITLE_WATCHDOG
    LARP_TRANSITION_RUNS LARP_UPLOAD_TAILS LARP_WARM_SIBLINGS LARP_XESS_PATH

Variables documentées seulement dans RDNA 1.4.1 :

    LARP_4K_UI_PLANE LARP_ANTI_LAG LARP_BVH_FENCES LARP_CLASSIFIER_UINT
    LARP_COHERENT_VIEWS LARP_COMPILER_GUARD LARP_CRASH_DUMP_DIR LARP_CRASH_LOG
    LARP_DEFER_UPSCALER_RESET LARP_DIAGNOSTIC LARP_DROP_UNBUILT_RT LARP_DSTORAGE_YIELD_MS
    LARP_EVEN_PACING LARP_FG_PACE_MADE LARP_FG_PAUSE_SPEED LARP_FILES_BUFFERED
    LARP_FRAMETIMES LARP_FSR_FG_DEBUG LARP_FSR_FG_PROXY LARP_FSR_FG_VERSION
    LARP_FSR_VERSION LARP_GUARD_MESH_INDIRECT LARP_GUARD_RT_DISPATCH LARP_HEAP_FIRST_LANE
    LARP_HEAP_NONUNIFORM LARP_HEAP_PASS_HELPERS LARP_KEEP_SRV_LAYOUT
    LARP_NO_AIM_VIGNETTE LARP_NO_LIVE_QUADS LARP_PIPELINE_TRACE LARP_PLAIN_INTS
    LARP_PREPARE_ONLY LARP_PREPARE_SAVE LARP_RT_HOLD_FRAMES LARP_SCRIPT_HOOKS
    LARP_SHADOW_WAIT LARP_SKIP_BINK LARP_SKIP_INTRO LARP_SPARSE_CHECK LARP_SWAP_BUFFERS
    LARP_TEST_NO_SITES LARP_THIN_BOOST LARP_TILES_AFTER_COPIES LARP_UNCAPPED_VIEWS
    LARP_VIEW_STRIPES

Le README Vodka 0.7.7 ajoute un tableau d’aide au diagnostic : LARP_HITCH_MS=100 (0 désactive), LARP_HOST_RAM_FLOOR_MB=768 (désactivé par défaut), LARP_THIN_PRIORITY demand par défaut sinon normal ou normal-unthrottled, LARP_BG_ECORES=0, LARP_ADAPTIVE_MIP_LIMITS=1 expérimental désactivé par défaut, LARP_IN_WORLD_PIPELINE_WORKERS=2, LARP_LAZY_PIPELINES=1, LARP_PIPELINE_BANNER=startup, LARP_KEEP_GRAPHICS_PIPELINES=base ou all, LARP_RR_PREWARM_SR=0, LARP_DLSS_KEEP_SR=1 ou 0 (automatique par défaut selon budget DXGI).

Le README RDNA ajoute : LARP_GUARD_RT_DISPATCH=1 et LARP_GUARD_MESH_INDIRECT=1 (désactivés par défaut), LARP_EVEN_PACING=1 (option de test, désactivée par défaut dans la doc initiale puis activée par défaut dans le CHANGELOG 1.4.0), LARP_FSR_FG_VERSION=3.1 ou 3.1.6, LARP_4K_UI_PLANE=1, LARP_DEFER_UPSCALER_RESET=1, LARP_DIAGNOSTIC=1/0, LARP_CRASH_LOG, LARP_CRASH_DUMP_DIR, LARP_FRAMETIMES=<fichier>, LARP_PIPELINE_TRACE, LARP_PREPARE_ONLY, LARP_PREPARE_SAVE, LARP_AMD_FAST_FP=0/1, LARP_AMD_GLASS_PREPASS=0/1, LARP_BVH_FENCES, LARP_HEAP_FIRST_LANE, LARP_COHERENT_VIEWS, LARP_NO_LIVE_QUADS, LARP_KILLS_GO_ON, LARP_PLAIN_INTS, LARP_UNCAPPED_VIEWS=1, LARP_CLASSIFIER_UINT=0, LARP_DROP_UNBUILT_RT=0, LARP_SHADOW_WAIT=0, LARP_THIN_PRIORITY=normal/normal-unthrottled, LARP_THIN_BOOST, LARP_DSTORAGE_YIELD_MS=4, LARP_HEAP_PASS_HELPERS=0, LARP_VIEW_STRIPES=0, LARP_IN_WORLD_PIPELINE_WORKERS=2 et les variables FSR/FG/CPU/RT déjà listées.

**Variables présentes dans les binaires mais non documentées.** L’extraction brute a trouvé environ 430 jetons LARP_* dans vodka.exe 0.7.7 et 316 dans vodka.exe RDNA 1.4.1. Une partie sont des réglages internes, des interrupteurs de performance ou des chaînes concaténées sans séparateur dans le binaire. Ils ne sont pas un contrat public. Exemples de familles non documentées : ABI_WIDE_LOADS, LIGHTING_SPLIT/BOOST/GATES, LPT_*, BUNDLE_*, PROMOTE_TABLE_*, SEND_AS_PREPARED_MIN_WEIGHT/MAX_INFLIGHT, RT_COMPACT_*, DSTORAGE_* avancés, STAGE_WEIGHTS, VIEW_LIMIT, WAVE32_INTRINSICS, RDNA JOIN_WAKE, XESS_FG_FORCE. Ils doivent être vérifiés au cas par cas avant exposition. Des variables du lanceur 0.7.7 comme LARP_ASYNC_COMPUTE, LARP_DLSS_PRESET, LARP_DSTORAGE_CACHE_GB, LARP_DS_*, LARP_RAIN_FIX, LARP_OVERLAY_THEME, LARP_PERF_OVERLAY, LARP_SUBRENDER_WORKERS sont présentes dans le binaire et/ou documentées par le CHANGELOG. À l’inverse, LARP_BORDERLESS, LARP_MOTION_BLUR, LARP_FIRST_PERSON_FOV, LARP_GAMMA, LARP_TAA, LARP_SCALING_MODE, LARP_PERF_ALERTS, LARP_LEFT_STICK_SENSITIVITY et LARP_RIGHT_STICK_SENSITIVITY ne sont pas présents comme variables reconnues.


## 7. Format des sauvegardes, préférences et progression

### 7.1 Arborescence observée et format des conteneurs

Aucune sauvegarde Vodka ou Vodka RDNA n’est présente dans les dossiers inspectés. Les dossiers LARP AMD et LarpCity présents fournissent un exemple lisible du format XGameSave hérité, que les binaires Vodka référencent également (modules xgamesave et layout.rs). L’arborescence observée sous une racine de données est :

    <data>\7952987A\
      settings.ini
      crashes.log
      saves\
        <slot>\
          <GUID de compte, ex. 00000000-0000-0000-0000-00007952987a>\
            Player~<hash>\v<N>\0
                                1
                                manifest
            SARC0000~<hash>\v<N>\{0,1,manifest, blobs optionnel}
            SARC0001~<hash>\v<N>\...
            SARC0004~<hash>\v<N>\...
            SARC0015~<hash>\v<N>\...
            SettingsProfileSettings~<hash>\v<N>\{0,1,manifest, blobs optionnel}
      screenshots\
      <autres journaux/caches propres au moteur>

Dans les exemples observés, v37, v6, v1, v2084, v28, v1216 sont des numéros de version croissants du conteneur. Ils ne sont pas des dates. Le fichier manifest observé contient des chaînes préfixées par leur longueur, par exemple 06 00 00 00 Player, 0E 00 00 00 Save Game Data. Le blob 0 observé commence par le magic ASAV. Un fichier blobs optionnel est présent dans certains conteneurs (ex. SARC0007, SARC0015 côté LarpCity).

- **Progression de jeu** : conteneurs SARC* (type ASAV 1). Ce sont les seuls à archiver comme « Parties ».
- **Profil joueur et préférences du titre** : Player~... (type 3) et SettingsProfileSettings~... (type 2) se trouvent dans le même dossier saves. Ce ne sont ni settings.ini ni bindings.ini. Une politique qui sauvegarde tout saves\ mélange donc identité, préférences du titre et progression. Les exclure de la détection de dernière partie.
- **Profil de commandes/paramètres du titre** : conteneur SettingsProfileSettings~... dans le même dossier saves. Ce n’est pas settings.ini ni bindings.ini. Une politique qui sauvegarde tout saves\\ mélange donc préférences du titre et progression.
- **Préférences du moteur** : settings.ini, bindings.ini, uw-options.ini, launcher-config.json, play.txt, six-launcher.ini, game-dir.txt. Hors du dossier saves et à archiver comme « Réglages et commandes ».
- **Logs et captures** : crashes.log et journaux moteur/lanceur, captures Photo Mode dans screenshots. Ils ne sont pas de la progression.

### 7.2 Versionnement, écriture et migrations

- Vodka 0.7.0 introduit l’écriture des sauvegardes sur un worker séparé, l’ordre des opérations, la conservation des anciennes sauvegardes pendant la migration et l’empêchement de réapparition des slots supprimés. Un import classe les sauvegardes par la plus récente lisible. CHANGELOG 0.7.2 ajoute la vérification des lectures incohérentes ou surdimensionnées avant retour au jeu.
- Vodka 0.7.7 possède un module de sauvegarde robuste avec commit différé, quarantine_legacy, migration legacy, gestion quota/espace disque disque, timeout de fermeture et nouvelle interface Sauvegardes : import preview, backup, restore, liste des sauvegardes. Le lanceur 0.7.7 mentionne les sources MicrosoftGame.Config, Versions, saves et backup.json, avec vérification backupId, nombre de slots attendus et état complet/incomplet. Le chemin exact du dossier de backup du lanceur n’a pas été trouvé dans un fichier réel.
- RDNA 1.4.1 est basé sur Vodka 0.6.1. Il possède le layout versionné xgamesave et une migration legacy plus prudente : le CHANGELOG 1.0.0 indique que le dossier n’est déplacé que si tous ses fichiers appartiennent à un ancien conteneur. Son lanceur plus ancien crée un dossier saves-backup-* lors d’un import. Il n’a pas le gestionnaire de sauvegardes complet de Vodka 0.7.7.
- Les deux moteurs savent lire un layout versionné, mais aucun test réel de chargement croisé Vodka 0.7.7 vers RDNA 1.4.1 ou inversement n’a été effectué. La compatibilité ne doit pas être déclarée avant un test en jeu sur copie isolée.

### 7.3 Dates de jeu et intégrité

Aucune sauvegarde Vodka réelle n’a été trouvée pour confirmer sa date. Les exemples LARP AMD et LarpCity montrent toutefois que l’enveloppe ASAV v2 partagée porte un horodatage Unix en secondes à l’offset 0x20 du fichier 0 et à l’offset 0x10 du fichier 1 ; les deux valeurs concordaient dans 9 et 11 conteneurs respectivement. Comme Vodka cite le même module xgamesave/layout.rs, on peut supposer le même emplacement, mais il faut l’observer sur une première sauvegarde Vodka avant de l’utiliser. Le numéro vN n’indique pas la date. Le lanceur 0.7.7 classe les imports par « newest readable save », sans dire s’il lit ASAV ou le mtime. Une date locale ne doit jamais être présentée comme date de jeu fiable sans ce test (ancienne sauvegarde copiée aujourd’hui, mtime modifié).

### 7.4 Chemins partagés et risque de collision

- Vodka 0.7.7 non portable utilise %LOCALAPPDATA%\\larp\\data pour toutes ses installations. Deux versions ou forks lançant le même exe par défaut partagent donc données, settings.ini et sauvegardes, sauf si un dossier data est placé à côté de vodka.exe ou si LARP_DATA_DIR diffère.
- RDNA lancé par SixLauncher est isolé par version : Root\\data et Root\\cache. RDNA lancé par le lanceur ou play.ps1 peut utiliser <dossier-jeu>\\data à cause du dossier data du jeu présent, ou %APPDATA%\\app.vglalala.vodka-rdna\\data. Les sauvegardes ne sont donc pas au même endroit selon le mode de lancement.
- LARP AMD et LarpCity possèdent chacun leur propre data\\7952987A\\saves. Aucun partage automatique n’est visible.

## 8. Confrontation avec le support SixLauncher actuel

### 8.1 Ce que SixLauncher lit, écrit et transmet

- **Lecture** : Vodka.cs ReadVodka lit uniquement six-launcher.ini à la racine du paquet. Pour chaque champ de VodkaSettings, une valeur absente ou hors choix devient le premier choix. Le fichier config-file accepte les clés sans section, ignore la casse et gère les commentaires. SixLauncher ne lit jamais settings.ini, bindings.ini, uw-options.ini, launcher-config.json, play.txt ni les conteneurs de sauvegarde.
- **Écriture** : LarpPackage.Save, branche IsVodka, écrit game-dir.txt et six-launcher.ini. Il ne touche pas settings.ini natif. Lorsque l’utilisateur modifie une touche, ApplyProfile écrit bindings.ini à la racine du paquet, en préservant les lignes inconnues, mais seulement pour les 24 clés legacy.
- **Lancement** : VodkaStartInfo construit vodka.exe run "<jeu>" --execute --console series-<s|x>, avec WorkingDirectory = racine du paquet. Il fixe LARP_LOG_FILE vers logs\\play.log, LARP_SHADER_REPLACE vers shader-replace, LARP_FSR_PATH si fsr existe, LARP_SDL_PATH si SDL3.dll existe, LARP_MNK_BINDINGS si bindings.ini existe. En RDNA seulement, il force aussi LARP_DATA_DIR=Root\\data et LARP_CACHE_DIR=Root\\cache.
- **Variables depuis six-launcher.ini** : à partir des choix de VodkaSettings, SixLauncher émet LARP_FRAME_RATE, LARP_FIRST_PERSON, LARP_UPSCALER, LARP_UPSCALER_SCALE, LARP_VSYNC, LARP_ULTRAWIDE, LARP_HDR, LARP_HDR_PAPER_WHITE, LARP_DEPTH_OF_FIELD, LARP_VIGNETTE, LARP_AIM_VIGNETTE, LARP_DARK_EDGES, LARP_HEAT_HAZE, LARP_MNK, LARP_HIDE_PAD_CURSOR, LARP_HDR_REFRESH, LARP_AMD_GLASS_PREPASS. En RDNA il ajoute LARP_BVH_FENCES et LARP_TILES_AFTER_COPIES.
- **Conditions d’émission** : une valeur default n’émet rien. upscaler_mode n’est émis que si upscaler vaut fsr. hdr_paper_white n’est émis que si hdr vaut 1. mouse est converti on/off en LARP_MNK 1/0.

### 8.2 Inventaire des réglages réellement exposés

| Section UI SixLauncher | Clés exposées | Défaut de lecture six-launcher.ini |
| --- | --- | --- |
| Graphismes, partie jeu | profile, rate, first_person_view | profile = s (Series S), rate = 60, first_person_view = default |
| Graphismes, affichage et rendu | resolution, vsync, ultrawide, upscaler, upscaler_mode, hdr, hdr_paper_white, depth_of_field, vignette, aim_vignette, dark_edges, heat_haze | default, default, default, default, default, default, default, default, default, default, default, default |
| Commandes | mouse, hide_pad_cursor | off, default |
| Correctifs Vodka | hdr_refresh, amd_glass_prepass (choix default ou 0) | default, default |
| Correctifs RDNA | hdr_refresh, amd_glass_prepass, bvh_fences, tiles_after_copies (choix default, 1, 0) | default pour chacun |

Total : 19 champs en Vodka classique, 21 en RDNA. Les listes exactes sont définies dans VodkaGame, VodkaGraphics, VodkaControls, VodkaTrouble, RdnaTrouble.

### 8.3 Défauts de correspondance et de comportement constatés

- **Ne pas reconduire borderless** : la clé borderless appartient au MenuSettings partagé et LarpPackage.Read la lit, mais VodkaGraphics ne l’expose pas à l’écran pour Vodka. Si elle était ajoutée par symétrie avec LARP_BORDERLESS, elle n’aurait pas d’effet : les binaires ne contiennent pas cette variable nue. La clé native est display_mode avec LARP_DISPLAY_MODE.
- **Motion Blur non exposé** : VodkaGraphics n’inclut pas motion_blur. LarpPackage.Read lit encore ce champ commun, mais même ajouté par symétrie il émettrait LARP_MOTION_BLUR, absent des binaires. Le réglage natif est settings.ini motion_blur, à écrire dans le bon fichier.
- **Défauts différents en RDNA** : aim_vignette est actif par défaut dans Vodka 0.7.7 et désactivé par défaut dans RDNA 1.4.1. Le choix Automatique de SixLauncher produit donc un résultat différent selon la variante, ce qui est cohérent avec les moteurs mais peu explicite dans l’interface.
- **Options RDNA fantômes** : hide_pad_cursor émet LARP_HIDE_PAD_CURSOR. Cette variable est absente du binaire RDNA 1.4.1. hdr_refresh émet LARP_HDR_REFRESH, également absent du binaire RDNA. Ces deux options n’ont d’effet que dans Vodka 0.7.7.
- **Options natives non exposées** : la majorité des clés settings.ini et la quasi-totalité des réglages du lanceur natif ne sont pas accessibles. La liste minimale à couvrir figure en section 9.
- **Upscaler limité** : SixLauncher ne propose que default/fsr/off pour les deux variantes. DLSS et XeSS sont absents, même côté Vodka NVIDIA. upscaler_mode est limité à cinq choix et n’expose ni ultra quality ni ultra performance. Le mode native est proposé sans tenir compte de la restriction RDNA Series S.
- **HDR incomplet** : SixLauncher n’expose que hdr et hdr_paper_white. Les trois réglages Vodka 0.7.7 hdr_peak_brightness, hdr_black_level et hdr_brightness manquent.
- **Fréquence limitée** : SixLauncher propose 30, 40, 60. Le cran 20 documenté dans le CHANGELOG et présent dans les chaînes n’est pas proposé.
- **Expérience de lecture** : une valeur inconnue ou avancée dans six-launcher.ini est remplacée par le choix par défaut dans l’état UI. Le fichier n’est pas réécrit pour autant si l’utilisateur ne modifie rien, mais le profil affiché masque la valeur réelle.
- **Importer les réglages du moteur** : l’action FromDisk lit six-launcher.ini, donc n’importe aucun changement F10, aucun settings.ini, aucun bindings.ini moteur et aucun launcher-config.json. Les réglages effectués dans le lanceur natif Vodka restent dans son propre fichier et ne sont pas visibles dans SixLauncher.

### 8.4 Validation des paquets, versions et isolation

- **Détection de version** : EngineCatalog.VersionOf lit les 30 premières lignes de CHANGELOG.md et cherche un en-tête ## suivi d’un numéro. Cela renvoie correctement 0.7.7 et 1.4.1 pour les paquets actuels. Version() de LarpPackage renvoie seulement « Vodka » ou « Vodka RDNA ». La distinction RDNA repose uniquement sur le nom du dossier racine exactement vodka-rdna. Un paquet RDNA renommé ou déplacé hors de la structure attendue serait mal classé. Les versions importées restent sous ...\\versions\\vodka-rdna\\<id>\\vodka-rdna et conservent donc le bon nom.
- **Contrôles de présence** : VodkaMissing exige vodka.exe, D3D12\\D3D12Core.dll et au moins un .dxil dans shader-replace. En RDNA il ajoute fsr\\amd_fidelityfx_loader_dx12.dll. EngineCatalog.Inspect exige en plus la DLL upscaler FSR pour RDNA, et pour Vodka classique vérifie l’absence de scripts\\shader-pack.sha256 alors que RDNA l’exige. Il ne vérifie ni vodka-launcher.exe, ni SDL3.dll, ni amd_fidelityfx_framegeneration_dx12.dll, ni les sidecars .views/.interface, ni l’intégrité SHA-256 des shaders ou des DLL. Un pack incomplet ou altéré peut donc être considéré présent.
- **Installation ZIP** : EngineCatalog.Extract localise vodka.exe comme marqueur, limite l’archive à 20 000 entrées et 4 Gio, contrôle les chemins et tailles, puis copie depuis le paquet de base les runtimes D3D12/SDL3/FSR dont le nom et le SHA-256 figurent dans le script get-runtimes.ps1. Il copie shader-replace uniquement s’il est absent. Le paquet ne fournit pas de copie complète des licences ni des scripts manquants.
- **Isolation des données** : en RDNA, SixLauncher impose data et cache à la racine de la version. C’est isolé entre versions, mais diffère du lanceur et de play.ps1 autonomes, qui peuvent écrire dans le data du jeu ou dans AppData. Une sauvegarde RDNA créée avec play.ps1 n’apparaît pas dans SixLauncher et inversement. En Vodka classique, SixLauncher ne définit pas LARP_DATA_DIR : toutes les versions non portables partagent %LOCALAPPDATA%\\larp\\data, ou Root\\data si un dossier data existe à côté de vodka.exe.
- **Format de profil et défauts** : profil initial copié depuis six-launcher.ini ou valeurs par défaut. Sans fichier, SixLauncher lit Series S et 60 i/s, alors que play.ps1 démarre avec Series X et 60. Les profils sont stockés dans data\\sixlauncher.json, avec backups JSON et historique, séparés des fichiers moteur.

### 8.5 Sauvegardes et archives de réglages dans SixLauncher

SettingsArchive est le seul mécanisme d’archive actuel. Ses noms autorisés sont exactement : options.ini, bindings.ini, launcher.ini, data/7952987A/settings.ini.

- options.ini et launcher.ini ne concernent pas les deux Vodka.
- bindings.ini est archivé s’il existe à la racine du paquet. C’est utile pour les bindings créés ou modifiés par SixLauncher, mais pas pour un settings.ini situé dans %LOCALAPPDATA%\\larp\\data, dans AppData RDNA ou dans le data du jeu.
- data/7952987A/settings.ini n’existe pas à la racine d’un paquet Vodka standard. L’archive sera donc généralement vide ou réduite à bindings.ini.
- six-launcher.ini, game-dir.txt, uw-options.ini, launcher-config.json, play.txt et les chemins de données réels ne sont jamais archivés.
- Aucun stockage, contrôle de date, manifeste SHA-256 ni restauration de parties n’existe dans SettingsArchive. L’interface Sauvegardes ne propose l’Export ZIP que pour Engine == 0 (LARP AMD), et le texte indique que la progression reste séparée.
- Risque : si un ZIP importé contient data/7952987A/settings.ini, SettingsArchive peut créer Root\\data\\7952987A\\settings.ini. Pour Vodka classique, cela crée un dossier data à côté de vodka.exe et peut faire basculer le moteur en mode portable, changeant la racine de sauvegarde. Pour RDNA, cela coïncide avec la racine forcée par SixLauncher. Ce scénario n’a pas été testé.

## 9. Options non exposées par SixLauncher

Priorité forte pour une V2/V3 fidèle aux moteurs :

- **Affichage et rendu** : display_mode, upscaler_mode complet (ultra quality, ultra performance), upscaler_sharpening, upscaler_sharpener, DLSS/XeSS, ray_reconstruction, neural_rendering, neural_rendering_scale, frame_warp, frame_warp_reach, anti_lag, first_person_fov, texture_detail.
- **HDR** : hdr_peak_brightness, hdr_black_level, hdr_brightness en Vodka 0.7.7. Le trio n’existe pas dans le schéma RDNA 1.4.1.
- **Génération d’images et latence** : frame_generation, frame_generator, reflex, boost Reflex, Anti-Lag 2 RDNA.
- **Qualité et charge CPU/GPU** : draw_scale, crowd_density, traffic_density, scaling_mode, taa, motion_blur, motion_blur_limit, motion_blur_scale, gamma, sync_interval, rain_fix, panel_scale, perf_alerts, courbes et sensibilités des sticks, desired_fps et toutes les clés avancées de la section 4.3.
- **Bindings** : toutes les clés hors des 24 anciennes, notamment Sprint, Handbrake, commandes aéronefs, Headlights, QuickThrow, SwitchShoulder, Dive, VehicleAim, Focus, RightStickMouse, ainsi que Enabled, Sensitivity, AimSensitivity, Prompts, NativeActions, WheelWeaponSwitch, SprintMode, KeyboardDriving, VehicleAutoCenter, AutoPadLayout.
- **Ultrawide** : auto_res, res_x, res_y, borderless_fullscreen, scale_to_fit, stretch_to_fit, fov_scale, hud_scale, loading_art, disable_upscaling, ignore_gamever.
- **Lanceur natif** : profils et thème, langue du lanceur et langue du overlay, préparation complète/équilibrée/rapide, réglages de pipeline et de workers, tous les champs launch, mods et VISE, Script Hooks, diagnostics, presets graphiques et customEnv RDNA, sauvegardes et backups du lanceur.
- **Diagnostic** : LARP_HITCH_MS, DRED, D3D12_DEBUG, crash log/dump, pipeline trace, prepare-only/save, guards RDNA, frametimings, variables d’aide de section 6.
- **RDNA spécifique** : les interrupteurs AMD automatiques et leurs overrides documentés (BVH_FENCES, HEAP_FIRST_LANE, COHERENT_VIEWS, NO_LIVE_QUADS, KILLS_GO_ON, PLAIN_INTS, UNCAPPED_VIEWS, CLASSIFIER_UINT, AMD_FAST_FP, AMD_GLASS_PREPASS). SixLauncher n’en expose que trois au total dans Correctifs et ne les réserve pas clairement à RDNA.

## 10. Incertitudes et validations à faire

1. **Aucun fichier Vodka réel à inspecter** : settings.ini, bindings.ini, uw-options.ini, launcher-config.json et les sauvegardes n’existent pas dans les dossiers audités. Les défauts et structures ont été lus dans les binaires et la documentation, pas observés après écriture.
2. **Racine du launcher Vodka sous Windows** : l’identifiant Tauri app.skuza.vodka et le chemin Linux sont solides. Le chemin exact %APPDATA%\\app.skuza.vodka reste une inférence. La chaîne <UserData>/larp-launcher existe dans le binaire mais sa condition d’activation n’est pas établie.
3. **Heuristique data du jeu RDNA** : play.ps1 est formel et le dossier <dossier-jeu>\\data existe. Le lanceur RDNA semble partager cette logique, sans preuve d’exécution. À vérifier avec un dossier temporaire et un test de chemin réel.
4. **Défauts des champs launcher** : la sérialisation des noms de champs est lisible, mais pas tous les objets de valeurs par défaut. Les champs non cités par la doc sont marqués non vérifiés. Un JSON généré dans un dossier jetable permettrait de les figer.
5. **Défauts et bornes des réglages avancés** : les clés du schéma sont extraites, mais toutes les plages de valeurs et certains lecteurs sont inconnus. Vodka lui-même marque desired_fps, graphics_quality_preset, texture_quality et sharpen_intensity comme sans lecteur trouvé.
6. **Chaînes binaires** : l’extraction brute de variables LARP_* contient des faux positifs de concaténation sans séparateur. Seules les variables documentées et celles recoupées avec les textes d’aide sont considérées comme fiables.
7. **Date de jeu** : le champ ASAV v2 observé sur LARP AMD/LarpCity est le candidat le plus solide, mais aucune sauvegarde Vodka réelle n’a encore permis de confirmer qu’il est alimenté de la même façon. Il faut copier une sauvegarde ancienne, modifier son mtime, l’importer et vérifier ce que le lanceur affiche et ce que le jeu lit.
8. **Compatibilité inter-versions** : même famille de conteneurs xgamesave, mais Vodka 0.7.7 et RDNA 1.4.1 n’ont pas la même maturité de migration ni de commit. Aucun essai de chargement croisé n’a été fait.
9. **Sauvegardes du lanceur 0.7.7** : backup.json, MicrosoftGame.Config et Versions sont visibles dans les chaînes de save_import/backup.rs. Le chemin disque exact et le schéma JSON complet des backups n’ont pas été confirmés par un fichier réel.
10. **Comportement de LARP_MNK_BINDINGS et bindings partiels** : SixLauncher peut créer un bindings.ini partiel sans le gabarit complet. La manière dont chaque moteur complète les clés absentes (valeurs par défaut en mémoire, écriture ultérieure) n’a pas été testée.

## 11. Recommandations concrètes pour le sprint

- Définir une seule source de vérité par moteur. Pour Vodka, lire et écrire settings.ini natif (ou un catalogue qui génère exactement les clés et les variables documentées), et traiter six-launcher.ini comme un simple stock d’interface historique à migrer.
- Ajouter d’abord les corrections de fidélité immédiates : display_mode/LARP_DISPLAY_MODE, motion_blur natif dans settings.ini, retrait ou masquage de hide_pad_cursor et hdr_refresh en RDNA, upscaler modes complets, HDR complet selon variante, préparation et lancement complets, sans introduire LARP_BORDERLESS ni LARP_MOTION_BLUR.
- Centraliser la résolution des racines de données/cache par variante. Ne pas imposer Root\\data à RDNA sans détecter, proposer et migrer la racine réelle du lanceur/play.ps1. Signaler le data du jeu comme cible potentielle.
- Séparer explicitement dans les sauvegardes : préférences (settings.ini, bindings.ini, uw-options.ini, launcher-config.json, six-launcher.ini), progression (SARC* uniquement), profil joueur (Player) et logs/captures. Ne pas considérer SettingsArchive comme un archiveur Vodka tant qu’il ne couvre pas ces fichiers.
- Ajouter un lecteur en lecture seule de l’arborescence versionnée, un rapport d’intégrité (manifest, vN, 0/1), une date estimée clairement étiquetée et un test de copie avant toute restauration.
- Constituer des jeux de test isolés : un dossier jeu factice avec data, un test play.ps1 vs lanceur vs SixLauncher, un test F10 settings.ini avant/après pour chaque variante, un test de chaque variable sur copie et un test de chargement croisé Vodka/RDNA avec sauvegarde synthétique.

## 12. Annexe — fichiers et preuves inspectés

- Documentation : apps/vodka/README.md, apps/vodka/CHANGELOG.md, apps/vodka/linux/README.md, apps/vodka-rdna/README.md, apps/vodka-rdna/README.zh-CN.md, apps/vodka-rdna/CHANGELOG.md.
- Scripts : apps/vodka/scripts/get-runtimes.ps1, apps/vodka/linux/{common.sh,run.sh,setup.sh}, apps/vodka-rdna/scripts/get-runtimes.ps1, apps/vodka-rdna/scripts/shader-pack.sha256, apps/vodka-rdna/play.ps1.
- Binaires : apps/vodka/{vodka.exe,vodka-launcher.exe,SDL3.dll,D3D12/D3D12Core.dll,fsr/*.dll}, apps/vodka-rdna/{vodka.exe,vodka-launcher.exe,SDL3.dll,D3D12/D3D12Core.dll,fsr/*.dll}.
- SixLauncher : src/Core/{Vodka.cs,LarpPackage.cs,EngineCatalog.cs,MenuSettings.cs,SettingsArchive.cs,SprintStore.cs,GraphicsCard.cs}, src/UI/{Pages.cs,LauncherActions.cs}, docs/plan-evolutions.md, tests/Sprint.ps1, dist/six-launcher.ini, data/sixlauncher.json (présence).
- Dossiers de sauvegarde de référence inspectés en lecture seule : apps/larp-amd/data/7952987A/saves et apps/larpcity-amd/data/7952987A/saves, uniquement pour comprendre la structure xgamesave héritée. Aucun contenu de progression n’a été copié dans ce rapport.

Ce rapport est un inventaire statique. Les essais en jeu, les modifications de moteurs et les écritures dans les dossiers de configuration sont laissés aux étapes suivantes, sur copies isolées.
