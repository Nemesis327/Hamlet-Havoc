**Projet de SAE de Semestre 5 en BUT informatique**



***Groupe :***

Andy Hainaut - Parcours A - Groupe Dév 1.2

Ilyes Sandli - Parcours A - Groupe Dév 1.2

Théo Pasquier - Parcours A - Groupe Dév 1.2

Tarik Benrabah - Parcours C - Groupe BD

Noa Arnould - Parcours B - Groupe réseau



*Principe général :*

Jeu vidéo multijoueur en ligne de création et attaque de village d’un autre joueur.



*Comment le jeu se joue :*

Les joueurs se connectent à leur compte et lancent une partie. Une fois leur adversaire trouvé par Matchmaking, ces deux joueurs se voient s’affronter dans une partie en plusieurs manches.

**Deux modes de jeu**, en 1 contre 1 :

- **En ligne** (bouton « EN LIGNE ») : avec un compte, contre un adversaire trouvé par le matchmaking. Les deux joueurs jouent chaque phase en même temps. Le serveur est sur le réseau de l'IUT.
- **Local** (bouton « COMBAT ») : au tour par tour sur la même machine. Un écran de transition cache le jeu entre les tours des deux joueurs.

**Ordre d'une manche en local** : le joueur A construit puis recrute, ensuite le joueur B, puis A attaque, puis B attaque. Le joueur qui commence (A) change à chaque manche. Un joueur ne voit pas les choix secrets de l'autre : les bombes adverses sont cachées.

**1 manche = 3 phases (pour chaque joueur) :**

1. **Construction** : placement des bâtiments sur la grille avec l'**argent** (gardé d'une manche à l'autre).
2. **Préparation des troupes** : achat des troupes avec la **nourriture** sur un écran plein qui cache le village adverse (ration de la manche, perdue si elle n'est pas utilisée). Les troupes ne sont pas encore posées.
3. **Attaque** (90 s) : le joueur pose ses troupes achetées où il veut, sauf à 3 cases ou moins d'un bâtiment (cases éclaircies), puis elles attaquent seules. L'attaque se termine plus tôt s'il ne reste ni troupe à poser ni troupe en vie.



*Comment gagner :*

Après les deux attaques (90 s chacune), le joueur qui a gagné le plus de **badges** remporte la manche. Chaque attaque rapporte de 0 à 3 badges :

- 1 badge pour avoir détruit au moins 50 % des bâtiments ;
- 1 badge pour avoir détruit la Maison (bâtiment central) ;
- 1 badge pour avoir tout détruit.

Les remparts et les pièges ne comptent pas. À nombre de badges égal, le meilleur pourcentage de bâtiments détruits l'emporte. À pourcentage égal, c'est le plus rapide à l'atteindre. En cas d'égalité parfaite, la manche est rejouée : villages restaurés, argent restant gardé, même ration de nourriture, ni dotation ni bonus.

Plus de ressources sont attribuées à chaque manche pour faire des villages plus grands et/ou plus sophistiqués.
Chaque partie se joue en BO5 : le premier joueur à remporter 3 manches gagne la partie.



*Lancer le jeu :*

- Sans Unity : télécharger la [dernière version](https://github.com/Nemesis327/Hamlet-Havoc/releases/latest) pour Windows ou Linux.
- Dans Unity **6000.6.0f1** : ouvrir `Assets/Scenes/SampleScene.unity`, puis Play.
- Construire la version Windows : menu `SAE > Construire le jeu (Windows)`, puis lancer `Builds/Windows/Hamlet Havoc.exe`.

Commandes : clic gauche pour poser, clic droit pour annuler ou revendre, touches 1 à 9 pour choisir dans la barre, Entrée pour confirmer un écran de transition, Échap pour annuler ou mettre en pause.



**Organisation du projet :**

*Partie dev :*

• Utilisation du moteur de jeu Unity et programmation en C#

• Le système de placement des bâtiments, les différentes unités et leurs effets, pareil pour les bâtiments
UI/UX

*Partie bd :*

• Stockage des informations de base (infos joueurs, stats…)

• Calcul de parcours de graphes pour gérer le mouvement des unités (cibles prioritaires, cibles plus proches…)

• Détails : [backend/README.md](backend/README.md)

*Partie réseau :*

• Jeu en ligne

• Sécurisation des comptes

• Installation de l’environnement Docker

• Sécurisation du Matchmaking pour que personne ne puisse y interférer

• Site web : accueil, classement et administration des comptes

• Détails : [API](backend/api/README.md), [matchmaking](backend/matchmaking/README.md), [serveur VM1](deploy/VM1/README.md)

• Éventuellement : création de divers types de matchmaking (partie rapide, privée, classée…)

