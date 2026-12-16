'use strict';
// Le jeton reste en mémoire : recharger la page ou attendre 15 min demande de se reconnecter.
const $ = id => document.getElementById(id);
let jeton = null, expiration = 0, page = 1, recherche = '', joueur = null, demande = 0;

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
  const actif = document.activeElement === bouton;
  bouton.disabled = true;
  dire('');
  try { await action(); } catch (e) { dire(e.message, true); return e; } finally {
    bouton.disabled = false;
    if (actif && document.activeElement === document.body) bouton.focus();   // désactiver le bouton lui retire le focus
  }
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
  demande++;   // ignore une liste encore en chargement
  jeton = joueur = null;
  $('confirmation').close();
  $('fiche').close();
  $('lignes').replaceChildren();
  $('comptes').hidden = $('session').hidden = true;
  $('connexion').hidden = false;
  $('connexion').elements.identifiant.focus();
}

// Page et recherche ne changent qu'une fois la liste reçue. Rend false si une demande plus récente l'a remplacée.
async function charger(p = page, texte = recherche) {
  const n = ++demande;
  $('liste').setAttribute('aria-busy', 'true');
  try {
    const r = await api('GET', `/admin/joueurs?page=${p}&recherche=${encodeURIComponent(texte)}`);
    if (n !== demande) return false;
    const pages = Math.max(1, Math.ceil(r.total / r.taille));
    if (p > pages) return await charger(pages, texte);   // dernière ligne de la dernière page supprimée
    page = p;
    recherche = texte;
    const actif = document.activeElement;
    const dansListe = $('lignes').contains(actif), dansPages = $('pages').contains(actif);
    $('lignes').replaceChildren(...r.joueurs.map(ligne));
    $('total').textContent = r.total ? `${r.total} compte${r.total > 1 ? 's' : ''}`
      : recherche ? `Aucun compte ne correspond à « ${recherche} ».` : 'Aucun compte inscrit.';
    $('page').textContent = `Page ${page} sur ${pages}`;
    $('pages').hidden = pages === 1;
    $('precedent').disabled = page <= 1;
    $('suivant').disabled = page >= pages;
    if (dansListe) viserCompte();
    else if (dansPages && pages === 1) $('recherche').elements.recherche.focus();
    else if (dansPages && actif.disabled) $(actif.id === 'suivant' ? 'precedent' : 'suivant').focus();
    return true;
  } finally { if (n === demande) $('liste').removeAttribute('aria-busy'); }
}

// Charge une autre liste et l'ajoute à l'historique : le bouton Retour rend la précédente.
// La recherche peut être un email : elle reste dans l'état de l'historique, pas dans l'URL.
async function aller(p, texte) {
  const avant = [page, recherche];
  if (await charger(p, texte) && (page !== avant[0] || recherche !== avant[1])) history.pushState({ page, recherche }, '');
}

// Les lignes sont recréées à chaque chargement : rend le focus au compte ouvert en dernier, sinon à la recherche
function viserCompte() {
  ($('gerer-' + joueur?.id) ?? $('recherche').elements.recherche).focus();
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
  bouton.id = 'gerer-' + j.id;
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
    champs[nom].value = champs[nom].defaultValue = j[nom];
    champs[nom].removeAttribute('aria-invalid');
  }
  if (!$('fiche').open) $('fiche').showModal();
}

async function fermerFiche() {
  const champs = $('edition').elements;
  const modifie = ['pseudo', 'email', 'mmr'].some(nom => champs[nom].value !== champs[nom].defaultValue);
  if (!modifie || await confirmer('Abandonner les modifications ?',
    `Les changements du compte ${joueur.pseudo} ne sont pas enregistrés.`, 'Abandonner')) $('fiche').close();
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
    $('recherche').elements.recherche.value = '';
    try { await charger(1, ''); } catch (erreur) { jeton = null; throw erreur; }
    history.replaceState({ page, recherche }, '');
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
$('fermer').onclick = fermerFiche;
// Échap : Chrome ne laisse annuler « cancel » qu'une fois d'affilée, d'où la touche. « cancel » reste pour le geste Retour d'Android.
$('fiche').onkeydown = e => { if (e.key === 'Escape') { e.preventDefault(); fermerFiche(); } };
$('fiche').oncancel = e => { e.preventDefault(); fermerFiche(); };
$('fiche').onclose = () => { $('nouveauMdp').hidden = true; $('mdp').textContent = ''; viserCompte(); };
$('recherche').onsubmit = e => {
  e.preventDefault();
  agir(e.target.querySelector('button'), () => aller(1, e.target.elements.recherche.value.trim()));
};
$('recherche').oninput = e => { if (!e.target.value && recherche) parcourir(aller(1, '')); };
// Pas agir() : charger() décide lui-même si ces boutons restent actifs
const parcourir = chargement => { dire(''); chargement.catch(e => dire(e.message, true)); };
$('precedent').onclick = () => parcourir(aller(page - 1, recherche));
$('suivant').onclick = () => parcourir(aller(page + 1, recherche));
window.onpopstate = e => {
  if (!jeton || !e.state) return;
  $('recherche').elements.recherche.value = e.state.recherche;
  parcourir(charger(e.state.page, e.state.recherche));
};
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
