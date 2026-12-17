#!/usr/bin/env bash
# =============================================================================
#  installer.sh — sauvegarde de PostgreSQL avec Restic, à lancer sur VM2 (sudo bash installer.sh)
#   1er passage : installe Restic, crée la clé SSH et le mot de passe du dépôt, puis s'arrête
#                 tant que VM1 n'accepte pas la clé (depot.sh).
#   2e passage  : crée le dépôt sur VM1, fait la première sauvegarde, la teste et active le minuteur.
#  Relancer le script est sans danger. PostgreSQL et Redis ne sont ni arrêtés ni modifiés.
# =============================================================================
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
DIR=/etc/sae-but3/sauvegarde
VM1_IP=${VM1_IP:-10.1.136.46}
VM2_IP=${VM2_IP:-10.1.136.61}
SAE_DATA=${SAE_DATA:-/home/noa.arnould/sae-data}
CONTENEUR=${CONTENEUR:-sae-postgres}

[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }
ip -o addr | grep -qF " $VM2_IP/" || { echo "Cette machine n'a pas l'adresse $VM2_IP : est-ce bien VM2 ?" >&2; exit 1; }
docker exec "$CONTENEUR" pg_isready -q || { echo "Le conteneur $CONTENEUR ne répond pas." >&2; exit 1; }
[[ -d $SAE_DATA ]] || { echo "Dossier $SAE_DATA introuvable." >&2; exit 1; }

# --- 1. Restic, clé SSH, mot de passe du dépôt (conservés s'ils existent) ------
command -v restic >/dev/null || NEEDRESTART_SUSPEND=1 DEBIAN_FRONTEND=noninteractive apt-get install -yq restic
install -d -m 755 /etc/sae-but3
install -d -m 700 "$DIR"
[[ -s $DIR/cle ]] || ssh-keygen -q -t ed25519 -N '' -C sauvegarde-vm2 -f "$DIR/cle"
install -m 644 "$DIR/cle.pub" /etc/sae-but3/sauvegarde-vm2.pub   # publique : copie lisible sans sudo, pour VM1
[[ -s $DIR/restic.password ]] || (umask 077; openssl rand -base64 33 | tr -d '\n' > "$DIR/restic.password")
printf '%s\n' "VM1_IP=$VM1_IP" "SAE_DATA=$SAE_DATA" "CONTENEUR=$CONTENEUR" > "$DIR/env"
install -m 755 sauvegarder.sh restaurer.sh /usr/local/sbin/

# --- 2. VM1 accepte-t-elle la clé ? ----------------------------------------------
[[ -s $DIR/known_hosts ]] || ssh-keyscan -t ed25519 "$VM1_IP" 2>/dev/null > "$DIR/known_hosts"
if ! ssh -i "$DIR/cle" -o IdentitiesOnly=yes -o BatchMode=yes -o ConnectTimeout=10 \
     -o UserKnownHostsFile="$DIR/known_hosts" -o StrictHostKeyChecking=yes \
     "sauvegarde@$VM1_IP" -s sftp </dev/null >/dev/null 2>&1; then
  echo "VM1 n'accepte pas encore la clé /etc/sae-but3/sauvegarde-vm2.pub."
  echo "Copier ce fichier sur VM1, y lancer sudo bash depot.sh <fichier>, puis relancer ce script."
  exit 3
fi

# --- 3. Dépôt, première sauvegarde, test de restauration ---------------------------
. /usr/local/sbin/sauvegarder.sh --env
restic cat config >/dev/null 2>&1 || restic init
/usr/local/sbin/sauvegarder.sh
/usr/local/sbin/restaurer.sh

# --- 4. Minuteur : toutes les 6 heures, rattrapé au démarrage s'il a été manqué ----------
cat > /etc/systemd/system/sae-sauvegarde.service <<'EOF'
[Unit]
Description=Sauvegarde de PostgreSQL (Restic, dépôt sur VM1)
After=docker.service network-online.target
Wants=network-online.target

[Service]
Type=oneshot
ExecStart=/usr/local/sbin/sauvegarder.sh
Nice=10
IOSchedulingClass=idle
EOF
cat > /etc/systemd/system/sae-sauvegarde.timer <<'EOF'
[Unit]
Description=Sauvegarde de PostgreSQL toutes les 6 heures

[Timer]
OnCalendar=00/6:15
RandomizedDelaySec=10m
Persistent=true

[Install]
WantedBy=timers.target
EOF
systemctl daemon-reload
systemctl enable -q --now sae-sauvegarde.timer
systemctl list-timers sae-sauvegarde.timer --no-pager --no-legend
echo
echo "Sauvegarde en place. Copiez le mot de passe du dépôt hors de VM2 (sudo cat $DIR/restic.password) :"
echo "sans lui, les sauvegardes sont illisibles si VM2 est perdue."
