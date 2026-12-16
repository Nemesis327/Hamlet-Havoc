#!/usr/bin/env bash
# =============================================================================
#  client-vm1.sh — envoi de tous les journaux de VM1 vers VM2 (rsyslog, TLS sur 6514)
#  Usage (sur VM1) : sudo bash client-vm1.sh vm2-ca.crt
#    vm2-ca.crt : autorité de VM2, dans le dépôt (deploy/VM1/tls/vm2-ca.crt).
#  Envoie tout ce que reçoit rsyslog : système, SSH, sudo, fail2ban, pare-feu, et les conteneurs
#  (pilote journald de deploy/VM1/compose.yml). Les journaux locaux restent en place.
#  Si VM2 est injoignable, les messages attendent sur disque (500 Mo au plus) et partent au retour.
# =============================================================================
set -euo pipefail
VM2_IP=${VM2_IP:-10.1.136.61}
CA=${1:-}
[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }
[[ -s $CA ]] && openssl x509 -noout -in "$CA" 2>/dev/null || { echo "Usage : sudo bash client-vm1.sh vm2-ca.crt" >&2; exit 2; }

dpkg -s rsyslog-gnutls >/dev/null 2>&1 || { apt-get update -qq; DEBIAN_FRONTEND=noninteractive apt-get install -y -qq rsyslog-gnutls >/dev/null; }
install -d -o root -g syslog -m 750 /etc/rsyslog.d/tls
install -o root -g syslog -m 644 "$CA" /etc/rsyslog.d/tls/vm2-ca.crt

# Avant 20-ufw.conf, qui arrête les messages du pare-feu après les avoir écrits
cat > /etc/rsyslog.d/10-sae-envoi.conf <<CONF
# Généré par deploy/journaux/client-vm1.sh — copie de tous les journaux vers VM2 (TLS, certificat vérifié)
action(type="omfwd" target="$VM2_IP" port="6514" protocol="tcp"
       template="RSYSLOG_SyslogProtocol23Format"
       streamDriver="gtls" streamDriverMode="1"
       streamDriverAuthMode="x509/name" streamDriverPermittedPeers="$VM2_IP"
       streamDriver.CAFile="/etc/rsyslog.d/tls/vm2-ca.crt"
       queue.type="LinkedList" queue.filename="sae_envoi" queue.maxDiskSpace="500m"
       queue.saveOnShutdown="on" action.resumeRetryCount="-1" action.resumeInterval="10")
CONF

rsyslogd -N1 -f /etc/rsyslog.conf 2>&1 | grep -v '^rsyslogd: version' || true
systemctl restart rsyslog
logger -t sae-test-journaux "Test d'envoi vers VM2 depuis $(hostname)"
sleep 3
if ss -tn "dport = :6514" | grep -q ESTAB; then
  echo "Connecté à $VM2_IP:6514. Message de test envoyé (sae-test-journaux)."
else
  echo "Pas de connexion à $VM2_IP:6514 : journalctl -u rsyslog -n 20" >&2; exit 1
fi
