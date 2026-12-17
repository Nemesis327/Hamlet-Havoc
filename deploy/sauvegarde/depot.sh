#!/usr/bin/env bash
# =============================================================================
#  depot.sh — dépôt des sauvegardes de VM2, à lancer sur VM1 (sudo bash depot.sh <clé publique de VM2>)
#   - compte « sauvegarde » sans mot de passe, dépôt dans /srv/sauvegarde/vm2 ;
#   - la clé n'est acceptée que depuis l'adresse de VM2, et ne donne que SFTP (ni shell, ni tunnel) ;
#   - sshd : le compte est ajouté à AllowUsers, configuration validée avant rechargement.
#  Relancer le script est sans danger (la clé est remplacée). Le jeu n'est pas touché.
# =============================================================================
set -euo pipefail
VM1_IP=${VM1_IP:-10.1.136.46}
VM2_IP=${VM2_IP:-10.1.136.61}
DROPIN=/etc/ssh/sshd_config.d/10-sae-sauvegarde.conf

[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }
ip -o addr | grep -qF " $VM1_IP/" || { echo "Cette machine n'a pas l'adresse $VM1_IP : est-ce bien VM1 ?" >&2; exit 1; }
[[ -r ${1:-} ]] || { echo "Usage : sudo bash depot.sh <fichier de la clé publique de VM2>" >&2; exit 2; }
cle=$(tr -d '\r' < "$1")
[[ $cle =~ ^ssh-ed25519\ [A-Za-z0-9+/=]+\ sauvegarde-vm2$ ]] || { echo "Ce n'est pas la clé sauvegarde-vm2." >&2; exit 1; }

id sauvegarde &>/dev/null || adduser --system --group --home /srv/sauvegarde --shell /bin/sh --disabled-password sauvegarde >/dev/null
install -d -m 700 -o sauvegarde -g sauvegarde /srv/sauvegarde /srv/sauvegarde/vm2 /srv/sauvegarde/.ssh
printf 'restrict,from="%s",command="/usr/lib/openssh/sftp-server" %s\n' "$VM2_IP" "$cle" > /srv/sauvegarde/.ssh/authorized_keys
chown sauvegarde:sauvegarde /srv/sauvegarde/.ssh/authorized_keys; chmod 600 /srv/sauvegarde/.ssh/authorized_keys

# AllowUsers se cumule d'un fichier à l'autre : noa.arnould reste autorisé
if ! sshd -T 2>/dev/null | grep -qi "^allowusers.*sauvegarde"; then
  echo "AllowUsers sauvegarde@$VM2_IP" > "$DROPIN"
  sshd -t || { rm -f "$DROPIN"; echo "Configuration sshd refusée : rien n'a changé." >&2; exit 1; }
  systemctl reload ssh
fi
if command -v ufw >/dev/null && LC_ALL=C ufw status | grep -q '^Status: active'; then
  # En tête : sinon une règle « 22/tcp LIMIT » placée avant refuse VM2 dès 6 connexions en 30 s
  ufw delete allow from "$VM2_IP" to "$VM1_IP" port 22 proto tcp >/dev/null 2>&1 || true
  ufw insert 1 allow from "$VM2_IP" to "$VM1_IP" port 22 proto tcp comment 'Sauvegarde (VM2)' >/dev/null
  LC_ALL=C ufw status numbered | sed -n '4,6p'
fi
sshd -T | grep -i '^allowusers'
echo "Dépôt prêt : /srv/sauvegarde/vm2 ($(df -h --output=avail /srv | tail -1 | tr -d ' ') libres). Relancer installer.sh sur VM2."
