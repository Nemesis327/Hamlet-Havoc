# Matchmaking — file d'attente et parties en ligne

Service .NET 10 sur VM1, derrière nginx : `wss://10.1.136.46/ws/jeu`. Design complet :
[`docs/superpowers/specs/2026-12-04-matchmaking-design.md`](../../docs/superpowers/specs/2026-12-04-matchmaking-design.md).

- Le client se connecte avec le jeton d'accès de l'API (premier message `auth`, jamais dans l'URL).
- Le service tient la file, les chronos (60 / 30 / 90 s) et le BO5. Il ne calcule rien lui-même : le simulateur Unity
  (`http://simulateur:8082`, réseau interne) valide les villages et les armées et rejoue les attaques.
- Une seule instance : la file et les parties sont en mémoire.

| Fichier | Rôle |
|---|---|
| `Salon.cs` | authentification, version du jeu, file d'attente, reconnexion |
| `Partie.cs` | déroulé d'une partie (phases, chronos, poses, manche nulle, abandon, déconnexion 30 s) |
| `Simulateur.cs` | contrat HTTP avec le simulateur Unity |
| `Session.cs` | une connexion WebSocket |

## Tests

Le SDK .NET n'est pas nécessaire : les tests tournent dans un conteneur. Depuis `backend/matchmaking/` :

```powershell
docker run --rm -v "${PWD}:/src" -w /src/tests mcr.microsoft.com/dotnet/sdk:10.0 dotnet test
```

Avec le VPN, les conteneurs de Docker Desktop peuvent perdre le DNS (`NU1301 ... api.nuget.org`) : ajouter
`--dns 192.168.65.7` (DNS interne de Docker Desktop).

Les tests jouent des parties entières avec deux clients WebSocket scriptés et un faux simulateur
(`tests/FauxSimulateur.cs`, jamais utilisé en production).

`SimulateurReelTests` joue une partie entière contre le vrai jeu. Il est ignoré sans `SIMULATEUR_URL`. Lancer
d'abord le jeu construit avec `"Builds/Windows/Hamlet Havoc.exe" -batchmode -nographics -simulateur -port 8092`,
puis ajouter `-e SIMULATEUR_URL=http://host.docker.internal:8092/` à la commande `docker run` ci-dessus.
