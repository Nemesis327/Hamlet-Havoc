#!/bin/bash
# =====================================================================
#  Hamlet Havoc - Base de données du jeu
#  03_roles.sh : utilisateur dédié au serveur de jeu (moindre privilège)
# ---------------------------------------------------------------------
#  Script shell (et non .sql) car il lit les identifiants dans le .env.
#  ATTENTION : ce fichier doit rester en fins de ligne LF.
# =====================================================================
set -euo pipefail

: "${DB_USER_JEU:?DB_USER_JEU manquant dans le .env}"
: "${DB_PASSWORD_JEU:?DB_PASSWORD_JEU manquant dans le .env}"

psql -v ON_ERROR_STOP=1 \
     -v db="$POSTGRES_DB" \
     -v user_jeu="$DB_USER_JEU" \
     -v mdp_jeu="$DB_PASSWORD_JEU" \
     -U "$POSTGRES_USER" -d "$POSTGRES_DB" <<-'EOSQL'
	CREATE ROLE :"user_jeu" LOGIN PASSWORD :'mdp_jeu';

	GRANT CONNECT ON DATABASE :"db" TO :"user_jeu";
	GRANT USAGE ON SCHEMA public TO :"user_jeu";

	-- Catalogue et vues : lecture seule
	GRANT SELECT ON type_batiment, type_unite, v_classement, v_village, v_catalogue_json TO :"user_jeu";

	-- Données de jeu : lecture, ajout, modification (pas de suppression)
	GRANT SELECT, INSERT, UPDATE ON
	    joueur, partie, manche, batiment_place,
	    composition_armee, deploiement, resultat_manche
	TO :"user_jeu";

	-- Un joueur peut déplacer ou retirer un bâtiment pendant la phase de préparation
	GRANT DELETE ON batiment_place, composition_armee TO :"user_jeu";

	-- Nécessaire pour les colonnes GENERATED ... AS IDENTITY
	GRANT USAGE ON ALL SEQUENCES IN SCHEMA public TO :"user_jeu";
EOSQL

echo "Rôle '$DB_USER_JEU' créé avec des droits limités."
