'use strict';
const $ = id => document.getElementById(id);

async function lire(url) {
  const r = await fetch(url, { signal: AbortSignal.timeout(10000) });
  if (!r.ok) throw new Error(r.status);
  return r.json();
}

async function etat() {
  try {
    const [, jeu] = await Promise.all([lire('/api/health'), lire('/ws/sante')]);
    const n = jeu.parties;
    $('etat').textContent = 'Serveur en ligne, ' + (n ? `${n} partie${n > 1 ? 's' : ''} en cours` : 'aucune partie en cours');
    $('etat').className = 'ok';
  } catch {
    $('etat').textContent = 'Le jeu en ligne est indisponible pour le moment.';
    $('etat').className = 'panne';
  }
}

const PALIERS = ['Bronze', 'Argent', 'Or', 'Platine', 'Diamant'];

async function classement() {
  try {
    // Comptes supprimés : anonymisés en « supprime-<id>-… » par l'API
    const joueurs = (await lire('/api/classement?limite=10')).filter(j => !/^supprime-\d+-/.test(j.pseudo));
    $('lignes').replaceChildren(...joueurs.map(j => {
      const ligne = document.createElement('tr');
      [j.rang, j.pseudo, j.palier, j.mmr].forEach((valeur, i) => {
        const cellule = ligne.insertCell();
        cellule.textContent = valeur;
        // Palier calculé par l'API ; couleur seulement pour les noms connus
        if (i === 2 && PALIERS.includes(valeur)) cellule.className = 'palier-' + valeur.toLowerCase();
        if (i === 3) cellule.className = 'nombre';
      });
      return ligne;
    }));
    $('tableau').hidden = !joueurs.length;
    $('etatClassement').hidden = joueurs.length > 0;
    $('etatClassement').textContent = 'Aucun joueur inscrit pour le moment.';
  } catch {
    $('etatClassement').textContent = 'Classement indisponible. Rechargez la page dans un instant.';
  }
}

etat();
classement();
