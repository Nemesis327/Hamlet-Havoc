-- =====================================================================
--  SAE BUT3 - Base de données du jeu
--  02_regles.sql : règles métier (triggers) et vues
-- ---------------------------------------------------------------------
--  Ces triggers sont un filet de sécurité côté base : même si un client
--  ou le serveur envoie des données incohérentes, la base les refuse.
--  Les messages d'erreur sont en français pour faciliter le débogage.
-- =====================================================================

BEGIN;

-- ---------------------------------------------------------------------
--  Fonction utilitaire : renvoie la partie d'une manche et vérifie que
--  le joueur fait bien partie de cette partie.
-- ---------------------------------------------------------------------
CREATE FUNCTION fn_partie_du_participant(p_manche_id BIGINT, p_joueur_id BIGINT)
RETURNS partie
LANGUAGE plpgsql AS $$
DECLARE
    v_partie partie;
BEGIN
    SELECT p.* INTO v_partie
    FROM manche m JOIN partie p ON p.id = m.partie_id
    WHERE m.id = p_manche_id;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Manche % introuvable', p_manche_id;
    END IF;

    IF p_joueur_id NOT IN (v_partie.joueur1_id, v_partie.joueur2_id) THEN
        RAISE EXCEPTION 'Le joueur % ne participe pas à la partie %', p_joueur_id, v_partie.id;
    END IF;

    RETURN v_partie;
END;
$$;

-- ---------------------------------------------------------------------
--  Placement d'un bâtiment (phase 1)
--   - le joueur participe à la partie
--   - le bâtiment tient entièrement dans la grille
--   - il ne chevauche aucun autre bâtiment du même village
--   - la limite max_par_village est respectée
--   - le coût total du village ne dépasse pas ressources_batiments
-- ---------------------------------------------------------------------
CREATE FUNCTION trg_batiment_place_verifier()
RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    v_partie  partie;
    v_type    type_batiment;
    v_budget  INTEGER;
    v_total   INTEGER;
    v_nombre  INTEGER;
BEGIN
    v_partie := fn_partie_du_participant(NEW.manche_id, NEW.joueur_id);

    SELECT * INTO v_type FROM type_batiment WHERE id = NEW.type_batiment_id;

    -- Limites de la grille
    IF NEW.x + v_type.largeur > v_partie.largeur_grille
       OR NEW.y + v_type.hauteur > v_partie.hauteur_grille THEN
        RAISE EXCEPTION 'Le bâtiment "%" en (%, %) dépasse de la grille %x%',
            v_type.nom, NEW.x, NEW.y, v_partie.largeur_grille, v_partie.hauteur_grille;
    END IF;

    -- Chevauchement avec un autre bâtiment du même village
    IF EXISTS (
        SELECT 1
        FROM batiment_place b
        JOIN type_batiment t ON t.id = b.type_batiment_id
        WHERE b.manche_id = NEW.manche_id
          AND b.joueur_id = NEW.joueur_id
          AND b.id IS DISTINCT FROM NEW.id
          AND NEW.x < b.x + t.largeur AND b.x < NEW.x + v_type.largeur
          AND NEW.y < b.y + t.hauteur AND b.y < NEW.y + v_type.hauteur
    ) THEN
        RAISE EXCEPTION 'Le bâtiment "%" en (%, %) chevauche un autre bâtiment', v_type.nom, NEW.x, NEW.y;
    END IF;

    -- Nombre maximum de ce type dans le village
    IF v_type.max_par_village IS NOT NULL THEN
        SELECT count(*) INTO v_nombre
        FROM batiment_place
        WHERE manche_id = NEW.manche_id
          AND joueur_id = NEW.joueur_id
          AND type_batiment_id = NEW.type_batiment_id
          AND id IS DISTINCT FROM NEW.id;

        IF v_nombre + 1 > v_type.max_par_village THEN
            RAISE EXCEPTION 'Limite atteinte : % "%" maximum par village', v_type.max_par_village, v_type.nom;
        END IF;
    END IF;

    -- Budget de construction
    SELECT ressources_batiments INTO v_budget FROM manche WHERE id = NEW.manche_id;

    SELECT coalesce(sum(t.cout), 0) INTO v_total
    FROM batiment_place b
    JOIN type_batiment t ON t.id = b.type_batiment_id
    WHERE b.manche_id = NEW.manche_id
      AND b.joueur_id = NEW.joueur_id
      AND b.id IS DISTINCT FROM NEW.id;

    IF v_total + v_type.cout > v_budget THEN
        RAISE EXCEPTION 'Budget de construction dépassé : % + % > %', v_total, v_type.cout, v_budget;
    END IF;

    RETURN NEW;
END;
$$;

CREATE TRIGGER batiment_place_verifier
    BEFORE INSERT OR UPDATE ON batiment_place
    FOR EACH ROW EXECUTE FUNCTION trg_batiment_place_verifier();

-- ---------------------------------------------------------------------
--  Composition de l'armée (phase 2)
--   - le joueur participe à la partie
--   - le coût total de l'armée ne dépasse pas ressources_unites
-- ---------------------------------------------------------------------
CREATE FUNCTION trg_composition_armee_verifier()
RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    v_budget  INTEGER;
    v_total   INTEGER;
    v_cout    INTEGER;
BEGIN
    PERFORM fn_partie_du_participant(NEW.manche_id, NEW.joueur_id);

    SELECT ressources_unites INTO v_budget FROM manche WHERE id = NEW.manche_id;
    SELECT cout INTO v_cout FROM type_unite WHERE id = NEW.type_unite_id;

    SELECT coalesce(sum(u.cout * c.quantite), 0) INTO v_total
    FROM composition_armee c
    JOIN type_unite u ON u.id = c.type_unite_id
    WHERE c.manche_id = NEW.manche_id
      AND c.joueur_id = NEW.joueur_id
      AND NOT (TG_OP = 'UPDATE'
               AND c.manche_id = OLD.manche_id
               AND c.joueur_id = OLD.joueur_id
               AND c.type_unite_id = OLD.type_unite_id);

    IF v_total + v_cout * NEW.quantite > v_budget THEN
        RAISE EXCEPTION 'Budget d''unités dépassé : % + % > %', v_total, v_cout * NEW.quantite, v_budget;
    END IF;

    RETURN NEW;
END;
$$;

CREATE TRIGGER composition_armee_verifier
    BEFORE INSERT OR UPDATE ON composition_armee
    FOR EACH ROW EXECUTE FUNCTION trg_composition_armee_verifier();

-- ---------------------------------------------------------------------
--  Déploiement d'une unité (phase 2)
--   - le joueur participe à la partie
--   - la position est dans la grille
--   - le joueur possède encore une unité de ce type dans son armée
-- ---------------------------------------------------------------------
CREATE FUNCTION trg_deploiement_verifier()
RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    v_partie      partie;
    v_disponible  INTEGER;
    v_deployees   INTEGER;
BEGIN
    v_partie := fn_partie_du_participant(NEW.manche_id, NEW.joueur_id);

    IF NEW.x >= v_partie.largeur_grille OR NEW.y >= v_partie.hauteur_grille THEN
        RAISE EXCEPTION 'Déploiement hors de la grille : (%, %)', NEW.x, NEW.y;
    END IF;

    SELECT coalesce(max(quantite), 0) INTO v_disponible
    FROM composition_armee
    WHERE manche_id = NEW.manche_id
      AND joueur_id = NEW.joueur_id
      AND type_unite_id = NEW.type_unite_id;

    SELECT count(*) INTO v_deployees
    FROM deploiement
    WHERE manche_id = NEW.manche_id
      AND joueur_id = NEW.joueur_id
      AND type_unite_id = NEW.type_unite_id
      AND id IS DISTINCT FROM NEW.id;

    IF v_deployees + 1 > v_disponible THEN
        RAISE EXCEPTION 'Plus d''unité de ce type disponible (% déployée(s) sur %)', v_deployees, v_disponible;
    END IF;

    RETURN NEW;
END;
$$;

CREATE TRIGGER deploiement_verifier
    BEFORE INSERT OR UPDATE ON deploiement
    FOR EACH ROW EXECUTE FUNCTION trg_deploiement_verifier();

-- ---------------------------------------------------------------------
--  Résultat d'une manche : le joueur doit participer à la partie
-- ---------------------------------------------------------------------
CREATE FUNCTION trg_resultat_manche_verifier()
RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM fn_partie_du_participant(NEW.manche_id, NEW.joueur_id);
    RETURN NEW;
END;
$$;

CREATE TRIGGER resultat_manche_verifier
    BEFORE INSERT OR UPDATE ON resultat_manche
    FOR EACH ROW EXECUTE FUNCTION trg_resultat_manche_verifier();

-- ---------------------------------------------------------------------
--  Manche : le vainqueur doit être l'un des deux joueurs, et une partie
--  ne peut pas avoir plus de manches que son format (BO3 -> 3, BO5 -> 5)
-- ---------------------------------------------------------------------
CREATE FUNCTION trg_manche_verifier()
RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    v_partie partie;
BEGIN
    SELECT * INTO v_partie FROM partie WHERE id = NEW.partie_id;

    IF NEW.numero > v_partie.format THEN
        RAISE EXCEPTION 'La partie % est en BO%, la manche % est impossible',
            v_partie.id, v_partie.format, NEW.numero;
    END IF;

    IF NEW.vainqueur_id IS NOT NULL
       AND NEW.vainqueur_id NOT IN (v_partie.joueur1_id, v_partie.joueur2_id) THEN
        RAISE EXCEPTION 'Le vainqueur % ne participe pas à la partie %', NEW.vainqueur_id, v_partie.id;
    END IF;

    RETURN NEW;
END;
$$;

CREATE TRIGGER manche_verifier
    BEFORE INSERT OR UPDATE ON manche
    FOR EACH ROW EXECUTE FUNCTION trg_manche_verifier();

-- =====================================================================
--  Vues
-- =====================================================================

-- Classement des joueurs (affichable dans le jeu)
CREATE VIEW v_classement AS
SELECT
    rank() OVER (ORDER BY j.mmr DESC)                     AS rang,
    j.id                                                  AS joueur_id,
    j.pseudo,
    j.mmr,
    count(p.id) FILTER (WHERE p.statut = 'terminee')      AS parties_jouees,
    count(p.id) FILTER (WHERE p.vainqueur_id = j.id)      AS victoires
FROM joueur j
LEFT JOIN partie p ON j.id IN (p.joueur1_id, p.joueur2_id)
GROUP BY j.id;

-- Village d'un joueur sur une manche, avec les caractéristiques des bâtiments
-- (utile au pathfinding et à l'affichage côté Unity)
CREATE VIEW v_village AS
SELECT
    b.manche_id,
    b.joueur_id,
    b.id          AS batiment_id,
    t.code,
    t.nom,
    b.x,
    b.y,
    t.largeur,
    t.hauteur,
    t.pv,
    t.degats,
    t.portee,
    t.est_principal
FROM batiment_place b
JOIN type_batiment t ON t.id = b.type_batiment_id;

COMMIT;
