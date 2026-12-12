#!/usr/bin/env bash
# =============================================================================
#  install-vm1-alert.sh — message Discord au démarrage et à l'arrêt de VM1
#  Usage : sudo bash install-vm1-alert.sh   (demande l'URL du webhook Discord)
#   - URL gardée dans /etc/sae-but3/secrets/discord_webhook (root, 600)
#   - service systemd sae-vm1-alert : « a démarré » quand le réseau est prêt,
#     « s'arrête » à un arrêt ou redémarrage propre
#  Une panne brutale (coupure, plantage) n'envoie rien : le workflow
#  « Surveillance VM1 » la signale, avec le retard des tâches planifiées de GitHub.
#  Relancer le script est sans danger ; il envoie un message de test.
# =============================================================================
set -euo pipefail

SECRET="/etc/sae-but3/secrets/discord_webhook"
SCRIPT="/usr/local/bin/sae-vm1-alert"
UNIT="/etc/systemd/system/sae-vm1-alert.service"

[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }

# --- 1. URL du webhook (jamais en argument : elle resterait dans l'historique) --
if [[ ! -s $SECRET ]]; then
  read -rsp "URL du webhook Discord : " url; echo
  [[ $url == https://discord.com/api/webhooks/* ]] || { echo "URL de webhook Discord invalide." >&2; exit 1; }
  [[ -d $(dirname "$SECRET") ]] || install -d -m 700 "$(dirname "$SECRET")"
  (umask 077; printf '%s\n' "$url" > "$SECRET")
fi

# --- 2. Script d'envoi ----------------------------------------------------------
cat > "$SCRIPT" <<'EOF'
#!/usr/bin/env bash
# sae-vm1-alert start|stop : message Discord au démarrage ou à l'arrêt de VM1
set -u
url=$(cat /etc/sae-but3/secrets/discord_webhook)
when=$(TZ=Europe/Paris date '+%d/%m à %H:%M')
case "${1:-}" in
  start) msg="🟢 **VM1 a démarré** ($when)"; tries=5 ;;   # réseau parfois lent au démarrage
  stop)  msg="🟠 **VM1 s'arrête** ($when) : jeu en ligne et API indisponibles"; tries=1 ;;
  *) echo "Usage : $0 start|stop" >&2; exit 2 ;;
esac
for ((i = 1; i <= tries; i++)); do
  curl -fsS --max-time 10 -H "Content-Type: application/json" -d "{\"content\":\"$msg\"}" "$url" && exit 0
  sleep 5
done
exit 1
EOF
chmod 755 "$SCRIPT"

# --- 3. Service systemd -----------------------------------------------------------
# After=network-online.target : démarré une fois le réseau prêt, arrêté avant lui.
cat > "$UNIT" <<'EOF'
[Unit]
Description=Message Discord au démarrage et à l'arrêt de VM1
Wants=network-online.target
After=network-online.target

[Service]
Type=oneshot
RemainAfterExit=yes
ExecStart=/usr/local/bin/sae-vm1-alert start
ExecStop=/usr/local/bin/sae-vm1-alert stop
TimeoutStartSec=90
TimeoutStopSec=20

[Install]
WantedBy=multi-user.target
EOF

systemctl daemon-reload
systemctl enable sae-vm1-alert.service
systemctl restart sae-vm1-alert.service   # message de test : « s'arrête » puis « a démarré » si déjà actif
systemctl --no-pager status sae-vm1-alert.service | head -5
