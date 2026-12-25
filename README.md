# Vosges Mania - Flipper 3D

Projet de flipper 3D développé sous **Unity 6000.6.0f1 + URP 17.6.0** dans le cadre du BUT Informatique.
Le jeu propose une expérience d'arcade articulée autour de trois tables thématiques (Campus & Forêt vosgienne sur `VosgesMania`, l'Atelier des Vosges sur `Industries`, et Galaxie — Horizon sur `GalaxieHorizon`), un système de score avec multiplicateurs, un classement mondial en ligne (Top 100) et une gestion complète du cycle de partie.

---

## Sommaire

1. [Présentation du projet](#présentation-du-projet)
2. [Commandes du jeu](#commandes-du-jeu)
3. [Fonctionnalités et règles du jeu](#fonctionnalités-et-règles-du-jeu)
4. [Configuration et équilibrage](#configuration-et-équilibrage)
5. [Installation et exécution](#installation-et-exécution)
6. [Classement en ligne et modération](#classement-en-ligne-et-modération)
7. [Auteurs](#auteurs)

---

## 1. Présentation du projet

Ce projet a été réalisé en C# avec le moteur de jeu Unity (URP). L'objectif était de concevoir un jeu de flipper jouable, modulaire et fidèle aux mécaniques classiques des machines physiques :

- Physique réaliste de la bille et des batteurs.
- Système de score dynamique avec combos, multiplicateurs et bonus de fin de bille.
- Architecture multi-scènes gérant la progression entre les tables.
- Menu principal avec sauvegarde locale du meilleur score, classement mondial et accès direct aux tables **Vosges Mania** et **Galaxie**.
- Table **Galaxie — Horizon** : table originale à trois flippers, trou noir, aimant « fronde », Station qui amarre les billes, cinq missions planètes et multiballs.
- Options (menu principal et pause) : volume, difficulté (Novice / Standard / Expert, mémorisée), remappage des touches, retour au menu et sortie.
- Support du clavier et de la borne xin-mo (flippers et lanceur).
- Cartes d'instructions directement intégrées sur la table (apron).

---

## 2. Commandes du jeu

Les contrôles par défaut sont configurables dans **Options** depuis le menu principal ou la pause :

| Action | Touche |
| :--- | :--- |
| **Batteur gauche** | `Q` ou `A` |
| **Batteur droit** | `D` |
| **Batteur secondaire** | `E` ou `R` (quand la table en possède un) |
| **Lanceur de bille (Plunger)** | `Espace` (maintenir pour jauger la force, relâcher pour lancer) |
| **Tilt gauche / droite** | Flèches `←` / `→` (disposition alternative : `A` / `D`) |
| **Pause** | `Échap` |
| **Valider / Rejouer** | `Entrée` |

*Note : Les commandes sont également consultables directement dans le jeu depuis le bouton "Options" du menu principal et sur la plaque de gauche du flipper.*

---

## 3. Fonctionnalités et règles du jeu

### Déroulement d'une partie
- Le joueur dispose de **3 billes** au départ.
- Des billes supplémentaires peuvent être débloquées en franchissant certains paliers de score.
- La bille est perdue lorsqu'elle tombe dans le drain inférieur.

### Progression entre les niveaux
La progression ne dépend pas uniquement de la perte des billes, mais du score accumulé :
- **Table 1 : Vosges Mania — Campus & Forêt** (`Assets/Scenes/VosgesMania.unity`)
  - Cibles simples, cibles matières, bumpers et rampes spécifiques (Vosges et IUT).
  - **Palier de passage :** 2 000 000 points.
  - Dès que le score atteint ce palier, la porte de progression (`ScoreProgressionGate`) déclenche automatiquement la transition vers la table suivante.
- **Table 2 : Industries — Atelier des Vosges** (`Assets/Scenes/Industries.unity`)
  - Deuxième environnement avec barème et contraintes de jeu plus exigeants.

- **Table Galaxie — Horizon** (`Assets/Scenes/GalaxieHorizon.unity`) : table originale, plan, modèles, affiche et règles compris. Accessible depuis le bouton **GALAXIE** du menu principal, indépendamment de la progression Vosges Mania → Industries.
  - **Mécanismes** : trou noir qui avale puis recrache la bille par un jet, aimant « fronde » (la bille est retenue, un flipper la tire vers le tir visé), disque tournant, trois flippers, deux rampes, Station qui amarre les billes, rétrofusée, boucliers.
  - **Règles** (`Assets/Scripts/Horizon/HorizonRules.cs`) : cinq missions planètes, trois multiballs et un final « Big Bang », tirs d'adresse, combos, bille bonus.
  - **Géométrie** : source unique `Tools/galaxie/plan_table.py` (cotes en mm) → `Assets/Data/HorizonLayout.json`. Modèles : `Tools/blender/build_horizon.py`. Impressions : `Tools/galaxie/horizon_art.py`.
  - **Flipper > Galaxie > Construire Galaxie Horizon** régénère toute la scène ; les réglages faits à la main dans cette scène sont alors perdus.
- **Ancienne table Galaxie — Odyssée Galactique** (`Assets/Scenes/Galaxie.unity`)
  - Remplacée par **Horizon** dans le menu et dans la version web. La scène reste dans le projet : le générateur d'Horizon y reprend l'interface et les gestionnaires.
  - **Base technique : la table Industries** (même plateau et même physique VPE). Le décor, les matériaux, les textes et les règles sont propres à Galaxie ; Industries n'est pas modifiée.
  - **Boucle principale** : trois étoiles d'une constellation (Lyre à gauche, Orion à droite), puis la rampe, puis le trou de ver. Les deux constellations livrées ensemble lancent le multiball « Alignement galactique ».
  - **Mécaniques propres à la table** :
    - **Quatre planètes → Supernova** : chaque bumper touché allume son anneau. Les quatre alignés ouvrent une supernova de 12 s (multiplicateur en hausse, bonus à chaque coup).
    - **Trou de ver** : la bille captée par le scoop ressort au-dessus de l'un des quatre couloirs du haut.
    - **Trou noir** : trois étoiles touchées l'ouvrent ; trois coups le referment.
  - **Odyssée en sept étapes**, affichée sur le fronton : Décollage (rampe), Constellation, Pluie d'étoiles (4 couloirs du haut), Comète de feu (12 tours de spinner), Trou de ver (×2), Supernova, Trou noir. Elle recommence avec un bonus une fois terminée.
  - **Ambiance spatiale originale** : boucle musicale synthétisée de 32 s (`Assets/Audio/Galaxie/AmbianceGalaxie.wav`) propre à Galaxie.
  - Mêmes contrôles clavier / borne que Vosges Mania ; difficulté et options partagées.
  - **Flipper > Galaxie > Réappliquer l'habillage** remet le thème sur la scène existante ; **Repartir d'Industries…** la recopie entièrement (les réglages manuels sont alors perdus). Côté fichiers, régénérer les visuels via `python Tools/galaxie/generate_art.py` et l'ambiance via `python Tools/galaxie/generate_audio.py`.

### Système de score et combos
- **Multiplicateur global :** Peut monter jusqu'à ×5 en enchaînant les rampes ou en complétant des séries de cibles.
- **Combo Tracker :** Réaliser des tirs consécutifs dans un intervalle de temps réduit applique un bonus exponentiel.
- **Bonus de fin de bille :** À chaque perte de bille (hors tilt), un décompte de points est calculé selon le nombre de rampes empruntées et le niveau de combo maximal atteint.
- **Gestion du Tilt :** Secouer abusivement la table entraîne un avertissement, puis le blocage temporaire des batteurs et la perte des bonus de la bille en cours.

---

### Points clés de conception :
- **Persistance du record :** Le meilleur score est sauvegardé localement via l'API `PlayerPrefs` (`VosgesTilt_HighScore`) et synchronisé automatiquement sur le HUD, le fronton et le menu principal.
- **Classement mondial :** À la fin d'une partie, le joueur peut saisir trois lettres (A–Z) pour inscrire son score dans le Top 100 en ligne. Les pseudos insultants sont refusés et les anciennes entrées offensantes sont masquées.
- **ScriptableObjects :** Le barème des points (`ScoreConfig`), la progression (`ProgressionConfig`), les difficultés (`DifficultyConfig`) et les réglages audio/mécaniques sont isolés du code dans des fichiers `.asset`, permettant d'ajuster l'équilibrage sans recompiler le projet.

---

## 4. Configuration et équilibrage

Les paramètres principaux peuvent être ajustés directement depuis l'inspecteur Unity :

1. **Seuil de changement de niveau :**  
   Fichier `Assets/Resources/Progression/ProgressionConfig.asset`  
   Variable : `Score Threshold` (par défaut `2 000 000`).

2. **Valeur des points par élément :**  
   Fichier `Assets/Config/NeutralScore.asset`  
   Contient la table des gains pour chaque cible, rampe, bumper, combo et bonus de multiball.

3. **Tolérance du Tilt et billes bonus :**
   Fichiers `Assets/Config/Difficulte_Novice.asset`, `Difficulte_Standard.asset` et `Difficulte_Expert.asset`.
   Ajustent le nombre de secousses autorisées, la vitesse maximale de la bille et les paliers d'extra ball. Le niveau actif se choisit dans **Options** et il est conservé dans `PlayerPrefs` (`VosgesTilt_Difficulty`).

---

## 5. Installation et exécution

### Prérequis
- **Unity 6000.6.0f1** avec le module WebGL et/ou Windows installé.
- **Git LFS** : les modèles, textures et polices sont suivis en LFS. Après le clone, exécuter :
  ```bash
  git lfs pull
  ```

### Lancement du projet dans l'éditeur
1. Cloner le dépôt :
   ```bash
   git clone <url-du-depot>
   ```
2. Ouvrir **Unity Hub**, cliquer sur **Add** et sélectionner le dossier racine du projet.
3. Vérifier la configuration des scènes dans **File > Build Settings...** :
   - Index `0` : `Assets/Scenes/MainMenu.unity`
   - Index `1` : `Assets/Scenes/Main.unity`
   - Index `2` : `Assets/Scenes/VosgesMania.unity`
   - Index `3` : `Assets/Scenes/Industries.unity`
   - Index `4` : `Assets/Scenes/Galaxie.unity`
   - Index `5` : `Assets/Scenes/GalaxieHorizon.unity`
4. Ouvrir la scène `MainMenu` et lancer le mode **Play**.
5. Pour un build WebGL : menu **Pinball > WebGL > Build Vosges Mania** (ou `-executeMethod BuildWebGL.BuildFromCommandLine` en batchmode).

---

## 6. Classement en ligne et modération

Le classement est hébergé sur Supabase. Les migrations SQL sont dans [`supabase/migrations/`](supabase/migrations/) et doivent être appliquées dans l'ordre :

- `20261123070000_flipper_scores.sql` : table des scores et Top 100.
- `20261123163000_flipper_run_tickets.sql` : tickets de partie et contrôles anti-triche.
- `20261222120000_flipper_initials_moderation.sql` : liste des pseudos interdits, masquage des anciennes entrées offensantes en `XXX` et rejet côté serveur des nouvelles soumissions insultantes.

Le client applique la même validation avant l'envoi (message explicite et bouton désactivé) et masque les entrées offensantes reçues de l'ancien classement, même si la migration SQL n'a pas encore été déployée.

---

## 7. Auteurs

Projet développé dans le cadre du cursus BUT Informatique (3ème année) :
- Équipe de développement : TAS Tom, CESAR Lucas, HOJA Valentin et FREY Alyssia
