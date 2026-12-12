'use strict';
// Le jeton reste en mémoire : recharger la page ou attendre 15 min demande de se reconnecter.
const $ = id => document.getElementById(id);
let jeton = null, page = 1, recherche = '', joueur = null;

function dire(texte, erreur = false, zone = $('fiche').open ? $('messageFiche') : $('message')) {
  zone.textContent = texte;
  zone.classList.toggle('erreur', erreur);
  zone.hidden = !texte;
}

async function api(methode, chemin, corps) {
  let reponse;
  try {
    reponse = await fetch('/api' + chemin, {
      method: methode,
      headers: { ...(corps && { 'Content-Type': 'application/json' }), ...(jeton && { Authorization: 'Bearer ' + jeton }) },
      body: corps && JSON.stringify(corps),
    });
  } catch { throw new Error('Serveur injoignable.'); }
  const donnees = await reponse.json().catch(() => null);
  if (reponse.ok) return donnees;
  if (jeton && reponse.status === 401) {
    fermerSession();
    throw new Error('Session expirée, reconnectez-vous.');
  }
  throw new Error(donnees?.message ?? (
    reponse.status === 403 ? "Ce compte n'est pas administrateur." :
    reponse.status === 429 ? 'Trop de requêtes, réessayez dans une minute.' : `Erreur ${reponse.status}.`));
}

// Exécute une action, bouton désactivé pendant l'appel, et affiche son erreur éventuelle
async function agir(bouton, action) {
  bouton.disabled = true;
  dire('');
  try { await action(); } catch (e) { dire(e.message, true); } finally { bouton.disabled = false; }
}

function fermerSession() {
  jeton = joueur = null;
  $('fiche').close();
  $('lignes').replaceChildren();
  $('comptes').hidden = $('quitter').hidden = true;
  $('connexion').hidden = false;
}

async function charger() {
  const r = await api('GET', `/admin/joueurs?page=${page}&recherche=${encodeURIComponent(recherche)}`);
  const pages = Math.max(1, Math.ceil(r.total / r.taille));
  if (page > pages) { page = pages; return charger(); }   // dernière ligne de la dernière page supprimée
  $('lignes').replaceChildren(...r.joueurs.map(j => {
    const ligne = document.createElement('tr');
    for (const v of [j.id, j.pseudo, j.email, j.mmr, new Date(j.dateCreation).toLocaleDateString('fr-FR')])
      ligne.insertCell().textContent = v;
    const bouton = document.createElement('button');
    bouton.type = 'button';
    bouton.textContent = 'Gérer';
    bouton.setAttribute('aria-label', 'Gérer ' + j.pseudo);
    bouton.onclick = () => ouvrir(j);
    ligne.insertCell().append(bouton);
    return ligne;
  }));
  $('total').textContent = r.total === 0 ? 'Aucun compte trouvé' : `${r.total} compte${r.total > 1 ? 's' : ''}`;
  $('page').textContent = `Page ${page} sur ${pages}`;
  $('precedent').disabled = page <= 1;
  $('suivant').disabled = page >= pages;
}

function ouvrir(j) {
  joueur = j;
  dire('', false, $('message'));
  dire('', false, $('messageFiche'));
  $('titre').textContent = `${j.pseudo} (n° ${j.id})`;
  const champs = $('edition').elements;
  champs.pseudo.value = j.pseudo;
  champs.email.value = j.email;
  champs.mmr.value = j.mmr;
  if (!$('fiche').open) $('fiche').showModal();
}

$('connexion').onsubmit = e => {
  e.preventDefault();
  const f = e.target;
  agir(f.querySelector('button'), async () => {
    const r = await api('POST', '/auth/connexion', { identifiant: f.identifiant.value, motDePasse: f.motDePasse.value });
    f.motDePasse.value = '';
    // Le refresh token ne sert pas ici : révoqué tout de suite
    api('POST', '/auth/deconnexion', { refreshToken: r.refreshToken }).catch(() => {});
    jeton = r.accessToken;
    page = 1;
    recherche = $('recherche').elements.recherche.value = '';
    try { await charger(); } catch (erreur) { jeton = null; throw erreur; }
    f.hidden = true;
    $('comptes').hidden = $('quitter').hidden = false;
  });
};

$('quitter').onclick = () => { fermerSession(); dire(''); };
$('fermer').onclick = () => $('fiche').close();
$('recherche').onsubmit = e => {
  e.preventDefault();
  recherche = e.target.elements.recherche.value.trim();
  page = 1;
  agir(e.target.querySelector('button'), charger);
};
// Pas agir() : charger() décide lui-même si ces boutons restent actifs
$('precedent').onclick = () => { page--; charger().catch(e => dire(e.message, true)); };
$('suivant').onclick = () => { page++; charger().catch(e => dire(e.message, true)); };

$('edition').onsubmit = e => {
  e.preventDefault();
  const c = e.target.elements;
  agir(e.target.querySelector('.principal'), async () => {
    ouvrir(await api('PUT', '/admin/joueurs/' + joueur.id,
      { pseudo: c.pseudo.value, email: c.email.value, mmr: c.mmr.valueAsNumber }));
    await charger();
    dire('Compte enregistré.');
  });
};

const actions = {
  deblocage: async () => { await api('POST', `/admin/joueurs/${joueur.id}/deblocage`); dire('Connexion débloquée.'); },
  deconnexion: async () => { await api('POST', `/admin/joueurs/${joueur.id}/deconnexion`); dire('Toutes les sessions sont fermées.'); },
  'mot-de-passe': async () => {
    if (!confirm(`Remplacer le mot de passe de ${joueur.pseudo} ? L'ancien ne marchera plus.`)) return;
    const r = await api('POST', `/admin/joueurs/${joueur.id}/mot-de-passe`);
    dire(`Nouveau mot de passe, affiché une seule fois : ${r.motDePasse}`);
  },
  supprimer: async () => {
    if (!confirm(`Supprimer définitivement le compte ${joueur.pseudo} ? Cette action ne peut pas être annulée.`)) return;
    const { pseudo, id } = joueur;
    await api('DELETE', '/admin/joueurs/' + id);
    $('fiche').close();
    await charger();
    dire(`Compte ${pseudo} supprimé.`);
  },
};
for (const bouton of document.querySelectorAll('[data-action]'))
  bouton.onclick = () => agir(bouton, actions[bouton.dataset.action]);
