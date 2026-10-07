-- =====================================================================
--  SAE BUT3 - Base de données du jeu
--  04_donnees_test.sql : catalogue de départ + une partie d'exemple
-- ---------------------------------------------------------------------
--  Catalogue : PROVISOIRE, à ajuster avec l'équipe Dev (équilibrage).
--  Seul le mur existe déjà côté Unity (sprite Assets/Sprites/Mur.png).
--  La colonne "code" doit correspondre au nom des prefabs Unity.
-- =====================================================================

BEGIN;

-- ---------------------------------------------------------------------
--  Catalogue des bâtiments
-- ---------------------------------------------------------------------
INSERT INTO type_batiment (code, nom, cout, pv, largeur, hauteur, degats, portee, est_principal, max_par_village) VALUES
    ('chateau', 'Château', 0,   2000, 3, 3, 0,  0, true,  1),
    ('tour',    'Tour',    150, 600,  1, 1, 40, 5, false, 4),
    ('mur',     'Mur',     20,  300,  1, 1, 0,  0, false, NULL),
    ('caserne', 'Caserne', 100, 800,  2, 2, 0,  0, false, 2);

-- ---------------------------------------------------------------------
--  Catalogue des unités
-- ---------------------------------------------------------------------
INSERT INTO type_unite (code, nom, cout, pv, degats, vitesse, portee, cible_preferee_id) VALUES
    ('soldat', 'Soldat', 20, 120, 15, 100, 1, NULL),
    ('archer', 'Archer', 30, 70,  12, 100, 4, NULL),
    ('belier', 'Bélier', 80, 400, 60, 60,  1, (SELECT id FROM type_batiment WHERE code = 'chateau'));

-- ---------------------------------------------------------------------
--  Joueurs de test (mots de passe factices, NON utilisables pour se connecter)
-- ---------------------------------------------------------------------
INSERT INTO joueur (pseudo, email, hash_mdp, mmr) VALUES
    ('test_alice',   'alice@test.local',   'HASH_FACTICE', 1000),
    ('test_bob',     'bob@test.local',     'HASH_FACTICE', 1050),
    ('test_charlie', 'charlie@test.local', 'HASH_FACTICE', 1200);

-- ---------------------------------------------------------------------
--  Une partie d'exemple : Alice contre Bob, BO3, grille 20x20
--  -> manche 1 terminée (Alice gagne), manche 2 en cours de préparation
-- ---------------------------------------------------------------------
INSERT INTO partie (joueur1_id, joueur2_id, format, seed)
SELECT a.id, b.id, 3, 424242
FROM joueur a, joueur b
WHERE a.pseudo = 'test_alice' AND b.pseudo = 'test_bob';

INSERT INTO manche (partie_id, numero, ressources_batiments, ressources_unites)
SELECT id, 1, 500, 300 FROM partie WHERE seed = 424242;

-- Villages de la manche 1 : (pseudo, code du bâtiment, x, y)
INSERT INTO batiment_place (manche_id, joueur_id, type_batiment_id, x, y)
SELECT m.id, j.id, t.id, v.x, v.y
FROM (VALUES
        -- Village d'Alice : château au centre, 2 tours, murs devant
        ('test_alice', 'chateau', 8, 8),
        ('test_alice', 'tour',    6, 9),
        ('test_alice', 'tour',   12, 9),
        ('test_alice', 'mur',     8, 7),
        ('test_alice', 'mur',     9, 7),
        ('test_alice', 'mur',    10, 7),
        -- Village de Bob : château décalé, 1 tour, 1 caserne, murs
        ('test_bob',   'chateau', 3, 3),
        ('test_bob',   'tour',    7, 4),
        ('test_bob',   'caserne', 3, 7),
        ('test_bob',   'mur',     2, 2),
        ('test_bob',   'mur',     3, 2),
        ('test_bob',   'mur',     4, 2)
     ) AS v(pseudo, code, x, y)
JOIN joueur        j ON j.pseudo = v.pseudo
JOIN type_batiment t ON t.code   = v.code
JOIN partie        p ON p.seed   = 424242
JOIN manche        m ON m.partie_id = p.id AND m.numero = 1;

-- Armées de la manche 1
INSERT INTO composition_armee (manche_id, joueur_id, type_unite_id, quantite)
SELECT m.id, j.id, u.id, v.quantite
FROM (VALUES
        ('test_alice', 'soldat', 5),
        ('test_alice', 'archer', 3),
        ('test_alice', 'belier', 1),
        ('test_bob',   'soldat', 8),
        ('test_bob',   'archer', 4)
     ) AS v(pseudo, code, quantite)
JOIN joueur     j ON j.pseudo = v.pseudo
JOIN type_unite u ON u.code   = v.code
JOIN partie     p ON p.seed   = 424242
JOIN manche     m ON m.partie_id = p.id AND m.numero = 1;

-- Quelques déploiements (sur la grille de l'adversaire)
INSERT INTO deploiement (manche_id, joueur_id, type_unite_id, x, y, tick)
SELECT m.id, j.id, u.id, v.x, v.y, v.tick
FROM (VALUES
        ('test_alice', 'belier', 0,  0,  0),
        ('test_alice', 'soldat', 0,  1,  5),
        ('test_alice', 'soldat', 1,  0,  5),
        ('test_alice', 'archer', 0,  5, 12),
        ('test_bob',   'soldat', 19, 19, 0),
        ('test_bob',   'soldat', 18, 19, 3),
        ('test_bob',   'archer', 19, 15, 8)
     ) AS v(pseudo, code, x, y, tick)
JOIN joueur     j ON j.pseudo = v.pseudo
JOIN type_unite u ON u.code   = v.code
JOIN partie     p ON p.seed   = 424242
JOIN manche     m ON m.partie_id = p.id AND m.numero = 1;

-- Résultats de la manche 1
INSERT INTO resultat_manche (manche_id, joueur_id, pct_destruction, etoiles, principal_detruit, temps_ms)
SELECT m.id, j.id, v.pct, v.etoiles, v.principal, v.temps
FROM (VALUES
        ('test_alice', 72.50, 2, true,  95000),
        ('test_bob',   41.00, 0, false, 120000)
     ) AS v(pseudo, pct, etoiles, principal, temps)
JOIN joueur j ON j.pseudo = v.pseudo
JOIN partie p ON p.seed   = 424242
JOIN manche m ON m.partie_id = p.id AND m.numero = 1;

UPDATE manche m
SET vainqueur_id = j.id, date_fin = m.date_debut + interval '4 minutes'
FROM joueur j, partie p
WHERE j.pseudo = 'test_alice' AND p.seed = 424242
  AND m.partie_id = p.id AND m.numero = 1;

-- Manche 2 : ressources augmentées de 20 % (règle à confirmer avec l'équipe)
INSERT INTO manche (partie_id, numero, ressources_batiments, ressources_unites)
SELECT id, 2, 600, 360 FROM partie WHERE seed = 424242;

COMMIT;
