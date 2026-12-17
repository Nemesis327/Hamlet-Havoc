# Sauvegarde de PostgreSQL (Restic)

La base du jeu (`sae_jeu`, conteneur `sae-postgres` sur VM2) est sauvegardée toutes les 6 heures dans un dépôt Restic sur VM1.
```
VM2 (10.1.136.61)                                      VM1 (10.1.136.46)
sae-sauvegarde.timer ── SFTP, port 22, clé dédiée ───► compte « sauvegarde »
  pg_dumpall -g + pg_dump sae_jeu                        /srv/sauvegarde/vm2 (dépôt chiffré)
  + ~/sae-data (compose, secrets, initdb)
Agent Zabbix ── date de la dernière réussite ──► alerte si plus de 13 h
```
- **Hors de la source** : si VM2 est perdue, les sauvegardes restent sur VM1.
- **Chiffré** : VM1 ne voit que des données chiffrées ; le mot de passe du dépôt reste sur VM2, avec une copie que vous gardez ailleurs.
- **Clé limitée** : elle n'est acceptée que depuis l'adresse de VM2, et ne donne que SFTP, sans shell ni tunnel.
- **RPO** : 6 heures au plus de parties perdues. **Rétention** : 4 dernières, 7 jours, 4 semaines, 6 mois.
- Redis n'est pas sauvegardé : il ne contient que la file d'attente et les parties en cours.

## Installation

Depuis le PC, dans l'ordre :
```powershell
scp -r deploy/sauvegarde vm2:
ssh -t vm2 "sudo bash sauvegarde/installer.sh"        # 1er passage : s'arrête en demandant la clé
scp -r deploy/sauvegarde vm1:
scp -3 vm2:/etc/sae-but3/sauvegarde-vm2.pub vm1:
ssh -t vm1 "sudo bash sauvegarde/depot.sh sauvegarde-vm2.pub"
ssh -t vm2 "sudo bash sauvegarde/installer.sh"        # 2e passage : dépôt, 1re sauvegarde, test, minuteur
ssh -t vm2 "python3 sauvegarde/zabbix.py"            # alerte dans Zabbix (mot de passe Admin)
```
Copiez ensuite le mot de passe du dépôt dans un gestionnaire de mots de passe : `ssh -t vm2 "sudo cat /etc/sae-but3/sauvegarde/restic.password"`.
Sans lui, les sauvegardes sont illisibles.

## Exploitation (sur VM2)

| Besoin | Commande |
|---|---|
| Prochaine sauvegarde | `systemctl list-timers sae-sauvegarde.timer` |
| Sauvegarder maintenant | `sudo systemctl start sae-sauvegarde` |
| Journal | `journalctl -u sae-sauvegarde -n 30` |
| Instantanés | `sudo bash -c '. /usr/local/sbin/sauvegarder.sh --env; restic snapshots'` |
| Tester la restauration | `sudo restaurer.sh` (dernier instantané) ou `sudo restaurer.sh <id>` |
| Changer le mot de passe du dépôt (s'il a fuité) | `sudo bash ~/sauvegarde/changer-mot-de-passe.sh` |

`restaurer.sh` charge l'instantané dans un PostgreSQL jetable et compare chaque table avec la base en service : la vraie base n'est jamais touchée. À refaire après chaque changement du schéma, et au moins une fois par mois.

## Restaurer la vraie base (PRA)

Coupe le jeu en ligne : prévenir l'équipe, vérifier qu'aucune partie n'est en cours (`https://10.1.136.46/ws/sante`).
```bash
sudo restaurer.sh <id>                                  # 1. vérifier l'instantané choisi
. /usr/local/sbin/sauvegarder.sh --env                  # (en root : sudo -i)
restic restore <id> --target /root/restauration         # 2. récupérer le dump
D=/root/restauration/var/lib/sae-sauvegarde/dump
docker cp $D/sae_jeu.dump sae-postgres:/tmp/            # 3. remplacer la base
docker exec sae-postgres pg_restore -U admin -d sae_jeu --clean --if-exists --single-transaction /tmp/sae_jeu.dump
```
VM2 perdue : réinstaller Ubuntu et Docker, restaurer `home/noa.arnould/sae-data` depuis l'instantané (même procédure, avec le mot de passe gardé à part), `docker compose up -d`, puis l'étape 3 et `roles.sql` si les rôles manquent.

## Limites

- VM1 et VM2 sont peut-être sur le même hyperviseur : une copie ailleurs (PC, autre site) protégerait aussi contre sa perte.
- VM2 peut supprimer ses propres sauvegardes (Restic en a besoin pour la rétention) : un attaquant root sur VM2 pourrait les effacer.
- Le compte `sauvegarde` peut lire les fichiers de VM1 lisibles par tous (pas de chroot), mais aucun fichier protégé.

## Désinstaller

VM2 : `sudo systemctl disable --now sae-sauvegarde.timer`, puis supprimer `/etc/systemd/system/sae-sauvegarde.*`, `/usr/local/sbin/{sauvegarder,restaurer}.sh` et `/etc/sae-but3/sauvegarde`.
VM1 : supprimer `/etc/ssh/sshd_config.d/10-sae-sauvegarde.conf`, `sudo systemctl reload ssh`, puis `sudo deluser --remove-home sauvegarde` (efface les sauvegardes).
