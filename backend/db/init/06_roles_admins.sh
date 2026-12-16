#!/bin/bash
# =====================================================================
#  SAE BUT3 - Base de données du jeu
#  06_roles_admins.sh : un rôle PostgreSQL par administrateur de la base
# ---------------------------------------------------------------------
#  Au lieu de partager le compte POSTGRES_USER (superutilisateur), chaque
#  administrateur a son propre rôle : le journal d'audit (05_audit.sql)
#  sait alors QUI a modifié le catalogue ou un compte.
#
#  Liste lue dans le .env :  DB_ADMINS=tarik:motdepasse1,noa:motdepasse2
#  Les rôles ne sont PAS superutilisateurs (un superutilisateur peut
#  désactiver les triggers d'audit). Ils reçoivent le rôle groupe admin_bd :
#   - lecture de toutes les tables, des vues et du journal d'audit ;
#   - modification du catalogue (type_unite, type_batiment) ;
#   - modification et anonymisation des comptes joueurs, purges RGPD.
#
#  Rejouable : relancer le script crée les nouveaux admins et met à jour
#  les mots de passe. Sur une base déjà en service :
#    docker compose exec db bash /docker-entrypoint-initdb.d/06_roles_admins.sh
#  ATTENTION : ce fichier doit rester en fins de ligne LF.
# =====================================================================
set -euo pipefail

PSQL=(psql -v ON_ERROR_STOP=1 -q -U "$POSTGRES_USER" -d "$POSTGRES_DB")

# Rôle groupe et ses droits (rejouable)
"${PSQL[@]}" -v db="$POSTGRES_DB" <<-'EOSQL'
	SELECT 'CREATE ROLE admin_bd NOLOGIN'
	 WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'admin_bd') \gexec

	GRANT CONNECT ON DATABASE :"db" TO admin_bd;
	GRANT USAGE ON SCHEMA public TO admin_bd;

	-- Lecture de tout, journal d'audit compris
	GRANT SELECT ON ALL TABLES IN SCHEMA public TO admin_bd;

	-- Catalogue : c'est là que se fait l'équilibrage
	GRANT INSERT, UPDATE, DELETE ON type_unite, type_batiment TO admin_bd;

	-- Comptes joueurs : correction et anonymisation (pas de suppression : les parties y font référence)
	GRANT UPDATE ON joueur TO admin_bd;
	GRANT EXECUTE ON FUNCTION fn_anonymiser_joueur(BIGINT),
	                          fn_purger_comptes_inactifs(INTERVAL),
	                          fn_purger_journal_audit(INTERVAL) TO admin_bd;

	GRANT USAGE ON ALL SEQUENCES IN SCHEMA public TO admin_bd;
EOSQL

if [ -z "${DB_ADMINS:-}" ]; then
    echo "DB_ADMINS vide dans le .env : aucun rôle d'administrateur nominatif créé."
    exit 0
fi

IFS=',' read -ra ADMINS <<< "$DB_ADMINS"
for entree in "${ADMINS[@]}"; do
    nom="${entree%%:*}"
    mdp="${entree#*:}"
    if ! [[ "$nom" =~ ^[a-z][a-z0-9_]{1,30}$ ]] || [ "$mdp" = "$entree" ] || [ ${#mdp} -lt 12 ]; then
        echo "DB_ADMINS : entrée '$nom' ignorée (format nom:motdepasse, nom en minuscules, mot de passe de 12 caractères ou plus)." >&2
        continue
    fi
    "${PSQL[@]}" -v nom="$nom" -v mdp="$mdp" <<-'EOSQL'
		SELECT format('CREATE ROLE %I LOGIN', :'nom')
		 WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'nom') \gexec
		ALTER ROLE :"nom" LOGIN NOSUPERUSER NOCREATEROLE NOCREATEDB PASSWORD :'mdp';
		GRANT admin_bd TO :"nom";
	EOSQL
    echo "Administrateur de la base '$nom' prêt (rôle admin_bd)."
done
