-- =====================================================================
--  SAE BUT3 - Base de données du jeu
--  05_audit.sql : traçabilité des modifications (qui a modifié quoi, quand)
-- ---------------------------------------------------------------------
--  Deux niveaux, remplis par des triggers (personne ne les saisit à la main) :
--   - des COLONNES d'audit sur joueur, type_unite et type_batiment :
--     la dernière modification d'une ligne, visible d'un coup d'œil ;
--   - un JOURNAL (journal_audit) : tout l'historique, en ajout seul.
--
--  Auteur enregistré = rôle PostgreSQL connecté (session_user), complété
--  par ce que l'application déclare dans la variable de session
--  sae.auteur, par exemple « serveur_jeu (admin 12) ».
--  Chaque administrateur de la base a son propre rôle (06_roles_admins.sh),
--  ce qui permet de savoir QUI a modifié le catalogue.
--
--  RGPD : le journal ne contient aucune donnée personnelle. Pour un joueur,
--  il note le NOM des colonnes modifiées (« email »), jamais leur valeur.
--  Pour le catalogue, il garde l'ancienne et la nouvelle valeur (historique
--  de l'équilibrage).
--
--  Limite : un superutilisateur peut toujours désactiver un trigger.
--  Les rôles des administrateurs ne sont donc pas superutilisateurs.
--
--  Ce script peut aussi être rejoué sur une base déjà en service.
-- =====================================================================

BEGIN;

SET LOCAL client_min_messages = warning;   -- pas de NOTICE quand on rejoue le script

-- =====================================================================
--  1. Le journal
-- =====================================================================
CREATE TABLE IF NOT EXISTS journal_audit (
    id         BIGINT       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    date       TIMESTAMPTZ  NOT NULL DEFAULT now(),
    table_nom  TEXT         NOT NULL,
    action     TEXT         NOT NULL CHECK (action IN ('INSERT', 'UPDATE', 'DELETE', 'ANONYMISATION')),
    ligne_id   BIGINT       NOT NULL,
    auteur     TEXT         NOT NULL,
    colonnes   TEXT[]       NOT NULL DEFAULT '{}',
    details    JSONB                                -- catalogue seulement : {"pv": [300, 320]}
);

CREATE INDEX IF NOT EXISTS journal_audit_ligne_idx ON journal_audit (table_nom, ligne_id);
CREATE INDEX IF NOT EXISTS journal_audit_date_idx  ON journal_audit (date);

COMMENT ON TABLE  journal_audit          IS 'Historique des modifications, en ajout seul, sans donnée personnelle';
COMMENT ON COLUMN journal_audit.auteur   IS 'Rôle PostgreSQL connecté + auteur déclaré par l''application (sae.auteur)';
COMMENT ON COLUMN journal_audit.colonnes IS 'Noms des colonnes modifiées (jamais leurs valeurs pour un joueur)';

-- Personne n'y a accès par défaut : seuls les triggers écrivent, les admins lisent (06_roles_admins.sh)
REVOKE ALL ON journal_audit FROM PUBLIC;

-- =====================================================================
--  2. Qui agit ?
-- =====================================================================
CREATE OR REPLACE FUNCTION fn_auteur_courant()
RETURNS TEXT
LANGUAGE sql STABLE AS $$
    SELECT session_user::text
        || coalesce(' (' || nullif(current_setting('sae.auteur', true), '') || ')', '');
$$;

COMMENT ON FUNCTION fn_auteur_courant() IS
    'session_user, plus l''auteur déclaré par l''application : SELECT set_config(''sae.auteur'', ''admin 12'', true)';

-- =====================================================================
--  3. Colonnes d'audit
--     joueur a déjà date_creation : pas besoin de cree_le
-- =====================================================================
ALTER TABLE joueur
    ADD COLUMN IF NOT EXISTS cree_par    TEXT NOT NULL DEFAULT session_user,
    ADD COLUMN IF NOT EXISTS modifie_le  TIMESTAMPTZ,
    ADD COLUMN IF NOT EXISTS modifie_par TEXT;

ALTER TABLE type_unite
    ADD COLUMN IF NOT EXISTS cree_le     TIMESTAMPTZ NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS cree_par    TEXT        NOT NULL DEFAULT session_user,
    ADD COLUMN IF NOT EXISTS modifie_le  TIMESTAMPTZ,
    ADD COLUMN IF NOT EXISTS modifie_par TEXT;

ALTER TABLE type_batiment
    ADD COLUMN IF NOT EXISTS cree_le     TIMESTAMPTZ NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS cree_par    TEXT        NOT NULL DEFAULT session_user,
    ADD COLUMN IF NOT EXISTS modifie_le  TIMESTAMPTZ,
    ADD COLUMN IF NOT EXISTS modifie_par TEXT;

-- =====================================================================
--  4. Le trigger d'audit
--     SECURITY DEFINER : il écrit dans le journal avec les droits du
--     propriétaire, sans que serveur_jeu ni les admins aient le droit
--     d'y écrire eux-mêmes (donc impossible d'y glisser une fausse ligne).
-- =====================================================================
CREATE OR REPLACE FUNCTION trg_audit()
RETURNS TRIGGER
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    -- colonnes qui ne sont pas des modifications « métier »
    v_ignorees CONSTANT TEXT[] := ARRAY['cree_le', 'cree_par', 'modifie_le', 'modifie_par', 'derniere_connexion'];
    v_auteur   TEXT := fn_auteur_courant();
    v_ancien   JSONB;
    v_nouveau  JSONB;
    v_colonnes TEXT[];
    v_details  JSONB;
    v_action   TEXT := TG_OP;
BEGIN
    IF TG_OP = 'INSERT' THEN
        NEW.cree_par    := v_auteur;
        NEW.modifie_le  := NULL;
        NEW.modifie_par := NULL;
        INSERT INTO journal_audit (table_nom, action, ligne_id, auteur)
        VALUES (TG_TABLE_NAME, 'INSERT', NEW.id, v_auteur);
        RETURN NEW;
    END IF;

    IF TG_OP = 'DELETE' THEN
        INSERT INTO journal_audit (table_nom, action, ligne_id, auteur)
        VALUES (TG_TABLE_NAME, 'DELETE', OLD.id, v_auteur);
        RETURN OLD;
    END IF;

    -- UPDATE : quelles colonnes ont vraiment changé ?
    v_ancien  := to_jsonb(OLD);
    v_nouveau := to_jsonb(NEW);
    SELECT coalesce(array_agg(c ORDER BY c), '{}')
      INTO v_colonnes
      FROM jsonb_object_keys(v_nouveau) AS c
     WHERE c <> ALL (v_ignorees)
       AND v_nouveau -> c IS DISTINCT FROM v_ancien -> c;

    -- Les colonnes d'audit ne se modifient pas à la main
    NEW.cree_par := OLD.cree_par;
    IF TG_TABLE_NAME <> 'joueur' THEN
        NEW.cree_le := OLD.cree_le;
    END IF;

    -- Rien de métier n'a changé (ex. simple connexion) : on ne trace pas
    IF cardinality(v_colonnes) = 0 THEN
        NEW.modifie_le  := OLD.modifie_le;
        NEW.modifie_par := OLD.modifie_par;
        RETURN NEW;
    END IF;

    NEW.modifie_le  := now();
    NEW.modifie_par := v_auteur;

    IF TG_TABLE_NAME = 'joueur' THEN
        -- RGPD : seulement le nom des colonnes, jamais les valeurs
        IF NEW.hash_mdp = '!' AND OLD.hash_mdp <> '!' THEN
            v_action := 'ANONYMISATION';
        END IF;
    ELSE
        -- Catalogue : ancienne et nouvelle valeur, utile pour suivre l'équilibrage
        SELECT jsonb_object_agg(c, jsonb_build_array(v_ancien -> c, v_nouveau -> c))
          INTO v_details
          FROM unnest(v_colonnes) AS c;
    END IF;

    INSERT INTO journal_audit (table_nom, action, ligne_id, auteur, colonnes, details)
    VALUES (TG_TABLE_NAME, v_action, NEW.id, v_auteur, v_colonnes, v_details);
    RETURN NEW;
END;
$$;

REVOKE ALL ON FUNCTION trg_audit() FROM PUBLIC;

DROP TRIGGER IF EXISTS z_audit ON joueur;
DROP TRIGGER IF EXISTS z_audit ON type_unite;
DROP TRIGGER IF EXISTS z_audit ON type_batiment;

-- « z_ » : les triggers BEFORE s'exécutent par ordre alphabétique, celui-ci en dernier
CREATE TRIGGER z_audit BEFORE INSERT OR UPDATE OR DELETE ON joueur
    FOR EACH ROW EXECUTE FUNCTION trg_audit();
CREATE TRIGGER z_audit BEFORE INSERT OR UPDATE OR DELETE ON type_unite
    FOR EACH ROW EXECUTE FUNCTION trg_audit();
CREATE TRIGGER z_audit BEFORE INSERT OR UPDATE OR DELETE ON type_batiment
    FOR EACH ROW EXECUTE FUNCTION trg_audit();

-- =====================================================================
--  5. Journal en ajout seul : ni modification ni suppression,
--     sauf la purge des lignes de plus d'un an (fonction ci-dessous)
-- =====================================================================
CREATE OR REPLACE FUNCTION trg_journal_audit_protege()
RETURNS TRIGGER
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' AND current_setting('sae.purge_journal', true) = 'on' THEN
        RETURN OLD;
    END IF;
    RAISE EXCEPTION 'journal_audit est en ajout seul : % interdit', TG_OP;
END;
$$;

DROP TRIGGER IF EXISTS journal_audit_protege ON journal_audit;
CREATE TRIGGER journal_audit_protege BEFORE UPDATE OR DELETE ON journal_audit
    FOR EACH ROW EXECUTE FUNCTION trg_journal_audit_protege();

-- Durée de conservation du journal : 1 an par défaut
CREATE OR REPLACE FUNCTION fn_purger_journal_audit(p_delai INTERVAL DEFAULT INTERVAL '1 year')
RETURNS INTEGER
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_nb INTEGER;
BEGIN
    IF p_delai < INTERVAL '6 months' THEN
        RAISE EXCEPTION 'Le journal doit être gardé au moins 6 mois';
    END IF;
    PERFORM set_config('sae.purge_journal', 'on', true);
    DELETE FROM journal_audit WHERE date < now() - p_delai;
    GET DIAGNOSTICS v_nb = ROW_COUNT;
    PERFORM set_config('sae.purge_journal', 'off', true);
    RETURN v_nb;
END;
$$;

REVOKE ALL ON FUNCTION fn_purger_journal_audit(INTERVAL) FROM PUBLIC;

-- =====================================================================
--  6. Consultation : le journal avec le pseudo ou le code de la ligne
-- =====================================================================
CREATE OR REPLACE VIEW v_journal_audit AS
SELECT a.date,
       a.auteur,
       a.action,
       a.table_nom,
       coalesce(j.pseudo, u.code, b.code, '(supprimé)') AS ligne,
       a.colonnes,
       a.details
FROM journal_audit a
LEFT JOIN joueur        j ON a.table_nom = 'joueur'        AND j.id = a.ligne_id
LEFT JOIN type_unite    u ON a.table_nom = 'type_unite'    AND u.id = a.ligne_id
LEFT JOIN type_batiment b ON a.table_nom = 'type_batiment' AND b.id = a.ligne_id
ORDER BY a.date DESC, a.id DESC;

REVOKE ALL ON v_journal_audit FROM PUBLIC;

COMMIT;
