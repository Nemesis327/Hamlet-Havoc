#!/usr/bin/env bash
# =============================================================================
#  make-api-secrets.sh — secrets de l'API sur VM1
#  Usage : sudo bash make-api-secrets.sh
#   - db_password    : mot de passe de serveur_jeu  (VM2 : cat ~/sae-data/secrets/pg_app_password)
#   - redis_password : mot de passe Redis           (VM2 : cat ~/sae-data/secrets/redis_password)
#   - jwt_secret     : généré ici (le matchmaking utilisera le même)
#   - db_migrations_password : mot de passe de sae_migrations, migrations SQL du déploiement
#                              (VM2 : bash deploy/VM2/migrations.sh, puis cat ~/sae-data/secrets/pg_migrations_password)
#  Un secret existant est conservé ; pour le changer, supprimer le fichier puis relancer.
# =============================================================================
set -euo pipefail
DIR=/etc/sae-but3/secrets
APP_GID=1654          # groupe "app" des images .NET (utilisateur du conteneur)

[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }
install -d -m 755 /etc/sae-but3
install -d -m 750 -g "$APP_GID" "$DIR"

demander() {   # $1 = fichier, $2 = invite
  if [[ -s "$DIR/$1" ]]; then echo "$1 : déjà présent, conservé."; return; fi
  local v; read -rsp "$2 : " v; echo
  [[ -n "$v" ]] || { echo "Valeur vide, abandon." >&2; exit 1; }
  printf '%s' "$v" > "$DIR/$1"
}

demander db_password    "Mot de passe de serveur_jeu (VM2 : secrets/pg_app_password)"
demander redis_password "Mot de passe Redis (VM2 : secrets/redis_password)"
demander db_migrations_password "Mot de passe de sae_migrations (VM2 : secrets/pg_migrations_password)"
if [[ ! -s "$DIR/jwt_secret" ]]; then
  openssl rand -base64 64 | tr -d '\n' > "$DIR/jwt_secret"
  echo "jwt_secret : généré."
fi

chown root:"$APP_GID" "$DIR"/*
chmod 640 "$DIR"/*
ls -l "$DIR"
