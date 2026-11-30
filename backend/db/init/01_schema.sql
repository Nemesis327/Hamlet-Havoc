-- =====================================================================
--  SAE BUT3 - Base de données du jeu
--  01_schema.sql : création des tables et des index
-- ---------------------------------------------------------------------
--  Schéma v1, aligné sur le code Unity existant (05-06/10/2026) :
--   - Money.cs (branche theo)        -> deux budgets par manche :
--                                       bâtiments (phase 1) et unités (phase 2)
--   - GridManager.cs / Node.cs (ilyes) -> grille logique de cellules entières
--                                       (x, y), 20 x 20 par défaut
--   - BuildingInventory / UnitInventory -> quantités par type de bâtiment / d'unité
--  Les règles métier (budgets, chevauchements, limites de la grille...)
--  sont vérifiées dans 02_regles.sql.
-- =====================================================================

BEGIN;

-- =====================================================================
--  1. Comptes joueurs
-- =====================================================================
CREATE TABLE joueur (
    id             BIGINT       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    pseudo         VARCHAR(32)  NOT NULL UNIQUE,
    email          VARCHAR(255) NOT NULL UNIQUE,
    hash_mdp       TEXT         NOT NULL,          -- haché par l'API (bcrypt/Argon2), jamais en clair
    mmr            INTEGER      NOT NULL DEFAULT 1000 CHECK (mmr >= 0),
    date_creation  TIMESTAMPTZ  NOT NULL DEFAULT now(),
    CHECK (length(trim(pseudo)) >= 3)
);

COMMENT ON TABLE  joueur     IS 'Comptes des joueurs';
COMMENT ON COLUMN joueur.mmr IS 'Niveau du joueur, utilisé par le matchmaking';

-- =====================================================================
--  2. Catalogue : données de jeu (lecture seule pour le serveur)
-- =====================================================================
CREATE TABLE type_batiment (
    id               SMALLINT    GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    code             VARCHAR(30) NOT NULL UNIQUE,   -- identifiant stable côté Unity (nom du prefab)
    nom              VARCHAR(50) NOT NULL UNIQUE,   -- nom affiché
    cout             INTEGER     NOT NULL CHECK (cout >= 0),
    pv               INTEGER     NOT NULL CHECK (pv > 0),
    largeur          SMALLINT    NOT NULL DEFAULT 1 CHECK (largeur > 0),   -- en cellules
    hauteur          SMALLINT    NOT NULL DEFAULT 1 CHECK (hauteur > 0),   -- en cellules
    degats           INTEGER     NOT NULL DEFAULT 0 CHECK (degats >= 0),
    portee           SMALLINT    NOT NULL DEFAULT 0 CHECK (portee >= 0),   -- en cellules
    est_principal    BOOLEAN     NOT NULL DEFAULT false,
    max_par_village  SMALLINT    CHECK (max_par_village > 0)               -- NULL = illimité
);

-- Un seul type de bâtiment peut être le bâtiment principal (château)
CREATE UNIQUE INDEX type_batiment_un_seul_principal
    ON type_batiment (est_principal) WHERE est_principal;

COMMENT ON COLUMN type_batiment.code IS 'Identifiant utilisé par Unity pour retrouver le prefab';

CREATE TABLE type_unite (
    id                 SMALLINT    GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    code               VARCHAR(30) NOT NULL UNIQUE,
    nom                VARCHAR(50) NOT NULL UNIQUE,
    cout               INTEGER     NOT NULL CHECK (cout >= 0),
    pv                 INTEGER     NOT NULL CHECK (pv > 0),
    degats             INTEGER     NOT NULL CHECK (degats >= 0),
    vitesse            SMALLINT    NOT NULL CHECK (vitesse > 0),   -- en centièmes de cellule par tick
    portee             SMALLINT    NOT NULL CHECK (portee >= 0),   -- en cellules
    cible_preferee_id  SMALLINT    REFERENCES type_batiment(id)    -- NULL = bâtiment le plus proche
);

COMMENT ON COLUMN type_unite.vitesse           IS 'Centièmes de cellule par tick (entier pour une simulation déterministe)';
COMMENT ON COLUMN type_unite.cible_preferee_id IS 'Cible prioritaire du pathfinding ; NULL = cible la plus proche';

-- =====================================================================
--  3. Parties et manches
-- =====================================================================
CREATE TABLE partie (
    id              BIGINT      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    joueur1_id      BIGINT      NOT NULL REFERENCES joueur(id),
    joueur2_id      BIGINT      NOT NULL REFERENCES joueur(id),
    format          SMALLINT    NOT NULL CHECK (format IN (3, 5)),          -- BO3 / BO5
    statut          VARCHAR(20) NOT NULL DEFAULT 'en_cours'
                    CHECK (statut IN ('en_cours', 'terminee', 'abandonnee')),
    vainqueur_id    BIGINT      REFERENCES joueur(id),
    largeur_grille  SMALLINT    NOT NULL DEFAULT 20 CHECK (largeur_grille > 0),  -- GridManager.width
    hauteur_grille  SMALLINT    NOT NULL DEFAULT 20 CHECK (hauteur_grille > 0),  -- GridManager.height
    seed            BIGINT      NOT NULL,                                    -- aléatoire reproductible
    date_debut      TIMESTAMPTZ NOT NULL DEFAULT now(),
    date_fin        TIMESTAMPTZ,
    CHECK (joueur1_id <> joueur2_id),
    CHECK (vainqueur_id IS NULL OR vainqueur_id IN (joueur1_id, joueur2_id)),
    CHECK (date_fin IS NULL OR date_fin >= date_debut),
    CHECK (statut = 'en_cours' OR date_fin IS NOT NULL)
);

COMMENT ON COLUMN partie.seed IS 'Graine aléatoire partagée par le serveur et les clients (simulation identique)';

CREATE TABLE manche (
    id                    BIGINT      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    partie_id             BIGINT      NOT NULL REFERENCES partie(id) ON DELETE CASCADE,
    numero                SMALLINT    NOT NULL CHECK (numero BETWEEN 1 AND 5),
    ressources_batiments  INTEGER     NOT NULL CHECK (ressources_batiments >= 0),  -- Money.buildingMoney (phase 1)
    ressources_unites     INTEGER     NOT NULL CHECK (ressources_unites >= 0),     -- Money.unitMoney (phase 2)
    vainqueur_id          BIGINT      REFERENCES joueur(id),                        -- NULL = en cours ou nulle
    date_debut            TIMESTAMPTZ NOT NULL DEFAULT now(),
    date_fin              TIMESTAMPTZ,
    UNIQUE (partie_id, numero),
    CHECK (date_fin IS NULL OR date_fin >= date_debut)
);

COMMENT ON COLUMN manche.ressources_batiments IS 'Budget de construction (phase 1), identique pour les deux joueurs';
COMMENT ON COLUMN manche.ressources_unites    IS 'Budget d''unités (phase 2), identique pour les deux joueurs';

-- =====================================================================
--  4. Contenu d'une manche
-- =====================================================================

-- Village : bâtiments placés par un joueur pendant la phase de préparation
CREATE TABLE batiment_place (
    id                BIGINT   GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    manche_id         BIGINT   NOT NULL REFERENCES manche(id) ON DELETE CASCADE,
    joueur_id         BIGINT   NOT NULL REFERENCES joueur(id),
    type_batiment_id  SMALLINT NOT NULL REFERENCES type_batiment(id),
    x                 SMALLINT NOT NULL CHECK (x >= 0),   -- cellule en bas à gauche
    y                 SMALLINT NOT NULL CHECK (y >= 0),
    UNIQUE (manche_id, joueur_id, x, y)
);

-- Armée : unités achetées par un joueur (UnitInventory)
CREATE TABLE composition_armee (
    manche_id      BIGINT   NOT NULL REFERENCES manche(id) ON DELETE CASCADE,
    joueur_id      BIGINT   NOT NULL REFERENCES joueur(id),
    type_unite_id  SMALLINT NOT NULL REFERENCES type_unite(id),
    quantite       SMALLINT NOT NULL CHECK (quantite > 0),
    PRIMARY KEY (manche_id, joueur_id, type_unite_id)
);

-- Déploiements : où et quand chaque unité est posée (permet le replay / la validation serveur)
CREATE TABLE deploiement (
    id             BIGINT   GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    manche_id      BIGINT   NOT NULL REFERENCES manche(id) ON DELETE CASCADE,
    joueur_id      BIGINT   NOT NULL REFERENCES joueur(id),   -- l'attaquant
    type_unite_id  SMALLINT NOT NULL REFERENCES type_unite(id),
    x              SMALLINT NOT NULL CHECK (x >= 0),
    y              SMALLINT NOT NULL CHECK (y >= 0),
    tick           INTEGER  NOT NULL CHECK (tick >= 0)
);

COMMENT ON COLUMN deploiement.tick IS 'Pas de simulation (temps fixe) auquel l''unité est posée';

-- Résultat de l'attaque de chaque joueur sur une manche
CREATE TABLE resultat_manche (
    manche_id          BIGINT       NOT NULL REFERENCES manche(id) ON DELETE CASCADE,
    joueur_id          BIGINT       NOT NULL REFERENCES joueur(id),   -- l'attaquant
    pct_destruction    NUMERIC(5,2) NOT NULL CHECK (pct_destruction BETWEEN 0 AND 100),
    etoiles            SMALLINT     NOT NULL CHECK (etoiles BETWEEN 0 AND 3),
    principal_detruit  BOOLEAN      NOT NULL DEFAULT false,
    temps_ms           INTEGER      CHECK (temps_ms >= 0),            -- durée pour atteindre ce résultat
    PRIMARY KEY (manche_id, joueur_id)
);

COMMENT ON TABLE resultat_manche IS 'Contient pourcentage, étoiles, destruction du principal et temps : couvre les variantes de condition de victoire';

-- =====================================================================
--  5. Index (PostgreSQL n'indexe pas automatiquement les clés étrangères)
-- =====================================================================
CREATE INDEX partie_joueur1_idx            ON partie (joueur1_id);
CREATE INDEX partie_joueur2_idx            ON partie (joueur2_id);
CREATE INDEX partie_en_cours_idx           ON partie (statut) WHERE statut = 'en_cours';
CREATE INDEX manche_partie_idx             ON manche (partie_id);
CREATE INDEX batiment_place_village_idx    ON batiment_place (manche_id, joueur_id);
CREATE INDEX deploiement_attaque_idx       ON deploiement (manche_id, joueur_id, tick);
CREATE INDEX joueur_mmr_idx                ON joueur (mmr);

COMMIT;
