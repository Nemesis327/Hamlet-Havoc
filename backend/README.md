# Backend — Base de données & infrastructure Docker

Ce dossier contient tout ce qui tourne **à côté** du jeu Unity : la base de données PostgreSQL et, à terme, les services réseau (Nginx, Redis, serveur de jeu).

> **En bref :** installez Docker Desktop une fois, puis `docker compose -f db/compose.yml up -d` depuis `backend/` démarre la base. C'est tout ce dont la plupart d'entre vous auront besoin.

---

## Sommaire

1. [Qui fait quoi](#1-qui-fait-quoi)
2. [Prérequis (à faire une seule fois)](#2-prérequis-à-faire-une-seule-fois)
3. [Premier lancement](#3-premier-lancement)
4. [Utilisation au quotidien](#4-utilisation-au-quotidien)
5. [Se connecter à la base pour voir les données](#5-se-connecter-à-la-base-pour-voir-les-données)
6. [Après un `git pull` : mettre sa base à jour](#6-après-un-git-pull--mettre-sa-base-à-jour)
7. [Règles de contribution](#7-règles-de-contribution)
8. [Dépannage](#8-dépannage)
9. [Aide-mémoire des commandes](#9-aide-mémoire-des-commandes)

---

## 1. Qui fait quoi

```
backend/
├── .env.example          ← modèle des variables (versionné)
├── .env                  ← VOS valeurs locales (jamais commité)
├── db/                   ← Base de données — responsable : Tarik
│   ├── compose.yml       ← définition du conteneur PostgreSQL
│   └── init/             ← scripts exécutés à la création de la base (dans l'ordre)
│       ├── 01_schema.sql         création des tables et index
│       ├── 02_regles.sql         règles du jeu (triggers) + vues v_classement, v_village
│       ├── 03_roles.sh           utilisateur limité pour le serveur de jeu
│       ├── 04_rgpd.sql           RGPD : dernière connexion, anonymisation, purge des inactifs
│       ├── 05_audit.sql          audit : colonnes cree_par / modifie_par, journal_audit
│       ├── 06_roles_admins.sh    un rôle par administrateur de la base (DB_ADMINS)
│       └── 04_donnees_test.sql   catalogue provisoire + 3 joueurs + 1 partie d'exemple
└── network/              ← Réseau (Nginx, Redis…) — responsable : Noa
```

| Membre | Ce qu'il fait dans `backend/` |
|---|---|
| **Tarik** (BDD) | Modifie `db/` : schéma, scripts, configuration PostgreSQL |
| **Noa** (Réseau) | Modifie `network/` et le `docker-compose.yml` racine |
| **Andy, Ilyes, Théo** (Dev) | **Ne modifient rien** — lancent la base, la consultent, la réinitialisent |

Le seul fichier que **tout le monde** crée est son propre `.env` (voir §3).

---

## 2. Prérequis (à faire une seule fois)

### Windows

1. **WSL2** — dans PowerShell **en administrateur** :
   ```powershell
   wsl --install
   ```
   puis redémarrer le PC.
2. **Docker Desktop** — https://www.docker.com/products/docker-desktop/
   À l'installation, garder l'option *Use WSL 2*.
3. **Git LFS** (pour les images/sons du projet Unity) :
   ```powershell
   git lfs install
   ```
4. **(Recommandé) DBeaver Community** — pour visualiser la base : https://dbeaver.io/download/

### Vérifier l'installation

```powershell
docker --version
docker compose version
```
Les deux commandes doivent afficher un numéro de version.

---

## 3. Premier lancement

> ⚠️ **Docker Desktop doit être ouvert** (indicateur vert « Engine running » en bas à gauche) avant toute commande `docker`.

**1. Se placer dans `backend/`** (depuis la racine du dépôt) :
```powershell
cd backend
```
L'invite doit afficher `...\SAE-BUT3\backend>`.

**2. Créer son fichier `.env`** à partir du modèle :
```powershell
cp .env.example .env
```
Vous pouvez laisser les valeurs par défaut pour travailler en local. Ce fichier est ignoré par Git : **ne le commitez jamais**.

**3. Démarrer la base :**
```powershell
docker compose -f db/compose.yml up -d
```
Le premier lancement télécharge l'image PostgreSQL (~1–2 min).

**4. Vérifier qu'elle est prête :**
```powershell
docker compose -f db/compose.yml ps
```
La colonne `STATUS` doit indiquer `Up ... (healthy)`.

Au tout premier démarrage, PostgreSQL exécute automatiquement les scripts de `db/init/` : les tables et les données de test sont créées.

### Ce que la base vérifie toute seule

Les triggers de `02_regles.sql` refusent les données incohérentes, avec un message d'erreur en français. Par exemple :

| Situation refusée | Message |
|---|---|
| Bâtiment qui dépasse de la grille | `Le bâtiment "Château" en (18, 18) dépasse de la grille 20x20` |
| Deux bâtiments qui se chevauchent | `Le bâtiment "Mur" en (9, 9) chevauche un autre bâtiment` |
| Trop de bâtiments d'un type | `Limite atteinte : 1 "Château" maximum par village` |
| Village trop cher | `Budget de construction dépassé : 360 + 150 > 500` |
| Armée trop chère | `Budget d'unités dépassé : 190 + 160 > 300` |
| Déployer une unité non achetée | `Plus d'unité de ce type disponible (1 déployée(s) sur 1)` |
| Joueur qui n'est pas dans la partie | `Le joueur 3 ne participe pas à la partie 1` |
| 4e manche dans un BO3 | `La partie 1 est en BO3, la manche 4 est impossible` |

Ces vérifications ne remplacent pas celles du jeu : elles servent de filet de sécurité côté serveur.

### Correspondance avec le code Unity

| Code Unity | Base de données |
|---|---|
| `Money.buildingMoney` (phase 1) | `manche.ressources_batiments` |
| `Money.unitMoney` (phase 2) | `manche.ressources_unites` |
| `GridManager.width` / `height` | `partie.largeur_grille` / `hauteur_grille` (20 par défaut) |
| `Node.x` / `Node.y` | `batiment_place.x` / `y` (cellule en bas à gauche du bâtiment) |
| `UnitInventory` | `composition_armee` (quantité par type d'unité) |
| Nom du prefab d'un bâtiment / d'une unité | `type_batiment.code` / `type_unite.code` |

---

## 4. Utilisation au quotidien

Toutes les commandes se lancent **depuis `backend/`**.

| Je veux… | Commande |
|---|---|
| Démarrer la base | `docker compose -f db/compose.yml up -d` |
| Arrêter la base (données conservées) | `docker compose -f db/compose.yml stop` |
| Redémarrer la base | `docker compose -f db/compose.yml start` |
| Voir si elle tourne | `docker compose -f db/compose.yml ps` |
| Voir les logs | `docker compose -f db/compose.yml logs -f db` (quitter : `Ctrl+C`) |

**Bon à savoir :**
- Fermer Docker Desktop arrête la base, mais **les données ne sont pas perdues** : elles sont stockées dans un volume Docker (`db_data`).
- La base n'utilise pas de ressources tant que Docker Desktop est fermé.

---

## 5. Se connecter à la base pour voir les données

### Avec DBeaver (recommandé)

*Base de données → Nouvelle connexion → PostgreSQL*, puis :

| Champ | Valeur |
|---|---|
| Hôte | `localhost` |
| Port | `5432` |
| Base de données | valeur de `POSTGRES_DB` dans votre `.env` (par défaut `sae_jeu`) |
| Utilisateur | valeur de `POSTGRES_USER` (par défaut `admin`) |
| Mot de passe | valeur de `POSTGRES_PASSWORD` |

DBeaver propose de télécharger le pilote PostgreSQL la première fois : acceptez.

Les tables sont dans *sae_jeu → Schémas → public → Tables*. Clic droit sur `public` → *Afficher le diagramme* pour voir le schéma complet.

### En ligne de commande

```powershell
docker compose -f db/compose.yml exec db psql -U admin -d sae_jeu
```
Quelques commandes utiles dans `psql` : `\dt` (lister les tables), `\d joueur` (structure d'une table), `\q` (quitter).

Pour modifier le catalogue, connectez-vous plutôt avec **votre** rôle (créé par `06_roles_admins.sh` depuis `DB_ADMINS`) : le journal d'audit enregistre alors votre nom.

```powershell
docker compose -f db/compose.yml exec db psql -U tarik -d sae_jeu
```

Qui a modifié quoi (les plus récents d'abord) :

```sql
SELECT date, auteur, action, table_nom, ligne, colonnes, details FROM v_journal_audit LIMIT 20;
```

Maintenance mensuelle (comptes inactifs depuis 3 ans, journal de plus d'un an) :

```sql
SELECT fn_purger_comptes_inactifs(), fn_purger_journal_audit();
```

### Depuis le code (serveur de jeu / API)

Le code **ne doit pas** utiliser le compte `admin`. Il utilise le compte limité défini par `DB_USER_JEU` / `DB_PASSWORD_JEU` :

| Contexte | Hôte | Port |
|---|---|---|
| Programme lancé sur votre PC (Unity, Rider…) | `localhost` | `5432` |
| Programme lancé dans un conteneur Docker du même Compose | `db` | `5432` |

---

## 6. Après un `git pull` : mettre sa base à jour

Les scripts de `db/init/` ne sont exécutés **qu'à la création** de la base. Si un `git pull` a modifié un fichier de `db/init/`, votre base locale ne le sait pas : il faut la recréer.

```powershell
docker compose -f db/compose.yml down -v
docker compose -f db/compose.yml up -d
```

> ⚠️ `down -v` **supprime toutes les données** de votre base locale (y compris ce que vous avez ajouté à la main). Ce n'est pas grave en développement : la base est recréée à partir des scripts, avec les données de test.

Pour savoir si c'est nécessaire, regardez si `git pull` mentionne des fichiers dans `backend/db/init/`.

---

## 7. Règles de contribution

1. **Ne modifiez pas les dossiers d'un autre membre** (`db/` → Tarik, `network/` → Noa). Besoin d'une nouvelle table, d'une colonne, d'une donnée de test ? Demandez au responsable ou ouvrez une *Issue* GitHub.
2. **Ne commitez jamais `.env`** ni aucun mot de passe réel. Si vous ajoutez une variable dans votre `.env`, ajoutez-la aussi dans `.env.example` avec une valeur factice.
3. **Fins de ligne :** les fichiers `.sh`, `.sql`, `.yml`, `.conf` et `Dockerfile` doivent être en **LF** (pas CRLF). Dans VS Code, vérifiez en bas à droite. Le `.gitattributes` du dépôt s'en charge normalement à la validation.
4. **Ne modifiez pas un script SQL déjà fusionné dans `main`** : ajoutez un nouveau fichier numéroté (`04_…sql`) pour que tout le monde puisse suivre l'évolution du schéma.
5. **Testez avant de pousser :** `down -v` puis `up -d` doit fonctionner sans erreur dans les logs.
6. Toute modification de `backend/` passe par une **pull request** relue par le responsable concerné.

---

## 8. Dépannage

| Symptôme | Cause probable | Solution |
|---|---|---|
| `error during connect ... dockerDesktopLinuxEngine` | Docker Desktop n'est pas lancé | Ouvrir Docker Desktop, attendre l'indicateur vert, relancer |
| `open ...\db\compose.yml: The system cannot find the path specified` | Le terminal n'est pas dans `backend/` | `cd backend` puis relancer |
| `cp : Impossible de trouver le chemin d'accès ... .env.example` | Même cause | `cd backend` |
| `env file ... .env not found` | Le `.env` n'a pas été créé | `cp .env.example .env` |
| `port is already allocated` / `bind: address already in use` sur 5432 | Un PostgreSQL est déjà installé et lancé sur votre PC | Arrêter le service PostgreSQL de Windows (*Services* → `postgresql-…` → Arrêter), ou changer `"5432:5432"` en `"5433:5432"` **dans votre copie locale uniquement** et utiliser le port 5433 dans DBeaver |
| Logs : `/bin/bash^M: bad interpreter` ou `$'\r': command not found` | Un script `.sh` est en CRLF | Ouvrir le fichier dans VS Code, passer en **LF**, enregistrer, puis `down -v` / `up -d` |
| Les tables n'ont pas changé après un `git pull` | Les scripts d'init ne tournent qu'à la création | `down -v` puis `up -d` (§6) |
| DBeaver : `password authentication failed` | Le `.env` a été modifié après la création de la base | `down -v` puis `up -d` pour recréer la base avec les nouveaux identifiants |
| Statut `unhealthy` ou conteneur qui redémarre en boucle | Erreur dans un script d'init | `docker compose -f db/compose.yml logs db` et chercher la ligne `ERROR` ; prévenir Tarik |

Toujours bloqué ? Envoyez à Tarik la commande lancée **et** le message d'erreur complet (ou la sortie de `docker compose -f db/compose.yml logs db`).

---

## 9. Aide-mémoire des commandes

À lancer depuis `backend/` :

```powershell
# Première fois
cp .env.example .env

# Démarrer / arrêter
docker compose -f db/compose.yml up -d
docker compose -f db/compose.yml stop
docker compose -f db/compose.yml start

# État et logs
docker compose -f db/compose.yml ps
docker compose -f db/compose.yml logs -f db

# Réinitialiser complètement (efface les données locales)
docker compose -f db/compose.yml down -v
docker compose -f db/compose.yml up -d

# Console SQL
docker compose -f db/compose.yml exec db psql -U admin -d sae_jeu
```

> Quand le fichier `backend/docker-compose.yml` commun sera en place, `-f db/compose.yml` ne sera plus nécessaire : `docker compose up -d` lancera tous les services (base, Nginx, Redis…).
