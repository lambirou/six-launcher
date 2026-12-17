# SixLauncher

## Télécharger SixLauncher 3

Choisis l’archive correspondant à ton système dans les [releases GitHub](https://github.com/lambirou/six-launcher/releases). Chaque archive inclut .NET et les bibliothèques Avalonia du lanceur. Les moteurs et le dossier du jeu se configurent séparément.

Le dépôt Git reste à la racine du projet. Le code source est regroupé dans `src/` : `Core/` pour la logique partagée, `UI/` pour les pages et actions communes, `WPF/` pour l’interface WPF, `Avalonia/` pour l’interface Avalonia et `Assets/` pour les ressources. Le projet .NET `SixLauncher.csproj` et le script de publication `package.py` sont à la racine du dépôt. Les exécutables, publications et archives générés sont déposés dans `dist/`, avec le fichier de configuration suivi `dist/six-launcher.ini`.

| Système | Archive | Ouvrir |
| --- | --- | --- |
| Windows x64 | `win-x64.zip` | Extraire puis ouvrir `SixLauncher.exe` |
| macOS Apple Silicon ou Intel | `osx-arm64.zip` ou `osx-x64.zip` | Extraire puis ouvrir `SixLauncher.app` |
| Linux x64 ou ARM64 | `linux-x64.tar.gz` ou `linux-arm64.tar.gz` | Extraire puis ouvrir `SixLauncher` |

Une session Linux de bureau avec X11 ou XWayland et les bibliothèques système de la distribution est nécessaire. La préversion macOS est distribuée en bundle de développement. Pour la distribution publique avec Gatekeeper, le bundle doit être signé avec Developer ID et notarié.

## Utiliser la version Avalonia

- Dans **Moteurs**, importe le ZIP du moteur ou ouvre son dossier pour y installer ton paquet local. Dans **Accueil**, choisis le moteur, le profil et le dossier contenant `game_scarlett_master.exe`.
- Les huit écrans reprennent les profils, les réglages, le matériel, les versions, le diagnostic, l’historique et les sauvegardes de Sprint Crépuscule. En fenêtre compacte, la navigation devient un menu, l’aide passe sous la liste et les actions défilent avec les réglages. Utilise **Q/E**, les flèches et **Ctrl+S** (**⌘S** sur Mac).
- Les données sont dans `SixLauncher` sous le dossier local de données utilisateur, avec `apps/` pour les moteurs de base et `data/` pour les profils, les versions importées, l’historique et les sauvegardes. Sous Windows, si `apps/` ou `data/` est à côté de l’exécutable, le lanceur reprend cette installation portable. Pour mettre à niveau WPF sur ce mode, extrais les fichiers de la version 3 au même niveau que les dossiers existants.
- La détection du GPU et la manette XInput sont disponibles sous Windows. La résolution de l’écran principal sert à identifier les profils sur les trois systèmes.

### Lancement des moteurs

| Moteur | Windows | macOS | Linux |
| --- | --- | --- | --- |
| LARP AMD | Activé | À valider | À valider |
| LarpCity | Activé | À valider | À valider |
| Vodka | Activé | À valider | À valider |
| Vodka RDNA | Activé | À valider | À valider |

Sur Mac et Linux, les écrans de gestion et le diagnostic des paquets Windows restent accessibles. Pour activer un moteur, son adaptateur doit transmettre les chemins, le répertoire de travail et les paramètres au moteur compatible. Vérifie sur un système cible la sélection Series S/X, le démarrage jusqu’en jeu, le journal produit et la réutilisation du même profil après redémarrage. Relève le système, l’architecture, le GPU, la version du moteur et, si applicable, la version de la couche de compatibilité.

### Construire et tester la version Avalonia

```powershell
dotnet publish SixLauncher.csproj -c Release -r win-x64 --self-contained -o dist/win-x64
python package.py dist/win-x64 win-x64 3.0.0-preview.2
```

Remplace `win-x64` par le RID cible. La publication et l’exécutable sont déposés dans `dist/<rid>/`, puis le script produit l’archive et son empreinte SHA-256 dans `dist/`. Exécute le lanceur autonome avec `--smoke-test` depuis une session graphique pour vérifier les huit écrans à plusieurs largeurs, les quatre moteurs factices, la persistance de l’état et l’import ZIP. Sur Mac, l’exécutable est dans `SixLauncher.app/Contents/MacOS/`. GitHub Actions construit les cinq cibles et prépare un brouillon sur les tags de version.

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
