#!/usr/bin/env bash
# =============================================================================
#  sauvegarder.sh — une sauvegarde de PostgreSQL vers le dépôt Restic de VM1 (lancé par sae-sauvegarde.timer)
#   - pg_dumpall --globals-only (rôles) + pg_dump de sae_jeu, plus le dossier sae-data (compose, secrets, initdb)
#   - rétention : 4 dernières, 7 jours, 4 semaines, 6 mois ; vérification du dépôt
#   - en cas de succès seulement : date écrite dans /var/lib/sae-sauvegarde/derniere-reussite (lue par Zabbix)
#  « . sauvegarder.sh --env » charge seulement les variables de Restic (installer.sh, restaurer.sh).
# =============================================================================
set -euo pipefail
DIR=/etc/sae-but3/sauvegarde
. "$DIR/env"
export RESTIC_REPOSITORY="sftp:sauvegarde@$VM1_IP:vm2"
export RESTIC_PASSWORD_FILE="$DIR/restic.password"
export RESTIC_CACHE_DIR=/var/cache/restic
SSH_CMD="ssh sauvegarde@$VM1_IP -i $DIR/cle -o IdentitiesOnly=yes -o BatchMode=yes -o ConnectTimeout=20 -o UserKnownHostsFile=$DIR/known_hosts -o StrictHostKeyChecking=yes -s sftp"
restic() { command restic -o sftp.command="$SSH_CMD" "$@"; }
[[ ${1:-} == --env ]] && return 0

ETAT=/var/lib/sae-sauvegarde
install -d -m 755 "$ETAT"
exec 9>"$ETAT/verrou"
flock -n 9 || { echo "Une sauvegarde est déjà en cours." >&2; exit 1; }

# Dumps dans un dossier propre à chaque fois : jamais d'ancien fichier sauvegardé par erreur
DUMP=$ETAT/dump
rm -rf "$DUMP"; install -d -m 700 "$DUMP"
trap 'rm -rf "$DUMP"' EXIT
docker exec "$CONTENEUR" pg_dumpall -U admin --globals-only > "$DUMP/roles.sql"
# -Z0 : non compressé, pour que Restic déduplique d'une sauvegarde à l'autre (il compresse lui-même)
docker exec "$CONTENEUR" pg_dump -U admin -d sae_jeu -Fc -Z0 > "$DUMP/sae_jeu.dump"
[[ -s $DUMP/sae_jeu.dump ]] || { echo "Dump vide : abandon." >&2; exit 1; }

restic backup --quiet --tag postgres "$DUMP" "$SAE_DATA"
restic forget --quiet --tag postgres --keep-last 4 --keep-daily 7 --keep-weekly 4 --keep-monthly 6 --prune
restic check --quiet
date +%s > "$ETAT/derniere-reussite.tmp" && mv "$ETAT/derniere-reussite.tmp" "$ETAT/derniere-reussite"
chmod 644 "$ETAT/derniere-reussite"
echo "Sauvegarde réussie : $(du -h "$DUMP/sae_jeu.dump" | cut -f1) de base."
