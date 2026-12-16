#!/usr/bin/env bash
# =============================================================================
#  tls.sh — chiffrement de PostgreSQL et Redis entre VM1 et VM2, à lancer sur VM2 (sans sudo : groupe docker)
#  Usage : bash tls.sh transition | strict
#   transition : PostgreSQL accepte TLS et le clair ; Redis écoute en clair sur 6379 et en TLS sur 6380.
#                L'API actuelle continue de fonctionner : à faire avant de déployer la nouvelle sur VM1.
#   strict     : PostgreSQL refuse toute connexion réseau sans TLS ; Redis n'écoute plus que 6380 en TLS.
#                À faire une fois la nouvelle API déployée sur VM1.
#  Certificats dans ~/sae-data/tls (autorité propre à VM2, créée une fois). Le compose de Tarik n'est pas modifié :
#  tout passe par compose.override.yml, lu automatiquement par docker compose. Supprimer ce fichier
#  puis « docker compose up -d » revient à l'état d'origine.
# =============================================================================
set -euo pipefail
MODE=${1:-}
[[ $MODE == transition || $MODE == strict ]] || { echo "Usage : bash tls.sh transition|strict" >&2; exit 2; }
VM2_IP=${VM2_IP:-10.1.136.61}
cd "${SAE_DATA:-$HOME/sae-data}"
[[ -f compose.yml ]] || { echo "compose.yml introuvable dans $PWD." >&2; exit 1; }
ip -o addr | grep -qF " $VM2_IP/" || { echo "Cette machine n'a pas l'adresse $VM2_IP : est-ce bien VM2 ?" >&2; exit 1; }

# --- 1. Autorité et certificat du serveur (3 ans, nom = adresse de VM2) -----------
install -d -m 700 tls
if [[ ! -s tls/ca.crt ]]; then
  (umask 077; openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out tls/ca.key)
  openssl req -x509 -new -key tls/ca.key -sha256 -days 3650 -subj "/CN=Hamlet Havoc VM2 CA" \
    -addext basicConstraints=critical,CA:TRUE -addext keyUsage=critical,keyCertSign,cRLSign -out tls/ca.crt
fi
if [[ ! -s tls/server.crt ]] || ! openssl x509 -checkend $((30*86400)) -noout -in tls/server.crt >/dev/null; then
  (umask 077; openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out tls/server.key)
  openssl req -new -key tls/server.key -subj "/CN=$VM2_IP" -out tls/server.csr
  printf '%s\n' "subjectAltName=IP:$VM2_IP" "extendedKeyUsage=serverAuth" "keyUsage=critical,digitalSignature" > tls/ext.cnf
  openssl x509 -req -in tls/server.csr -CA tls/ca.crt -CAkey tls/ca.key -CAcreateserial -days 1095 -sha256 \
    -extfile tls/ext.cnf -out tls/server.crt 2>/dev/null
  rm -f tls/server.csr tls/ext.cnf
fi
chmod 644 tls/ca.crt tls/server.crt; chmod 600 tls/ca.key tls/server.key
openssl verify -CAfile tls/ca.crt tls/server.crt >/dev/null
# Refus du clair sur le réseau ; le socket local (pg_dump, healthcheck) reste ouvert dans le conteneur
printf '%s\n' "local all all trust" "hostnossl all all all reject" "hostssl all all all scram-sha-256" > tls/pg_hba.conf
chmod 644 tls/pg_hba.conf

# --- 2. compose.override.yml ----------------------------------------------------------
if [[ $MODE == strict ]]; then
  HBA="-c hba_file=/tls/pg_hba.conf"; CLAIR="--port 0"
  PORTS="[\"$VM2_IP:6380:6380\"]"
  SANTE='redis-cli --tls -p 6380 --cacert /tls/ca.crt -h 127.0.0.1 -a "$$(cat /run/secrets/redis_password)" --no-auth-warning ping | grep -q PONG'
else
  HBA=""; CLAIR=""
  PORTS="[\"$VM2_IP:6379:6379\", \"$VM2_IP:6380:6380\"]"
  SANTE='redis-cli -a "$$(cat /run/secrets/redis_password)" --no-auth-warning ping | grep -q PONG'
fi
cat > compose.override.yml <<EOF
# Généré par tls.sh $MODE ($(date '+%F %T')) — ne pas modifier à la main, relancer tls.sh.
services:
  postgres:
    # La clé doit appartenir à l'utilisateur postgres : copiée au démarrage, avant le passage de root à postgres
    entrypoint: ["sh", "-c", 'install -o postgres -g postgres -m 600 /tls/server.key /var/run/postgresql/server.key && export DB_PASSWORD_JEU="\$\$(cat /run/secrets/pg_app_password)"; exec docker-entrypoint.sh "\$\$@"', "sh"]
    # Reprend la commande de compose.yml, plus TLS
    command: >
      postgres
        -c password_encryption=scram-sha-256
        -c log_connections=on
        -c log_disconnections=on
        -c max_connections=100
        -c shared_buffers=512MB
        -c ssl=on
        -c ssl_cert_file=/tls/server.crt
        -c ssl_key_file=/var/run/postgresql/server.key
        -c ssl_min_protocol_version=TLSv1.2
        $HBA
    volumes:
      - ./tls/server.crt:/tls/server.crt:ro
      - ./tls/server.key:/tls/server.key:ro
      - ./tls/pg_hba.conf:/tls/pg_hba.conf:ro
  redis:
    entrypoint: ["sh", "-c", 'exec redis-server /usr/local/etc/redis/redis.conf --requirepass "\$\$(cat /run/secrets/redis_password)" --tls-port 6380 --tls-cert-file /tls/server.crt --tls-key-file /tls/server.key --tls-ca-cert-file /tls/ca.crt --tls-auth-clients no --tls-protocols "TLSv1.2 TLSv1.3" $CLAIR']
    volumes:
      - ./tls/server.crt:/tls/server.crt:ro
      - ./tls/server.key:/tls/server.key:ro
      - ./tls/ca.crt:/tls/ca.crt:ro
    ports: !override $PORTS
    healthcheck:
      test: ["CMD-SHELL", '$SANTE']
EOF
docker compose config -q

# --- 3. Redémarrage (quelques secondes de coupure pour l'API) et vérifications -------------
docker compose up -d --wait --wait-timeout 90 postgres redis
echo "PostgreSQL : $(echo | openssl s_client -starttls postgres -connect "$VM2_IP:5432" -CAfile tls/ca.crt -verify_ip "$VM2_IP" -verify_return_error 2>/dev/null | grep -E '^(New,|Verify return code)' | tr -s ' ' | paste -sd ';')"
echo "Redis 6380 : $(echo | openssl s_client -connect "$VM2_IP:6380" -CAfile tls/ca.crt -verify_ip "$VM2_IP" -verify_return_error 2>/dev/null | grep -E '^(New,|Verify return code)' | tr -s ' ' | paste -sd ';')"
if timeout 3 bash -c "</dev/tcp/$VM2_IP/6379" 2>/dev/null; then echo "Redis 6379 : ouvert (en clair)"; else echo "Redis 6379 : fermé"; fi
docker exec sae-postgres psql -U admin -d sae_jeu -Atc \
  "select 'Connexions réseau : '||count(*)||', dont '||count(*) filter (where ssl)||' en TLS' from pg_stat_ssl join pg_stat_activity using (pid) where client_addr is not null"
echo
echo "Autorité à copier dans le dépôt (publique) : deploy/VM1/tls/vm2-ca.crt <- $PWD/tls/ca.crt"
