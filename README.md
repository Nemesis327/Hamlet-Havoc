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

**1 manche = 3 phases :**

1. **Construction** : placement des bâtiments sur la grille avec l'**argent** (gardé d'une manche à l'autre).
2. **Préparation des troupes** : achat des troupes avec la **nourriture** sur un écran gris qui cache le village adverse (ration de la manche, perdue si elle n'est pas utilisée). Les troupes ne sont pas encore posées.
3. **Attaque** (90 s) : le joueur pose ses troupes achetées où il veut, sauf à 3 cases ou moins d'un bâtiment (cases éclaircies), puis elles attaquent seules. L'attaque se termine plus tôt s'il ne reste ni troupe à poser ni troupe en vie.



*Comment gagner :*

Celui qui fait le score le plus élevé (en détruisant des bâtiments du village) ou détruit le bâtiment central en premier gagne la manche.
Plus de ressources sont attribuées à chaque manche pour faire des villages plus grands et/ou plus sophistiqués.
Chaque partie se joue en BO5 : le premier joueur à remporter 3 manches gagne la partie.



Plus le joueur détruit de bâtiments, plus son score augmente et si il détruit le bâtiment central il gagne instantanément. Cependant, chaque phase *‘attaque’* ne dure qu’une certaine durée limitée. Si aucun des bâtiments centraux ne sont détruits, le joueur avec le plus haut score l’emporte.

Les 2 attaques se déroulent simultanément.



**Comment nous envisageons le projet :**

*Partie dev :*

• Utilisation du moteur de jeu Unity et programmation en C#

• Le système de placement des bâtiments, les différentes unités et leurs effets, pareil pour les bâtiments
UI/UX

*Partie bd :*

• Stockage des informations de base (infos joueurs, stats…)

• Calcul de parcours de graphes pour gérer le mouvement des unités (cibles prioritaires, cibles plus proches…)

*Partie réseau :*

• Jeu en ligne

• Sécurisation des comptes

• Installation de l’environnement Docker

• Sécurisation du Matchmaking pour que personne ne puisse y interférer

• Eventuellement : Création de divers types de matchmaking (partie rapide, privée, classée…)

