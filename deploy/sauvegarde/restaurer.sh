#!/usr/bin/env bash
# =============================================================================
#  restaurer.sh — test de restauration, sans toucher à la base en service (sudo restaurer.sh [instantané])
#   1. restaure l'instantané (le dernier par défaut) dans un dossier temporaire ;
#   2. le charge dans un PostgreSQL jetable, sans port publié ;
#   3. compare le nombre de lignes de chaque table avec la base en service.
#  Un écart est normal si des parties ont eu lieu depuis la sauvegarde ; une table absente ou vide ne l'est pas.
# =============================================================================
set -euo pipefail
. /usr/local/sbin/sauvegarder.sh --env
SNAP=${1:-latest}
TMP=$(mktemp -d)
TEST=sae-restauration-test
trap 'docker rm -f "$TEST" >/dev/null 2>&1 || true; rm -rf "$TMP"' EXIT

restic snapshots --tag postgres --compact | tail -4
restic restore "$SNAP" --tag postgres --target "$TMP" --include /var/lib/sae-sauvegarde/dump --quiet
D=$TMP/var/lib/sae-sauvegarde/dump
[[ -s $D/sae_jeu.dump ]] || { echo "Pas de dump dans l'instantané $SNAP." >&2; exit 1; }

IMAGE=$(docker inspect -f '{{.Config.Image}}' "$CONTENEUR")
docker run -d --name "$TEST" -e POSTGRES_USER=admin -e POSTGRES_DB=sae_jeu \
  -e POSTGRES_PASSWORD="$(openssl rand -hex 16)" -v "$D:/dump:ro" "$IMAGE" >/dev/null
for _ in $(seq 60); do docker exec "$TEST" pg_isready -q -U admin -d sae_jeu 2>/dev/null && break; sleep 1; done
sleep 2   # l'image redémarre PostgreSQL une fois après l'initialisation
for _ in $(seq 30); do docker exec "$TEST" pg_isready -q -U admin -d sae_jeu 2>/dev/null && break; sleep 1; done
# « role admin already exists » est attendu : le reste des rôles est recréé
docker exec "$TEST" psql -q -U admin -d postgres -f /dump/roles.sql >/dev/null 2>&1 || true
docker exec "$TEST" pg_restore -U admin -d sae_jeu --exit-on-error /dump/sae_jeu.dump

compter() {
  docker exec "$1" psql -U admin -d sae_jeu -Atc "select string_agg(t, ' ' order by t) from (
    select format('%s=%s', table_name, (xpath('/row/n/text()', query_to_xml(format('select count(*) as n from %I', table_name), false, true, '')))[1]) t
    from information_schema.tables where table_schema = 'public' and table_type = 'BASE TABLE') s"
}
prod=$(compter "$CONTENEUR"); rest=$(compter "$TEST")
echo; printf '%-22s %10s %10s\n' table production restaurée
ok=1
for p in $prod; do
  t=${p%%=*}; n=${p#*=}; r=$(tr ' ' '\n' <<<"$rest" | sed -n "s/^$t=//p")
  printf '%-22s %10s %10s\n' "$t" "$n" "${r:-ABSENTE}"
  [[ -n $r ]] || ok=0
  [[ $n -gt 0 && ${r:-0} -eq 0 ]] && ok=0
done
docker exec "$TEST" psql -U admin -d postgres -Atc "select 'rôle '||rolname from pg_roles where rolname = 'serveur_jeu'"
((ok)) && echo "Restauration vérifiée." || { echo "Restauration INCOMPLÈTE." >&2; exit 1; }
