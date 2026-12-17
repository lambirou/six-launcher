# Sprint 1 — Inventaire des réglages et formats de sauvegarde

Date de l’inventaire : 17 décembre 2026.

Périmètre : versions installées dans SixLauncher sous `apps/`, lues sans lancer le jeu. Les données personnelles (noms de parties, identifiants de compte, chemins machine) ne sont pas recopiées dans ce document. Les fichiers observés servent uniquement de preuves de format.

Sources machine lisibles :

- `docs/inventaire/reglages-larp-amd.csv` : 262 lignes, une ligne par clé et par source native (les mêmes noms peuvent apparaître dans plusieurs fichiers).
- `docs/inventaire/sauvegardes-larp-amd.csv` : chemins, rôles, formats et limites de datation.
- `docs/inventaire-larpcity.md` : annexe détaillée LarpCity (117 clés settings.ini, contrôles, surcharges, ASAV/blobs).
- `docs/inventaire-vodka.md` : annexe détaillée Vodka et Vodka RDNA (settings.ini, bindings.ini, uw-options.ini, launcher-config.json, variables, sauvegardes).
- `docs/inventaire/sauvegardes-larpcity.csv` et `docs/inventaire/sauvegardes-vodka.csv` : synthèse des chemins et formats.
- `docs/inventaire/fixtures-sauvegardes.json` : cas synthétiques de détection, tri et compatibilité.

## Synthèse

| Moteur | Version inspectée | Réglages relevés | Progression / sauvegardes | Couverture actuelle de SixLauncher | Écarts majeurs |
| --- | --- | --- | --- | --- | --- |
| LARP AMD | amd-4.7.3 | 167 identifiants dans le catalogue JSON du launcher officiel ; 32 options.ini ; 118 clés settings.ini observées ; controls.ini et options F10 plus riches que le catalogue | `data/7952987A/saves` : conteneurs ASAV v2, date Unix interne | 27 réglages, 24 touches bindings.ini, 4 fichiers dans SettingsArchive | Catalogue JSON en retard sur le binaire ; controls.ini non géré ; bindings.ini Darner obsolète ; aucune sauvegarde de partie |
| LarpCity AMD | v1.3.1-amd-rc.4 (BUILD.txt ; README v1.2.4 obsolète) | 117 clés settings.ini, 3 options.ini, 40 actions + 15 clés optionnelles controls.ini, surcharges user.env/user.ps1 | data/7952987A/saves : 12 conteneurs ASAV v2 dont 10 SARC, 3 blobs | 3 réglages seulement (profile, rate, fsr_fg_version), contrôles et F10 inaccessibles | 117 clés settings absentes, controls.ini non lu, exports limités au profil 7952987A codé en dur, progression non gérée |
| Vodka | 0.7.7 | settings.ini très étendu (clés principales + avancées), bindings.ini, uw-options.ini (11 clés), launcher-config.json, 176 variables documentées au total avec RDNA | data/7952987A/saves sous %LOCALAPPDATA%\larp\data ; aucun fichier Vodka réel observé | 19 champs dans six-launcher.ini traduits en variables | modes DLSS/XeSS, génération, latence, sharpening, HDR avancé, contrôles complets, ultrawide, lanceur natif et parties absents |
| Vodka RDNA | 1.4.1 (binaire --version 0.1.0) | même famille que Vodka 0.6.1 + play.ps1, Script Hooks, Diagnostic Mode et 176 variables documentées | data/7952987A/saves sous AppData ou data du jeu détecté par play.ps1 ; aucun fichier réel observé | 21 champs ; force apps/vodka-rdna/data et cache | racine de données différente entre SixLauncher et play.ps1/lanceur natif ; options RDNA fantômes ; parties non gérées |

Les quatre moteurs partagent l’interface SixLauncher, mais leurs surfaces de configuration sont distinctes. Le sprint 3 devra s’appuyer sur un catalogue par moteur et par version, avec une conversion native explicite, plutôt que sur un tableau unique en français.

## LARP AMD — amd-4.7.3

### Provenance et volumétrie

Build lu dans `BUILD.txt` : `amd-4.7.3`, commit `3b762b7`, compilé pour Windows x64.

Surfaces de configuration trouvées dans `apps/larp-amd` :

| Surface | Volume constaté | Alimentation / lecture |
| --- | --- | --- |
| `bin/launcher-options.json` | 182 lignes réparties sur 167 identifiants uniques : 106 settings, 40 touches, 14 options, 7 launcher. Un onglet caché `Play` contient `pipeline_hold` seul, ce qui laisse 166 identifiants visibles. | Catalogue du launcher externe officiel, généré depuis `larp-game/src/settings.rs` selon son en-tête. |
| `options.ini` | 32 clés reconnues et validées par `bin/launch2.ps1` ; 14 figurent dans le JSON (dont `pipeline_hold` dans l’onglet caché), 18 sont absentes du JSON. | Script de lancement officiel : table `$opt` et validations regex/listes ; commentaires abondants dans le fichier fourni. |
| `launcher.ini` | Ligne 1 : console `x` ou `s`. 8 clés après elle, dont 7 dans le JSON ; `cache_dir` est une clé spéciale du launcher. | `bin/launch2.ps1` et `bin/launcher2.ps1`. |
| `data/7952987A/settings.ini` | 118 clés dans le fichier fourni : 35 dans `[picture]`, 81 dans `[untested]`, 2 dans `[layer]`. Le JSON décrit 106 réglages, dont 3 absents du fichier fourni (`depth_of_field`, `dark_edges`, `heat_haze`). | Moteur (menu F10) et launcher officiel. |
| `controls.ini` | 40 actions dans le JSON, 44 actions du profil Classic dans `controlsClassic`, plus `profile`, `keyboard_driving` et 10 réglages de souris/manette repérés dans le binaire 4.7.3. | Launcher officiel et menu F10. |
| `bindings.ini` | 20 contrôles dans le fichier fourni ; SixLauncher en gère 24, dont 4 `Look*` absents du fichier fourni. | Format Darner historique. Le binaire 4.7.3 ne contient plus les chaînes `bindings.ini`, `MoveUp`, `LookUp`, `LARP_MNK` ni `LARP_BINDINGS_ONLY`. |
| `data/7952987A/menu_style.ini`, `title-values.ini`, `storage/settings/settings.xml` | 2 clés de style observées ; `title-values.ini` est un instantané des valeurs par défaut du jeu ; XML RAGE 6.0 avec 69 feuilles de réglage réparties en 7 sections. | Fichiers écrits par le moteur ou par la couche hôte ; hors catalogue du launcher. |

Le JSON du launcher et le binaire 4.7.3 divergent sur plusieurs choix. Le JSON contient par exemple `upscaler = auto|off|dlss|fsr`, `frame_generation = off|2x|3x|4x`, `frame_rate = default|30|40|60|120|240` et six résolutions explicites plus `default`. Les chaînes du binaire 4.7.3 ajoutent `DittoSR`, les modes `5x` et `6x`, les paliers de netteté `0.1` à `0.9`, six résolutions explicites supplémentaires (`3840x2400`, `5120x1440`, `3840x1600`, `2560x1080`, `1680x1050`, `1280x800`) et `language` jusqu’à 11 langues (`en`, `de`, `fr`, `pl`, `tr`, `zh-CN`, `zh-TW`, `es`, `pt-BR`, `ru`, `it`). L’inventaire CSV conserve les deux niveaux : `expose_moteur` correspond au launcher externe ou au menu F10, et `ecart` signale les divergences.

### Inventaire des fichiers de réglages LARP AMD

#### `options.ini`

Les 32 clés validées par `launch2.ps1` sont :

`frame_rate`, `stream_budget`, `wave_lanes`, `darner_mouse`, `fsr_fg_version`, `gpu_debug`, `mesh_counts`, `heap_first_lane`, `audio_gain`, `audio_reverb`, `byte_views`, `shader_replace`, `pipeline_wait`, `cpu_cores`, `compile_threads`, `leave_out`, `fg_hudless`, `heap_nonuniform`, `no_live_quads`, `amd_leave_out`, `defer_discards`, `pipeline_hold`, `fg_proxy`, `antilag2`, `xess_fg`, `game_taa`, `prompts`, `bindings_only`, `fg_record`, `fg_car_fix`, `fg_edge_fix`, `record_priority`, `join_wake`.

Points importants :

- `frame_rate` (`default|30|40|60`), `stream_budget` (`default` ou entier positif en Mo) et `wave_lanes` (`default|32|64`) surchargent les valeurs stockées dans `settings.ini`.
- `compile_threads` accepte aussi `low`, `medium`, `high` et les entiers `1..32`, alors que le JSON n’expose que `max` et `default`.
- `pipeline_wait` accepte `full` ou un entier de `1` à `99` ms, alors que le JSON n’affiche que `full|8|4`.
- `cpu_cores` accepte aussi `title`, absent du JSON.
- `leave_out`, `heap_nonuniform`, `no_live_quads` et `amd_leave_out` acceptent des listes de hashes SHA de 16 chiffres hexadécimaux. Ce sont des réglages de diagnostic/correctifs, à isoler dans une catégorie Expert.
- `audio_gain` accepte un décimal de `0` à `4` ; `audio_reverb`, `byte_views`, `shader_replace`, `mesh_counts` et `defer_discards` ne sont pas exposés par le launcher officiel.
- `antilag2` et `xess_fg` sont partiellement reconstruits par SixLauncher à travers `latency` et `fg`, mais le stockage natif reste séparé.
- `prompts` est bien supporté par le moteur ; `bindings_only` existe aussi côté script, mais son usage Darner n’est plus cohérent avec le chemin `controls.ini` de 4.7.3.

#### `launcher.ini`

La première ligne donne le profil console (`x` ou `s`). Les clés après elle sont `perf_overlay`, `defer_lists`, `list_priority`, `unpack_threads`, `advanced`, `cache_dir`, `hdr` et `hdr_paper_white`. `advanced` accepte des paires `NAME=VALUE` séparées par des points-virgules, converties en variables `LARP_NAME` au lancement ; `cache_dir` déplace le cache des shaders. SixLauncher ne lit que la première ligne (profil console) et, lors d’un changement de profil, réécrit tout `launcher.ini` avec cette seule ligne : les clés natives du launcher officiel (options HDR, panneau, cache, etc.) seraient alors perdues. À corriger en priorité au sprint 3.

#### `settings.ini` et options F10

Le fichier fourni utilise les sections `[picture]`, `[untested]` et `[layer]`. Le JSON décrit les réglages de qualité finement, mais 13 clés présentes dans `settings.ini` ou dans le binaire ne sont pas dans son catalogue :

- HUD et caméra : `hud_placement`, `hud_scale`, `fov_third_on_foot`, `fov_third_vehicle`, `fov_first_on_foot`, `fov_first_vehicle`, `film_grain`, `lens_flares`.
- HDR et rendu : `hdr_peak_nits`, `nvapi_cvv`, `weather_fix`.
- Couche : `pipeline_cache_dir` et `keep_graphics_pipelines` dans `[layer]`.
- Les options `hdr` et `hdr_paper_white` existent à la fois dans `settings.ini` et dans `launcher.ini`. La précédence exacte entre les deux emplacements reste à confirmer par un essai en jeu.

Le menu F10 du binaire 4.7.3 déclare aussi 26 entrées `look.start.*`. Parmi celles qui ne figurent pas dans le catalogue JSON ou dans les fichiers observés, on trouve : `controls` (`auto|mnk|pad` via `LARP_CONTROLS`), `display_mode` (`windowed|borderless`), `advisor`, `card_budget`, `ds_haptics`, `ds_lightbar`, `ds_trigger_strength`, `ds_triggers`, `haptics_gain`, `fg_backend`, `mfg_unlocker`, `panel_color`, `panel_corner`, `panel_opacity`, `panel_scale`, `panel_shown`, `panel_small_detail`, `stretch` et l’action `graphics_preset`. Les valeurs de certaines de ces entrées ne sont connues que par les chaînes de l’interface du binaire ; elles sont marquées « à confirmer » dans le CSV et ne doivent pas être exposées avant un essai dédié.

#### `controls.ini` et `bindings.ini`

LARP 4.7.3 dispose de deux générations de configuration des commandes :

1. **`controls.ini` (format actuel).** Le menu F10 et le launcher officiel utilisent un profil (`classic|modern|custom`), 40 actions de jeu, quatre actions supplémentaires du profil Classic (`confirm`, `cancel`, `pause`, `map`), ainsi que `keyboard_driving`. Les chaînes du binaire ajoutent `sensitivity`, `invert_y`, `wheel_invert`, `vehicle_auto_center`, `enabled`, `lmb_melee`, `ads_sensitivity`, `walk_scale`, `flight_mouse` et `stick_drag_range`. Les choses à noter pour la migration :
   - lorsqu’aucune touche n’est liée, le jeu utilise le profil Classic PC et `keyboard_driving=1` ;
   - dès qu’une touche est modifiée par le launcher officiel, il écrit tout le profil (`profile=custom`) afin de ne pas modifier les autres touches ;
   - les chaînes `modern`, `classic` et `custom` sont les seules valeurs de profil reconnues par le harnais officiel.
2. **`bindings.ini` (format Darner historique).** Le fichier fourni contient 20 contrôles de manette et mappe des touches clavier/souris ; SixLauncher en édite 24, y compris `LookUp/Down/Left/Right`. Le binaire 4.7.3 ne contient plus les chaînes de ce format ; `darner_mouse` et `bindings_only` restent dans les scripts, mais le chemin actuel est `controls.ini` et `LARP_CONTROLS`. Une validation en jeu est nécessaire avant de conserver `bindings.ini` pour cette version.

Le choix `prompts` (`auto|keys|playstation|xbox`) est indépendant du type de manette branchée : le mode `playstation` demande les symboles PlayStation et `xbox` les symboles Xbox. C’est le réglage à reprendre pour le besoin « type de touche » du sprint 3. LARP 4.5.1 refuse `prompts` et `bindings_only` selon SixLauncher ; cette règle de version devra être vérifiée dans le moteur avant d’afficher le choix.

### Couverture actuelle de SixLauncher pour LARP AMD

SixLauncher expose 27 réglages via `MenuSettings` : profil, langue du jeu, résolution, mode d’affichage, cadence, upscaler, qualité et netteté d’upscaling, génération d’images, latence, détail des textures, flou de mouvement, clavier/souris, indications de touches, vue première personne, touches intégrées uniquement, attente et tenue des pipelines, cœurs CPU, cadencement et HUD de génération, anti-aliasing du jeu, diagnostic GPU, correctif de crash AMD, version FSR FG, threads de compilation et largeur des vagues. Les écarts de choix sont détaillés dans le CSV.

- **Non couverts dans le catalogue du launcher officiel :** `stream_budget`, `hdr`, `hdr_paper_white`, `perf_overlay`, `defer_lists`, `list_priority`, `unpack_threads`, `advanced` et `cache_dir` ; 18 options.ini hors JSON (dont `audio_gain`, `shader_replace`, `xess_fg`, `fg_record`, `fg_car_fix`, `fg_edge_fix`, `antilag2`, `leave_out` et les correctifs par hashes) ; les 10 réglages de souris/manette ajoutés en 4.7.3 ; les 13 clés `settings.ini` hors JSON et les options F10 de panneau, DualSense et compatibilité.
- **Contrôles :** SixLauncher ne lit ni n’écrit `controls.ini` et ne reconnaît pas les 44 actions Classic. Son éditeur `bindings.ini` cible un format historique.
- **Perte possible dans `launcher.ini` :** changer de profil console via SixLauncher remplace le fichier entier par `x\r\n` ou `s\r\n`, effaçant les options natives qui y étaient stockées.
- **Archives :** `SettingsArchive` ne sauvegarde que `options.ini`, `bindings.ini`, `launcher.ini` et `data/7952987A/settings.ini`. Il omet `controls.ini`, `title-values.ini`, `menu_style.ini`, `storage/settings/settings.xml` et toutes les parties.

### Sauvegardes et progression LARP AMD

Les chemins et rôles sont détaillés dans `sauvegardes-larp-amd.csv`. Résumé :

- Racine observée : `data/7952987A/saves/<compte>/<guid-titre>/<conteneur>~<hash>/vN/`.
- Un conteneur contient `manifest`, `0` (`Save Game Data`) et `1` (`Save Game Header`). Le manifeste est une suite de quatre chaînes ASCII précédées d’un entier 32 bits little-endian : le nom du conteneur deux fois, puis les libellés `Save Game Data` et `Save Game Header`.
- `0` et `1` commencent par la signature `ASAV` et une version de format `2`. Pour les neuf conteneurs examinés, `0` a un en-tête de 368 octets et `1` mesure 296 octets.
- **Date.** Un entier 32 bits little-endian à l’offset 32 de `0` et à l’offset 16 de `1` contient une date Unix en secondes. Les neuf valeurs internes concordent à la seconde près avec la date UTC des fichiers ; elles constituent donc le bon champ pour comparer des parties après copie, restauration ou archivage. La date du fichier ne doit servir qu’au contrôle ou au repli explicitement signalé « date estimée ».
- **Type.** Le champ 32 bits à l’offset 8 de `0` vaut `1` pour les conteneurs `SARC*` (parties de jeu), `2` pour `SettingsProfileSettings~*`, `3` pour `Player~*` et `5` pour les fichiers `storage/GA*` (photos). Les parties de jeu observées sont donc les seuls conteneurs `SARC*` ; `Player` et `SettingsProfileSettings` doivent être exclus de la détection de la partie la plus récente, même si leur date est plus récente.
- **Nom lisible.** Le nom de partie est stocké en UTF-16LE à l’offset 40 de `0` et de `1`. Les exemples observés montrent des libellés manuels et des libellés préfixés `(Auto)`, ce qui confirme la coexistence de sauvegardes manuelles et automatiques dans les mêmes conteneurs `SARC*`.
- **Divers.** `SettingsProfileSettings` (type `2`), `Player` (type `3`) et les photos `GA*` (type `5`) ne sont pas des parties de jeu. `storage/settings/settings.xml` est le stockage de réglages natifs du jeu, à séparer des réglages du moteur. `storage/cloudcache` et `cloudpers` étaient vides dans l’installation inspectée. `temp/telemetrycache.dat` est un cache à ignorer.
- **Incertitudes.** La signification exacte de l’algorithme derrière les 8 octets `8..15` de `1`, des champs `24`/`28` de `0` et du reste de la charge utile n’est pas établie. Le lecteur Sprint 4 devra valider la signature, la version, la cohérence `manifest`/`1`/`0` et recouper les deux timestamps sans prétendre déchiffrer la progression.

### Interface et lancement LARP AMD

- `bin/larp.exe --help` expose les commandes `config`, `prepare-shaders`, `run`, `shader-info`, etc. `larp.exe run` accepte notamment `--lang`, `--unimplemented trap|zero`, `--strict`, `--execute`, `--console series-x|series-s`, `--stream-budget MB` et `--card-budget MB` ; les arguments passés après `--` sont transmis au jeu (`-skipToIIS`, `-Intro`).
- `bin/launch2.ps1` utilise `LARP_DLSS_PATH`, `LARP_FSR_PATH`, `LARP_CACHE_DIR` et `LARP_DATA_DIR`, puis traduit les options en variables `LARP_*` et en arguments. Il ne transmet pas `--card-budget` aujourd’hui, et ne pose pas `LARP_PIPELINE_CACHE_DIR` depuis `settings.ini`.
- Le launcher officiel expose un onglet de recherche, des indicateurs « redémarrage nécessaire », des dépendances (`needs`) et des profils matériels (`cardChoices`). SixLauncher gère aussi des dépendances (upscaler/génération, HDR, souris/clavier) mais avec ses propres règles et un catalogue plus restreint.

### Écarts et décisions à prendre pour LARP AMD

1. **Versionner le catalogue par build.** Le JSON du launcher 4.7.3 et le binaire divergent sur les choix de résolution, de génération d’images, de langue et de netteté. Il faut une source unique pour SixLauncher, ou un chargement du catalogue fourni par le paquet avec un schéma SixLauncher explicite.
2. **Traiter `controls.ini` comme le format principal.** Avant le sprint 3, confirmer en jeu sur 4.7.3 que `bindings.ini` n’a plus d’effet, puis implémenter les 44 actions Classic, les presets et les réglages souris de `controls.ini`.
3. **Exposer les fichiers cachés par catégorie.** Les 18 options.ini hors JSON, les 13 clés settings.ini hors JSON et les options F10 DualSense/panneau nécessitent une catégorie Expert/Affichage et des règles de visibilité par version et périphérique.
4. **Détecter le format de sauvegarde par conteneur, pas par mtime.** Le timestamp interne est fiable dans l’échantillon. La règle auto/manuel et la compatibilité inter-moteurs restent à démontrer en jeu.


## LarpCity AMD — v1.3.1-amd-rc.4

Le détail complet des 117 clés de réglage, des scripts de lancement et des preuves se trouve dans l’annexe [inventaire-larpcity.md](inventaire-larpcity.md). Points structurants pour la suite :

- **Version.** Le README du paquet annonce encore `v1.2.4-amd`, alors que `BUILD.txt`, le log d’exécution et le SHA-256 du binaire confirment `v1.3.1-amd-rc.4` (commit `2554c234e05ef6e748407c03727e47ebd8eebe6f`). SixLauncher lit bien `BUILD.txt`. Toute automatisation future doit utiliser cette source et le hash, pas le README.
- **`options.ini`.** Seulement trois clés sont traitées par `bin/launch.ps1` : `frame_rate` (`30|40|60`, défaut `60`), `stream_budget` (`default` ou entier positif, transmis en `--stream-budget`) et `fsr_fg_version` (défaut `default`, transmis par `LARP_FSR_FG_VERSION`). Une clé inconnue est ignorée avec un avertissement, contrairement à LARP AMD qui arrête le lancement.
- **`data/7952987A/settings.ini`.** 117 clés : 34 dans `[picture]`, 81 dans `[untested]` et 2 dans `[layer]`. Les valeurs admises sont proches de LARP AMD 4.7.3 mais diffèrent sur certains choix (résolutions, netteté, générateur `mvfg|ditto`, langues, etc.). Le groupe `[untested]` est explicitement signalé comme non validé sur cet hôte ; il ne doit pas être présenté comme équivalent aux correctifs testés.
- **`controls.ini`.** Le moteur lit un format clé = valeur, avec 40 actions actives dans `controls.example.ini`, 15 clés optionnelles commentées, les profils `classic|modern|custom`, la sensibilité, l’inversion, le recentrage véhicule, la conduite clavier et les extras avion/puzzle. `launch.ps1` ne lit pas `bindings.ini` et le binaire ne le cite pas. SixLauncher ne prend en charge ni `controls.ini` ni les touches `NUM*`, `CAPSLOCK`, virgules multiples et `MOUSE*` du nouveau schéma.
- **Surcharges utilisateur.** `user.env` (lignes `NAME=value`) puis `user.ps1` (script dot-sourcé) sont chargés après les valeurs fixes de `launch.ps1`. Ils ne sont ni exportés ni archivés par SixLauncher et doivent être préservés tels quels lors des mises à jour et des changements de profil.
- **Autres réglages.** `launcher.ini` est un marqueur SixLauncher pour le profil console et n’est pas lu par `launch.ps1`. `data/7952987A/menu_style.ini` (`display_mode`, `recommend_prompt`) et `storage/settings/settings.xml` (RAGE 6.0) restent hors du catalogue SixLauncher. `storage/GA*` contient des blobs ASAV de photos, hors progression. `dittosr.ini`, `OptiScaler.ini` et les DLL MFG/OptiScaler sont des éléments externes optionnels, absents du paquet.

### Sauvegardes LarpCity

- L’arborescence observée est `data/7952987A/saves/<slot>/<guid-titre>/<conteneur>~<hash>/vN/`. L’échantillon contient 12 conteneurs : 10 `SARC*`, `Player` et `SettingsProfileSettings`.
- Les fichiers `manifest`, `0` et `1` suivent la même enveloppe ASAV v2 que LARP AMD. Le timestamp Unix est porté par les 8 octets à l’offset 0x20 de `0` et 0x10 de `1` ; le manifest ne porte aucune date.
- Trois conteneurs (`Player/v28`, `SARC0007/v7` et `SARC0015/v1216`) possèdent en plus un fichier `blobs` de 4 octets contenant l’entier 32 bits `2`. LARP AMD 4.7.3 n’en avait aucun dans son échantillon de 9 conteneurs. Un lecteur commun devra donc tolérer la présence ou l’absence de ce fichier.
- `SettingsProfileSettings` (type ASAV `2`), `Player` (type `3`) et les photos `storage/GA*` (type `5`) ne sont pas des parties de jeu. L’exemple ne permet pas de dire si chaque `SARC` est manuel ou automatique ni quelle version complète constitue le dernier point de restauration.
- Le numéro `vN` n’est pas chronologique : `v1216` ou `v2084` coexistent avec des `v1`. Ne jamais trier sur `vN` ; utiliser le timestamp interne et l’état de complétude validé par le moteur.

### Couverture SixLauncher pour LarpCity

- L’UI `Engine == 1` n’expose que trois réglages : `profile`, `rate` et `fsr_fg_version`. `LarpPackage.Save` refuse explicitement toute autre clé et toute modification de touches pour LarpCity.
- `SettingsArchive` archive seulement `options.ini`, `bindings.ini`, `launcher.ini` et `data/7952987A/settings.ini` avec l’identifiant `7952987A` codé en dur. Il omet `controls.ini`, `menu_style.ini`, `settings.xml`, `user.env`, `user.ps1` et les sauvegardes. Le ZIP de logs exclut les sauvegardes mais peut contenir un `settings.ini` du profil codé en dur.
- Les contrôles, les 117 clés de `settings.ini`, les surcharges utilisateur et la progression ne sont pas auditables dans SixLauncher aujourd’hui.


## Vodka 0.7.7 et Vodka RDNA 1.4.1

L’inventaire détaillé — schémas de `settings.ini`, `bindings.ini`, `uw-options.ini`, champs de `launcher-config.json`, ligne de commande, 176 variables documentées et limites — est dans l’annexe [inventaire-vodka.md](inventaire-vodka.md).

- **Versions et variantes.** `apps/vodka` est en **0.7.7** (lanceur et binaire). `apps/vodka-rdna` est en **1.4.1** d’après son lanceur et son changelog, basé sur Vodka 0.6.1 ; son exécutable répond toutefois `vodka 0.1.0` à `--version`. SixLauncher lit le changelog pour afficher la version. Les deux paquets fournissent D3D12 1.620.2, FSR 2.4.0 et SDL3 3.4.20 ; RDNA ajoute `play.ps1` et la synchronisation des shaders OG Vodka.
- **Fichiers natifs.** Les réglages du moteur vivent dans `data/7952987A/settings.ini` (clés de rendu, HDR, génération, qualité, contrôles, panneaux et options de titre très nombreuses), `bindings.ini` pour les commandes clavier/souris/manette, `ultrawide/uw-options.ini` (11 clés), `launcher-config.json` pour le lanceur natif, et par variables `LARP_*`. `six-launcher.ini` est un stock propre à SixLauncher que les moteurs Vodka ne lisent pas : SixLauncher traduit ses champs en variables au lancement.
- **Couverture SixLauncher.** `Vodka.cs` expose 19 champs en Vodka classique et 21 en RDNA (profil console, cadence, vue première personne, résolution, vsync, ultrawide, FSR et son mode, HDR et papier blanc, effets expérimentaux, souris, pointeur de manette et correctifs). Le détail exact montre que `VodkaGraphics` ne propose ni `borderless` ni `motion_blur` malgré leur présence dans le modèle commun : il ne faut pas les considérer comme acquis pour Vodka. Les modes DLSS/XeSS, la génération d’images, la latence, la netteté, les réglages HDR avancés, les densités, les distances, les courbes de sticks, les commandes complètes, les options ultrawide et les réglages du lanceur natif sont absents.
- **Écarts de fidélité immédiats.** `upscaler` ne propose que `default|fsr|off` alors que les deux variantes reconnaissent au moins `dlss`, `fsr` et `xess` ; `upscaler_mode` omet `ultra quality` et `ultra performance` et est émis uniquement si `upscaler=fsr` ; `frame_rate` omet le cran 20 documenté. `hide_pad_cursor` et `hdr_refresh` sont exposés en RDNA alors que les binaires RDNA ne contiennent pas `LARP_HIDE_PAD_CURSOR` ni `LARP_HDR_REFRESH`. `aim_vignette` a un défaut différent dans les deux forks (`default` suit le fork). `motion_blur`, s’il est ajouté, doit écrire `settings.ini` et non émettre `LARP_MOTION_BLUR`, absent des binaires.
- **Commandes.** `bindings.ini` est un format propre à Vodka, différent de `controls.ini` de LARP/LarpCity. Il contient des contrôles comme `Sensitivity`, `NativeAim`, `AimSensitivity`, `Prompts`, `KeyboardDriving`, `VehicleAutoCenter`, `NativeActions`, `WheelWeaponSwitch`, `SprintMode`, ainsi que les touches manette, véhicule, avion, puzzle et souris. Le gabarit 0.7.7 contient cinq clés absentes du gabarit RDNA : `AutoPadLayout`, `Horn`, `AircraftPitchForward`, `AircraftPitchBack` et `AircraftGear`. SixLauncher ne lit/écrit que 24 anciennes touches et rate les sensibilités, modes, boutons et commandes aéronefs. Certains noms de touches natifs (`CapsLock`, pavé numérique, codes virtuels) sont refusés par son validateur.
- **Ultrawide.** `ultrawide/uw-options.ini` gère `auto_res`, `res_x`/`res_y`, `borderless_fullscreen`, `scale_to_fit`, `stretch_to_fit`, `fov_scale`, `hud_scale`, `loading_art`, `disable_upscaling` et `ignore_gamever`. Les résolutions 16:10 et ultralarges prédéfinies activent VI-Ultrawide sans lire ce fichier.

### Chemins de données et sauvegardes Vodka

- **Aucune sauvegarde Vodka réelle n’était présente** dans les dossiers audités. Les deux variantes citent néanmoins le même module `xgamesave/layout.rs` et doivent écrire sous la racine de données active : `<data>/7952987A/settings.ini`, `saves/`, `screenshots/`, `crashes.log`. Le format attendu est la même famille ASAV v2 versionnée que LARP AMD et LarpCity, mais la compatibilité Vodka ↔ les autres moteurs reste à confirmer par essai.
- **Vodka 0.7.7** : racine par défaut `%LOCALAPPDATA%\\larp\\data`, ou `data` à côté de `vodka.exe` (portable), ou `LARP_DATA_DIR`. Toutes les installations non portables partagent la même racine.
- **Vodka RDNA 1.4.1** : racine par défaut `%APPDATA%\\app.vglalala.vodka-rdna\\data`, ou `data` du dossier du jeu s’il existe, ou `paths.dataDir` du `launcher-config.json`, ou `LARP_DATA_DIR`. Le dossier `<dossier-jeu>\\data` existe déjà pour les ressources `ttdb` : `play.ps1` le choisit donc comme racine de données, tandis que SixLauncher force `apps\\vodka-rdna\\data` et `cache`. Une sauvegarde faite avec `play.ps1` ou le lanceur natif n’apparaît pas dans SixLauncher, et réciproquement.
- **Sauvegarde/restauration déjà présente dans Vodka 0.7.7.** Le lanceur natif possède `find_saves`, `import_save_slots`, `preview_save_import`, `restore_saves` et une sauvegarde `backup.json` avec vérification de nombre de slots. RDNA 1.4.1 est plus ancien et utilise un dossier `saves-backup-*` lors de l’import. Le chemin disque exact de `backup.json` n’a pas été observé.
- **Distinction à conserver.** Les `SARC*` portent la progression, `SettingsProfileSettings` les préférences du titre et `Player` le profil joueur. Tous trois se trouvent sous `saves/`. Les réglages du moteur (`settings.ini`, `bindings.ini`, `uw-options.ini`, `launcher-config.json`, `six-launcher.ini`) sont hors de l’arbre des parties. Les captures Photo Mode vont dans `screenshots/`, à exclure des archives de progression.
- **Date.** Aucun fichier Vodka n’a permis de lire un timestamp réel. L’enveloppe ASAV v2 des exemples LARP AMD et LarpCity porte une date Unix à l’offset 0x20 de `0` et 0x10 de `1` ; Vodka devra être testé sur une sauvegarde réelle, en copiant une partie ancienne avec un mtime neuf. Le numéro `vN` est un numéro de version, pas une date.

### Écarts et décisions à prendre pour Vodka

1. **Abandonner le modèle unique `six-launcher.ini` comme source de vérité.** Le sprint 3 doit lire/écrire les fichiers natifs par variante (`settings.ini`, `bindings.ini`, `uw-options.ini`, `launcher-config.json`) ou générer exactement les variables attendues, avec un catalogue distinct pour 0.7.7 et 1.4.1.
2. **Corriger d’abord les options fantômes et les correspondances.** Ne pas exposer `hide_pad_cursor` et `hdr_refresh` en RDNA, ne pas supposer `borderless` ou `motion_blur` actifs, compléter les modes d’upscaler et les réglages HDR par variante.
3. **Unifier les racines de données.** Détecter et proposer la racine réellement utilisée par le lanceur natif ou `play.ps1` avant de planifier une sauvegarde Vodka RDNA, et isoler explicitement le dossier `data` du jeu.
4. **Réutiliser le gestionnaire natif Vodka 0.7.7 comme référence de comportement.** Ses commandes de découverte, aperçu et restauration de parties sont un contrat utile pour le sprint 4, sans en déduire la compatibilité inter-moteurs.


## Analyse transversale

### Où vivent réellement les réglages

| Moteur | Réglages du moteur | Commandes | Surcouche locale | Ce que SixLauncher pilote aujourd’hui |
| --- | --- | --- | --- | --- |
| LARP AMD 4.7.3 | `settings.ini` + `options.ini` + `launcher.ini` | `controls.ini` (nouveau) et `bindings.ini` Darner historique (le binaire ne cite plus ce dernier) | JSON du launcher officiel, options F10, `title-values.ini`, `menu_style.ini` | Profils en mémoire et 4 fichiers dans `SettingsArchive` ; 27 réglages via UI ; pages Correctifs et Avancé héritées de 4.x |
| LarpCity rc.4 | `data/7952987A/settings.ini` + `options.ini` (3 clés) | `controls.ini` (40 clés actives + 15 optionnelles) | `user.env` et `user.ps1`, `launcher-config.json` du launcher natif | 3 réglages ; refuse toute autre écriture ; ignore `controls.ini` et les surcharges `user.*` |
| Vodka 0.7.7 | `<data>/7952987A/settings.ini` + `LARP_*` | `bindings.ini` Vodka (gabarit complet) | `six-launcher.ini` (SixLauncher) + `launcher-config.json` + `uw-options.ini` | 19 champs dans `six-launcher.ini` traduits en variables ; ne lit pas `settings.ini` natif |
| Vodka RDNA 1.4.1 | `<data>/7952987A/settings.ini` + `LARP_*` | `bindings.ini` Vodka (gabarit proche de 0.6.1) | `launcher-config.json` + `uw-options.ini` + `play.ps1`/`play.txt` | 21 champs ; impose `apps/vodka-rdna/data`, divergence avec `play.ps1`/lanceur natif |

Conséquence pour le sprint 3 : un « catalogue SixLauncher » doit distinguer le nom logique d’un réglage, le fichier ou la variable native par moteur/version, la conversion des valeurs, les dépendances et le moment d’application. Le modèle actuel `MenuSettings` + `LarpPackage.Read/Save` mélange ces niveaux.

### Formats de sauvegarde : ce qui est prouvé et ce qui reste à établir

| Point | LARP AMD 4.7.3 | LarpCity rc.4 | Vodka 0.7.7 | Vodka RDNA 1.4.1 |
| --- | --- | --- | --- | --- |
| Fichiers réels observés | Oui, 9 conteneurs | Oui, 12 conteneurs | Non | Non |
| Racine | `apps/larp-amd/data/7952987A/saves` | `apps/larpcity-amd/data/7952987A/saves` | `%LOCALAPPDATA%\\larp\\data` par défaut, portable ou `LARP_DATA_DIR` | `%APPDATA%\\app.vglalala.vodka-rdna\\data`, `data` du jeu ou `LARP_DATA_DIR` ; SixLauncher force `apps/vodka-rdna/data` |
| Enveloppe | ASAV v2 | ASAV v2 | Même module `xgamesave` attendu | Même module `xgamesave` attendu |
| Conteneurs | 7 `SARC*`, `Player`, `SettingsProfileSettings` | 10 `SARC*`, `Player`, `SettingsProfileSettings` | Non observés | Non observés |
| `blobs` optionnel | Absent des 9 conteneurs | Présent dans 3 conteneurs (4 octets, valeur 2) | Non observé | Non observé |
| Timestamp interne | Offset 0x20 de `0`, 0x10 de `1` ; 9/9 cohérents avec mtime UTC | Même champ ; 11/11 cohérents | Non vérifié | Non vérifié |
| Partie de jeu | `SARC*` | `SARC*` | `SARC*` attendu | `SARC*` attendu |
| Profil / préférences | `Player`, `SettingsProfileSettings` | `Player`, `SettingsProfileSettings` | Même distinction attendue | Même distinction attendue |
| Gestion native | Import/export manuel d’un dossier `saves` avec renommage complet | Pas de gestion de parties observée dans le paquet | `find_saves`, aperçu, `backup.json`, restauration | Ancien import avec `saves-backup-*` |

Points d’attention transverses :

1. **Ne pas classer `Player` comme une partie.** Dans les exemples LARP AMD et LarpCity, `SARC*` porte les parties (noms manuels et `(Auto)`) ; `Player` est un conteneur de profil (type 3) et `SettingsProfileSettings` un conteneur de préférences (type 2). Les inclure fausserait la « dernière partie » et les archives.
2. **Ne pas fusionner les racines à l’aveugle.** RDNA lancé par `play.ps1` peut écrire dans `<dossier-jeu>/data`, tandis que SixLauncher écrit sous `apps/vodka-rdna/data`. Vodka non portable peut partager `%LOCALAPPDATA%\\larp\\data` entre versions. Le sprint 4 doit afficher la racine active et éviter de présenter une liste comme complète si d’autres racines connues existent.
3. **Le timestamp interne ASAV est la meilleure preuve disponible pour LARP AMD et LarpCity.** Il survit à une copie de fichier et permet de comparer des sauvegardes restaurées. Pour Vodka, il faut valider le même champ sur une première sauvegarde réelle avant de l’utiliser. Le numéro `vN` n’est jamais chronologique (`v1` à `v2084` observés).
4. **La compatibilité entre moteurs reste à démontrer pour chaque paire.** Une ressemblance d’enveloppe ASAV ne suffit pas : il faut charger la partie dans le moteur cible, la sauvegarder à nouveau et vérifier le résultat. Les cas synthétiques de [fixtures-sauvegardes.json](inventaire/fixtures-sauvegardes.json) fixent les règles de tri à tester avant d’autoriser un transfert réel.
5. **Les archives actuelles ne couvrent pas les réglages réels de tous les moteurs.** `SettingsArchive` ne connaît que quatre noms LARP et l’identifiant `7952987A` codé en dur. Pour Vodka, la configuration peut vivre sous AppData ; pour LarpCity, `controls.ini` et `user.*` sont oubliés. Une refonte par moteur est nécessaire au sprint 4 et devra aussi préserver `six-launcher.ini`, `game-dir.txt` et les fichiers de lancement locaux sans les inclure dans les archives de parties.

## Décisions recommandées avant les sprints suivants

1. **Valider la source de vérité des réglages** moteur par moteur lors d’une courte revue de conception. Proposition : pour LARP AMD et LarpCity, lire/écrire les fichiers natifs avec un catalogue dérivé du paquet et versionné ; pour Vodka/RDNA, lire/écrire `settings.ini`, `bindings.ini`, `uw-options.ini` et `launcher-config.json`, en conservant `six-launcher.ini` uniquement comme stock d’interface historique le temps de migrer les profils.
2. **Découper les contrôles par format.** Les nouveaux `controls.ini` LARP/LarpCity (actions, presets, souris) et `bindings.ini` Vodka (sensibilité, modes, touches multiples) sont incompatibles avec le format Darner 24 touches de SixLauncher. Le sprint 3 doit migrer l’éditeur plutôt que d’ajouter des clés à l’ancien validateur.
3. **Décider le périmètre de la V1 exhaustivité.** Les catalogues contiennent des options de diagnostic et de test expérimentales (panneau F10, DualSense, variables internes, clés `untested`). Proposition : les classer dans `Expert` ou `Diagnostic`, avec mention « non validé sur cet hôte » et masquage par version/périphérique, puis n’exposer en niveau standard que les réglages documentés et testés.
4. **Figer les racines et les règles de datation avant le sprint 4.** Ajouter une étape de détection qui affiche les racines trouvées, distingue les données du jeu des données moteur, exclut `Player`/`SettingsProfileSettings`/`storage/GA*` des parties, lit le timestamp ASAV avec repli « date estimée » et utilise les fixtures synthétiques comme tests de régression.
5. **Préparer l’internationalisation à partir des identifiants, pas des textes.** Les libellés français actuels sont mêlés aux clés métier, aux messages d’erreur et aux noms de profils. Le sprint 2 devra introduire des clés de ressources stables et conserver les noms natifs de fichiers et de valeurs afin que les traductions ne cassent aucune écriture INI/JSON.

## Ce qui reste à vérifier en jeu

- L’écriture réelle de `controls.ini` et le sort de `bindings.ini` dans LARP AMD 4.7.3 (test d’une touche, puis contrôle des fichiers et du comportement en jeu).
- La précédence effective entre `settings.ini` et `launcher.ini` pour `hdr`/`hdr_paper_white`, ainsi que les valeurs exactes des options F10 DualSense/panneau découvertes dans le binaire.
- Les réglages `untested` de LarpCity et de Vodka : leur effet n’est pas garanti par le paquet.
- La racine réelle de données Vodka RDNA avec `play.ps1`, le lanceur natif et SixLauncher, et l’isolation à mettre en place.
- La première sauvegarde Vodka : présence de `blobs`, horodatage interne, choix de la plus récente, et compatibilité Vodka 0.7.7 ↔ Vodka RDNA 1.4.1.
- Les transferts entre LARP AMD, LarpCity, Vodka et Vodka RDNA : à tester sur copies isolées uniquement après avoir établi une matrice de compatibilité et une restauration de secours.

Cet inventaire est statique : aucun jeu ni lanceur natif n’a été exécuté, et aucun moteur n’a été modifié. Les annexes et CSV contiennent les preuves et les incertitudes détaillées.

