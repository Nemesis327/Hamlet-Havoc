#!/usr/bin/env bash
# =============================================================================
#  securite.sh — tests de concurrence et de contournement (jamais en production)
#  Usage : bash securite.sh http://api:8080 [https://proxy]
#   1er argument : API en direct, sans nginx (sinon sa limite masque les tests)
#   2e argument  : nginx, pour vérifier sa limite de connexion
#  Crée des comptes "sec_*" et bloque leur connexion.
# =============================================================================
set -uo pipefail
API="$1"; PROXY="${2:-}"
MDP="Correct-Horse-42"; T="$(date +%s)"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
OK=0; KO=0

verifier() { # libellé obtenu attendu
  if [[ "$2" == "$3" ]]; then OK=$((OK+1)); echo "  OK  $1"
  else KO=$((KO+1)); echo "  KO  $1 : $2 (attendu $3)"; fi
}
post()  { curl -sk -o "${3:-/dev/null}" -w '%{http_code}' -H 'Content-Type: application/json' -d "$2" "$1"; }
compte() { post "$API/api/auth/inscription" "{\"pseudo\":\"$1\",\"email\":\"$1@test.fr\",\"motDePasse\":\"$MDP\"}"; }
connexion() { post "$API/api/auth/connexion" "{\"identifiant\":\"$1\",\"motDePasse\":\"$2\"}" "${3:-/dev/null}"; }
refresh() { post "$API/api/auth/refresh" "{\"refreshToken\":\"$1\"}" "${2:-/dev/null}"; }

A="sec_a_$T"; B="sec_b_$T"; C="sec_c_$T"
for p in "$A" "$B" "$C"; do verifier "inscription $p" "$(compte "$p")" 201; done

# 20 essais simultanés : 5 seulement doivent atteindre la vérification du mot de passe
for i in $(seq 20); do connexion "$A" faux-mot-de-passe > "$TMP/essai$i" & done; wait
verifier "essais simultanés non bloqués" "$(cat "$TMP"/essai* | grep -o 401 | wc -l | tr -d ' ')" 5

# Pseudo et email désignent le même compte : un seul compteur
for i in 1 2 3; do connexion "$B" faux-mot-de-passe >/dev/null; done
for i in 1 2; do connexion "$B@test.fr" faux-mot-de-passe >/dev/null; done
verifier "blocage commun au pseudo" "$(connexion "$B" "$MDP")" 429
verifier "blocage commun à l'email" "$(connexion "$B@test.fr" "$MDP")" 429

# Une réussite remet le compteur à zéro
for i in 1 2 3 4; do connexion "$C" faux-mot-de-passe >/dev/null; done
verifier "réussite au 5e essai" "$(connexion "$C" "$MDP")" 200
verifier "compteur remis à zéro" "$(connexion "$C" faux-mot-de-passe)" 401

# Jeton présenté plusieurs fois en même temps : aucune session ne doit survivre
survivants=0
for tour in $(seq 40); do
  connexion "$C" "$MDP" "$TMP/session" >/dev/null
  R="$(jq -r .refreshToken "$TMP/session")"
  for i in 1 2 3 4; do refresh "$R" "$TMP/r$i" >/dev/null & done; wait
  for i in 1 2 3 4; do
    N="$(jq -r '.refreshToken // empty' "$TMP/r$i")"
    [[ -n "$N" && "$(refresh "$N")" == 200 ]] && survivants=$((survivants+1))
  done
done
verifier "sessions survivant à un rejeu simultané" "$survivants" 0

# Sans rejeu, la rotation continue de fonctionner
connexion "$C" "$MDP" "$TMP/session" >/dev/null
R="$(jq -r .refreshToken "$TMP/session")"
verifier "rotation 1" "$(refresh "$R" "$TMP/r1")" 200
verifier "rotation 2" "$(refresh "$(jq -r .refreshToken "$TMP/r1")")" 200

verifier "catalogue" "$(curl -sk -o /dev/null -w '%{http_code}' "$API/api/catalogue")" 200

# nginx : la limite s'applique aussi aux autres écritures qu'ASP.NET accepte
if [[ -n "$PROXY" ]]; then
  for chemin in /api/auth/connexion /api/auth/Connexion /api/auth/connexion/ /api/auth/CONNEXION// \
                /api/auth/%63onnexion /api//auth/connexion /api/auth/in%C5%BFcription; do
    passes=0
    for i in $(seq 12); do
      code="$(post "$PROXY$chemin" "{\"identifiant\":\"inconnu_$RANDOM$i\",\"motDePasse\":\"faux-mot-de-passe\"}")"
      [[ "$code" == 401 || "$code" == 400 ]] && passes=$((passes+1))
    done
    (( passes <= 6 )) && r=limité || r="$passes essais passés"
    verifier "nginx $chemin" "$r" limité
    sleep 1
  done
fi

echo "Résultat : $OK OK, $KO KO"
[[ $KO -eq 0 ]]
