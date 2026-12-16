#!/usr/bin/env bash
# =============================================================================
#  classee.sh — parties classées : route interne du matchmaking, Elo, paliers (jamais en production)
#  Usage : bash classee.sh http://api:8080 fichier-du-secret-jwt [https://proxy]
#   Le secret sert à signer le jeton de service du matchmaking, comme Resultats.cs.
#   Avec le 3e argument (nginx), vérifie que la route interne n'est pas exposée.
#  Crée des comptes "cl_*" et modifie leur MMR.
# =============================================================================
set -uo pipefail
API="$1"; SECRET="$(tr -d '\r\n' < "$2")"; PROXY="${3:-}"
MDP="Correct-Horse-42"; T="$(date +%s)"
OK=0; KO=0
verifier() { if [[ "$2" == "$3" ]]; then OK=$((OK+1)); echo "  OK  $1"; else KO=$((KO+1)); echo "  KO  $1 : $2 (attendu $3)"; fi; }
b64() { openssl base64 -A | tr '+/' '-_' | tr -d '='; }
jeton() { # audience sujet
  local h p now; now=$(date +%s)
  h=$(printf '{"alg":"HS256","typ":"JWT"}' | b64)
  p=$(printf '{"iss":"sae-but3-api","aud":"%s","sub":"%s","iat":%s,"nbf":%s,"exp":%s}' "$1" "$2" "$now" "$now" $((now+60)) | b64)
  printf '%s.%s.%s' "$h" "$p" "$(printf '%s.%s' "$h" "$p" | openssl dgst -sha256 -hmac "$SECRET" -binary | b64)"
}
partie() { # corps jeton [fichier]
  curl -sk -o "${3:-/dev/null}" -w '%{http_code}' -H 'Content-Type: application/json' ${2:+-H "Authorization: Bearer $2"} \
    -d "$1" "$API/interne/parties-classees"
}
champ() { python3 -c "import json,sys; d=json.load(open(sys.argv[1])); print($2)" "$1"; }

A="cl_a_$T"; B="cl_b_$T"
for j in "$A" "$B"; do
  curl -sk -o /tmp/cl_$j -w '%{http_code}' -H 'Content-Type: application/json' \
    -d "{\"pseudo\":\"$j\",\"email\":\"$j@test.fr\",\"motDePasse\":\"$MDP\"}" "$API/api/auth/inscription" >/dev/null
done
IA=$(champ /tmp/cl_$A "d['id']"); IB=$(champ /tmp/cl_$B "d['id']")
verifier "palier d'un compte neuf" "$(champ /tmp/cl_$A "d['palier']")" Argent
CORPS="{\"joueur1\":$IA,\"joueur2\":$IB,\"vainqueur\":$IA,\"dureeSecondes\":600}"

SERVICE=$(jeton sae-but3-interne matchmaking)
verifier "sans jeton" "$(partie "$CORPS")" 401
curl -sk -o /tmp/cl_cnx -H 'Content-Type: application/json' -d "{\"identifiant\":\"$A\",\"motDePasse\":\"$MDP\"}" "$API/api/auth/connexion"
verifier "jeton de joueur refusé" "$(partie "$CORPS" "$(champ /tmp/cl_cnx "d['accessToken']")")" 401
verifier "jeton d'une autre audience" "$(partie "$CORPS" "$(jeton sae-but3 matchmaking)")" 401
verifier "jeton d'un autre sujet" "$(partie "$CORPS" "$(jeton sae-but3-interne joueur)")" 401
verifier "jeton de service sur une route de joueur" \
  "$(curl -sk -o /dev/null -w '%{http_code}' -H "Authorization: Bearer $SERVICE" "$API/api/joueurs/moi")" 401
verifier "vainqueur hors partie" "$(partie "{\"joueur1\":$IA,\"joueur2\":$IB,\"vainqueur\":999999,\"dureeSecondes\":1}" "$SERVICE")" 400
verifier "joueur inconnu" "$(partie "{\"joueur1\":$IA,\"joueur2\":999999,\"vainqueur\":$IA,\"dureeSecondes\":1}" "$SERVICE")" 404

verifier "partie enregistrée" "$(partie "$CORPS" "$SERVICE" /tmp/cl_res)" 200
verifier "vainqueur à même niveau : +16" "$(champ /tmp/cl_res "[e['nouveau'] for e in d if e['id']==$IA][0]")" 1016
verifier "perdant : -16" "$(champ /tmp/cl_res "[e['nouveau'] for e in d if e['id']==$IB][0]")" 984

curl -sk "$API/api/classement?limite=100" > /tmp/cl_cls
verifier "classement : MMR du vainqueur" "$(champ /tmp/cl_cls "[l['mmr'] for l in d if l['pseudo']=='$A'][0]")" 1016
verifier "classement : palier" "$(champ /tmp/cl_cls "[l['palier'] for l in d if l['pseudo']=='$A'][0]")" Argent
verifier "classement : partie comptée" "$(champ /tmp/cl_cls "[(l['partiesJouees'], l['victoires']) for l in d if l['pseudo']=='$A'][0]")" "(1, 1)"

# Série de victoires de A : l'écart diminue, le palier monte (Or à 1100)
for i in $(seq 9); do partie "$CORPS" "$SERVICE" /tmp/cl_res >/dev/null; done
verifier "après 10 victoires : Or" "$(champ /tmp/cl_res "[e['palier'] for e in d if e['id']==$IA][0]")" Or
verifier "somme des MMR conservée" "$(champ /tmp/cl_res "sum(e['nouveau'] for e in d)")" 2000

if [[ -n "$PROXY" ]]; then
  verifier "route interne invisible par nginx" "$(curl -sk -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' \
    -H "Authorization: Bearer $SERVICE" -d "$CORPS" "$PROXY/interne/parties-classees")" 404
fi
echo "Parties classées : $OK OK, $KO KO"
[[ $KO -eq 0 ]]
