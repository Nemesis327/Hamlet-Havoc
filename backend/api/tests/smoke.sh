#!/usr/bin/env bash
# =============================================================================
#  smoke.sh — test de bout en bout de l'API, à travers nginx (TLS + CA interne)
#  Usage (sur VM1) : bash backend/api/tests/smoke.sh [https://10.1.136.46]
#  Crée un compte de test "test_<horodatage>".
# =============================================================================
set -uo pipefail
BASE="${1:-https://10.1.136.46}"
CA="${CA:-/etc/sae-but3/tls/ca.crt}"
P="test_$(date +%s)"; MDP="Correct-Horse-42"
OK=0; KO=0

N_AUTH=0
req() {  # méthode chemin [json] [jeton] -> "code corps"
  # nginx : 5 connexions/inscriptions par minute et par IP (rafale de 5) -> on respecte le rythme
  if [[ "$2" =~ ^/api/auth/(connexion|inscription)$ ]]; then
    N_AUTH=$((N_AUTH+1)); (( N_AUTH > 5 )) && sleep 12
  fi
  local args=(-s --cacert "$CA" -o /tmp/smoke.body -w '%{http_code}' -X "$1" "$BASE$2" -H 'Content-Type: application/json')
  [[ -n "${3:-}" ]] && args+=(-d "$3")
  [[ -n "${4:-}" ]] && args+=(-H "Authorization: Bearer $4")
  CODE=$(curl "${args[@]}"); BODY=$(cat /tmp/smoke.body)
}
check() { # libellé code_attendu
  if [[ "$CODE" == "$2" ]]; then OK=$((OK+1)); printf '  \033[32mOK\033[0m  %-48s %s\n' "$1" "$CODE"
  else KO=$((KO+1)); printf '  \033[31mKO\033[0m  %-48s %s (attendu %s) %s\n' "$1" "$CODE" "$2" "$BODY"; fi
}

echo "API : $BASE   compte de test : $P"
req GET  /api/health;                                                         check "santé (PostgreSQL + Redis)" 200
req POST /api/auth/inscription "{\"pseudo\":\"$P\",\"email\":\"$P@test.fr\",\"motDePasse\":\"$MDP\"}"; check "inscription" 201
req POST /api/auth/inscription "{\"pseudo\":\"${P^^}\",\"email\":\"x$P@test.fr\",\"motDePasse\":\"$MDP\"}"; check "pseudo déjà pris (autre casse)" 409
req POST /api/auth/inscription "{\"pseudo\":\"a\",\"email\":\"a@test.fr\",\"motDePasse\":\"$MDP\"}"; check "pseudo trop court" 400
req POST /api/auth/inscription "{\"pseudo\":\"x$P\",\"email\":\"y$P@test.fr\",\"motDePasse\":\"court\"}"; check "mot de passe trop court" 400
req POST /api/auth/connexion   "{\"identifiant\":\"$P\",\"motDePasse\":\"mauvais-mdp\"}";       check "connexion, mauvais mot de passe" 401
req POST /api/auth/connexion   "{\"identifiant\":\"inconnu_$P\",\"motDePasse\":\"$MDP\"}";      check "connexion, compte inconnu (même réponse)" 401
req POST /api/auth/connexion   "{\"identifiant\":\"$P@test.fr\",\"motDePasse\":\"$MDP\"}";      check "connexion par email" 200
ACCES=$(jq -r .accessToken <<<"$BODY"); R1=$(jq -r .refreshToken <<<"$BODY")
req GET  /api/joueurs/moi "" "$ACCES";                                         check "profil avec jeton" 200
req GET  /api/joueurs/moi;                                                     check "profil sans jeton" 401
req GET  /api/joueurs/moi "" "${ACCES%?}x";                                    check "profil avec jeton falsifié" 401
req POST /api/auth/refresh "{\"refreshToken\":\"$R1\"}";                        check "refresh (rotation)" 200
R2=$(jq -r .refreshToken <<<"$BODY")
req POST /api/auth/refresh "{\"refreshToken\":\"$R1\"}";                        check "rejeu de l'ancien refresh token" 401
req POST /api/auth/refresh "{\"refreshToken\":\"$R2\"}";                        check "famille révoquée après le rejeu" 401
req POST /api/auth/connexion "{\"identifiant\":\"$P\",\"motDePasse\":\"$MDP\"}"; R3=$(jq -r .refreshToken <<<"$BODY")
req POST /api/auth/deconnexion "{\"refreshToken\":\"$R3\"}";                    check "déconnexion" 204
req POST /api/auth/refresh "{\"refreshToken\":\"$R3\"}";                        check "refresh après déconnexion" 401
req GET  /api/classement?limite=5;                                             check "classement" 200
req GET  /api/catalogue;                                                       check "catalogue" 200
echo
echo "Résultat : $OK OK, $KO KO   (durée ~40 s : nginx limite connexion/inscription à 5/min)"
[[ $KO -eq 0 ]]
