#!/usr/bin/env bash
# =============================================================================
#  changer-mot-de-passe.sh — nouveau mot de passe du dépôt Restic, sur VM2 (sudo bash changer-mot-de-passe.sh)
#  À faire si le mot de passe a pu être lu par quelqu'un d'autre. Les sauvegardes existantes restent lisibles
#  avec le nouveau, l'ancien ne sert plus à rien. Le mot de passe n'est jamais affiché.
# =============================================================================
set -euo pipefail
[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }
. /usr/local/sbin/sauvegarder.sh --env
NOUVEAU=$DIR/restic.password.nouveau
(umask 077; openssl rand -base64 33 | tr -d '\n' > "$NOUVEAU")
install -d -m 755 /var/lib/sae-sauvegarde
exec 9>/var/lib/sae-sauvegarde/verrou
flock 9                                 # attend la fin d'une sauvegarde en cours
restic key passwd --new-password-file "$NOUVEAU"
mv "$NOUVEAU" "$RESTIC_PASSWORD_FILE"
restic cat config >/dev/null && echo "Mot de passe changé : copiez le nouveau hors de VM2."
