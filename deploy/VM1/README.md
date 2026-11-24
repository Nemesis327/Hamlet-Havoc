# VM1 — reverse proxy (HTTPS/WSS sur 443)

```
Joueurs ──HTTPS/WSS:443──► nginx (sae-proxy) ──HTTP interne──► api:8080       (/api/…)
                              TLS + épinglage                └─► matchmaking:8081 (/ws/…)
                              limite 5 req/min sur /api/auth/
```

## Première installation (sur VM1)
```bash
sudo bash deploy/tools/make-certs.sh          # CA interne + certificat, affiche le PIN
docker compose -f deploy/vm1/compose.yml up -d
docker compose -f deploy/vm1/compose.yml ps   # proxy "healthy"
```

## Mettre la clé de la CA hors ligne
La clé de la CA permet de signer n'importe quel certificat : elle ne doit pas rester sur un serveur exposé.
```bash
sudo install -o noa.arnould -m 600 /root/sae-pki/ca.key ~/ca.key
# depuis le PC : scp noa.arnould@10.1.136.46:~/ca.key .
shred -u ~/ca.key && sudo shred -u /root/sae-pki/ca.key
```
Pour renouveler le certificat (tous les ~2 ans), recopier `ca.key` dans `/root/sae-pki/`, relancer
`make-certs.sh`, puis la retirer à nouveau. Le PIN ne change pas.

## Ajouter l'API et le matchmaking
Décommenter les services `api` et `matchmaking` dans `compose.yml`. Ils n'exposent aucun port sur la VM :
seul nginx les joint, par le réseau Docker `sae-app`. Tant qu'ils n'existent pas, `/api/` et `/ws/`
répondent `503 {"error":"service_unavailable"}`.
