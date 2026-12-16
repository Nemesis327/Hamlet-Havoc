# Journaux centralisés (rsyslog, VM1 → VM2)

Tous les journaux de VM1 sont copiés sur VM2 en continu :

- le système, SSH, sudo, fail2ban et le pare-feu ;
- les conteneurs : nginx, l'API, le matchmaking et le simulateur.

Si VM1 est compromise ou perdue, ses journaux restent lisibles sur VM2.

| | VM1 (envoi) | VM2 (réception) |
|---|---|---|
| Script | `client-vm1.sh` | `serveur-vm2.sh` |
| Configuration | `/etc/rsyslog.d/10-sae-envoi.conf` | `/etc/rsyslog.d/40-sae-reception.conf` |
| Certificats | `/etc/rsyslog.d/tls/vm2-ca.crt` | `/etc/rsyslog.d/tls/` (copiés depuis `~/sae-data/tls`) |
| Réseau | sortie vers `10.1.136.61:6514` | `ufw` : 6514/tcp depuis VM1 seulement |

**Transport**
- **Chiffrement** : TLS sur le port 6514.
- **Vérification** : VM1 vérifie le certificat de VM2. Il s'agit de la même autorité que pour PostgreSQL et Redis (`deploy/VM2/tls.sh`).

**Coupure de VM2**
- **Pendant la coupure** : les messages attendent sur le disque de VM1, dans `/var/spool/rsyslog`, avec 500 Mo au plus.
- **Au retour de VM2** : ils partent sans perte.

**Conteneurs**
- **Pilote** : `deploy/VM1/compose.yml` les fait écrire dans journald, avec pour nom de programme le nom du conteneur (`sae-api`…).
- **Lecture** : `docker logs` fonctionne comme avant.

## Installation

Suivre cet ordre :

1. **Sur VM2**, après `deploy/VM2/tls.sh` :
   ```bash
   sudo bash serveur-vm2.sh
   ```
2. **Sur VM1** :
   ```bash
   sudo bash client-vm1.sh vm2-ca.crt
   ```
   `vm2-ca.crt` est le fichier `deploy/VM1/tls/vm2-ca.crt` du dépôt.

Les deux scripts peuvent être relancés sans risque.

Après un renouvellement du certificat par `tls.sh`, relancer `serveur-vm2.sh`.

## Lire les journaux (sur VM2)

Fichiers de VM1 : `/var/log/distant/vm1/<programme>.log`, par exemple :
- `sshd.log`, `sudo.log` et `kernel.log` (pare-feu) ;
- `sae-proxy.log`, `sae-api.log` et `sae-matchmaking.log`.

Exemples :

```bash
sudo tail -f /var/log/distant/vm1/sae-api.log
sudo grep -h 'Failed password' /var/log/distant/vm1/sshd.log*
```

Les fichiers sont tournés chaque jour, ou dès 200 Mo, et gardés 30 jours compressés (`/etc/logrotate.d/sae-distant`).

## Vérifier

Sur VM1, envoyer un message de test :

```bash
logger -t sae-test-journaux "test"
```

Sur VM2, il doit apparaître quelques secondes plus tard :

```bash
sudo tail -1 /var/log/distant/vm1/sae-test-journaux.log
```

En cas de problème, consulter `journalctl -u rsyslog -n 20` sur chacune des deux VM.

## Désinstaller

Sur VM1 :

```bash
sudo rm /etc/rsyslog.d/10-sae-envoi.conf
sudo systemctl restart rsyslog
```

Sur VM2 :

```bash
sudo rm /etc/rsyslog.d/40-sae-reception.conf
sudo systemctl restart rsyslog
sudo ufw delete allow proto tcp from 10.1.136.46 to any port 6514
```
