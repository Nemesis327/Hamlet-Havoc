-- =====================================================================
--  SAE BUT3 - Base de données du jeu
--  04_rgpd.sql : protection des données personnelles (RGPD)
-- ---------------------------------------------------------------------
--  Données personnelles stockées : joueur.pseudo et joueur.email, plus
--  l'historique de jeu rattaché au joueur. Rien d'autre (ni nom, ni âge,
--  ni adresse) : principe de minimisation.
--
--  Un compte supprimé est ANONYMISÉ et non effacé : les parties jouées
--  restent cohérentes pour l'adversaire, mais plus rien ne relie le
--  compte à une personne. Marqueur d'un compte supprimé : hash_mdp = '!'
--  (le même que DepotJoueurs.Anonymiser côté API).
--
--  Ce script peut aussi être rejoué sur une base déjà en service.
-- =====================================================================

BEGIN;

-- =====================================================================
--  1. Date de dernière connexion, pour limiter la durée de conservation
-- =====================================================================
ALTER TABLE joueur
    ADD COLUMN IF NOT EXISTS derniere_connexion TIMESTAMPTZ NOT NULL DEFAULT now();

COMMENT ON COLUMN joueur.pseudo             IS 'Donnée personnelle (RGPD), publique dans le classement';
COMMENT ON COLUMN joueur.email              IS 'Donnée personnelle (RGPD), jamais affichée, sert à la connexion';
COMMENT ON COLUMN joueur.derniere_connexion IS 'Mise à jour par l''API à chaque connexion, sert à purger les comptes inactifs';

-- =====================================================================
--  2. Anonymiser un compte (même résultat que l'API)
-- =====================================================================
CREATE OR REPLACE FUNCTION fn_anonymiser_joueur(p_joueur_id BIGINT)
RETURNS VOID
LANGUAGE plpgsql AS $$
DECLARE
    v_nom TEXT := 'supprime-' || p_joueur_id || '-' || left(md5(random()::text), 6);
BEGIN
    UPDATE joueur
       SET pseudo   = v_nom,
           email    = v_nom || '@supprime.invalid',
           hash_mdp = '!',
           mmr      = 0
     WHERE id = p_joueur_id
       AND hash_mdp <> '!';
END;
$$;

-- =====================================================================
--  3. Purge des comptes inactifs (3 ans sans connexion par défaut)
--     À lancer par l'administrateur de la base, par exemple une fois par mois :
--     SELECT fn_purger_comptes_inactifs();
-- =====================================================================
CREATE OR REPLACE FUNCTION fn_purger_comptes_inactifs(p_delai INTERVAL DEFAULT INTERVAL '3 years')
RETURNS INTEGER
LANGUAGE plpgsql AS $$
DECLARE
    v_id BIGINT;
    v_nb INTEGER := 0;
BEGIN
    -- Auteur enregistré dans le journal d'audit (05_audit.sql)
    PERFORM set_config('sae.auteur', 'purge automatique', true);
    FOR v_id IN
        SELECT id FROM joueur
         WHERE hash_mdp <> '!'
           AND derniere_connexion < now() - p_delai
    LOOP
        PERFORM fn_anonymiser_joueur(v_id);
        v_nb := v_nb + 1;
    END LOOP;
    RETURN v_nb;
END;
$$;

-- PostgreSQL donne le droit EXECUTE à tout le monde par défaut : on le retire
REVOKE ALL ON FUNCTION fn_anonymiser_joueur(BIGINT)         FROM PUBLIC;
REVOKE ALL ON FUNCTION fn_purger_comptes_inactifs(INTERVAL) FROM PUBLIC;

-- =====================================================================
--  4. Les comptes supprimés n'apparaissent plus dans le classement
--     (mêmes colonnes qu'avant : les droits sur la vue sont conservés)
-- =====================================================================
CREATE OR REPLACE VIEW v_classement AS
SELECT
    rank() OVER (ORDER BY j.mmr DESC)                     AS rang,
    j.id                                                  AS joueur_id,
    j.pseudo,
    j.mmr,
    count(p.id) FILTER (WHERE p.statut = 'terminee')      AS parties_jouees,
    count(p.id) FILTER (WHERE p.vainqueur_id = j.id)      AS victoires
FROM joueur j
LEFT JOIN partie p ON j.id IN (p.joueur1_id, p.joueur2_id)
WHERE j.hash_mdp <> '!'
GROUP BY j.id;

COMMIT;
