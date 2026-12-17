# Inventaire technique — LarpCity AMD installé et support SixLauncher

Date de l’inventaire : 17 décembre 2026.

Périmètre : lecture seule de l’installation apps/larpcity-amd, des sources SixLauncher (src/Core, src/UI, ainsi que les appels utiles des deux interfaces), sans lancer le jeu et sans modifier le moteur. Les données personnelles du dossier data ne sont pas reproduites : les identifiants de profil, de compte et les chemins d’utilisateur sont remplacés par des marqueurs. Les seuls éléments recopiés sont des schémas, des noms de clés et des extraits techniques nécessaires à la compréhension.

## 1. Synthèse

- Le paquet s’annonce README v1.2.4-amd, mais BUILD.txt et le journal d’exécution disent v1.3.1-amd-rc.4, commit 2554c234e05ef6e748407c03727e47ebd8eebe6f. Le SHA-256 calculé de bin/larp.exe est identique à celui de BUILD.txt. Le README est donc une documentation partiellement ancienne.
- Le moteur lit sa configuration utilisateur principalement dans data/<profil>/settings.ini : 117 clés réparties en [picture] (34), [untested] (81) et [layer] (2). Le fichier fourni contient des commentaires détaillés, mais son exemple actif n’est pas entièrement à « default » : résolution 2560x1440, quality, 2x, fsr, antilag2=on et first_person=off y figurent.
- Le lanceur du paquet, bin/launch.ps1, ne lit pas settings.ini. Il lit game-dir.txt et options.ini, efface les variables LARP_* héritées du shell, pose des variables fixes, lance le moteur, puis laisse user.env et user.ps1 surcharger ses réglages.
- Les commandes clavier/souris sont dans controls.ini, avec 40 clés actives documentées dans l’exemple et 15 clés optionnelles commentées. controls.ini n’est pas lu par SixLauncher aujourd’hui.
- Les sauvegardes de progression sont sous data/<profil>/saves/<slot>/<guid>/<conteneur>~<hash>/v<N>/. Elles contiennent 0, 1, manifest et parfois blobs. L’enveloppe 0 est un binaire ASAV version 2, horodaté en secondes Unix ; 1 est un sidecar de 296 octets ; manifest est une suite de chaînes UTF-8 préfixées par leur longueur. SettingsProfileSettings se trouve dans le même arbre que la progression, mais joue un rôle de profil/préférences.
- SixLauncher reconnaît le paquet et ses dépendances, mais son support LarpCity est volontairement très étroit : pour Engine == 1, l’UI n’expose que profil (Series S/X), cadence (30/40/60) et fsr_fg_version (default/3.1/4.0). LarpPackage.Save refuse toute autre modification avec le message renvoyant au menu F10.
- L’export/import de réglages de SixLauncher ne couvre que options.ini, bindings.ini, launcher.ini et data/<profil>/settings.ini. Il ne couvre ni controls.ini, ni menu_style.ini, ni settings.xml, ni les sauvegardes, ni user.ps1/user.env, ni le cache. L’identifiant de profil est codé en dur dans LarpPackage.cs et SettingsArchive.cs.
- Plusieurs choix de l’UI historique ne correspondent plus aux valeurs du moteur installé (résolutions supplémentaires, noms de touches, génération d’images limitée à 2x–4x, etc.). Ils sont toutefois masqués ou refusés pour LarpCity.

## 2. Preuves d’identification et divergence documentaire

| Élément | Preuve observée |
|---|---|
| Nom annoncé par le README | LarpCity v1.2.4-amd - Windows AMD [Test], README.txt:1-23 |
| Nom réel du build | LarpCity v1.3.1-amd-rc.4 - Windows AMD [Test] (FULL), BUILD.txt:1 |
| Commit | 2554c234e05ef6e748407c03727e47ebd8eebe6f, BUILD.txt:4 |
| Impact cache shaders | 400 programmes traduits sur 1110 changent par rapport à rc.3 ; shaders de remplacement inchangés, BUILD.txt:5 |
| SHA-256 déclaré | D648B88DFF2D9A256729E9F67BC9484F4E87877487EDE52251FF145EEAB6931A, BUILD.txt:6 |
| SHA-256 calculé de bin/larp.exe | D648B88DFF2D9A256729E9F67BC9484F4E87877487EDE52251FF145EEAB6931A |
| Confirmation en exécution | logs/play.log:1-2 indique build v1.3.1-amd-rc.4, commit 2554c234e05e et le même SHA-256 |
| Version SixLauncher | LarpPackage.Version() lit BUILD.txt et extrait vX.Y.Z-amd-rc.N (src/Core/LarpPackage.cs:109-121) |
| Droits | GPL-3.0-or-later dans README.txt:1 et LICENSE.txt |

Le README reste utile pour l’installation, les raccourcis F7/F9/F10 et les mises à jour, mais ses numéros de version et certaines explications de menu ne sont pas une source fiable sur l’état exact des réglages de rc.4. FRAME-GENERATION.md est plus récent et décrit le comportement de cette génération de build.

## 3. Cartographie de l’installation

Arborescence utile, hors milliers de fichiers de cache :

    apps/larpcity-amd/
      README.txt, BUILD.txt, FRAME-GENERATION.md, LICENSE.txt
      options.ini, launcher.ini, game-dir.txt
      controls.example.ini, user.example.env, user.example.ps1
      configure.cmd, series-x.cmd, series-s.cmd, update-from-old-folder.cmd
      2b-Optional-Defender-Exclusion-RunAsAdmin.bat
      bin/larp.exe, bin/launch.ps1, bin/configure.ps1, bin/update-from-old-folder.ps1
      bin/D3D12/, bin/dlss/, bin/fsr/, bin/shader-replace/
      cache/dstorage/, cache/images/, cache/pipelines/, cache/shaders/
      data/<profil>/
        settings.ini, menu_style.ini
        storage/GA*_*, storage/settings/settings.xml
        temp/telemetrycache.dat
        saves/<slot>/<guid>/<conteneur>~<hash>/v<N>/...
      logs/play.log

Le cache est reconstructible et ne fait pas partie des sauvegardes. data est explicitement présenté comme contenant sauvegardes et réglages (README.txt:31-35,46-54 ; bin/launch.ps1:5-8,58-60).

### 3.1 Fichiers de configuration et leur rôle

| Fichier | Emplacement | Producteur / lecteur | Rôle établi |
|---|---|---|---|
| game-dir.txt | racine du paquet | bin/configure.ps1 écrit ; bin/launch.ps1:14-18 lit la première ligne | Chemin du dossier contenant game_scarlett_master.exe. Contenu d’exemple non reproduit ici. |
| options.ini | racine | bin/launch.ps1:20-41 lit ; SixLauncher lit/écrit | 3 réglages de lancement : frame_rate, stream_budget, fsr_fg_version. |
| launcher.ini | racine | ni launch.ps1 ni les chaînes du binaire ne le lisent | Marqueur de profil Series S/X utilisé par SixLauncher (LarpPackage.cs:74,156,252-254). Le paquet fournit un contenu minimal « x ». |
| controls.ini | racine, data/<profil>/ ou bin/, ou chemin LARP_CONTROLS_INI | moteur uniquement | Touches et paramètres souris/manette. Absent par défaut ; controls.example.ini est le modèle. |
| controls.example.ini | racine | documentation statique | 40 affectations/paramètres actifs + 15 optionnelles commentées. |
| user.example.env, user.example.ps1 | racine | modèles | À copier en user.env et user.ps1 pour surcharger le lancement. |
| user.env, user.ps1 | racine | bin/launch.ps1:63-100 | Surcharges utilisateur non écrasées par les mises à jour. |
| data/<profil>/settings.ini | profil | moteur F10 et démarrage ; SixLauncher lit/écrit tout le fichier via archive | Réglages de la couche et réglages du titre sans menu sur build console. 117 clés. |
| data/<profil>/menu_style.ini | profil | moteur | 2 clés observées : display_mode, recommend_prompt. |
| data/<profil>/storage/settings/settings.xml | profil | format natif du titre | Réglages RAGE/console du titre, versionnés 6.0, distincts du settings.ini de la couche. |
| bindings.ini | racine | SixLauncher historique | SixLauncher le lit/écrit pour les modèles LARP AMD ; aucun bindings.ini dans le paquet LarpCity et le binaire ne cite pas ce fichier. |
| dittosr.ini | dossier dittosr externe | composant DittoSR non livré | Mentionné par settings.ini et FRAME-GENERATION.md ; non installé ici. |
| OptiScaler.ini | bin/ | outil tiers non livré | Documenté dans FRAME-GENERATION.md pour une installation manuelle OptiScaler + MFG Unlocker. |

Le binaire larp.exe ne contient aucune occurrence de launcher.ini, user.ps1, user.env, bindings.ini ou settings.xml. Il cite options.ini uniquement dans des messages d’aide/erreur du lancement, pas comme fichier lu directement : le passage options.ini → moteur se fait par variables d’environnement et arguments dans bin/launch.ps1.

## 4. Lancement, scripts et précédence

### 4.1 Scripts

- configure.cmd appelle bin/configure.ps1. Celui-ci vérifie la présence de game_scarlett_master.exe puis écrit le chemin résolu dans game-dir.txt en UTF-8 (bin/configure.ps1:10-19).
- series-x.cmd appelle bin/launch.ps1 sans option ; series-s.cmd l’appelle avec -SeriesS (les deux .cmd, ligne 2).
- launch.ps1 construit :
  - toujours : larp.exe run "<game_scarlett_master.exe>" --execute -- <arguments du titre> ;
  - pour Series S : --console series-s ; pour Series X : aucun --console, le moteur prend alors son choix du menu F10 ou Series X par défaut ;
  - si stream_budget != default : --stream-budget <valeur> avant -- ;
  - sauf avec -Intro : -skipToIIS après --. Les .cmd n’exposent -Intro qu’en argument PowerShell direct.
- Avant de lancer, launch.ps1 supprime toutes les variables d’environnement LARP_* héritées du shell (ligne 44), crée cache, data et logs, se place à la racine et redirige stdout/stderr vers logs/play.log. Le fichier play.log est donc réécrit à chaque lancement ; play.log.err est fusionné puis supprimé (lignes 58-60,112-117).
- Variables fixes posées par launch.ps1 (lignes 45-53) : LARP_CACHE_DIR=<racine>/cache ; LARP_DATA_DIR=<racine>/data ; LARP_FRAME_RATE=<frame_rate> ; LARP_DLSS_PATH=<bin>/dlss ; LARP_FSR_PATH=<bin>/fsr ; LARP_DS_TRIGGERS=1 ; LARP_PROMPTS=auto ; LARP_TRAINER=1. LARP_FSR_FG_VERSION n’est posée que si fsr_fg_version != default.
- LARP_MFG_UNLOCKER et LARP_HDR sont présents en commentaire seulement dans launch.ps1:54-56. LARP_CORES n’est plus posé par défaut ; README.txt:80-86 explique comment remettre l’ancien comportement CCD via LARP_CORES=ccd dans user.ps1 ou launch.ps1. Le README recommande encore de modifier launch.ps1, alors que son propre en-tête et user.example.ps1 recommandent user.ps1 pour ne pas perdre la modification à la mise à jour.
- user.env est lu après les valeurs fixes : lignes NAME=value, commentaires # ou ; en début de ligne, guillemets simples/doubles retirés autour de la valeur, NAME= vide retire la variable. Une erreur est signalée sans empêcher le démarrage (launch.ps1:67-89).
- user.ps1 est ensuite dot-sourcé ; il peut modifier les variables ou les valeurs du tableau $opt (par exemple $opt['stream_budget']='3000' avant la construction des arguments) et un échec est signalé sans bloquer le démarrage (launch.ps1:90-100 ; user.example.ps1:29-31).
- update-from-old-folder.ps1 migre data, cache, game-dir.txt, controls.ini, user.ps1/user.env, options.ini et éventuellement mods/mfg. data est copié et l’ancien data du nouveau paquet est conservé sous data.before-update-YYYYMMDD-HHMMSS ; le cache est déplacé ou copié ; un options.ini contenant une clé inconnue du nouveau lanceur est conservé comme options.old.ini (lignes 140-218).
- 2b-Optional-Defender-Exclusion-RunAsAdmin.bat agit sur cache/pipelines ou sur LARP_PIPELINE_CACHE_DIR si la variable existe (lignes 6-7,24-44). Il ne modifie pas le moteur ; il ajoute ou retire une exclusion Defender pour ce dossier.

### 4.2 Précédence

1. Le shell est nettoyé des LARP_* par launch.ps1.
2. Les valeurs du lanceur et d’options.ini sont posées.
3. user.env surcharge, puis user.ps1 surcharge.
4. Le moteur applique ses priorités propres : les commentaires de settings.ini indiquent qu’une variable d’environnement nommée pour une option l’emporte sur settings.ini ; --console cité dans le binaire l’emporte sur le choix du menu ; --stream-budget l’emporte sur le budget de console. Les commentaires de settings.ini indiquent aussi que la variable LARP_* équivalente gagne sur la clé correspondante.
5. Dans settings.ini, « default » laisse la valeur du titre (ou de la couche pour certaines options de couche) ; le menu F10 réécrit settings.ini immédiatement pour les options qu’il expose.

La précédence exacte entre une option de settings.ini et un appel CLI n’est écrite que pour les cas ci-dessus ; les autres combinaisons n’ont pas été testées.

## 5. options.ini — contrat du lanceur

Format : lignes clé = valeur, commentaire introduit par ; ou #, clés et valeurs passées en minuscules par launch.ps1:24-30. Une clé inconnue est ignorée avec avertissement, pas rejetée. Défaut interne de launch.ps1 : frame_rate=60, stream_budget=default, fsr_fg_version=default.

| Clé | Type / validation | Défaut lanceur | Valeur d’exemple | Traduction | Support SixLauncher |
|---|---|---|---|---|---|
| frame_rate | entier strict, choix 30, 40, 60 (launch.ps1:33-35) | 60 si absent | 60 | LARP_FRAME_RATE, qui prime sur le plafond du menu F10 selon options.ini:3-5 | Exposé et écrit sous la clé UI rate pour LarpCity |
| stream_budget | default ou entier positif de 1 à 9999999 par regex (launch.ps1:36-38) | default | default | --stream-budget N seulement si non default | Non exposé |
| fsr_fg_version | default ou version numérique 1 à 3 composantes (launch.ps1:39-41) | default | default | LARP_FSR_FG_VERSION seulement si non default | Exposé (default, 3.1, 4.0), écrit dans options.ini |

Le commentaire d’options.ini rappelle que le titre vise 30 i/s par défaut et que frame_rate du lanceur l’emporte. Le budget de streaming est présenté comme un plafond à baisser pour une carte dont la mémoire sature : 6236 Mo en Series X, 3977 Mo en Series S ; une valeur supérieure ou égale au budget natif ne change rien. Le moteur peut aussi choisir un budget automatique inférieur selon la mémoire de la carte (chaîne d’aide du binaire sur --stream-budget et --card-budget).

## 6. Réglages du moteur dans data/<profil>/settings.ini

Format INI UTF-8 avec commentaires ; les valeurs admises et les moments d’application ci-dessous viennent des commentaires du fichier installé. « Immédiat » signifie « Takes effect at once » ; « ressources » précise que le titre recrée ses ressources de rendu ; « redémarrage » signifie « Takes effect at the next start ». Les clés et valeurs inconnues sont signalées dans le journal et ignorées (settings.ini:1-8).

### 6.1 [picture] — 34 clés

| Clé | Valeurs admises | Exemple actif | Application / dépendance | Variable prioritaire |
|---|---|---|---|---|
| language | default, en, de, fr, pl, tr, zh-CN, zh-TW, es, pt-BR, ru, it | default | Immédiat | LARP_LANGUAGE |
| resolution | default, 3840x2160, 5120x1440, 3440x1440, 3840x1200, 2560x1440, 1920x1080, 1664x936, 1280x720 | 2560x1440 | Redémarrage (fenêtre/back buffers) | LARP_RESOLUTION |
| frame_rate | default, 30, 40, 60, 120, 240 | default | Immédiat | LARP_FRAME_RATE |
| upscaler | default, off, dlss, fsr, dittosr | default | Immédiat, ressources | LARP_UPSCALER ; DittoSR dépend de son dossier/chemin LARP_DITTOSR_PATH |
| upscaler_mode | default, native, ultra quality, quality, balanced, performance, ultra performance | quality | Immédiat, ressources | LARP_UPSCALER_SCALE |
| upscaler_sharpening | default, off, 0.1 à 1 par pas de 0.1 | default | Immédiat | LARP_SHARPENING |
| hud_placement | default, centered, screen edges | default | Immédiat ; expérimental ultrawide | LARP_HUD_PLACEMENT |
| hud_scale | default, 50%, 75%, 100%, 125%, 150% | default | Immédiat ; expérimental | LARP_HUD_SCALE |
| exposure | default, -2.0 à +2.0 par pas listés (0.25 jusqu’à 1, puis 0.5/1) | default | Immédiat | LARP_EXPOSURE |
| hdr | default, off, on | default | Redémarrage ; nécessite affichage Windows en HDR | LARP_HDR |
| hdr_paper_white | default, 80, 100, 120, 150, 203, 250, 300, 400, 500 | default | Immédiat ; nits des zones SDR | LARP_HDR_PAPER_WHITE |
| hdr_peak_nits | default, 400, 600, 800, 1000, 1500, 2000, 4000 | default | Redémarrage | LARP_HDR_MAX_NITS |
| frame_generation | default, off, 2x, 3x, 4x, 5x, 6x | 2x | Immédiat ; nécessite DLSS, FSR ou DittoSR comme upscaler ; FSR et DittoSR ne produisent qu’une image intermédiaire (2x) | LARP_FRAME_GENERATION |
| frame_generator | default, dlss, fsr, mvfg, ditto | fsr | Immédiat ; DLSS/NGX, FSR, MVFG, DittoSR ou chemin propre de la couche | LARP_FRAME_GENERATOR |
| reflex | default, off, on, boost | default | Immédiat ; NVIDIA | LARP_REFLEX |
| antilag2 | default, off, on | on | Immédiat ; AMD ; désactivé de fait pendant la génération d’images | LARP_ANTILAG2 |
| texture_detail | default, full, 1 level down, 2 levels down | default | Immédiat | LARP_TEXTURE_DETAIL |
| nvapi_cvv | default, off, on | default | Redémarrage ; NVIDIA, BAR1 > 256 Mio, conditions GPU/Windows précisées dans le commentaire | LARP_CVV |
| first_person | default, off, on | off | Immédiat ; build de jeu 1.0.2.1 seulement ; F7 bascule aussi | LARP_FIRST_PERSON |
| fov_third_on_foot | default, 80 à 120 par pas de 5 | default | Immédiat ; build 1.0.2.1 | aucune variable citée |
| fov_third_vehicle | idem | default | Immédiat ; build 1.0.2.1 | aucune |
| fov_first_on_foot | idem | default | Immédiat ; build 1.0.2.1 | aucune |
| fov_first_vehicle | idem | default | Immédiat ; build 1.0.2.1 | aucune |
| vignette | default, off, on | default | Immédiat ; build 1.0.2.1 | aucune |
| film_grain | default, off, on | default | Immédiat ; expérimental non confirmé en jeu ; build 1.0.2.1 | aucune |
| lens_flares | default, off, on | default | Immédiat ; expérimental non confirmé en jeu ; build 1.0.2.1 | aucune |
| weather_fix | default, off, on | default | Redémarrage ; build 1.0.2.1 | LARP_WEATHER_FIX |
| scaling_mode | default, 1/1, 1/2, 2/3, 3/4, 4/5, 5/6, 7/8, 9/10, 11/12, 14/15, 29/30 | default | Immédiat, ressources | aucune |
| taa | default, 0, 1, 2 | default | Immédiat, ressources | aucune |
| motion_blur | default, off, on | default | Immédiat, ressources | aucune |
| motion_blur_limit | default, 4, 8, 12, 16, 24, 32 | default | Immédiat ; défaut du titre 16 | aucune |
| motion_blur_scale | default, 0.25, 0.5, 0.75, 1, 1.5, 2 | default | Immédiat ; défaut du titre 1 | aucune |
| gamma | default ou 0 à 30 | default | Immédiat ; défaut du titre 15 (gamma 2,4) | aucune |
| sync_interval | default, 1, 2, 3, 4 | default | Immédiat, ressources ; règle la cadence seulement si le plafond vaut 0 | aucune |

### 6.2 [untested] — 81 clés

Le fichier les classe explicitement « Untested : settings the title reads whose effect on this host is not known ». Sauf indication contraire, elles prennent effet immédiatement selon le commentaire. Les valeurs « qualité » sont Q = low, medium, high, ultra ; « interrupteur » = off, on ; « niveau » = 0, 1, 2, 3. Toutes ont pour exemple actif default et aucune variable d’environnement n’y est citée.

| Clé | Valeurs admises | Remarque / application |
|---|---|---|
| desired_fps | default, 30, 40, 60 | Immédiat ; aucun lecteur trouvé par l’auteur |
| directional_shadow_quality | default + Q | Immédiat, ressources |
| global_illumination_quality | default + Q | Immédiat, ressources |
| graphics_quality_preset | default, 0, 1, 2, 3 | Immédiat ; aucun lecteur trouvé |
| lighting_quality | default + Q | Immédiat |
| local_shadow_quality | default + Q | Immédiat, ressources |
| mirror_quality | default + Q | Immédiat, ressources |
| particle_quality | default + Q | Immédiat |
| reflection_quality | default + Q | Immédiat, ressources |
| subsurface_scatter_quality | default + Q | Immédiat, ressources |
| tessellation | default + Q | Immédiat |
| texture_quality | default + Q | Immédiat ; aucun lecteur trouvé |
| volumetrics_quality | default + Q | Immédiat |
| water_quality | default + Q | Immédiat |
| async_compute_enabled | default, off, on | Immédiat |
| alpha_transmission | default + Q | Immédiat |
| bvh_quality | default + Q | Immédiat |
| damage_models_enabled | default, off, on | Immédiat |
| decal_quality | default + Q | Immédiat |
| decoration_texture_shift | default, 0, 1, 2, 3 | Immédiat, ressources |
| deepsurface_quality | default + Q | Immédiat, ressources |
| directional_screen_space_shadow_quality | default, 0, 1, 2, 3 | Immédiat |
| fur_display_quality | default + Q | Immédiat |
| grass_lod | default, 0.25, 0.5, 0.75, 1, 1.5, 2, 4 | Immédiat |
| hair_gpu_memory_budget | default + Q | Immédiat |
| hair_simulation_quality | default + Q | Immédiat |
| object_detail_distance | default, 0.25, 0.5, 0.75, 1, 1.5, 2, 4 | Immédiat |
| texture_distance_all | default, 0.25, 0.5, 0.75, 1, 1.5, 2, 4 | Immédiat |
| texture_distance_high_mat | default, 0.0625, 0.125, 0.1875, 0.25, 0.375, 0.5, 1 | Immédiat |
| texture_distance_medium_mat | default, 0.125, 0.25, 0.375, 0.5, 0.75, 1, 2 | Immédiat |
| texture_distance_low_mat | default, 0.25, 0.5, 0.75, 1, 1.5, 2, 4 | Immédiat |
| texture_distance_buildings | idem texture_distance_low_mat | Immédiat |
| texture_distance_objects | idem texture_distance_low_mat | Immédiat |
| texture_distance_hd_models | idem texture_distance_low_mat | Immédiat |
| texture_distance_lone_hd | idem texture_distance_low_mat | Immédiat |
| texture_distance_distant | default, 0.5, 1, 1.5, 2, 3, 4, 8 | Immédiat |
| texture_distance_far_1 | default, 1, 2, 3, 4, 6, 8, 16 | Immédiat |
| texture_distance_far_2 | default, 2, 4, 6, 8, 12, 16, 32 | Immédiat |
| texture_distance_far_3 | default, 4, 8, 12, 16, 24, 32, 64 | Immédiat |
| texture_distance_far_4 | default, 8, 16, 24, 32, 48, 64, 128 | Immédiat |
| small_cull_threshold | default, 0, 0.5, 1, 2, 4 | Immédiat |
| texture_upgrades_a_frame | default, 1, 2, 5, 10, 20, 40 | Immédiat |
| texture_streaming_quality | default + Q | Immédiat |
| lens_flares_screen_res_div_exponent | default ou 0 à 4 | Immédiat |
| people_texture_limit | default + Q | Immédiat |
| people_props_texture_limit | default + Q | Immédiat |
| pom_quality | default + Q | Immédiat |
| rt_directional_shadows | default + Q | Immédiat |
| rt_local_shadows | default + Q | Redémarrage (le titre lit la valeur mais ne redessine qu’après recréation des ressources) |
| rt_lod_light_shadows | default, off, on | Immédiat |
| rt_dynamic_shadows | default, off, on | Immédiat |
| shadow_alpha_shadow_quality | default + Q | Immédiat |
| shadow_alpha_tinted_shadows | default, off, on | Immédiat |
| shadow_grass_shadows | default + Q | Immédiat |
| shadow_long_shadows | default, off, on | Immédiat |
| shadow_particle_shadows | default, off, on | Immédiat |
| shadow_soft_shadows | default + Q | Immédiat, ressources |
| sharpen_intensity | default, 0, 0.25, 0.5, 0.75, 1, 1.25, 1.5, 2 | Immédiat ; aucun lecteur trouvé |
| ssro_sample_count | default, 1, 2, 4, 8 | Immédiat |
| transfer_queues_enabled | default, off, on | Immédiat |
| tree_quality | default + Q | Immédiat |
| tree_tessellation_enabled | default, off, on | Immédiat |
| imposter_quality | default + Q | Immédiat |
| vehicle_lod_bias | default, -1, -0.5, 0, 0.5, 1 | Immédiat |
| vehicle_texture_limit | default + Q | Immédiat |
| vehicle_hd_count | default, 0, 1, 2, 3, 4, 6, 8 | Immédiat |
| volumetrics_lighting_quality | default + Q | Immédiat, ressources |
| volumetrics_raymarch_resolution_unclamped | default, off, on | Immédiat, ressources |
| water_lighting_quality | default + Q | Immédiat, ressources |
| water_reflection_res_x | default, 256, 512, 1024, 2048 | Immédiat |
| water_reflection_res_y | default, 128, 256, 512, 1024 | Immédiat |
| water_reflection_ssr | default, off, on | Immédiat |
| water_simulation_quality | default + Q | Immédiat, ressources |
| water_surface_wave_sim_quality | default + Q | Immédiat |
| water_tessellation_quality | default + Q | Immédiat |
| weapon_texture_limit | default + Q | Immédiat |
| world_height_shadow_quality | default, 0, 1, 2, 3 | Immédiat |
| map_msaa | default, off, on | Immédiat |
| vrs_enabled | default, off, on | Immédiat |
| timecycle_quality | default + Q | Immédiat |
| texture_level_bias | default, -2, -1, -0.5, 0, 0.5, 1 | Immédiat |

### 6.3 [layer] — 2 clés

| Clé | Valeurs | Exemple | Application | Priorité |
|---|---|---|---|---|
| pipeline_cache_dir | default ou chemin de dossier ; un chemin contenant ; ou # ne peut pas être écrit dans l’INI | default | Redémarrage ; remplace le sous-dossier pipelines du cache | LARP_PIPELINE_CACHE_DIR, qui accepte tout chemin |
| keep_graphics_pipelines | default (off), off, on | default | Redémarrage ; résidence des pipelines graphiques en RAM système ; recommandé seulement à partir de 64 Go de RAM et avec marge de commit | LARP_KEEP_GRAPHICS_PIPELINES |

### 6.4 Interprétation du fichier d’exemple

Le journal play.log:35 dit qu’au démarrage 5 options sur 115 étaient modifiées (version antérieure du fichier) : resolution=2560x1440, upscaler_mode=quality, frame_generation=2x, frame_generator=fsr, antilag2=on ; frame_rate=60 y était forcé par LARP_FRAME_RATE. Le fichier actuellement lu comporte 117 clés et six valeurs non default (les cinq précédentes plus first_person=off). Cette différence de comptage entre le journal et le fichier actuel n’est pas expliquée par les seuls fichiers statiques ; elle peut refléter une évolution du template entre l’exécution et l’inventaire. Le journal montre aussi que le titre natif était à 3840x2160/30 avant surcharge par la couche.

## 7. controls.ini — clavier, souris, manette

Le format est clé = valeur sans section. Les chemins de recherche observés dans play.log et dans le binaire sont : racine du paquet/controls.ini, data/<profil>/controls.ini, bin/controls.ini ; LARP_CONTROLS_INI désigne un chemin complet prioritaire. En l’absence de fichier, le moteur utilise les affectations par défaut, profile classic (play.log indique binds=25, profile="classic"). Les profils cités par controls.example.ini:5 et les chaînes du binaire sont classic, modern, custom.

Valeurs de touches : noms symboliques séparés par des virgules (exemple W, UP ; Q, MOUSE3 ; R, MOUSE5), Mouse1 à Mouse5, none pour désaffecter. Plusieurs touches peuvent viser une même action. Les touches du pavé numérique de l’exemple utilisent NUM0..NUM9, NUMADD, NUMSUBTRACT ; elles sont reconnues par le moteur mais refusées par le validateur historique de SixLauncher (BindingKey dans LarpPackage.cs:54-56). Les commentaires signalent qu’une touche déjà utilisée par le D-pad peut déclencher deux actions, que Mouse1 à Mouse5 sont réservables, et que certains libellés d’actions correspondent aux boutons de manette.

### 7.1 Paramètres actifs de l’exemple

| Paramètre | Valeur d’exemple / défaut | Type et choix |
|---|---|---|
| profile | classic | classic, modern, custom |
| sensitivity | 1.0 | réel ; 1 = référence |
| invert_y | 0 | booléen 0/1 ; variable LARP_MOUSE_INVERT_Y |
| wheel_invert | 0 | booléen 0/1 ; variable LARP_WHEEL_SCROLL_INVERT |
| vehicle_auto_center | 1 | 0 = pas de recentrage, 1 = comportement du jeu ; variable LARP_VEHICLE_AUTO_CENTER ; F8 décrit par le journal |
| keyboard_driving | 1 | 1 = direction clavier active en véhicule ; 0 = désactivée ; variable LARP_KEYBOARD_DRIVING |
| move_up, move_down, move_left, move_right | W, S, A, D | Stick gauche ; alternatives séparées par virgules |
| sprint, confirm, jump, reload, cancel | SPACE, ENTER, B, CTRL, BACKSPACE | Actions |
| enter_vehicle, interact, weapon_wheel, cover, crouch | F,E / none / TAB / Q,MOUSE3 / SHIFT | Actions ; Tab + clic molette change de panneau d’inventaire |
| look_behind, focus, view, menu, pause, map | C / CAPSLOCK / V,M / ESC / P / none | Actions |
| right_stick_mouse, handbrake | ALT / SPACE | Stick droit à la souris ; frein à main |
| aim_key, shoot_key | Z, X | Gâchettes ; LMB/RMB servent aussi de tir/visée ou d’accélérateur/frein selon le commentaire |
| dpad_up, dpad_down, dpad_left, dpad_right | UP,T / DOWN / LEFT / RIGHT | Croix directionnelle |
| horn, radio_wheel, headlights | G / Q / H | Extra au volant, remplace l’action à pied de la touche |
| walk | G | Marche lente, voir aussi LARP_WALK_KEY/LARP_WALK_SCALE |
| left_stick_drag, right_stick_drag | MOUSE4 / R,MOUSE5 | Résolution de puzzles à la souris, stick maintenu |

### 7.2 Clés optionnelles commentées dans l’exemple

| Clé | Défaut documenté | Domaine / variable |
|---|---|---|
| walk_scale | 0.4 | Facteur de marche lente ; LARP_WALK_SCALE |
| lmb_melee | 0 | Clic gauche = coup à mains nues ; LARP_LMB_MELEE |
| ads_sensitivity | 1.0, bornes 0.1 à 2.0 | Sensibilité en visée ; LARP_ADS_SENS |
| stick_drag_range | 400, bornes 50 à 5000 | Course souris pour stick plein ; LARP_STICK_DRAG_RANGE |
| flight_mouse | 0 | Souris pilote l’appareil ; LARP_FLIGHT_MOUSE |
| flight_throttle_up | NUMADD | Gaz en siège pilote |
| flight_throttle_down | NUMSUBTRACT | Frein en siège pilote |
| flight_yaw_left | Q, NUM7 | Lacet gauche |
| flight_yaw_right | E, NUM9 | Lacet droit |
| flight_pitch_down | W, NUM8 | Tangage vers le bas |
| flight_pitch_up | S, NUM5 | Tangage vers le haut |
| flight_roll_left | A, NUM4 | Roulis gauche |
| flight_roll_right | D, NUM6 | Roulis droit |
| flight_fire, flight_gear | SPACE,NUM0 / G | Tir aérien, train |
| walk | G | Marche lente, déjà actif dans l’exemple |

Le binaire contient aussi des variables de mappage avancé non documentées dans controls.example.ini : LARP_MAP_MOUSE, LARP_MAP_DRAG_SENS, LARP_MAP_DRAG_INVERT, LARP_MAP_WHEEL_INVERT et LARP_WALK_KEY. Leurs valeurs par défaut exactes n’ont pas été démontrées sans exécution.

## 8. menu_style.ini et état graphique natif du titre

### 8.1 data/<profil>/menu_style.ini

| Clé | Valeur de l’exemple | Valeurs / rôle établi | Incertitude |
|---|---|---|---|
| display_mode | borderless | windowed ou borderless (chaînes et libellés F10) ; Alt+Entrée bascule aussi le mode | Le défaut d’un fichier absent et l’écriture exacte par F10 n’ont pas été tracés |
| recommend_prompt | done | marqueur d’état après affichage de la recommandation ; seule valeur observée done | Liste complète des valeurs et défaut non établis |

Ce fichier n’est ni commenté par le paquet ni géré par SixLauncher. Le journal montre que des bascules Alt+Entrée ont écrit display_mode dans cet état de menu.

### 8.2 data/<profil>/storage/settings/settings.xml

Fichier natif XML/RAGE, UTF-8 avec BOM, racine rage__fwSystemSettingsCollection, versionMajor=6 et versionMinor=0 dans chaque sous-système. Ce n’est pas le même espace que settings.ini : le journal montre que la couche superpose à l’exécution ses valeurs (par exemple résolution 2560x1440 et 60 i/s) aux valeurs natives du titre, tout en laissant settings.xml sur 3840x2160/30 dans l’exemple. SixLauncher ne le lit ni ne l’écrit et ne l’inclut pas dans son ZIP de logs.

Groupes et balises présents dans l’exemple :

- graphics : versionMajor, versionMinor, hdr=false, hdrIntensity=50, hdrPeakBrightnessUIDefaultNits=600, hdrPeakBrightnessGameDefaultNits=1000, hdrPeakBrightnessManuallyChanged=false, hdrPeakBrightness=1000, hdrBlackLevels=50, hdrFilmicMode=true, gamma=25, anisotropicFiltering=0, desiredFPS=30, fsrQuality=2, graphicsQualityPreset=0.
- advancedGraphics : versionMajor/Minor ; asyncComputeEnabled=true ; damageModelsEnabled=true ; decorationResolutionShift=0 ; directionalScreenSpaceShadowQuality=0 ; fsrSharpen=0.2 ; grassLod=1 ; lodScale=1 ; texLodScale_Global=1 ; texLodScale_Mat_High=0.25 ; texLodScale_Mat_Med=0.5 ; texLodScale_Mat_Low=1 ; texLodScale_Buildings=1 ; texLodScale_Objects=1 ; texLodScale_HD=1 ; texLodScale_OrphanHD=1 ; texLodScale_LOD=2 ; texLodScale_SLOD1=4 ; texLodScale_SLOD2=8 ; texLodScale_SLOD3=16 ; texLodScale_SLOD4=32 ; smallCullThreshold=1 ; maxTexUpgradesPerFrame=5 ; lensFlaresScreenResDivExponent=2 ; motionBlur=true ; motionBlurLimit=16 ; motionBlurScale=1 ; rtLODLightShadows=false ; rtDynamicShadows=true ; shadowAlphaTintedShadows=true ; shadowLongShadows=false ; shadowParticleShadows=true ; sharpenEnabled=true ; sharpenIntensity=1 ; ssroSampleCount=2 ; transferQueuesEnabled=true ; treeTessellationEnabled=false ; vehicleLodBias=0 ; vehicleHDCount=2 ; volumetricsRaymarchResolutionUnclamped=false ; waterReflectionResX=512 ; waterReflectionResY=256 ; waterReflectionSSR=true ; worldHeightShadowQuality=0 ; mapMSAA=false ; vrsEnabled=false ; manualMipBias=0.
- video : versionMajor/Minor ; uiOverlay=true ; uiResolution 3840×2160 ; adapterIndex=0 ; outputIndex=0 ; refreshRate 60/1 ; resolutionFullscreen 1920×1080 ; tripleBuffered=false ; frameRateLimit=60 ; vSync=2.
- videoCardDescription : valeur d’exemple masquée (description matérielle/console).
- ai, audio, population, physics : versionMajor/Minor ; audio contient aussi lowFrequencySoundUpdate=false.

Les bornes et valeurs par défaut de ce schéma natif ne sont pas documentées dans le paquet : les valeurs ci-dessus sont celles de l’exemple, pas un catalogue normatif.

## 9. Variables d’environnement et commutateurs

### 9.1 Variables publiques ou directement documentées par le paquet

| Variable | Valeurs / type | Effet, source et défaut |
|---|---|---|
| LARP_CACHE_DIR | chemin | Cache ; posée à <paquet>/cache par launch.ps1 |
| LARP_DATA_DIR | chemin | Données ; posée à <paquet>/data |
| LARP_GAME_DIR | chemin | Localisation du titre et de MicrosoftGame.config/TitleId pour les commandes du binaire ; non posée par launch.ps1 |
| LARP_FRAME_RATE | 30,40,60 (le moteur accepte aussi 120,240 dans settings.ini) | Cadence cible ; posée depuis options.ini |
| LARP_DLSS_PATH | chemin | Dossier des DLL DLSS ; défaut bin/dlss |
| LARP_FSR_PATH | chemin | Dossier des DLL FSR ; défaut bin/fsr |
| LARP_DITTOSR_PATH | chemin | Dossier DittoSR, absent du paquet |
| LARP_FSR_FG_VERSION | default ou 3.1/4.0 etc. | Version de génération FSR ; le lanceur ne pose la variable que si options.ini n’est pas default |
| LARP_HDR | 0/1 (on/off) | Sortie HDR10 ; prochain démarrage |
| LARP_MFG_UNLOCKER | 0/1 | 0 interdit l’unlocker détecté ; 1 l’active ; auto-détection par ressource de version dans les DLL/fichiers nommés mfg, modifiée en rc.4 |
| LARP_MFG_UNLOCKER_DLL | chemin | DLL MFG Unlocker explicite |
| LARP_FG_BACKEND | ngx ou streamline | Force le backend de génération ; en rc.4 Streamline est sélectionné automatiquement si OptiScaler répond à DLSS-G |
| LARP_CORES | free/fast/ccd (autres valeurs non confirmées) | Placement des threads ; README recommande ccd pour revenir au comportement à deux CCD ; free est visible dans les journaux du binaire |
| LARP_PROMPTS | auto, keys, playstation, xbox | Style des invites ; lanceur pose auto |
| LARP_DS_TRIGGERS | booléen | Effets adaptatifs DualSense ; lanceur pose 1 |
| LARP_TRAINER | booléen | Formateur/entraînement de la couche ; lanceur pose 1 ; effet détaillé non documenté dans le paquet |
| LARP_PACK_COPIES | 0/1 | Exemple user.example.ps1:37 ; signification non explicitée dans le paquet |
| LARP_LANGUAGE | code langue | Prime sur picture.language |
| LARP_RESOLUTION | résolution liste picture.resolution | Prime sur picture.resolution |
| LARP_UPSCALER | default/off/dlss/fsr/dittosr | Prime sur picture.upscaler |
| LARP_UPSCALER_SCALE | choix de upscaler_mode | Prime sur picture.upscaler_mode |
| LARP_SHARPENING | choix de upscaler_sharpening | Prime sur la netteté |
| LARP_HUD_PLACEMENT, LARP_HUD_SCALE | choix des clés homonymes | Prime sur HUD |
| LARP_EXPOSURE | choix de exposure | Prime sur exposition |
| LARP_HDR_PAPER_WHITE, LARP_HDR_MAX_NITS | choix des clés homonymes | Priment sur HDR papier/blanc et pic ; le binaire contient aussi l’ancien nom DARNER_HDR_MAX_NITS |
| LARP_FRAME_GENERATION, LARP_FRAME_GENERATOR | choix des clés homonymes | Priment sur génération/générateur |
| LARP_REFLEX, LARP_ANTILAG2 | choix des clés homonymes | Priment sur réduction de latence |
| LARP_TEXTURE_DETAIL, LARP_CVV | choix des clés homonymes | Priment sur détail/VRAM CVV |
| LARP_FIRST_PERSON, LARP_WEATHER_FIX | choix des clés homonymes | Priment sur première personne/météo |
| LARP_PIPELINE_CACHE_DIR | chemin | Remplace [layer] pipeline_cache_dir ; accepte ; et # |
| LARP_KEEP_GRAPHICS_PIPELINES | booléen/choix | Remplace [layer] keep_graphics_pipelines |
| LARP_DISPLAY_MODE | windowed, borderless | Mode fenêtré/sans bordure ; variable du menu look |
| LARP_STRETCH | booléen | Étire le cadre au lieu de conserver le rapport ; menu look |
| LARP_PERF_OVERLAY | booléen/choix | Superposition F9 ; menu look |
| LARP_NO_ADVISOR | booléen | Désactive les conseils ; menu look |
| LARP_PANEL_CORNER | top-left/top-right/bottom-left/bottom-right | Coin du panneau de performance |
| LARP_PANEL_OPACITY, LARP_PANEL_SCALE, LARP_PANEL_SMALL_DETAIL, LARP_PANEL_COLOR | valeurs numériques/listes du menu look | Apparence du panneau ; couleurs observées : black, plum, graphite, navy, petrol, forest, wine, violet, brown, midnight ; bornes exactes non toutes établies |
| LARP_DS_HAPTICS, LARP_DS_LIGHTBAR, LARP_DS_TRIGGER_STRENGTH, LARP_DS_TRIGGER_RUMBLE, LARP_DS_TOUCHPAD, LARP_DUALSENSE | valeurs propres au menu manette | Haptique USB, barre lumineuse, force des gâchettes, tactile, émulation DualSense ; listes complètes non toutes documentées |
| LARP_HAPTICS_GAIN_DB, LARP_HAPTICS_LOG, LARP_PAD_EFFECTS_LOG | nombre / booléen | Gain en dB, journalisation haptique/effets ; gain 8.0 visible dans play.log |
| LARP_CONTROLS | choix du menu | Active/désactive ou choisit le dispositif de contrôle ; valeurs exactes non toutes établies |
| LARP_CONTROLS_INI | chemin complet | Force le fichier controls.ini |
| LARP_MOUSE_SENS, LARP_MOUSE_INVERT_Y, LARP_WHEEL_SCROLL_INVERT, LARP_VEHICLE_AUTO_CENTER, LARP_KEYBOARD_DRIVING | voir controls.ini | Surcharges des réglages de souris/conduite |
| LARP_MOUSE_CAMERA | direct (valeur observée), autres non confirmées | Mode de caméra souris |
| LARP_ADS_SENS, LARP_WALK_SCALE, LARP_WALK_KEY, LARP_STICK_DRAG_RANGE, LARP_LMB_MELEE, LARP_FLIGHT_MOUSE | voir controls.example.ini | Surcharges des extras clavier/souris |
| LARP_MAP_MOUSE, LARP_MAP_DRAG_SENS, LARP_MAP_DRAG_INVERT, LARP_MAP_WHEEL_INVERT | nombres/booléens | Mappemonde à la souris ; détectés dans le binaire et les journaux, non détaillés dans l’exemple |

### 9.2 Autres commutateurs présents dans le binaire, sans documentation utilisateur

Le binaire contient de nombreux interrupteurs expérimentaux, de diagnostic ou internes. Le relevé ci-dessous recense les noms récurrents ou présents dans un message du binaire, hors variables déjà documentées en 9.1. Le paquet ne garantit ni leur stabilité, ni leurs valeurs, ni leur effet. Ne pas les exposer dans SixLauncher sans validation en jeu.

    Diagnostic/journal : LARP_LOG, LARP_DLSS_LOG, LARP_STACKS_AT_KILL, LARP_TITLE_WATCHDOG,
      LARP_SESSION_WATCH, LARP_CARD_TIMES, LARP_GPU_TIMING, LARP_NOTE_BUFFERS, LARP_SHADER_NAMES,
      LARP_NAME_OBJECTS, LARP_EMIT_DUMP, LARP_PIX, LARP_PIX_MARKERS, LARP_PRELOAD, LARP_PRELOAD_CPU,
      LARP_PRELOAD_THREADS, LARP_PRELOAD_FLUSH_S, LARP_CAPTURE, LARP_CAPTURE_FRAMES,
      LARP_CAPTURE_WORLD, LARP_CAPTURE_WORLD_EVERY, LARP_WARM_BAD, LARP_WARM_MANIFEST,
      LARP_KEPT_CHECK, LARP_RELAUNCHED_FROM.
    D3D12/GPU/cache : LARP_D3D12_DEBUG, LARP_D3D12_DRED, LARP_D3D12_GBV, LARP_DXIL,
      LARP_ALLOW_NO_RT, LARP_NVIDIA_SHADOW_REPLACE, LARP_BVH_FENCES, LARP_RT_POSITIONS_MB,
      LARP_RT_WHOLE, LARP_HEAP_FIRST_LANE, LARP_FAST_HEAP_TABLES, LARP_HOST_FLOAT,
      LARP_HOST_MAX_WAVE, LARP_HOST_NAME, LARP_HOST_NVIDIA, LARP_HOST_RAM_FLOOR_MB,
      LARP_HOST_WAVE, LARP_TITLE_MEMORY, LARP_MEMORY_ORPHANS, LARP_WORKER_STACK_MB,
      LARP_WAIT_SPIN_US, LARP_ONE_QUEUE, LARP_OWNED_SLAB, LARP_RESIDENCY_ALIAS_POOL,
      LARP_RESIDENCY_PRIORITY, LARP_VIEW_HEAP, LARP_VIEW_LIMIT, LARP_OWNERLESS_VIEWS,
      LARP_DESCRIPTOR_STRIPES, LARP_COPY_MEMO, LARP_DEFER_CACHED_COMPUTE, LARP_OPT_COPY_BATCH,
      LARP_OPT_FENCE_WAIT, LARP_OPT_LIST_REUSE, LARP_OPT_RELEASE_HELD,
      LARP_OPT_SKIP_UNTOUCHED_LISTS, LARP_OPT_VIEW_MIRROR, LARP_KEEP_DRAWN_PIPELINES,
      LARP_KEEP_WORLD_LOAD, LARP_PIPELINE_BLOBS, LARP_PIPELINE_BLOBS_MEMORY_MB,
      LARP_PIPELINE_HOLD_PRIORITY, LARP_PIPELINE_WAIT_MS, LARP_QUAD_PREWARM,
      LARP_QUAD_VARIANT_WAIT, LARP_SKIP_PIPELINES, LARP_COMPILER_GUARD, LARP_LEAVE_OUT,
      LARP_STALL_S, LARP_WINE_NO_SPARSE, LARP_BCPACK_OLD_BC7, LARP_DSTORAGE_CACHE_GB,
      LARP_DSTORAGE_STAGING_MB, LARP_DSTORAGE_WORKERS, LARP_SUBRENDER_WORKERS, LARP_AGILITY.
    Shaders/traduction : LARP_SHADER_REPLACE, LARP_SHADER_OPT, LARP_SHADER_SAVE,
      LARP_SHADER_LOOP_LIMIT, LARP_BYTE_VIEWS, LARP_COHERENT_VIEWS, LARP_JOIN_EDGES,
      LARP_MESH_EDGE_FLAGS, LARP_LOOP_EXIT, LARP_LOOP_REPORT, LARP_ROOT_CONSTANTS_FIRST,
      LARP_ROOT_DENY_UNUSED, LARP_NO_LIVE_QUADS, LARP_NO_MODS, LARP_DEFER_DISCARDS,
      LARP_NATIVE_OUTPUT, LARP_NATIVE_SHADERS, LARP_NATIVE_SIZE, LARP_AMD_GLASS_PREPASS.
    Images/génération : LARP_FSR_VERSION, LARP_FSR_AUTO_EXPOSURE, LARP_FSR_PRE_EXPOSURE,
      LARP_DLSS_PRESET, LARP_DLSS_JITTER, LARP_EVEN_PACING, LARP_FG_HUDLESS, LARP_FG_PACE_MADE,
      LARP_STREAMLINE_DIR, LARP_STREAMLINE_LOG, LARP_STREAMLINE_VERIFY,
      LARP_STREAMLINE_MFG_UNLOCKER_DLL, LARP_SLFG_NO_CAMERA, LARP_SL_BUFFERS, LARP_MVFG_OFF,
      LARP_REFLEX_SLEEP, LARP_DARK_TITLE.
    Démarrage/entrée/audio : LARP_SKIP_BINK, LARP_SKIP_INTRO, LARP_INPUT_SCRIPT,
      LARP_DS_TOUCHPAD, LARP_DS_TRIGGER_RUMBLE, LARP_DSP_REVERB, LARP_AUDIO_LOCK,
      LARP_XMA_PRIORITY, LARP_SDL_PATH, LARP_EXPERIMENTAL_VIRTUAL_HUD, LARP_NO_TEARING,
      LARP_BORDERLESS_COMPOSED, LARP_BORDERLESS_EXACT, LARP_DUALSENSE, LARP_DS_HAPTICS,
      LARP_DS_LIGHTBAR, LARP_DS_TRIGGER_STRENGTH, LARP_HAPTICS_GAIN_DB, LARP_HAPTICS_LOG,
      LARP_PAD_EFFECTS_LOG, LARP_ALIAS_SHARE.

Certains littéraux extraits sont accolés dans la table de chaînes du binaire (par exemple LARP_DLSS_LOG6 ou LARP_PREH3). Ils n’ont pas été retenus comme noms certains. Aucun nom non observé n’est ajouté. Les valeurs par défaut, types et bornes des interrupteurs internes n’ont pas été déduits sans code source ni exécution.
## 10. Ligne de commande du moteur

Le binaire embarque une CLI à sous-commandes. Les commandes observées dans ses chaînes d’aide sont : inspect, imports, exports, census, paths, strict, missing, lib-exports, lib, lists, shader-info, disasm, translate, validate, pipelines, run, exe, unimplemented, execute, console, stream-budget, card-budget, title-args, config, recommend, apply, zip-logs, startup-report, log, nv-profile, mb, remove. Plusieurs de ces mots sont des options ou verbes internes à une sous-commande ; la liste exacte des sous-commandes et de leurs arguments n’a pas été validée par exécution de --help.

Options et arguments dont la sémantique est écrite dans les chaînes d’aide :

| Élément | Sémantique et valeurs |
|---|---|
| run <exe> | Prépare/mappe/charge une exécutable de titre ; sans --execute s’arrête après le binding |
| --execute | Lance réellement le titre ; utilisé par launch.ps1 |
| --console <modèle> | Modèle de console vu par le titre : series-x ou series-s (aide : sans option, choix du menu sinon Series X) ; la CLI a priorité |
| --stream-budget <Mo> | Budget de mémoire streamée du titre en Mo ; ne peut que baisser ce que le modèle de console prévoit |
| --card-budget <Mo> | Budget mémoire de la carte utilisé par la couche, notamment si inférieur au budget système ; priorité au plus bas des deux |
| --title-args ... ou après -- | Arguments passés au titre ; launch.ps1 utilise -- puis -skipToIIS sauf -Intro |
| --config | Paramètre de lancement cité dans l’aide ; format exact non analysé |
| paths | Montre LARP_GAME_DIR, LARP_CACHE_DIR, LARP_DATA_DIR et vérifie chemins/profile/saves/storage ; nécessite MicrosoftGame.config pour résoudre le TitleId |
| zip-logs / log <fichier> | Archive ou inspecte les journaux ; n’a pas été exécuté ici |
| nv-profile --mb 1024 ou 2048, --remove, --exe | Règle le tas de shaders NVIDIA via profil de pilote ; nécessite administrateur et ne concerne pas la génération d’images |
| recommend [--apply] | Calcule des réglages recommandés ; --apply écrit settings.ini et menu_style.ini ; non exécuté ici |
| startup-report | Analyse les temps de démarrage du dernier play.log sans lancer le jeu |

## 11. Format des sauvegardes et stockage local

### 11.1 Arborescence observée

    data/<profil>/
      settings.ini
      menu_style.ini
      storage/
        GA<nombre>_<nombre>                 (4 fichiers dans l’exemple, enveloppe ASAV)
        settings/settings.xml
      temp/telemetrycache.dat               (2 Mio, entièrement nul dans l’exemple)
      saves/
        <slot>/
          <guid>/
            Player~<hash16hex>/v28/
              0  1  blobs  manifest
            SARC0000~<hash16hex>/v1/  0  1  manifest
            SARC0001~<hash16hex>/v1/  0  1  manifest
            SARC0002~<hash16hex>/v8/  0  1  manifest
            SARC0003~<hash16hex>/v4/  0  1  manifest
            SARC0004~<hash16hex>/v1/  0  1  manifest
            SARC0005~<hash16hex>/v1/  0  1  manifest
            SARC0006~<hash16hex>/v2/  0  1  manifest
            SARC0007~<hash16hex>/v7/  0  1  blobs  manifest
            SARC0008~<hash16hex>/v1/  0  1  manifest
            SARC0015~<hash16hex>/v1216/ 0 1 blobs manifest
            SettingsProfileSettings~<hash16hex>/v7/
              0  1  manifest

Les noms de profil, hash de conteneur et GUID exacts sont volontairement généralisés. L’exemple contient 12 conteneurs : 10 SARC, Player et SettingsProfileSettings. Les suffixes ~hash et v<N> sont bien des composants de chemin écrits par le moteur ; leur algorithme de calcul et la règle d’incrément de N ne sont pas établis par la seule lecture des fichiers. Les numéros ne sont pas contigus (v1216 notamment), ce qui interdit de déduire l’ordre chronologique du seul numéro de version.

Le binaire contient le module larp-hle/xgamesave.rs et les messages « game save: not moved to the versioned layout yet », « moved to the versioned layout », « game save: failed » et « no complete committed save version ». Cela confirme une migration vers cette disposition versionnée et l’existence d’un mécanisme de commit, mais le format de l’ancienne disposition et l’algorithme de sélection de la version complète ne sont pas visibles dans les données statiques.

### 11.2 Enveloppe ASAV des fichiers 0

Les 11 fichiers 0 observés partagent la même enveloppe de 368 octets avant les données. Champs établis par comparaison des exemples :

| Offset | Taille | Contenu observé |
|---|---|---|
| 0x000 | 4 | magie ASCII ASAV |
| 0x004 | u32 LE | version de conteneur = 2 dans tous les exemples |
| 0x008 | u32 LE | type : 1 = SARC, 2 = SettingsProfileSettings, 3 = Player, 5 = fichiers storage PHOTO |
| 0x00C | u32 LE | 1 pour les conteneurs non compressés, 3 pour les SARC compressés ; sémantique exacte du codec non établie |
| 0x010 | u32 LE | 0 pour les non compressés, 384 pour les SARC compressés ; rôle exact non établi |
| 0x014 | u32 LE | 368 (0x170), offset de début des données utiles |
| 0x018 | u32 LE | 0 pour les non compressés ; pour les SARC, taille stockée associée = taille du fichier moins 40 octets |
| 0x01C | u32 LE | taille décompressée : égale à la taille du fichier pour les non compressés ; environ 1 à 1,6 Mio pour les SARC de 300 à 473 Kio |
| 0x020 | u64 LE | horodatage Unix en secondes, partie haute nulle dans l’exemple |
| 0x028 | 256 | nom d’affichage UTF-16LE terminé par zéro et complété |
| 0x128 | zone fixe | nom de conteneur ASCII complété (SARC0000, Player, SettingsProfileSettings) |
| 0x154-0x15F | 12 | métadonnées supplémentaires présentes pour les SARC compressés ; valeur 0x06180600 et flottant 4.95/6.93 selon l’exemple, signification non établie |
| 0x160 | u32 | empreinte/contrôle non nulle dans tous les exemples ; ni CRC-32 standard du payload à partir de 368, ni CRC du fichier à partir de 40 dans les essais effectués ; algorithme non identifié |
| 0x168 | u32 | taille totale du fichier 0 |
| 0x16C | u32 | zéro dans les exemples |
| 0x170 | reste | données propres au titre, compressées pour les SARC, brutes pour Player/SettingsProfileSettings |

Les types et offsets ci-dessus sont une reconstruction à partir de plusieurs fichiers. Les zones explicitement marquées « rôle non établi » ne doivent pas être écrites ou modifiées sans validation. Aucun désassemblement complet de xgamesave.rs n’a été fait.

### 11.3 Sidecar 1

Chaque fichier 0 possède un fichier 1 de exactement 296 octets dans l’exemple :

- 0x00 u32 = 6 (constante dans les 11 exemples) ;
- 0x04 u32 = taille du fichier 0 correspondant ;
- 0x08 8 octets = empreinte non nulle, différente du SHA-256 affiché ; algorithme non identifié ;
- 0x10 u64 LE = même horodatage Unix que le fichier 0 ;
- 0x18 u32 = même champ de métadonnées que 0x154 du fichier 0 (0 pour Player/Settings, non nul pour SARC) ;
- 0x1C u32 = même taille stockée que 0x018 du fichier 0 ;
- 0x20 u32 = même taille décompressée que 0x01C du fichier 0 ;
- 0x24 260 octets = nom d’affichage UTF-16LE complété (130 unités de code).

Le sidecar paraît être un enregistrement d’index/résumé du fichier 0 ; son usage exact par le moteur n’est pas prouvé par la seule structure.

### 11.4 manifest et blobs

Le fichier manifest ne contient ni JSON, ni date, ni table de hachage : c’est une suite de chaînes UTF-8 préfixées par un uint32 LE de longueur. Les 11 exemples ont exactement quatre chaînes :

    u32 longueur + chaîne 1
    u32 longueur + chaîne 2
    u32 longueur + chaîne 3
    u32 longueur + chaîne 4

Pour les SARC et SettingsProfileSettings, chaîne 1 = chaîne 2 = nom du conteneur (par exemple SARC0000 ou SettingsProfileSettings), puis « Save Game Data » et « Save Game Header ». Pour Player, les deux premières valent Player, suivies des deux mêmes libellés. Les manifests SARC mesurent 62 octets, ceux de Player 58 et celui de SettingsProfileSettings 92. La sémantique exacte des quatre champs (nom, description, type de données, en-tête) reste une interprétation plausible, pas une preuve.

blobs est présent seulement pour Player/v28, SARC0007/v7 et SARC0015/v1216 dans l’exemple. Il fait 4 octets et contient le u32 LE 2 dans ces trois cas. Son rôle (compteur, génération ou nombre de blobs) est incertain ; le binaire mentionne aussi new.blobs et une migration de sauvegarde.

### 11.5 Date et distinction préférences / progression

- La date métier stockée dans le conteneur est l’entier Unix secondes aux offsets 0x020 du fichier 0 et 0x10 du fichier 1. Dans les 11 conteneurs testés, il coïncide à la seconde avec la date de modification UTC des fichiers 0, 1 et manifest. Exemple : les conteneurs de l’exemple couvrent le 4 décembre 2026 14:15 à l’horodatage de SettingsProfileSettings, jusqu’au 11 décembre 2026 20:11 pour SARC0007. Le manifest ne porte pas de date interne : sa date n’est que celle du système de fichiers.
- Les fichiers storage/GA* utilisent aussi ASAV v2, type 5, codec non compressé, offset 368, nom affiché PHOTO et horodatage Unix ; ils ne sont pas dans saves et ne possèdent ni v<N>, ni sidecar 1, ni manifest. Ce sont des données de stockage persistant hors arbre de sauvegarde ; leur contribution exacte à la progression n’est pas établie.
- SettingsProfileSettings est dans saves mais son type ASAV et son nom indiquent un conteneur de profil/préférences, à ne pas archiver comme progression sans arbitrage. Le fichier de réglages de la couche settings.ini, menu_style.ini et le XML natif sont clairement des préférences, pas la progression.
- Player contient notamment un nom et des libellés « Save Game Data/Header » ; les SARC portent des données de jeu. L’exemple ne permet pas d’affirmer que chaque SARC est une sauvegarde manuelle ou automatique, ni quel conteneur constitue le dernier point de restauration. Le moteur maintient manifest et une détection de version complète ; aucune règle de commit n’est établie ici.
- Les builds futurs devront être vérifiés de nouveau : la structure versionnée et ASAV v2 sont datées de ce build ; les messages du binaire montrent que le format a déjà migré.

## 12. Confrontation au support actuel de SixLauncher

### 12.1 Ce qui est réellement lu et écrit pour LarpCity

- Pages.cs:20-21,29-36 filtre les sections pour Engine==1 : seules les clés profile, rate et fsr_fg_version de MenuSettings sont exposées. Les autres groupes ne sont pas construits.
- LarpPackage.Read() (lignes 149-180) lit néanmoins picture : language, resolution, upscaler, upscaler_mode, upscaler_sharpening, texture_detail, motion_blur, first_person, et des options héritées ; il calcule aussi rate, scale, fg, latency et mouse. Cela sert à créer un profil ou à comparer l’état local, pas à exposer ces champs dans l’onglet LarpCity.
- LarpPackage.Save() (209-270) :
  - refuse si une clé autre que profile/rate/fsr_fg_version change pour LarpCity, ou si bindingChanges est non vide (216-218) ;
  - écrit profile dans launcher.ini ;
  - écrit rate dans options.ini sous frame_rate (255-256) ;
  - écrit fsr_fg_version dans options.ini (OptionDefaults → MapChange) ;
  - applique des écritures sûres avec sauvegarde/rollback (FileEdit, 526-613).
- LarpPackage.StartProfile() lance series-s.cmd ou series-x.cmd (273-300). Le choix profile sert donc au script ; launcher.ini est un marqueur pour SixLauncher et non une lecture du launch.ps1 installé.

### 12.2 Matrice de compatibilité

| Domaine moteur | Support SixLauncher actuel | Écart / risque |
|---|---|---|
| BUILD et identification | Version() lit BUILD.txt et reconnaît v1.3.1-amd-rc.4 | OK avec le build installé ; README obsolète ne doit pas servir de clé de version |
| game-dir.txt | Lu par LarpPackage.Read et écrit par Save, vérification de game_scarlett_master.exe | OK |
| options.frame_rate | Exposé en rate, 30/40/60, écrit dans options.ini | OK pour ces trois choix ; le moteur accepte aussi 120/240 dans settings.ini mais options.ini les refuse |
| options.stream_budget | Non exposé, non écrit par l’UI | À ajouter ou laisser au F10/options.ini ; validation actuelle du script : default ou entier positif |
| options.fsr_fg_version | Exposé default/3.1/4.0, écrit | OK sur le principe ; la validation moteur accepte d’autres versions numériques |
| settings.ini [picture] | Le fichier est lu en lecture par Read; pour LarpCity, Save refuse toute clé autre que les trois autorisées | Tous les réglages F10 sont invisibles dans SixLauncher ; Profiles contient pourtant des valeurs en cache qui peuvent être périmées |
| settings.ini [untested] | Aucun mapping ni UI | 81 clés absentes ; ne pas exposer comme validées |
| settings.ini [layer] | Aucun mapping | pipeline_cache_dir et keep_graphics_pipelines absents |
| controls.ini | Non lu : ReadBindings lit bindings.ini, absent du paquet | Toutes les touches LarpCity sont hors support ; le formulaire de liaisons est de plus masqué pour Engine==1 |
| menu_style.ini | Non lu, non exporté | display_mode/recommend_prompt hors support |
| settings.xml natif | Non lu, non exporté | Préférences natives hors support ; ne pas confondre avec settings.ini |
| user.env/user.ps1 | Non gérés par l’UI ni SettingsArchive | Surcharges utilisateur hors profil/export ; à préserver lors des opérations |
| game-dir/launch.ps1 | Lecture de game-dir ; inspection des scripts et DLL | OK ; chemin de log et scripts vérifiés |
| contrôles/settings.archive | Exporte tout settings.ini et options.ini par lecture brute | Import remplace le fichier entier ; aucun parsing sémantique des nouvelles clés |
| sauvegardes | Aucune lecture, écriture, sauvegarde ou restauration | Hors périmètre actuel ; sauvegardes de profils SixLauncher = JSON de configuration, pas les sauvegardes du jeu |

### 12.3 Détails des incompatibilités de valeurs et de modèles

- Résolutions : SixLauncher propose aussi 2560x1080 et 3840x1600, absentes des valeurs admises par settings.ini ; il omet 3840x1200 et 5120x1440 figure bien, mais le défaut moteur est default. Pour LarpCity, l’écran n’écrit pas resolution, donc le risque est latent dans les profils/Read.
- upscaler : SixLauncher normalise auto en default à l’écriture, mais ne connaît pas dittosr ; il lit default comme auto. Encore une fois non écrit pour LarpCity.
- upscaler_sharpening : l’UI SixLauncher omet 0.1, 0.3, 0.5, 0.7, 0.9, 0.2/0.4/0.6/0.8/1 et utilise off comme défaut, alors que le moteur accepte default. Mapping legacy insuffisant.
- first_person : le moteur admet default, off, on ; l’UI n’a que off/on. motion_blur et texture_detail ont des défauts UI (default) mais sont dans des groupes non affichés pour LarpCity.
- fg : le modèle historique SixLauncher ne couvre que xess2/3/4, fsr2/3/4, dlss2/3/4 et lit xess_fg dans options.ini ; le moteur installé expose frame_generation jusqu’à 6x, frame_generator mvfg/ditto/fsr/dlss et LARP_FRAME_GENERATOR. LarpPackage.ReadGeneration() perd 5x/6x et ne distingue pas mvfg/ditto. Non écrit pour LarpCity, mais un profil importé ou conçu pour LARP AMD n’est pas transposable.
- latency : mapping vers antilag2/reflex relativement proche, mais UI et sauvegarde refusées pour LarpCity ; pas de mapping direct des valeurs default du moteur autrement que par antilag2/reflex.
- mouse/bindings : le moteur a remplacé le couple bindings.ini/mouse par controls.ini, tout en gardant un mode de compatibilité interne ? Le binaire ne cite pas bindings.ini. SixLauncher envoie des noms de contrôles MoveUp, DpadUp… et un validateur limité à Mouse1-5 et touches simples ; controls.ini utilise des noms d’actions et des touches NUM*, CAPSLOCK, etc. Un mapping direct n’existe pas dans le code actuel.
- Les options Correctifs (pipeline_wait, pipeline_hold, cpu_cores, fg_proxy, fg_hudless, game_taa, gpu_debug, heap_first_lane, compile_threads, wave_lanes) sont des clés options.ini de l’ancien moteur LARP AMD. Le launch.ps1 LarpCity ne reconnaît que frame_rate, stream_budget, fsr_fg_version et ignore les autres avec un avertissement (ligne 29) ; elles ne doivent pas être présentées comme actives pour LarpCity.

### 12.4 SettingsArchive : portée exacte et risques

- Liste fermée SettingsNames (SettingsArchive.cs:17-20) : options.ini, bindings.ini, launcher.ini, data/<id-codé-en-dur>/settings.ini. L’identifiant est aussi codé en dur dans LarpPackage.cs:22. Si le dossier de profil réel change, SixLauncher lit/écrit un chemin inexistant ou différent.
- Export : crée un ZIP avec les fichiers présents, sans les sauvegardes, sans cache, sans controls.ini, menu_style.ini, settings.xml, user.ps1/user.env, game-dir.txt ; remplace la destination si overwrite=true (SettingsArchive.cs:27-30,200-234).
- Import : n’accepte que les noms de la liste fermée (106-112), rejette doublons, chemins dangereux, points de reparse, taille > 4 Mio par fichier et > 32 Mio pour l’archive, > 1024 entrées ; écrit d’abord un ZIP de sauvegarde settings-before-import-YYYYMMDD-HHMMSS-GUID.zip, puis applique les octets entrants par remplacement atomique avec rollback (32-52,91-119,526-613). Il ne fusionne pas les commentaires ou clés : le fichier settings.ini entrant remplace intégralement l’existant.
- ZipLogs : collecte *.log, options.ini, data/**/settings.ini et crashes.log hors saves, remplace le nom d’utilisateur Windows par <user> dans le texte, sans garantir l’absence d’autres données personnelles (SettingsArchive.cs:54-89,236-264). Il n’embarque pas settings.xml ni manifest/sauvegardes, mais peut embarquer un settings.ini de profil fixe.
- Les sauvegardes faites par SprintStore (src/Core/SprintStore.cs:43-124) sont des JSON de PlayerProfile dans data/backups, avec référence/snapshots de configuration SixLauncher. Le commentaire ligne 43 rappelle qu’elles ne contiennent jamais les sauvegardes du jeu. Elles ne doivent pas être confondues avec les conteneurs ASAV.

## 13. Points incertains et vérifications non réalisées

1. Aucun lancement du jeu, aucune commande larp.exe n’a été exécutée. Les comportements d’écriture F10, la migration de sauvegarde et l’effet réel des options [untested] ne sont pas testés en jeu.
2. Le code source du moteur n’est pas présent dans le paquet ; l’analyse repose sur les textes, les scripts, les exemples binaires et les chaînes de larp.exe. Les noms de champs internes de l’enveloppe ASAV sont descriptifs et ne sont pas des noms officiels prouvés.
3. La signification exacte de 0x00C, 0x010, 0x154, 0x158, 0x160 dans le fichier 0, du hash de 0x08 dans le fichier 1, de la constante 6 du sidecar, du hash de dossier ~..., de blobs et de la règle de sélection v<N> reste inconnue.
4. Le format de compression des SARC n’est pas identifié : les essais zlib standard sur les offsets candidats ont échoué. Ne pas supposer qu’un décompresseur zlib suffit.
5. Le défaut réel de display_mode/recommend_prompt dans menu_style.ini et leur comportement en cas de fichier absent ne sont pas prouvés ; seule la valeur de l’exemple est certaine.
6. Le rôle de certains commutateurs internes LARP_* et leurs valeurs par défaut ne sont pas documentés. La liste 9.2 peut contenir des frontières de littéraux concaténés à confirmer par désassemblage ou source ; elle ne doit pas être publiée comme interface stable.
7. La persistance exacte du réglage F10 stream_budget n’est pas établie : le fichier options.ini est le lieu documenté par le paquet et le lanceur, tandis que le binaire décrit aussi un réglage de menu. Aucun fichier observé ne contient de clé stream_budget active.
8. L’exemple data appartient à une exécution réelle et comporte des noms/identifiants propres à l’utilisateur ; seules les structures, tailles, dates et clés ont été reportées. Les valeurs présentes dans settings.ini/settings.xml ne doivent pas être assimilées à des valeurs par défaut universelles.
9. Le README annonce v1.2.4 et certaines fonctions d’une version antérieure ; en cas de doute, BUILD.txt, le journal et le binaire SHA-256 concordant priment.
10. Les règles de compatibilité future (nouveau build rc, nouveau format de sauvegarde, autre profil) doivent être re-testées ; SettingsArchive et LarpPackage ne lisent pas dynamiquement le nom du dossier de profil ni controls.ini.

## 14. Sources inspectées

- apps/larpcity-amd : README.txt, BUILD.txt, FRAME-GENERATION.md, LICENSE.txt, options.ini, launcher.ini, controls.example.ini, user.example.env, user.example.ps1, game-dir.txt, tous les .cmd et .bat.
- apps/larpcity-amd/bin : configure.ps1, launch.ps1, update-from-old-folder.ps1, larp.exe (SHA-256, chaînes ASCII/UTF-16, aide CLI).
- apps/larpcity-amd/data/<profil> : settings.ini intégral, menu_style.ini, storage/settings/settings.xml, quatre fichiers storage/GA*_, temp/telemetrycache.dat, arborescence et octets des fichiers de saves sans identifiants personnels.
- apps/larpcity-amd/logs/play.log : lecture ciblée des en-têtes de version, chemins, réglages appliqués et erreurs, sans recopie des chemins personnels.
- SixLauncher : src/Core/LarpPackage.cs, SettingsArchive.cs, MenuSettings.cs, EngineCatalog.cs, SprintStore.cs ; src/UI/Pages.cs, LauncherActions.cs ; références d’appel dans Avalonia/LauncherDialogs.cs et WPF/Operations.cs.

