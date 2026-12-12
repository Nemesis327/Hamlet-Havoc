# VM1 — site, API et parties en ligne (HTTPS/WSS sur 443)

```
Joueurs ──HTTPS/WSS:443──► nginx (sae-proxy) ──HTTP interne──► api:8080         (/api/…) ──► PostgreSQL et Redis (VM2)
                              TLS                            ├─► matchmaking:8081 (/ws/…) ──► simulateur:8082
                              limite 5 req/min sur /api/auth/└─► nginx/html       (/, /admin/, /site/)
```
Seul nginx publie un port. Les autres services ne sont joignables que par le réseau Docker `sae-app`. Si l'API ou
le matchmaking est arrêté, nginx répond `503 {"error":"service_unavailable"}`.

## Première installation (sur VM1)
```bash
sudo bash deploy/tools/make-certs.sh          # CA interne + certificat, affiche le PIN
sudo bash deploy/tools/make-api-secrets.sh    # mots de passe PostgreSQL et Redis, secret des jetons
sudo bash deploy/tools/install-runner.sh      # runner GitHub, réservé à deploy.yml sur main
sudo bash deploy/tools/install-vm1-alert.sh   # facultatif : alertes Discord
```
Lancer ensuite le workflow **Deploy VM1** (Actions > Deploy VM1 > Run workflow, branche `main`). Il télécharge le
simulateur, construit les images et démarre tout. Vérifier sur VM1 que les 4 conteneurs sont `healthy` :
```bash
docker ps
```

## Déploiement
VM1 se redéploie seule, ce qui **coupe les parties en cours** :
- à une fusion dans `main` qui touche `deploy/VM1/`, `backend/api/`, `backend/matchmaking/` ou `deploy.yml` ;
- après la publication d'une release (tag `v*`).

Avant de fusionner, vérifier que `https://10.1.136.46/ws/sante` indique `"parties":0`.

## Site et administration
Les pages sont dans `nginx/html/` : l'accueil (`index.html`, `site/`) et l'administration des comptes (`admin/`).
Les administrateurs sont les ids de joueurs de la variable GitHub `ADMIN_JOUEURS` (ex. `1,4`), lue au déploiement :
relancer **Deploy VM1** après l'avoir changée.

Le certificat vient de la CA interne : un navigateur affiche « Non sécurisé » tant que `ca.crt` n'y est pas installé.
Le jeu, lui, vérifie la clé épinglée du serveur.

## Mettre la clé de la CA hors ligne
La clé de la CA permet de signer n'importe quel certificat : elle ne doit pas rester sur un serveur exposé.
```bash
sudo install -o noa.arnould -m 600 /root/sae-pki/ca.key ~/ca.key
# depuis le PC : scp noa.arnould@10.1.136.46:~/ca.key .
shred -u ~/ca.key && sudo shred -u /root/sae-pki/ca.key
```
Pour renouveler le certificat (tous les ~2 ans), recopier `ca.key` dans `/root/sae-pki/`, relancer
`make-certs.sh`, puis la retirer à nouveau. Le PIN ne change pas.

## Simulateur des parties en ligne
Le service `simulateur` est le build Linux du jeu lancé avec `-simulateur` : il vérifie les villages et les
armées et rejoue les combats pour le matchmaking (port 8082, réseau `sae-app` uniquement, sans authentification :
ne jamais le publier ni l'ajouter à nginx). `deploy.yml` télécharge le zip Linux de la dernière release GitHub
dans `simulateur/jeu.zip` (non versionné), donc le serveur a toujours la version des joueurs. Une nouvelle release
redéploie VM1 automatiquement.
