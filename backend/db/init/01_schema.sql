-- =====================================================================
--  Hamlet Havoc - Base de données du jeu
--  01_schema.sql : création des tables et des index
-- ---------------------------------------------------------------------
--  Schéma v2, aligné sur le code Unity.
--  Principe retenu en équipe :
--   - le COMPORTEMENT d'une unité / d'un bâtiment est codé en C#
--     (Paladin.cs, Medecin.cs...) ;
--   - ses STATS (coût, PV, dégâts...) sont stockées ici, seule source
--     de vérité, puis exportées vers Unity (vue v_catalogue_json).
--
--  Correspondance avec le C# :
--   UnitObject.unitHpMax            -> type_unite.pv
--   UnitObject.unitAtkOnEnemy       -> type_unite.degats_unite
--   UnitObject.unitAtkOnBuilding    -> type_unite.degats_batiment
--   UnitObject.unitAtkSpeed         -> type_unite.delai_attaque (secondes entre 2 attaques)
--   UnitObject.unitSpeed            -> type_unite.vitesse       (cellules / seconde)
--   UnitObject.unitRange            -> type_unite.portee        (cellules)
--   UnitObject.price                -> type_unite.cout
--   buldingObject.buldingAtkOnEnemy -> type_batiment.degats_unite
--   buldingObject.buldingAtkSpeed   -> type_batiment.delai_attaque
--   buldingObject.buldingRange      -> type_batiment.portee
--   SystemePlacement.buldingSize    -> type_batiment.largeur / hauteur
--   GridManager.width / height      -> partie.largeur_grille / hauteur_grille
--   Money.buildingMoney / unitMoney -> manche.ressources_batiments / ressources_unites
--  Convention : 1 cellule de la grille = 1 unité Unity.
--  Les règles métier (budgets, phases, chevauchements...) sont dans 02_regles.sql.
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
    id                  SMALLINT     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    code                VARCHAR(30)  NOT NULL UNIQUE,   -- clé partagée avec Unity (nom du BuildingData)
    nom                 VARCHAR(50)  NOT NULL UNIQUE,   -- nom affiché
    description         TEXT         NOT NULL DEFAULT '',
    categorie           VARCHAR(20)  NOT NULL DEFAULT 'autre'
                        CHECK (categorie IN ('principal', 'defense', 'rempart', 'production',
                                             'economie', 'piege', 'autre')),
    cout                INTEGER      NOT NULL CHECK (cout >= 0),
    pv                  INTEGER      NOT NULL CHECK (pv > 0),
    largeur             SMALLINT     NOT NULL DEFAULT 1 CHECK (largeur > 0),   -- en cellules
    hauteur             SMALLINT     NOT NULL DEFAULT 1 CHECK (hauteur > 0),   -- en cellules
    degats_unite        INTEGER      NOT NULL DEFAULT 0 CHECK (degats_unite >= 0),
    delai_attaque       NUMERIC(5,2) NOT NULL DEFAULT 1 CHECK (delai_attaque > 0),
    portee              NUMERIC(5,2) NOT NULL DEFAULT 0 CHECK (portee >= 0),
    est_principal       BOOLEAN      GENERATED ALWAYS AS (categorie = 'principal') STORED,
    max_par_village     SMALLINT     CHECK (max_par_village > 0),             -- NULL = illimité
    bloque_passage      BOOLEAN      NOT NULL DEFAULT true,
    compte_destruction  BOOLEAN      NOT NULL DEFAULT true,
    gain_ressources     INTEGER      NOT NULL DEFAULT 0 CHECK (gain_ressources >= 0),
    butin_si_detruit    INTEGER      NOT NULL DEFAULT 0 CHECK (butin_si_detruit >= 0),
    nb_defenseurs       SMALLINT     NOT NULL DEFAULT 0 CHECK (nb_defenseurs >= 0)
    -- unite_defense_id est ajoutée après la création de type_unite (référence croisée)
);

-- Un seul type de bâtiment peut être le bâtiment principal (château)
CREATE UNIQUE INDEX type_batiment_un_seul_principal
    ON type_batiment (est_principal) WHERE est_principal;

COMMENT ON COLUMN type_batiment.code               IS 'Identifiant partagé avec Unity : nom du fichier BuildingData';
COMMENT ON COLUMN type_batiment.est_principal      IS 'Calculé automatiquement : true si categorie = principal';
COMMENT ON COLUMN type_batiment.degats_unite       IS 'buldingObject.buldingAtkOnEnemy';
COMMENT ON COLUMN type_batiment.delai_attaque      IS 'buldingObject.buldingAtkSpeed : secondes entre deux attaques';
COMMENT ON COLUMN type_batiment.portee             IS 'buldingObject.buldingRange, en cellules';
COMMENT ON COLUMN type_batiment.bloque_passage     IS 'false pour les pièges : visibles mais ignorés par le calcul de trajet';
COMMENT ON COLUMN type_batiment.compte_destruction IS 'true si le bâtiment compte dans le pourcentage de destruction';
COMMENT ON COLUMN type_batiment.gain_ressources    IS 'Banque : argent gagné pour la prochaine attaque';
COMMENT ON COLUMN type_batiment.butin_si_detruit   IS 'Banque : argent donné à l''adversaire s''il la détruit';

CREATE TABLE type_unite (
    id                  SMALLINT     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    code                VARCHAR(30)  NOT NULL UNIQUE,   -- clé partagée avec Unity (nom du UnitData)
    nom                 VARCHAR(50)  NOT NULL UNIQUE,
    description         TEXT         NOT NULL DEFAULT '',
    cout                INTEGER      NOT NULL CHECK (cout >= 0),
    pv                  INTEGER      NOT NULL CHECK (pv > 0),
    degats_unite        INTEGER      NOT NULL DEFAULT 0 CHECK (degats_unite >= 0),
    degats_batiment     INTEGER      NOT NULL DEFAULT 0 CHECK (degats_batiment >= 0),
    soin                INTEGER      NOT NULL DEFAULT 0 CHECK (soin >= 0),
    delai_attaque       NUMERIC(5,2) NOT NULL DEFAULT 1 CHECK (delai_attaque > 0),
    vitesse             NUMERIC(5,2) NOT NULL CHECK (vitesse > 0),
    portee              NUMERIC(5,2) NOT NULL CHECK (portee >= 0),
    type_cible          VARCHAR(20)  NOT NULL DEFAULT 'plus_proche'
                        CHECK (type_cible IN ('plus_proche', 'batiment', 'unite', 'allie_blesse')),
    traverse_remparts   BOOLEAN      NOT NULL DEFAULT false,
    cible_preferee_id   SMALLINT     REFERENCES type_batiment(id),   -- NULL = pas de préférence
    batiment_requis_id  SMALLINT     REFERENCES type_batiment(id)    -- NULL = recrutable sans bâtiment
);

COMMENT ON COLUMN type_unite.code               IS 'Identifiant partagé avec Unity : nom du fichier UnitData';
COMMENT ON COLUMN type_unite.degats_unite       IS 'UnitObject.unitAtkOnEnemy';
COMMENT ON COLUMN type_unite.degats_batiment    IS 'UnitObject.unitAtkOnBuilding';
COMMENT ON COLUMN type_unite.delai_attaque      IS 'UnitObject.unitAtkSpeed : secondes entre deux attaques';
COMMENT ON COLUMN type_unite.vitesse            IS 'UnitObject.unitSpeed, en cellules par seconde';
COMMENT ON COLUMN type_unite.portee             IS 'UnitObject.unitRange, en cellules';
COMMENT ON COLUMN type_unite.type_cible         IS 'Ce que l''unité attaque : plus_proche, batiment, unite ou allie_blesse (soigneur)';
COMMENT ON COLUMN type_unite.cible_preferee_id  IS 'Type de bâtiment visé en priorité par le pathfinding ; NULL = aucun';
COMMENT ON COLUMN type_unite.batiment_requis_id IS 'Bâtiment à posséder dans son village pour recruter l''unité ; NULL = toujours disponible';

-- Poste de garde : unité qu'il fait sortir pour défendre le village
ALTER TABLE type_batiment
    ADD COLUMN unite_defense_id SMALLINT REFERENCES type_unite(id),
    ADD CONSTRAINT type_batiment_defenseurs_coherents
        CHECK ((unite_defense_id IS NULL) = (nb_defenseurs = 0));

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
    phase                 VARCHAR(12) NOT NULL DEFAULT 'preparation'
                          CHECK (phase IN ('preparation', 'attaque', 'terminee')),
    ressources_batiments  INTEGER     NOT NULL CHECK (ressources_batiments >= 0),  -- Money.buildingMoney
    ressources_unites     INTEGER     NOT NULL CHECK (ressources_unites >= 0),     -- Money.unitMoney
    vainqueur_id          BIGINT      REFERENCES joueur(id),                        -- NULL = en cours ou nulle
    date_debut            TIMESTAMPTZ NOT NULL DEFAULT now(),
    date_fin              TIMESTAMPTZ,
    UNIQUE (partie_id, numero),
    CHECK (date_fin IS NULL OR date_fin >= date_debut)
);

COMMENT ON COLUMN manche.phase                IS 'preparation -> attaque -> terminee (uniquement dans cet ordre)';
COMMENT ON COLUMN manche.ressources_batiments IS 'Budget de construction, identique pour les deux joueurs';
COMMENT ON COLUMN manche.ressources_unites    IS 'Budget d''unités, identique pour les deux joueurs';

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

-- Déploiements : où et quand chaque unité est posée (replay / validation serveur)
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
    etoiles            SMALLINT     NOT NULL,
    principal_detruit  BOOLEAN      NOT NULL DEFAULT false,
    temps_ms           INTEGER      CHECK (temps_ms >= 0),            -- durée pour atteindre ce résultat
    PRIMARY KEY (manche_id, joueur_id),
    -- +1 étoile si >= 50 %, +1 si bâtiment principal détruit, +1 si 100 %
    CONSTRAINT resultat_manche_etoiles_coherentes
        CHECK (etoiles = (pct_destruction >= 50)::int
                       + principal_detruit::int
                       + (pct_destruction = 100)::int)
);

COMMENT ON TABLE resultat_manche IS 'Pourcentage, étoiles, destruction du principal et temps : couvre les variantes de condition de victoire';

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