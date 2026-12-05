#!/usr/bin/env bash
# =============================================================================
#  install-runner.sh — runner GitHub auto-hébergé sur VM1
#  Usage : sudo bash install-runner.sh
#   - crée le compte gh-runner (sans sudo, groupe docker)
#   - télécharge le runner, vérifie son SHA-256, l'enregistre (label vm1)
#   - n'accepte que deploy.yml sur main, puis démarre le service systemd
#  Jeton (1 h) : GitHub > Settings > Actions > Runners > New self-hosted runner
#  Relancer le script après un échec est sans danger.
# =============================================================================
set -euo pipefail

REPO="Nemesis327/Hamlet-Havoc"
VERSION="2.338.2"
SHA256="baebf204307bac6193480852732f0aba2ae97b6c5597c244f4d5558390147c40"
USER_RUNNER="gh-runner"
DIR="/home/$USER_RUNNER/actions-runner"
HOOK_DIR="/opt/sae-runner"

[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }

# --- 1. Compte dédié -----------------------------------------------------------
id "$USER_RUNNER" &>/dev/null || useradd -m -s /bin/bash "$USER_RUNNER"
usermod -aG docker "$USER_RUNNER"
install -d -o "$USER_RUNNER" -g "$USER_RUNNER" "$DIR"
cd "$DIR"

# --- 2. Téléchargement vérifié -------------------------------------------------
if [[ ! -x config.sh ]]; then
  tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
  curl -fL --retry 3 -o "$tmp/runner.tar.gz" \
    "https://github.com/actions/runner/releases/download/v$VERSION/actions-runner-linux-x64-$VERSION.tar.gz"
  echo "$SHA256  $tmp/runner.tar.gz" | sha256sum -c -
  tar xzf "$tmp/runner.tar.gz" -C "$DIR"
  chown -R "$USER_RUNNER:$USER_RUNNER" "$DIR"
fi

# --- 3. Garde-fou : seul deploy.yml de main peut s'exécuter ---------------------
# Le groupe docker équivaut à root : sans ce contrôle, un workflow poussé sur
# n'importe quelle branche pourrait prendre la VM. Exécuté avant chaque job.
install -d -m 755 "$HOOK_DIR"
cat > "$HOOK_DIR/verifier-job.sh" <<EOF
#!/usr/bin/env bash
attendu="$REPO/.github/workflows/deploy.yml@refs/heads/main"
if [[ "\${GITHUB_WORKFLOW_REF:-}" != "\$attendu" ]]; then
  echo "::error::Runner réservé à \$attendu (reçu : \${GITHUB_WORKFLOW_REF:-vide})"
  # Un simple échec laisserait tourner les étapes "if: always()" : on arrête le worker.
  pkill -KILL -u "\$(id -u)" -f 'bin/Runner\.Worker'
  exit 1
fi
EOF
chmod 755 "$HOOK_DIR/verifier-job.sh"

# --- 4. Enregistrement ---------------------------------------------------------
if [[ ! -s .runner ]]; then
  read -rsp "Jeton d'enregistrement GitHub : " ACTIONS_RUNNER_INPUT_TOKEN; echo
  [[ -n "$ACTIONS_RUNNER_INPUT_TOKEN" ]] || { echo "Jeton vide, abandon." >&2; exit 1; }
  export ACTIONS_RUNNER_INPUT_TOKEN     # par l'environnement : invisible dans ps
  HOME="/home/$USER_RUNNER" runuser -u "$USER_RUNNER" -- ./config.sh --unattended \
    --url "https://github.com/$REPO" --name vm1 --labels vm1 --work _work --replace
  unset ACTIONS_RUNNER_INPUT_TOKEN
fi

# Après config.sh, qui crée .env ; avant le démarrage du service
touch .env
sed -i '/^ACTIONS_RUNNER_HOOK_JOB_STARTED=/d' .env
echo "ACTIONS_RUNNER_HOOK_JOB_STARTED=$HOOK_DIR/verifier-job.sh" >> .env
chown "$USER_RUNNER:$USER_RUNNER" .env

# --- 5. Service systemd ---------------------------------------------------------
[[ -s .service ]] || ./svc.sh install "$USER_RUNNER"
./svc.sh stop >/dev/null || true      # relit .env si le service tournait déjà
./svc.sh start
