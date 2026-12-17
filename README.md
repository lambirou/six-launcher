<p align="center">
  <img src="src/Assets/Icone.svg" width="96" alt="">
</p>

<h1 align="center">SixLauncher</h1>

<p align="center">
  <strong>Quatre moteurs, un seul lanceur. Garde tes réglages quand tu changes de version.</strong>
</p>

<p align="center">
  <a href="https://github.com/lambirou/six-launcher/releases"><strong>Télécharger SixLauncher</strong></a> ·
  <a href="#premier-lancement">Premier lancement</a> ·
  <a href="https://github.com/lambirou/six-launcher/issues">Signaler un problème</a> ·
  <a href="#contribuer">Contribuer</a>
</p>

SixLauncher 3 regroupe **LARP AMD, LarpCity, Vodka et Vodka RDNA** dans une interface pilotable au clavier ou à la manette sous Windows. Tu peux dupliquer un profil pour tester une autre résolution, installer une nouvelle version du moteur à côté de la précédente et revenir à ta configuration de départ.

> [!IMPORTANT]
> **Le lancement du jeu est disponible uniquement sous Windows.** Sur macOS et Linux, tu peux gérer les profils et les versions, puis diagnostiquer les paquets Windows. Les archives incluent .NET et Avalonia. Les moteurs et les fichiers du jeu sont à fournir séparément.

## Télécharger SixLauncher 3

Dans les [versions publiées sur GitHub](https://github.com/lambirou/six-launcher/releases), repère la fin du nom de l’archive correspondant à ton système. Extrais tout son contenu avant d’ouvrir le lanceur.

| Système | Fin du nom de l’archive | Fichier à ouvrir |
| --- | --- | --- |
| Windows x64 | `win-x64.zip` | `SixLauncher.exe` |
| macOS Apple Silicon | `osx-arm64.zip` | `SixLauncher.app` |
| macOS Intel | `osx-x64.zip` | `SixLauncher.app` |
| Linux x64 | `linux-x64.tar.gz` | `SixLauncher` |
| Linux ARM64 | `linux-arm64.tar.gz` | `SixLauncher` |

Linux nécessite une session graphique X11 ou XWayland. La préversion macOS est une application de développement sans notarisation. Gatekeeper peut en bloquer l’ouverture.

## Premier lancement

1. Dans **Moteurs**, sélectionne ton moteur, choisis **Importer un ZIP** et confirme l’activation d’une archive locale de confiance. Tu peux aussi ouvrir le dossier du moteur pour y installer ton paquet.
2. Dans **Accueil**, vérifie le moteur et le profil. Clique sur **Dossier du jeu** et choisis le dossier contenant `game_scarlett_master.exe`.
3. Ouvre **Diagnostic** pour repérer les fichiers, dépendances ou shaders manquants.
4. Sous Windows, clique sur **Jouer**. SixLauncher applique les réglages du profil avant de démarrer le moteur.

**Si le jeu se ferme aussitôt**, ouvre la dernière tentative dans **Historique** et consulte les journaux du moteur. La mention « Démarré » confirme uniquement la création du processus.

## Garder une configuration qui fonctionne

| Tu veux… | Marche à suivre |
| --- | --- |
| Comparer deux réglages | Duplique le profil **Actuel**, modifie la copie et applique-la avec **Ctrl+S** ou **⌘S** sur Mac. |
| Récupérer des réglages modifiés en jeu | Dans **Profils**, sélectionne **Reprendre les réglages du moteur** pour créer un profil à partir des fichiers actuels. |
| Revenir au moteur de départ | Dans **Moteurs**, choisis **Version initiale**. Les versions importées restent dans des dossiers séparés. |
| Restaurer tes touches et tes réglages | Dans **Sauvegardes**, restaure une copie du profil, puis applique-la au moteur. La progression du jeu reste indépendante. |

Le lanceur mémorise les modifications du profil dès l’édition. **Appliquer au moteur** ou **Jouer** écrit ces réglages dans les fichiers du moteur. Les profils tiennent compte du moteur et de la résolution principale. Sous Windows, SixLauncher détecte aussi le GPU et sa mémoire vidéo.

### Navigation rapide

Utilise **Q / E** pour changer d’onglet, les **flèches** pour parcourir les réglages, **Entrée** pour valider et **Échap** pour revenir à l’accueil. Sous Windows, une manette XInput permet aussi de naviguer avec **LB / RB** et la croix directionnelle.

### Données et mises à jour

SixLauncher utilise le répertoire local de données utilisateur, sous `SixLauncher/`. Le dossier `apps/` contient les moteurs de base. Le dossier `data/` conserve les profils, les versions importées, les sauvegardes et l’historique. Les caches et la progression du jeu ne sont pas migrés entre versions de moteur.

**Installation portable Windows** — Si `apps/` ou `data/` se trouve à côté de l’exécutable, SixLauncher utilise cette installation. Pour passer de la version 2 à la version 3, conserve ces dossiers et extrais la nouvelle version au même niveau.

## Contribuer

**Tu peux tester l’interface sans installer le jeu ni télécharger de moteur.** Le test intégré utilise quatre moteurs factices et vérifie les huit écrans à plusieurs largeurs, la persistance des données et l’import ZIP.

### Lancer le projet en local

Avec le SDK .NET 10 et une session graphique, exécute ces commandes depuis la racine du dépôt.

```sh
dotnet run --project SixLauncher.csproj -- --smoke-test
dotnet run --project SixLauncher.csproj
```

### Choisir une première contribution

- **Reproduire un problème** — [Ouvre un ticket](https://github.com/lambirou/six-launcher/issues/new) avec la version de SixLauncher, le système, l’architecture, le moteur et les étapes de reproduction. Précise le résultat attendu et le résultat observé. Masque les chemins personnels dans les journaux.
- **Améliorer la navigation** — Teste une fenêtre compacte au clavier. Pour un problème de mise en page, joins une capture avec la taille de fenêtre et le facteur d’échelle.
- **Étendre la compatibilité** — Pour un adaptateur macOS ou Linux, vérifie les chemins, le répertoire de travail et les paramètres transmis. Documente les essais Series S/X, le démarrage en jeu, les journaux et la réutilisation du profil après redémarrage.

| Où intervenir | Contenu |
| --- | --- |
| [src/Core](src/Core/) | Catalogue des moteurs, matériel, profils et archives |
| [src/UI](src/UI/) | Pages et actions communes aux deux interfaces |
| [src/Avalonia](src/Avalonia/) | Interface de la version 3 et [test intégré](src/Avalonia/LauncherSmokeTest.cs) |
| [src/WPF](src/WPF/) | Interface Windows historique de la version 2 |

Pour proposer une modification, crée une branche dans ton fork et ouvre une **pull request** ciblée. Décris le problème résolu et les tests effectués. Pour un changement visuel, ajoute des captures avant et après. Garde les paquets moteurs, fichiers de jeu et données personnelles hors du dépôt.

<details>
<summary><strong>Construire une archive autonome de la version 3</strong></summary>

Avec le SDK .NET 10 et Python 3.12, voici un exemple pour Windows x64.

```powershell
dotnet publish SixLauncher.csproj -c Release -r win-x64 --self-contained -o dist/win-x64
python package.py dist/win-x64 win-x64 3.0.0
```

Adapte les trois occurrences de `win-x64` à la cible choisie. [package.py](package.py) produit l’archive et son empreinte SHA-256 dans `dist/`. Pour tester la publication, lance l’exécutable avec `--smoke-test` dans une session graphique. Sur Mac, il se trouve dans `SixLauncher.app/Contents/MacOS/`.

Le [workflow de publication](.github/workflows/release.yml) construit les cinq cibles et prépare un brouillon de publication pour les tags de version.

</details>

<details>
<summary><strong>Version 2 · Guide Windows WPF et compilation</strong></summary>

## Sprint Crépuscule WPF (version 2)

SixLauncher est un lanceur WPF pour Windows x64 et .NET Framework 4.8. Il utilise les dossiers `apps/larp-amd`, `apps/larpcity-amd`, `apps/vodka` et `apps/vodka-rdna`. Le fichier `dist/six-launcher.ini` désigne le dossier de base de LARP AMD sous `apps`. Les moteurs et les données du jeu restent externes à l’exécutable.

### Utilisation

- La fenêtre utilise ses propres contrôles dans l’entête, à droite du nom du GPU : réduire, agrandir/restaurer et fermer. Glisse l’entête pour déplacer la fenêtre et double-clique-la pour l’agrandir ou la restaurer. Les bords restent redimensionnables et l’agrandissement respecte la zone de travail Windows.
- Dans **Accueil**, sélectionne le moteur et le profil. Si nécessaire, choisis le dossier contenant `game_scarlett_master.exe`.
- Un premier profil **Actuel** reprend les réglages existants. Chaque moteur et chaque combinaison carte graphique, mémoire vidéo et résolution principale disposent de profils distincts. **Matériel** propose une base à tester. La cadence affichée est une cible.
- Les changements de profil sont mémorisés dans SixLauncher. **Ctrl+S** les applique au moteur, tout comme **Jouer**. Pour récupérer des changements effectués dans le jeu, utilise **Profils → Reprendre les réglages du moteur**.
- Utilise **Q/E** pour les onglets, les flèches pour sélectionner et modifier, **Entrée** pour activer et **Échap** pour revenir à l’accueil. Avec une manette XInput, utilise LB/RB, la croix, A/B, X pour les sous-onglets et Y pour jouer. Les boîtes de dialogue Windows peuvent nécessiter le clavier ou la souris.
- **Diagnostic** vérifie la présence du jeu, du moteur, des dépendances et des shaders. Il ne vérifie pas la stabilité en jeu. **Historique** conserve les 300 dernières tentatives. « Démarré » signifie que Windows a démarré le processus. Sélectionne une ligne pour ouvrir sa fiche. Les journaux détaillés restent accessibles via les boutons du moteur.
- **Moteurs** installe une archive ZIP locale de confiance dans un dossier distinct. Sélectionne la ligne du moteur, importe le ZIP, puis confirme l’activation. Les flèches changent la version et **Version initiale** revient au dossier de base. Les données et caches propres à un dossier de version ne sont pas migrés. Pour Vodka, les bibliothèques locales manquantes ne sont reprises que si leur empreinte correspond au manifeste fourni. En l’absence de dossier de shaders, SixLauncher réutilise les shaders locaux du même moteur.
- **Sauvegardes** enregistre les réglages et les touches en JSON. Restaure une copie, puis applique-la avec **Ctrl+S**. La progression du jeu est indépendante. Pour LARP AMD, les archives ZIP concernent les fichiers du moteur déjà appliqués.

Les fichiers locaux sont dans `data/` à la racine du projet. On y trouve `sixlauncher.json`, `backups/`, `versions/` et `logs/`. Conserve ce dossier lors des mises à jour.

### Compilation et tests

Depuis le dossier du projet avec Windows PowerShell et .NET Framework 4.8 installé, exécute les commandes suivantes.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Sprint.ps1 -LocalPackages
```

Sans `-LocalPackages`, les tests utilisent uniquement des paquets de démonstration temporaires. Avec ce paramètre, ils vérifient aussi les paquets présents en lecture seule et extraient les archives disponibles dans un dossier temporaire. Seul un programme factice reçoit la commande de lancement. Le script compile dans `dist/six-launcher.exe` et les tests visent ce fichier par défaut.

### Recréer le ZIP historique Windows

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package-windows.ps1 -Version v2.0.0
```

Le script compile `dist/six-launcher.exe`, exécute les tests, puis crée son ZIP et son fichier SHA-256 dans `dist/`. Le ZIP contient l’exécutable, le fichier de configuration `six-launcher.ini` et ce guide. Les sources ne nécessitent aucun paquet moteur ni fichier du jeu pour être compilées.

</details>
