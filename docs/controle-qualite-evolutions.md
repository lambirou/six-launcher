# Contrôle qualité de SixLauncher du 17 décembre 2026

Révision examinée `a9cfb77` • [Plan](plan-evolutions.md) • Avalonia v3 et WPF v2

**Avis défavorable à la livraison des écritures sur les parties.** Les lots sont séparables. Conserver la consultation et les routes inter-moteurs bloquées. Le code applicatif est resté inchangé.

## Résultats des essais

Les deux compilations et les deux suites du plan passent sous Windows. Pour Avalonia, utilisation du SDK de `.build-cache`, des dépendances locales, de `build --no-restore` puis de `run --no-build -- --smoke-test`. Avertissement NU1900, audit des vulnérabilités NuGet indisponible. Quatre moteurs simulés et huit écrans aux largeurs 1440, 1320, 1180, 390 et 340 px. Pour WPF, `build.ps1` puis `tests/Sprint.ps1` sous Windows PowerShell en STA pour les tests. Comparaison indépendante des JSON avec l’anglais, 506 clés par langue, aucune valeur vide ni différence de paramètres de format détectée.

### Contre-tests reproduits hors des suites

Avec le SaveManager de dist/six-launcher.exe et un répertoire temporaire neuf par cas, créer saves/account/title/slot/progress contenant « new ». Dans save-transfer-journal.json, renseigner TargetRoot, TargetContainer, une TargetFingerprint calculée avec HashDirectory pour les deux premiers cas et différente du contenu présent pour les deux derniers et BackupPath sous save-backups. Utiliser des chemins absolus. Ces essais isolent la gestion du journal sans charger de partie.

| Gravité | État et action | Observation | Critère de correction |
| --- | --- | --- | --- |
| Bloquant | completed, secours référencé absent, UndoLastTransfer | Succès et cible supprimée | Refuser si un secours attendu manque. Conserver la cible et le journal. |
| Bloquant | undoPrepared, même secours absent, RecoverInterruptedTransfer | Succès et cible supprimée au lieu d’une reprise sûre | Préserver aussi UndoTempPath jusqu’à vérification du résultat. |
| Bloquant | completed, secours contenant « old » avec BackupFingerprint calculée par HashDirectory, UndoLastTransfer | Succès et « new » remplacé par « old » malgré la divergence de TargetFingerprint | Avant déplacement, comparer la cible à l’empreinte de fin de transfert. Refuser si elle a changé. |
| Majeur | verified, cible divergente, OldPath absent, RecoverInterruptedTransfer | Succès « recovered » sans réparation, contenu « new » inchangé | Signaler le conflit et conserver les éléments de reprise. |

Voir [SaveTransfer.cs](../src/Core/SaveTransfer.cs) lignes 600–633, 654–676 et 731–758. Distinguer le cas légitime où aucune cible n’existait avant transfert. Ajouter ces cas aux deux suites avec contrôle des empreintes.

### Autres écarts relevés à la lecture

- **Bloquant, fin de transaction** — SaveTransfer.cs lignes 558–579 et 874. Après suppression de oldPath, un échec d’écriture de completed déclenche la suppression de la nouvelle cible alors que oldPath ne peut plus être renommé. Le secours externe peut encore exister. Écrire le journal par remplacement atomique, conserver la cible vérifiée et tester une panne à chaque transition.
- **Majeur, archivage différé** — SaveTransfer.cs lignes 149–162. Un scan inaccessible ou ne contenant que des parties invalides peut aboutir à « aucun changement » et effacer l’instantané en attente. Tester une indisponibilité temporaire suivie d’un retour du dossier. Conserver l’instantané tant que le scan est incertain.
- **Majeur, égalités** — [Pages.cs](../src/UI/Pages.cs) lignes 156–186. Quand Latest est nul, la première partie devient la source et son chemin est mémorisé malgré l’égalité affichée. Exiger une sélection explicite avant archivage ou transfert en cas d’ambiguïté.
- **Confirmation incomplète** — Pages.cs lignes 319–351 et ressources save.restore.confirm et save.transfer.confirm. Le compte cible et la build manquent dans la confirmation. La date cible apparaît seulement si elle est plus récente. Présenter les deux progressions et les identités avant validation.

## Couverture du plan

| Lot | Bilan |
| --- | --- |
| 1. Inventaire | Partiel. La matrice principale décrit quatre builds de référence. Elle ne démontre pas la comparaison par clé pour 4.5.1, 4.6 et chaque import. Les deux Vodka restent à qualifier sur des sauvegardes réelles. |
| 2. Langues | Parité structurelle validée. Reste à contrôler visuellement les glyphes chinois et arabes, les chemins, les pluriels et la navigation manette en RTL sur les deux interfaces. |
| 3. Réglages | Catalogue partagé et exclusion de prompts en 4.5.1 présents. Vérifier les défauts par build, car NativeCatalog.cs lignes 257–264 peut retenir le premier choix ou une chaîne vide sans défaut explicite. Les symboles en jeu après relance restent à vérifier. |
| 4. Progression | Scan, datation et archives couverts sur données synthétiques. Réserves sur les égalités et la reprise de l’archivage différé. |
| 5. Transfert | Refus inter-moteurs conforme à la prudence du plan. Annulation et reprise bloquantes même pour une restauration sur build identique. |

Aucun jeu lancé ni fichier personnel utilisé pour les contre-tests. Avant feu vert, rejouer les deux suites enrichies, puis vérifier sur des copies isolées les sauvegardes manuelle et automatique, le changement de préférences seul et le chargement suivi d’une nouvelle sauvegarde pour chaque route envisagée.


## Corrections apportées après le contrôle

- Les mises à jour du journal passent par un remplacement atomique. Le transfert garde l’ancien dossier jusqu’à l’inscription de l’état final. Une reprise qui détecte une cible divergente renvoie une erreur et conserve le journal.
- L’annulation vérifie l’empreinte de la progression transférée et le secours attendu. Elle prépare la copie du secours sur le volume de destination et conserve le dossier déplacé jusqu’à la vérification et à l’inscription du résultat.
- L’archivage différé garde l’instantané si la racine connue est indisponible ou si une partie est incomplète. En cas d’égalité, la page des parties attend une sélection explicite.
- La confirmation indique la build, le compte et la progression cible. La réinitialisation conserve les réglages natifs dont le défaut est inconnu.
- Les paquets et la compilation par défaut utilisent Avalonia. La suite WPF faisait encore partie de la validation à cette étape. Depuis son retrait, les contrôles de livraison passent par Avalonia.

Les vérifications en jeu, l’inventaire par clé des builds absentes et les contrôles visuels ou manette restent des éléments de validation distincts. Les routes inter-moteurs restent bloquées tant que les essais de chargement et de nouvelle sauvegarde en jeu manquent.

Avant le retrait de WPF, la suite historique et le test de la publication autonome Avalonia passaient sous Windows. Le ZIP de contrôle contient un seul exécutable SixLauncher, et son SHA-256 correspond au fichier de contrôle.
