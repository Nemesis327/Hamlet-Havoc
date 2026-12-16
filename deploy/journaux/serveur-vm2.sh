#!/usr/bin/env bash
# =============================================================================
#  serveur-vm2.sh — réception des journaux de VM1 sur VM2 (rsyslog, TLS sur 6514)
#  Usage (sur VM2) : sudo bash serveur-vm2.sh
#  Prérequis : deploy/VM2/tls.sh déjà lancé (certificat de VM2 dans ~/sae-data/tls).
#  Relancer après un renouvellement du certificat par tls.sh. Sans risque si relancé.
#  Journaux rangés dans /var/log/distant/vm1/<programme>.log, gardés 30 jours.
# =============================================================================
set -euo pipefail
VM1_IP=${VM1_IP:-10.1.136.46}
TLS_SRC=${TLS_SRC:-$(getent passwd "${SUDO_USER:-root}" | cut -d: -f6)/sae-data/tls}
[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }
for f in ca.crt server.crt server.key; do
  [[ -s $TLS_SRC/$f ]] || { echo "$TLS_SRC/$f introuvable : lancer d'abord deploy/VM2/tls.sh." >&2; exit 1; }
done

dpkg -s rsyslog-gnutls >/dev/null 2>&1 || { apt-get update -qq; DEBIAN_FRONTEND=noninteractive apt-get install -y -qq rsyslog-gnutls >/dev/null; }

# Certificats lisibles par rsyslog (utilisateur syslog) ; /etc/rsyslog.d/ est autorisé par AppArmor
install -d -o root -g syslog -m 750 /etc/rsyslog.d/tls
install -o root -g syslog -m 644 "$TLS_SRC/ca.crt"     /etc/rsyslog.d/tls/ca.crt
install -o root -g syslog -m 644 "$TLS_SRC/server.crt" /etc/rsyslog.d/tls/server.crt
install -o root -g syslog -m 640 "$TLS_SRC/server.key" /etc/rsyslog.d/tls/server.key
install -d -o syslog -g adm -m 750 /var/log/distant

cat > /etc/rsyslog.d/40-sae-reception.conf <<CONF
# Généré par deploy/journaux/serveur-vm2.sh — journaux reçus de VM1 (TLS, port 6514)
module(load="imtcp" maxSessions="20")
template(name="SaeDistant" type="string" string="/var/log/distant/%\$.hote%/%\$.prog%.log")
ruleset(name="sae-distant") {
  # Seul VM1 est attendu (pare-feu) ; une autre source est rangée sous son adresse
  if \$fromhost-ip == "$VM1_IP" then set \$.hote = "vm1"; else set \$.hote = \$fromhost-ip;
  set \$.prog = replace(replace(\$programname, "/", "_"), "..", "_");
  if \$.prog == "" then set \$.prog = "divers";
  action(type="omfile" dynaFile="SaeDistant" dynaFileCacheSize="50"
         dirCreateMode="0750" fileCreateMode="0640" fileOwner="syslog" fileGroup="adm")
  stop
}
input(type="imtcp" port="6514" ruleset="sae-distant"
      streamDriver.name="gtls" streamDriver.mode="1" streamDriver.authMode="anon"
      streamDriver.CAFile="/etc/rsyslog.d/tls/ca.crt"
      streamDriver.CertFile="/etc/rsyslog.d/tls/server.crt"
      streamDriver.KeyFile="/etc/rsyslog.d/tls/server.key")
CONF

cat > /etc/logrotate.d/sae-distant <<'CONF'
# Généré par deploy/journaux/serveur-vm2.sh — journaux reçus de VM1
/var/log/distant/*/*.log {
    daily
    maxsize 200M
    rotate 30
    missingok
    notifempty
    compress
    delaycompress
    sharedscripts
    su syslog adm
    postrotate
        /usr/lib/rsyslog/rsyslog-rotate
    endscript
}
CONF

rsyslogd -N1 -f /etc/rsyslog.conf 2>&1 | grep -v '^rsyslogd: version' || true
systemctl restart rsyslog
if ufw status | grep -q '^Status: active'; then
  ufw status | grep -q "6514/tcp .*ALLOW.*$VM1_IP" || ufw allow proto tcp from "$VM1_IP" to any port 6514 comment 'Journaux depuis VM1 (rsyslog TLS)' >/dev/null
fi
sleep 1
ss -ltn 'sport = :6514' | grep -q LISTEN && echo "rsyslog écoute sur 6514 (TLS)." || { echo "rsyslog n'écoute pas sur 6514 : journalctl -u rsyslog" >&2; exit 1; }
