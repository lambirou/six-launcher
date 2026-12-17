# Matrice directionnelle de compatibilité des sauvegardes

Mise à jour : 17 décembre 2026.

La matrice est indexée par moteur et build source, moteur et build cible, et version du format de jeu. Le service `SaveManager` la consulte avant toute écriture. Une route absente ou marquée **non validée en jeu** est refusée avec `save.error.routeUnverified`; l’interface continue d’afficher le statut et la compatibilité de la sélection.

## Routes publiées

| Source → Cible | LARP AMD 4.7.3 | LarpCity v1.3.1-amd-rc.4 | Vodka 0.7.7 | Vodka RDNA 1.4.1 |
| --- | --- | --- | --- | --- |
| **LARP AMD 4.7.3** | Même build : activée | Non validée en jeu — bloquée | Non validée en jeu — bloquée | Non validée en jeu — bloquée |
| **LarpCity v1.3.1-amd-rc.4** | Non validée en jeu — bloquée | Même build : activée | Non validée en jeu — bloquée | Non validée en jeu — bloquée |
| **Vodka 0.7.7** | Non validée en jeu — bloquée | Non validée en jeu — bloquée | Même build : activée | Non validée en jeu — bloquée |
| **Vodka RDNA 1.4.1** | Non validée en jeu — bloquée | Non validée en jeu — bloquée | Non validée en jeu — bloquée | Même build : activée |

Les tests automatisés utilisent ASAV v2 et enregistrent une route synthétique dans une instance privée de `SaveCompatibilityMatrix` pour vérifier la transaction (copie temporaire, empreinte, sauvegarde de secours, annulation, reprise). Cette inscription n’est jamais publiée par l’application.

## Preuve exigée avant d’activer une route

1. Utiliser deux installations isolées et des copies de test, jamais les sauvegardes personnelles.
2. Charger la partie dans le moteur cible, la sauvegarder à nouveau et confirmer que la progression, le profil, les commandes et la date sont cohérents.
3. Relever les builds exacts, la version ASAV, les empreintes avant/après et la date du test.
4. Ajouter une preuve structurée à la matrice uniquement pour le couple de builds testé. Un changement de build ou de format invalide la preuve et rétablit le blocage.

## États du journal de transfert

| État | Signification | Reprise automatique |
| --- | --- | --- |
| `prepared` | La cible a été copiée en secours et le dossier temporaire est prêt ; l’ancien dossier peut avoir été déplacé | Rétablit l’ancien dossier après vérification de son empreinte |
| `verified` | La nouvelle cible est vérifiée ; l’ancien dossier peut rester à nettoyer | Vérifie l’empreinte de la cible, inscrit la fin du transfert puis nettoie l’ancien dossier |
| `completed` | Transfert terminé et annulable | Aucune action automatique |
| `undoPrepared` | L’annulation est en cours et la cible transférée peut se trouver dans un dossier temporaire | Vérifie le secours, prépare et vérifie sa copie, puis termine l’annulation avant de nettoyer les dossiers temporaires |
| `needsAttention` | Le rollback ou une vérification a échoué | Tente une restauration sûre, sinon conserve les dossiers et signale l’erreur |

Toute empreinte inattendue, sauvegarde de secours absente ou corrompue conduit à conserver les fichiers et à demander une inspection manuelle. Le jeu doit être fermé avant toute reprise.
