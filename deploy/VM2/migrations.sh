#!/usr/bin/env bash
# =============================================================================
#  migrations.sh — rôle des migrations SQL lancées au déploiement de VM1 (à lancer sur VM2, une fois)
#  Usage : bash migrations.sh            (dans ~/sae-data, ou SAE_DATA=dossier)
#
#  Crée le rôle « sae_migrations » (LOGIN, ni superutilisateur, ni création de base ou de rôle) et
#  lui donne la propriété des tables, vues, séquences et fonctions du schéma public : ALTER TABLE,
#  CREATE OR REPLACE FUNCTION/VIEW et GRANT demandent d'être propriétaire. Le déploiement de VM1
#  n'a ainsi jamais le superutilisateur « admin ».
#  Mot de passe généré dans secrets/pg_migrations_password, jamais affiché ; à recopier sur VM1 avec
#  deploy/tools/make-api-secrets.sh.
#
#  Rejouable. À relancer après une base recréée (initdb) : les scripts de backend/db/init/ sont
#  alors exécutés par « admin », qui redevient propriétaire. Une restauration (pg_dump) demande que
#  le rôle existe déjà.
# =============================================================================
set -euo pipefail
ROLE=sae_migrations
cd "${SAE_DATA:-$HOME/sae-data}"
[[ -f compose.yml ]] || { echo "compose.yml introuvable dans $PWD." >&2; exit 1; }

MDP=secrets/pg_migrations_password
if [[ ! -s "$MDP" ]]; then
  (umask 077; openssl rand -hex 32 > "$MDP")
  echo "Mot de passe de $ROLE généré dans $PWD/$MDP."
fi

# Le mot de passe passe par l'entrée standard de psql, jamais par la ligne de commande
{
  printf '%s\n' "\\set mdp '$(cat "$MDP")'"
  cat <<'SQL'
\set ON_ERROR_STOP 1
\set role sae_migrations
BEGIN;
SELECT format('CREATE ROLE %I', :'role') WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = :'role') \gexec
ALTER ROLE :"role" LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD :'mdp';
SELECT format('GRANT CONNECT ON DATABASE %I TO %I', current_database(), :'role') \gexec
GRANT USAGE, CREATE ON SCHEMA public TO :"role";

-- Propriété de tout le schéma public. Les séquences des colonnes IDENTITY suivent leur table.
SELECT format('ALTER %s %s OWNER TO %I',
              CASE c.relkind WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW'
                             WHEN 'S' THEN 'SEQUENCE' WHEN 'f' THEN 'FOREIGN TABLE' ELSE 'TABLE' END,
              c.oid::regclass, :'role')
  FROM pg_class c
 WHERE c.relnamespace = 'public'::regnamespace
   AND c.relkind IN ('r', 'p', 'v', 'm', 'S', 'f')
   AND c.relowner <> :'role'::regrole
   AND NOT EXISTS (SELECT FROM pg_depend d WHERE d.objid = c.oid AND d.deptype IN ('a', 'i'))
\gexec
SELECT format('ALTER %s %s OWNER TO %I', CASE p.prokind WHEN 'p' THEN 'PROCEDURE' ELSE 'FUNCTION' END,
              p.oid::regprocedure, :'role')
  FROM pg_proc p
 WHERE p.pronamespace = 'public'::regnamespace AND p.prokind IN ('f', 'p') AND p.proowner <> :'role'::regrole
\gexec
SELECT format('ALTER %s %s OWNER TO %I', CASE t.typtype WHEN 'd' THEN 'DOMAIN' ELSE 'TYPE' END,
              t.oid::regtype, :'role')
  FROM pg_type t
 WHERE t.typnamespace = 'public'::regnamespace AND t.typtype IN ('e', 'd') AND t.typowner <> :'role'::regrole
\gexec
COMMIT;

SELECT count(*) AS "objets encore à admin"
  FROM pg_class c
 WHERE c.relnamespace = 'public'::regnamespace AND c.relkind IN ('r', 'p', 'v', 'm')
   AND c.relowner <> :'role'::regrole;
SQL
} | docker compose exec -T postgres sh -c 'psql -X -q -U "$POSTGRES_USER" -d "$POSTGRES_DB"'

echo "Rôle $ROLE prêt. Sur VM1 : sudo bash deploy/tools/make-api-secrets.sh (mot de passe : cat $PWD/$MDP)."
