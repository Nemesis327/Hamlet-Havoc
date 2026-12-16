#!/usr/bin/env bash
# =============================================================================
#  make-certs.sh — CA interne + certificat HTTPS du reverse proxy (VM1)
#
#  Usage : sudo bash make-certs.sh
#   - crée la CA interne si elle n'existe pas (10 ans)
#   - crée la clé du serveur si elle n'existe pas (CONSERVÉE aux renouvellements,
#     pour que l'empreinte épinglée dans le client Unity ne change pas)
#   - (ré)émet le certificat serveur (825 jours) et l'installe pour nginx
#   - affiche l'empreinte à épingler dans Unity
#  Relancer le script = renouveler le certificat, sans changer l'empreinte.
# =============================================================================
set -euo pipefail

SERVER_IP="10.1.136.46"
SERVER_DNS="sae-but3-grp-arnould-vm1"
PKI_DIR="/root/sae-pki"                 # CA : lisible par root uniquement
TLS_DIR="/etc/sae-but3/tls"             # monté en lecture seule dans nginx

[[ $EUID -eq 0 ]] || { echo "À lancer avec sudo." >&2; exit 1; }
umask 077
mkdir -p "$PKI_DIR" "$TLS_DIR"
chmod 755 "$(dirname "$TLS_DIR")" "$TLS_DIR"   # ca.crt lisible ; privkey.pem reste en 600
cd "$PKI_DIR"

# --- 1. CA interne -----------------------------------------------------------
if [[ ! -s ca.key ]]; then
  echo "==> Création de la CA interne"
  openssl ecparam -name prime256v1 -genkey -noout -out ca.key
  openssl req -x509 -new -key ca.key -sha256 -days 3650 \
    -subj "/C=FR/O=Hamlet Havoc Groupe Arnould/CN=Hamlet Havoc Root CA" \
    -addext "basicConstraints=critical,CA:TRUE,pathlen:0" \
    -addext "keyUsage=critical,keyCertSign,cRLSign" \
    -addext "subjectKeyIdentifier=hash" \
    -out ca.crt
fi

# --- 2. Clé du serveur (réutilisée) -------------------------------------------
if [[ ! -s server.key ]]; then
  echo "==> Création de la clé serveur"
  openssl ecparam -name prime256v1 -genkey -noout -out server.key
fi

# --- 3. Certificat serveur ----------------------------------------------------
echo "==> Émission du certificat serveur pour $SERVER_IP"
cat > server.ext <<EXT
basicConstraints=critical,CA:FALSE
keyUsage=critical,digitalSignature
extendedKeyUsage=serverAuth
subjectAltName=IP:$SERVER_IP,DNS:$SERVER_DNS
subjectKeyIdentifier=hash
authorityKeyIdentifier=keyid
EXT
openssl req -new -key server.key -subj "/O=Hamlet Havoc Groupe Arnould/CN=$SERVER_IP" -out server.csr
openssl x509 -req -in server.csr -CA ca.crt -CAkey ca.key -CAcreateserial \
  -sha256 -days 825 -extfile server.ext -out server.crt
openssl verify -CAfile ca.crt server.crt

# --- 4. Installation pour nginx ----------------------------------------------
cat server.crt ca.crt > "$TLS_DIR/fullchain.pem"
install -m 600 server.key "$TLS_DIR/privkey.pem"
install -m 644 ca.crt     "$TLS_DIR/ca.crt"

# --- 5. Empreintes à épingler --------------------------------------------------
# PIN_PUBKEY : SHA-256 de la clé publique brute (= X509Certificate.GetPublicKey()
#              côté C#), stable tant que server.key ne change pas.
PIN_PUBKEY="$(openssl x509 -in server.crt -noout -pubkey | openssl pkey -pubin -outform DER \
              | tail -c 65 | openssl dgst -sha256 -binary | base64)"
# PIN_SPKI : format standard HPKP / curl --pinnedpubkey (pour tester)
PIN_SPKI="$(openssl x509 -in server.crt -noout -pubkey | openssl pkey -pubin -outform DER \
            | openssl dgst -sha256 -binary | base64)"

echo
echo "Certificat installé dans $TLS_DIR (valide jusqu'au $(openssl x509 -in server.crt -noout -enddate | cut -d= -f2))"
echo "PIN Unity (clé publique brute) : $PIN_PUBKEY"
echo "PIN SPKI (curl)                : sha256//$PIN_SPKI"
echo
echo "Ensuite : docker compose -f <repo>/deploy/vm1/compose.yml restart proxy"
echo "IMPORTANT : copie $PKI_DIR/ca.key hors de la VM puis supprime-la (voir README)."
