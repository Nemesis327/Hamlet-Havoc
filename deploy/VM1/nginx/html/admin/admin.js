'use strict';
// Le jeton reste en mémoire : recharger la page ou attendre 15 min demande de se reconnecter.
const $ = id => document.getElementById(id);
let jeton = null, expiration = 0, page = 1, recherche = '', joueur = null;

function dire(texte, erreur = false) {
  const zone = $($('fiche').open ? 'messageFiche' : jeton ? 'message' : 'messageConnexion');
  for (const id of ['messageFiche', 'message', 'messageConnexion']) $(id).hidden = true;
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
  } catch { throw new Error('Serveur injoignable. Vérifiez votre connexion, puis réessayez.'); }
  const donnees = await reponse.json().catch(() => null);
  if (reponse.ok) return donnees;
  if (jeton && reponse.status === 401) {
    fermerSession();
    throw new Error('Session expirée, reconnectez-vous.');
  }
  const erreur = new Error(donnees?.message ?? (
    reponse.status === 403 ? "Ce compte n'est pas administrateur." :
    reponse.status === 429 ? 'Trop de requêtes, réessayez dans une minute.' : `Erreur ${reponse.status}.`));
  erreur.champ = /^(pseudo|email|mmr)_/.exec(donnees?.erreur)?.[1];
  throw erreur;
}

// Exécute une action, bouton désactivé pendant l'appel, et affiche son erreur éventuelle
async function agir(bouton, action) {
  bouton.disabled = true;
  dire('');
  try { await action(); } catch (e) { dire(e.message, true); return e; } finally { bouton.disabled = false; }
}

function confirmer(question, detail, accord) {
  const boite = $('confirmation');
  $('question').textContent = question;
  $('detail').textContent = detail;
  $('accord').textContent = accord;
  boite.returnValue = 'non';   // Échap ferme sans choisir
  boite.showModal();
  return new Promise(suite => boite.addEventListener('close', () => suite(boite.returnValue === 'oui'), { once: true }));
}

function fermerSession() {
  clearTimeout(expiration);
  jeton = joueur = null;
  $('confirmation').close();
  $('fiche').close();
  $('lignes').replaceChildren();
  $('comptes').hidden = $('session').hidden = true;
  $('connexion').hidden = false;
  $('connexion').elements.identifiant.focus();
}

async function charger() {
  $('liste').setAttribute('aria-busy', 'true');
  try {
    const r = await api('GET', `/admin/joueurs?page=${page}&recherche=${encodeURIComponent(recherche)}`);
    const pages = Math.max(1, Math.ceil(r.total / r.taille));
    if (page > pages) { page = pages; return await charger(); }   // dernière ligne de la dernière page supprimée
    $('lignes').replaceChildren(...r.joueurs.map(ligne));
    $('total').textContent = r.total ? `${r.total} compte${r.total > 1 ? 's' : ''}`
      : recherche ? `Aucun compte ne correspond à « ${recherche} ».` : 'Aucun compte inscrit.';
    $('page').textContent = `Page ${page} sur ${pages}`;
    $('pages').hidden = pages === 1;
    $('precedent').disabled = page <= 1;
    $('suivant').disabled = page >= pages;
  } finally { $('liste').removeAttribute('aria-busy'); }
}

function ligne(j) {
  const tr = document.createElement('tr');
  const cellule = (valeur, classe = '') => {
    const td = tr.insertCell();
    td.textContent = valeur;
    td.className = classe;
  };
  cellule(j.id, 'large nombre');
  cellule(j.pseudo);
  cellule(j.email, 'large');
  cellule(j.mmr, 'nombre');
  cellule(new Date(j.dateCreation).toLocaleDateString('fr-FR'), 'large');
  const bouton = document.createElement('button');
  bouton.type = 'button';
  bouton.className = 'bouton';
  bouton.textContent = 'Gérer';
  bouton.setAttribute('aria-label', 'Gérer ' + j.pseudo);
  bouton.onclick = () => { dire(''); ouvrir(j); };
  tr.insertCell().append(bouton);
  return tr;
}

function ouvrir(j) {
  joueur = j;
  $('titre').textContent = `${j.pseudo} (n° ${j.id})`;
  const champs = $('edition').elements;
  for (const nom of ['pseudo', 'email', 'mmr']) {
    champs[nom].value = j[nom];
    champs[nom].removeAttribute('aria-invalid');
  }
  if (!$('fiche').open) $('fiche').showModal();
}

$('connexion').onsubmit = e => {
  e.preventDefault();
  const f = e.target.elements;
  agir(e.target.querySelector('button'), async () => {
    const r = await api('POST', '/auth/connexion', { identifiant: f.identifiant.value, motDePasse: f.motDePasse.value });
    f.motDePasse.value = '';
    // Le refresh token ne sert pas ici : révoqué tout de suite
    api('POST', '/auth/deconnexion', { refreshToken: r.refreshToken }).catch(() => {});
    jeton = r.accessToken;
    page = 1;
    recherche = $('recherche').elements.recherche.value = '';
    try { await charger(); } catch (erreur) { jeton = null; throw erreur; }
    const duree = r.expiresIn * 1000;
    expiration = setTimeout(() => { fermerSession(); dire('Session expirée, reconnectez-vous.', true); }, duree);
    $('fin').textContent = "Session ouverte jusqu'à " +
      new Date(Date.now() + duree).toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' });
    e.target.hidden = true;
    $('comptes').hidden = $('session').hidden = false;
    $('recherche').elements.recherche.focus();
  });
};

$('quitter').onclick = () => { fermerSession(); dire('Vous êtes déconnecté.'); };
$('fermer').onclick = () => $('fiche').close();
$('fiche').onclose = () => { $('nouveauMdp').hidden = true; $('mdp').textContent = ''; };
$('recherche').onsubmit = e => {
  e.preventDefault();
  recherche = e.target.elements.recherche.value.trim();
  page = 1;
  agir(e.target.querySelector('button'), charger);
};
// Pas agir() : charger() décide lui-même si ces boutons restent actifs
$('precedent').onclick = () => { page--; charger().catch(e => dire(e.message, true)); };
$('suivant').onclick = () => { page++; charger().catch(e => dire(e.message, true)); };
$('copier').onclick = () => navigator.clipboard.writeText($('mdp').textContent)
  .then(() => dire('Mot de passe copié.'), () => dire('Copie impossible : sélectionnez le mot de passe à la main.', true));

$('edition').onsubmit = async e => {
  e.preventDefault();
  const c = e.target.elements;
  for (const nom of ['pseudo', 'email', 'mmr']) c[nom].removeAttribute('aria-invalid');
  const erreur = await agir(e.target.querySelector('.principal'), async () => {
    ouvrir(await api('PUT', '/admin/joueurs/' + joueur.id,
      { pseudo: c.pseudo.value, email: c.email.value, mmr: c.mmr.valueAsNumber }));
    await charger();
    dire('Compte enregistré.');
  });
  if (erreur?.champ) {
    c[erreur.champ].setAttribute('aria-invalid', 'true');
    c[erreur.champ].focus();
  }
};

const actions = {
  deblocage: async () => { await api('POST', `/admin/joueurs/${joueur.id}/deblocage`); dire('Connexion débloquée.'); },
  deconnexion: async () => { await api('POST', `/admin/joueurs/${joueur.id}/deconnexion`); dire('Toutes les sessions sont fermées.'); },
  'mot-de-passe': async () => {
    if (!await confirmer(`Réinitialiser le mot de passe de ${joueur.pseudo} ?`,
      "L'ancien mot de passe ne marchera plus et le joueur sera déconnecté.", 'Réinitialiser')) return;
    const r = await api('POST', `/admin/joueurs/${joueur.id}/mot-de-passe`);
    $('mdp').textContent = r.motDePasse;
    $('nouveauMdp').hidden = false;
    dire('Mot de passe réinitialisé.');
    $('fiche').scrollTop = 0;
    $('copier').focus();
  },
  supprimer: async () => {
    const { pseudo, id } = joueur;
    if (!await confirmer(`Supprimer le compte ${pseudo} ?`,
      'Le pseudo, l\'email et le mot de passe seront effacés. Cette action ne peut pas être annulée.', 'Supprimer le compte')) return;
    await api('DELETE', '/admin/joueurs/' + id);
    $('fiche').close();
    await charger();
    dire(`Compte ${pseudo} supprimé.`);
  },
};
for (const bouton of document.querySelectorAll('[data-action]'))
  bouton.onclick = () => agir(bouton, actions[bouton.dataset.action]);
