"""Ajoute à Zabbix la surveillance de la sauvegarde (sur VM2 : python3 zabbix.py, demande le mot de passe Admin).

Élément : date de /var/lib/sae-sauvegarde/derniere-reussite, relevée par l'agent de VM2.
Trigger : « La sauvegarde de PostgreSQL a plus de 13 h » (deux passages de 6 h manqués), ou fichier illisible depuis 3 h.
Ce qui existe déjà est laissé tel quel.
"""
import getpass
import json
import os
import urllib.request

URL = os.environ.get("ZABBIX_URL", "http://127.0.0.1:8090/api_jsonrpc.php")
CLE = "vfs.file.time[/var/lib/sae-sauvegarde/derniere-reussite,modify]"
NOM_TRIGGER = "La sauvegarde de PostgreSQL a plus de 13 h"
jeton = None


def api(methode, **params):
    entetes = {"Content-Type": "application/json-rpc"}
    if jeton:
        entetes["Authorization"] = "Bearer " + jeton
    corps = json.dumps({"jsonrpc": "2.0", "id": 1, "method": methode, "params": params}).encode()
    with urllib.request.urlopen(urllib.request.Request(URL, corps, entetes), timeout=30) as r:
        reponse = json.load(r)
    if "error" in reponse:
        raise SystemExit(f"{methode} : {reponse['error']['data']}")
    return reponse["result"]


jeton = api("user.login", username="Admin", password=os.environ.get("ZABBIX_ADMIN") or getpass.getpass("Mot de passe Admin de Zabbix : "))
hote = api("host.get", filter={"host": "VM2"}, output=["hostid"])
if not hote:
    raise SystemExit("Hôte VM2 introuvable dans Zabbix.")
hostid = hote[0]["hostid"]

if not api("item.get", hostids=hostid, filter={"key_": CLE}, output=["itemid"]):
    api("item.create", hostid=hostid, name="Dernière sauvegarde réussie", key_=CLE,
        type=7, value_type=3, units="unixtime", delay="5m", history="31d", trends="0")   # 7 : agent actif
if not api("trigger.get", hostids=hostid, filter={"description": NOM_TRIGGER}, output=["triggerid"]):
    api("trigger.create", description=NOM_TRIGGER, priority=4,
        expression=f"now()-last(/VM2/{CLE})>46800 or nodata(/VM2/{CLE},3h)=1",
        comments="Voir journalctl -u sae-sauvegarde sur VM2, puis deploy/sauvegarde/README.md.")
api("user.logout")
print("Surveillance de la sauvegarde en place dans Zabbix.")
