#!/usr/bin/env bash
# =============================================================================
#  admin.sh — tests de l'administration des comptes (jamais en production)
#  Usage : bash admin.sh http://api:8080
#  Base vide, API lancée avec Admin__Joueurs=1,2 : les deux premiers comptes créés sont administrateurs.
# =============================================================================
set -uo pipefail
API="$1"; MDP="Correct-Horse-42"; OK=0; KO=0; CORPS=""; CODE=""
req() { # méthode chemin [json] [jeton]
  local a=(-s -w '\n%{http_code}' -X "$1" "$API/api$2")
  [[ -n "${3:-}" ]] && a+=(-H 'Content-Type: application/json' -d "$3")
  [[ -n "${4:-}" ]] && a+=(-H "Authorization: Bearer $4")
  local r; r=$(curl "${a[@]}"); CODE="${r##*$'\n'}"; CORPS="${r%$'\n'*}"
}
verifier() { # libellé obtenu attendu
  if [[ "$2" == "$3" ]]; then OK=$((OK+1)); echo "  OK  $1"
  else KO=$((KO+1)); echo "  KO  $1 : $2 (attendu $3) $CORPS"; fi
}
champ() { grep -o "\"$1\":\"\?[^\",}]*" <<<"$CORPS" | head -1 | sed 's/^[^:]*:"\{0,1\}//'; }
connexion() { req POST /auth/connexion "{\"identifiant\":\"$1\",\"motDePasse\":\"$2\"}"; }

for p in chef chef2 alice bob; do
  req POST /auth/inscription "{\"pseudo\":\"$p\",\"email\":\"$p@test.fr\",\"motDePasse\":\"$MDP\"}"
  verifier "inscription $p" "$CODE" 201
done
[[ "$(champ id)" == 4 ]] || { echo "La base doit être vide au départ."; exit 1; }

connexion alice "$MDP"; JOUEUR=$(champ accessToken); R_ALICE=$(champ refreshToken)
connexion chef "$MDP"; ADMIN=$(champ accessToken); R_ADMIN=$(champ refreshToken)
J=/admin/joueurs

req GET $J;                                        verifier "sans jeton" "$CODE" 401
req GET $J "" "$JOUEUR";                           verifier "joueur ordinaire" "$CODE" 403
req DELETE $J/4 "" "$JOUEUR";                      verifier "suppression par un joueur ordinaire" "$CODE" 403
req POST /auth/refresh "{\"refreshToken\":\"$R_ADMIN\"}"
req GET $J "" "$(champ accessToken)";              verifier "jeton issu d'un refresh" "$CODE" 403
req GET $J "" "$ADMIN";                            verifier "liste" "$CODE/$(champ total)" 200/4
verifier "aucune empreinte dans la liste" "$(grep -ci 'argon\|hash' <<<"$CORPS")" 0
req GET "$J?recherche=ALI" "" "$ADMIN";            verifier "recherche sans casse" "$(champ total)" 1
req GET "$J?recherche=%25" "" "$ADMIN";            verifier "% n'est pas un joker" "$(champ total)" 0
req GET "$J?page=-5" "" "$ADMIN";                  verifier "page négative" "$CODE" 200

M() { req PUT "$J/$1" "{\"pseudo\":\"$2\",\"email\":\"$3\",\"mmr\":$4}" "$ADMIN"; }
M 3 Alice2 ALICE2@test.fr 1200;                    verifier "modification" "$CODE/$(champ pseudo)/$(champ email)/$(champ mmr)" 200/Alice2/alice2@test.fr/1200
M 3 alice2 alice2@test.fr 1200;                    verifier "changer seulement la casse" "$CODE" 200
M 3 BOB alice2@test.fr 1200;                       verifier "pseudo pris (autre casse)" "$CODE" 409
M 3 alice2 bob@test.fr 1200;                       verifier "email pris" "$CODE" 409
M 3 alice2 alice2@test.fr -1;                      verifier "MMR négatif" "$CODE" 400
M 3 '<b>' alice2@test.fr 1;                        verifier "pseudo invalide" "$CODE" 400
M 2 pirate pirate@test.fr 1;                       verifier "autre administrateur protégé" "$CODE" 403
M 1 chef chef@test.fr 1500;                        verifier "son propre compte" "$CODE" 200
M 99 fantome fantome@test.fr 1;                    verifier "compte inexistant" "$CODE" 404
req DELETE $J/1 "" "$ADMIN";                       verifier "se supprimer soi-même" "$CODE" 403

req POST $J/3/deconnexion "" "$ADMIN";             verifier "déconnexion partout" "$CODE" 204
req POST /auth/refresh "{\"refreshToken\":\"$R_ALICE\"}"; verifier "session révoquée" "$CODE" 401

for i in 1 2 3 4 5 6; do connexion bob faux-mot-de-passe; done; verifier "compte bloqué" "$CODE" 429
req POST $J/4/deblocage "" "$ADMIN";               verifier "déblocage" "$CODE" 204
connexion bob "$MDP";                              verifier "connexion après déblocage" "$CODE" 200

req POST $J/4/mot-de-passe "" "$ADMIN"; NOUVEAU=$(champ motDePasse); verifier "nouveau mot de passe" "$CODE/${#NOUVEAU}" 200/16
connexion bob "$MDP";                              verifier "ancien mot de passe refusé" "$CODE" 401
connexion bob "$NOUVEAU"; R_BOB=$(champ refreshToken); verifier "nouveau mot de passe accepté" "$CODE" 200

req DELETE $J/4 "" "$ADMIN";                       verifier "suppression" "$CODE" 204
req POST /auth/refresh "{\"refreshToken\":\"$R_BOB\"}"; verifier "session du compte supprimé" "$CODE" 401
connexion bob "$NOUVEAU";                          verifier "connexion au compte supprimé" "$CODE" 401
req DELETE $J/4 "" "$ADMIN";                       verifier "déjà supprimé" "$CODE" 404
req GET $J "" "$ADMIN";                            verifier "absent de la liste" "$(champ total)" 3
req POST /auth/inscription "{\"pseudo\":\"bob\",\"email\":\"bob@test.fr\",\"motDePasse\":\"$MDP\"}"; verifier "pseudo et email libérés" "$CODE" 201

echo "Résultat : $OK OK, $KO KO"
[[ $KO -eq 0 ]]
