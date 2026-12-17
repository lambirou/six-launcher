# SixLauncher — feuille de route du 17 décembre 2026

Proposition pour Avalonia v3 et WPF v2. Chaque lot peut être livré séparément. Commencer la reconnaissance des sauvegardes en parallèle du catalogue. Attendre la validation des formats avant d’autoriser les transferts.

## 1. Recenser les réglages et les formats par version

Construire une matrice pour LARP AMD, LarpCity AMD, Vodka et Vodka RDNA, y compris les versions importées. Comparer pour chaque build la documentation fournie, les options de lancement, les fichiers de configuration et les variables d’environnement reconnues avec les options réellement appliquées par SixLauncher.

| Périmètre | Point de départ | Vérification prioritaire |
| --- | --- | --- |
| LARP AMD | MenuSettings.cs et LarpPackage.cs | Différences entre 4.5.1, 4.6 et les versions ultérieures |
| LarpCity AMD | Pages.Sections ne propose que profile, rate et fsr_fg_version | Relever les autres réglages natifs et leur mode d’écriture |
| Vodka et Vodka RDNA | Vodka.cs et six-launcher.ini | Distinguer les options propres à chaque variante et les arguments transmis |

Pour chaque réglage, consigner la source, la clé stable, les versions, le type, les choix ou bornes, la valeur par défaut, les dépendances, le mode de lecture et d’écriture et le besoin de relance. Inclure les options de diagnostic dans Avancé. Signaler les inconnues et conserver leurs valeurs intactes.

En parallèle, relever les racines de sauvegarde par build et vérifier si plusieurs installations partagent un dossier. Sur des copies de test, comparer avant et après une sauvegarde manuelle, une sauvegarde automatique et un simple changement de préférence. LARP AMD et LarpCity locaux contiennent data/7952987A/saves avec des conteneurs versionnés, des manifestes et des préférences. Localiser et qualifier séparément les deux Vodka.

**Sortie attendue** — matrice versionnée, jeux de données synthétiques et liste explicite des écarts. Aucun fichier personnel dans Git.

## 2. Internationaliser les deux interfaces

- Introduire des identifiants stables de pages, sections, actions et messages avant de traduire les libellés. Retirer les comparaisons fonctionnelles sur les textes français. Préserver les profils existants et les valeurs natives des moteurs.
- Centraliser dans des ressources partagées les menus, infobulles, erreurs, dialogues, raccourcis, états et textes accessibles. Conserver les journaux bruts des moteurs.
- Proposer anglais, français, espagnol, portugais, chinois et arabe. Proposition initiale pour les variantes régionales — pt-BR et zh-Hans. Détecter la langue système, mémoriser le choix manuel et utiliser l’anglais en secours. La langue du jeu reste indépendante.
- Prévoir la lecture de droite à gauche en arabe, garder chemins et raccourcis lisibles, vérifier les polices chinoises et arabes et localiser dates, nombres et pluriels.

**Validation** — aucune clé manquante dans les six langues, paramètres de messages identiques, changement de langue sans perte du profil ni de la sélection, contrôle visuel aux trois largeurs et navigation clavier/manette en arabe. Appliquer ces contrôles à chaque lot suivant.

## 3. Afficher et appliquer tous les réglages disponibles

Déplacer la sélection des réglages de src/UI/Pages.cs vers un catalogue partagé dans src/Core. Chaque moteur fournit les réglages de sa version et leur conversion vers le format natif. Utiliser le même catalogue pour afficher, lire, valider, réinitialiser, appliquer et lancer. Prévoir une recherche, les dépendances expliquées et une restauration des valeurs par défaut par section.

Dans **Commandes → Type de touches affichées**, réutiliser prompts avec Automatique, Clavier, Xbox et PlayStation. Le choix concerne les symboles affichés en jeu et conserve les affectations physiques. LARP 4.5.1 refuse cette option. Expliquer l’indisponibilité sur les versions incompatibles. Pour chaque autre moteur, vérifier l’existence d’un équivalent avant de l’écrire.

**Validation** — chaque réglage recensé et pris en charge est accessible. Tester lecture → modification → application → relecture, limites invalides, changement de build et conservation des clés inconnues. Vérifier en jeu les deux familles de symboles pour chaque moteur compatible, y compris après relance.

## 4. Identifier et archiver la progression

Dans **Sauvegardes**, séparer **Réglages et commandes** de **Parties**. Conserver SettingsArchive pour les réglages. Ajouter un service dédié aux parties et un lecteur par format.

1. Afficher moteur, build, compte, emplacement de partie, type, date locale et état d’intégrité. Distinguer un dossier inaccessible d’une partie absente.
2. Comparer les dates de jeu fiables en UTC par compte et jeu. À défaut, indiquer « date estimée » d’après les fichiers de progression. Ignorer les dates des préférences, des archives et des restaurations. En cas d’égalité ou de doute, présenter les candidats sans choisir automatiquement.
3. Archiver manuellement ou, sur option, après fermeture du jeu si la progression a changé. Stocker hors des builds dans data/, avec manifeste, date de jeu distincte de la date d’archivage, version du format et empreintes SHA-256. Permettre de nommer, exporter, importer et vérifier les archives.

**Validation** — une copie ancienne restaurée aujourd’hui ne prend pas la première place si sa date interne est connue. Tester aussi doublons, préférences plus récentes, dates absentes, conteneur incomplet et archive altérée.

## 5. Restaurer et transférer entre moteurs

Parcours proposé — choisir une partie ou une archive → sélectionner le moteur et le compte cibles → comparer les progressions → confirmer → vérifier le résultat. Conserver la source. Avertir si la destination est plus récente.

- Publier une matrice directionnelle de compatibilité par format et version. Commencer par la restauration sur le même moteur, puis tester LARP AMD ↔ LarpCity et les routes Vodka. Exiger une partie effectivement chargée et sauvegardée à nouveau avant de déclarer une route compatible.
- Bloquer les écritures si le jeu tourne, si les fichiers changent, si les chemins désignent la même cible ou si le format ou le compte sont incompatibles. Laisser la consultation disponible.
- Vérifier l’espace libre et les chemins des archives. Sauvegarder la cible, préparer les conteneurs complets et leurs index dans un dossier temporaire sur le volume cible, vérifier les empreintes puis remplacer avec journal de reprise. Préserver les préférences et les autres parties. Si leur séparation est incertaine, bloquer le transfert.
- En cas d’échec, rétablir la cible et permettre la reprise après interruption. Afficher l’archive de secours et une action Annuler après succès.

**Validation** — simuler disque plein, interruption, archive contenant un chemin sortant, conflit de compte et échec de vérification. Comparer les empreintes avant et après annulation. Vérifier que la source et les parties voisines restent intactes.

## Contrôles avant livraison

Compléter src/Avalonia/LauncherSmokeTest.cs et tests/Sprint.ps1 avec des profils anciens et les quatre moteurs simulés. Exécuter les deux suites à chaque changement partagé.

~~~powershell
dotnet build SixLauncher.csproj
dotnet run --project SixLauncher.csproj -- --smoke-test
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Sprint.ps1
~~~

Compléter sous Windows avec des parties de test isolées et documenter dans le README les réglages disponibles, les langues, les routes vérifiées et la procédure de récupération.

## État de livraison — 17 décembre 2026

- **Sprint 1 — inventaire.** Livré dans `docs/sprint-1-inventaire.md`, `docs/inventaire-larpcity.md`, `docs/inventaire-vodka.md` et `docs/inventaire/`.
- **Sprint 2 — internationalisation.** Livré pour Avalonia et WPF avec six catalogues complets (`en`, `fr`, `es`, `pt-BR`, `zh-Hans`, `ar`), détection/repli, mémoire du choix, RTL arabe, polices de repli et tests clavier/persistance. La langue du jeu reste un réglage distinct.
- **Sprint 3 — réglages.** Catalogue partagé complété par les sources natives des paquets : toutes les clés `settings.ini` de LarpCity, les lignes et clés LARP AMD, les commandes `controls.ini`, les fichiers Vodka `settings.ini`, `bindings.ini` et `uw-options.ini`, ainsi que les options de lancement documentées. Recherche inter-onglets, valeurs libres, notes de redémarrage/non-validation, dépendances de variantes, réinitialisation par section avec défauts versionnés, conservation des clés inconnues et `prompts` Xbox/PlayStation sont couverts par les deux interfaces.
- **Sprint 4 — progression.** Service de scan/datation ASAV v2, séparation des préférences et du profil joueur, dates fiables ou estimées, égalités explicites, archives ZIP vérifiées avec empreintes et dates, import/export, archivage automatique différé et reprise de l’instantané en attente.
- **Sprint 5 — restauration et transferts.** Matrice directionnelle publiée dans [matrice-compatibilite-sauvegardes.md](matrice-compatibilite-sauvegardes.md), sélection du compte cible, contrôle d’espace et d’empreintes, sauvegarde de secours vérifiée, journal transactionnel `prepared`/`verified`/`completed`/`undoPrepared`, annulation et reprise automatique au démarrage. Les routes inter-moteurs restent volontairement bloquées tant qu’elles n’ont pas été chargées puis resauvegardées en jeu.

Limites explicitement conservées : aucun moteur n’a été lancé pendant les tests automatisés ; les routes inter-moteurs, l’effet réel des options `[untested]` et les champs propres au lanceur natif Vodka non convertibles en option moteur ou variable documentée restent à valider sur un hôte Windows avec le jeu. Les tests synthétiques ne sont jamais présentés comme une validation en jeu.
