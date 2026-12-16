#!/bin/sh
# =============================================================================
#  migrations.sh — applique les scripts SQL de backend/db/init/ pas encore passés sur la base de VM2
#  Lancé à chaque déploiement par « docker compose --profile migrations run --rm -T migrations »,
#  avant que les conteneurs ne changent : si un script échoue, le déploiement s'arrête là.
#
#  - Rôle sae_migrations (propriétaire du schéma, deploy/VM2/migrations.sh), TLS verify-full.
#  - Table « migration » : nom des scripts passés. 01_schema.sql et 02_regles.sql (CREATE simples, déjà
#    dans toute base) y sont inscrits sans être lancés. 03_roles.sh (shell) n'est jamais lancé ici.
#  - Un script est inscrit après sa réussite, pas dans la même transaction (04_rgpd.sql a son propre
#    BEGIN/COMMIT) : à partir de 04, chaque script doit pouvoir être rejoué (IF NOT EXISTS, OR REPLACE).
#  - L'ancienne API tourne encore pendant la migration : n'ajouter que ce qu'elle tolère (colonnes avec
#    valeur par défaut, nouvelles tables) ; une nouvelle table a besoin de son GRANT à serveur_jeu.
# =============================================================================
set -eu
PGPASSWORD="$(cat /run/secrets/db_migrations_password)"
export PGPASSWORD
sql() { psql -X -q -v ON_ERROR_STOP=1 "$@"; }

sql <<'SQL'
CREATE TABLE IF NOT EXISTS migration (
    nom          TEXT        PRIMARY KEY,
    appliquee_le TIMESTAMPTZ NOT NULL DEFAULT now()
);
INSERT INTO migration (nom) VALUES ('01_schema.sql'), ('02_regles.sql') ON CONFLICT DO NOTHING;
SQL

n=0
for f in /sql/*.sql; do
  [ -e "$f" ] || continue
  nom="$(basename "$f")"
  deja="$(echo "SELECT 1 FROM migration WHERE nom = :'nom'" | sql -tA -v nom="$nom")"
  [ -z "$deja" ] || continue
  echo "Migration : $nom"
  sql -f "$f"
  echo "INSERT INTO migration (nom) VALUES (:'nom')" | sql -v nom="$nom"
  n=$((n + 1))
done
echo "Migrations appliquées : $n"
