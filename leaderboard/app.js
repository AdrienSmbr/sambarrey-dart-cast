/*
  Classement Sambarrey Dart, lu en direct depuis Firestore.

  Page volontairement passive : l'application écrit un seul document
  (« leaderboard/current ») à la fin de chaque partie, cette page l'affiche et
  se met à jour toute seule. Moyennes et ratios arrivent déjà calculés, pour
  qu'une même statistique ne puisse pas différer entre l'app et le web.

  Le document en ligne peut être plus ancien que cette page : un champ absent
  n'est jamais affiché comme un zéro, sa ligne est simplement omise.

  ?demo affiche des joueurs inventés ; ?demo=ancien, les mêmes sans les champs
  les plus récents.
*/

const FIREBASE = 'https://www.gstatic.com/firebasejs/12.17.1';
const FALLBACK_COLOR = '#D9B36A';

const el = (id) => document.getElementById(id);

// -------------------------------------------------------------- OUTILS

/** Les noms traversent `innerHTML` : un chevron ne doit pas casser la page. */
function esc(value) {
  return String(value === null || value === undefined ? '' : value).replace(/[&<>"']/g, (c) => (
    { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]
  ));
}

const num = (value) => Number(value) || 0;
const int = (value) => Math.round(num(value));
const dec = (value) => num(value).toFixed(1).replace('.', ',');
const plural = (count, one, many) => `${count} ${count < 2 ? one : many}`;

function cssColor(value) {
  const hex = String(value || '').replace('#', '');
  return /^([0-9a-f]{2})?[0-9a-f]{6}$/i.test(hex) ? `#${hex.slice(-6)}` : FALLBACK_COLOR;
}

/** Initiale blanche sur les teintes foncées, presque noire sur les autres. */
function textOn(color) {
  const [r, g, b] = [1, 3, 5].map((start) => {
    const c = parseInt(color.slice(start, start + 2), 16) / 255;
    return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b > 0.22 ? '#0A120F' : '#FFFFFF';
}

function avatar(player) {
  const color = cssColor(player.avatarColorHex);
  const letter = String(player.name || '?').trim().charAt(0).toUpperCase() || '?';
  return `<div class="avatar" aria-hidden="true" style="background:${color};color:${textOn(color)}"><span>${esc(letter)}</span></div>`;
}

/** Relie un groupe d'onglets : clic, flèches du clavier, état annoncé. */
function bindTabs(tabs, onSelect) {
  const names = Object.keys(tabs);
  const select = (name) => {
    names.forEach((key) => {
      tabs[key].setAttribute('aria-selected', String(key === name));
      tabs[key].tabIndex = key === name ? 0 : -1;
    });
    onSelect(name);
  };
  names.forEach((name, index) => {
    tabs[name].addEventListener('click', () => select(name));
    tabs[name].addEventListener('keydown', (event) => {
      const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
      if (!step) return;
      const next = names[(index + step + names.length) % names.length];
      select(next);
      tabs[next].focus();
    });
  });
  return select;
}

// ------------------------------------------------------------ CLASSEMENT

function showState(name) {
  ['loading', 'empty', 'error', 'board'].forEach((id) => el(id).classList.toggle('hidden', id !== name));
}

const selectBoardTab = bindTabs({ podium: el('tabPodium'), byMode: el('tabByMode') }, (name) => {
  el('podiumView').classList.toggle('hidden', name !== 'podium');
  el('modeView').classList.toggle('hidden', name !== 'byMode');
});

/** Un joueur est un vrai bouton : son toucher ouvre sa fiche. */
function playerButton(player, className, tab, html) {
  const button = document.createElement('button');
  button.className = className;
  button.innerHTML = html;
  button.addEventListener('click', () => openSheet(player, tab));
  return button;
}

function podiumStep(player, rank) {
  return playerButton(player, `step ${['first', 'second', 'third'][rank - 1]}`, 'podium', `
    ${avatar(player)}
    <span class="name">${esc(player.name)}</span>
    <span class="wins">${plural(int(player.firstPlaces), 'victoire', 'victoires')}</span>
    <span class="games">${plural(int(player.gamesPlayed), 'partie', 'parties')}</span>
    <span class="block">${rank}</span>`);
}

function rankRow(player, rank) {
  return playerButton(player, 'row', 'podium', `
    <span class="rank">${rank}</span>${avatar(player)}
    <span class="who"><span class="name">${esc(player.name)}</span>
      <span class="sub">${plural(int(player.firstPlaces), 'victoire', 'victoires')} · ${plural(int(player.gamesPlayed), 'partie', 'parties')}</span></span>
    <span class="points">${int(player.podiumPoints)} pts</span>`);
}

function modeRow(player) {
  const mode = (value, label) => `<span class="mode"><b>${value}</b><span>${label}</span></span>`;
  return playerButton(player, 'row by-mode', 'byMode', `
    ${avatar(player)}<span class="name">${esc(player.name)}</span>
    <span class="modes">
      ${mode(int(player.x01Wins), '501')}${mode(int(player.cricketWins), 'Cricket')}
      ${mode(int(player.killerWins), 'Killer')}${mode(`${int(player.duoWins)}/${int(player.duoGamesPlayed)}`, 'Duo')}
    </span>`);
}

function fill(node, children) {
  node.textContent = '';
  children.forEach((child) => node.appendChild(child));
}

function render(data) {
  const players = Array.isArray(data.players) ? data.players : [];
  if (players.length === 0) {
    showState('empty');
    return;
  }

  // Le vainqueur au centre ; à moins de trois joueurs, le podium se resserre.
  const steps = players.slice(0, 3).map((player, i) => podiumStep(player, i + 1));
  fill(el('podium'), steps.length > 1 ? [steps[1], steps[0]].concat(steps.slice(2)) : steps);
  el('podium').style.gridTemplateColumns = `repeat(${steps.length}, minmax(0, 1fr))`;
  fill(el('rest'), players.slice(3).map((player, i) => rankRow(player, i + 4)));
  fill(el('modeList'), players.map(modeRow));

  // Blague perso : n'a de sens que quand ce n'est pas Adrien en tête.
  el('jokeLine').classList.toggle('hidden', String(players[0].name || '').trim().toLowerCase() === 'adrien');

  const updated = relativeTime(data.updatedAt);
  el('updatedAt').textContent = updated;
  el('updatedAt').classList.toggle('hidden', !updated);

  // Une fiche ouverte suit le classement en direct.
  if (sheet.player) {
    // Deux joueurs peuvent porter le même prénom : sans certitude, on ne change rien.
    const same = players.filter((player) => player.name === sheet.player.name
      && player.avatarColorHex === sheet.player.avatarColorHex);
    if (same.length === 1) {
      sheet.player = same[0];
      renderSheet(true);
    }
  }

  showState('board');
  showWelcome();
}

function relativeTime(timestamp) {
  if (!timestamp) return '';
  const date = typeof timestamp.toDate === 'function' ? timestamp.toDate() : new Date(timestamp);
  const minutes = Math.round((Date.now() - date.getTime()) / 60000);
  if (Number.isNaN(minutes)) return '';
  if (minutes < 1) return "Mis à jour à l'instant";
  if (minutes < 60) return `Mis à jour il y a ${minutes} min`;
  if (minutes < 24 * 60) return `Mis à jour il y a ${Math.round(minutes / 60)} h`;
  return `Mis à jour le ${date.toLocaleDateString('fr-FR')}`;
}

// ---------------------------------------------------------------- FICHE

const sheet = { player: null, tab: 'podium', opener: null };

/**
 * Une ligne de fiche, liée à un champ du document. Champ absent : pas de ligne.
 * `format` reçoit la valeur et la fiche entière.
 */
const stat = (label, field, format, key = false) => ({ label, field, format: format || int, key });
const RULE = { rule: true };

const points = (value) => `${int(value)} pts`;
const averagePoints = (value) => `${dec(value)} pts`;
const percent = (value) => `${int(value)} %`;
const precisePercent = (value) => `${dec(value)} %`;
const has = (player, field) => player[field] !== undefined && player[field] !== null;

/** Assemble une carte ; vide si le document ne contient aucun de ses champs. */
function card(player, title, rows, before = '') {
  const kept = rows.filter((row) => row.rule || has(player, row.field));
  // Pas de filet en tête, en fin, ni deux de suite.
  const clean = kept.filter((row, i) => !row.rule || (kept[i + 1] && !kept[i + 1].rule && (i > 0 || before)));
  if (!before && !clean.some((row) => !row.rule)) return '';
  return `<section class="card"><h3>${esc(title)}</h3>${before}${clean.map((row) => (row.rule
    ? '<div class="rule"></div>'
    : `<div class="stat${row.key ? ' key' : ''}"><span>${esc(row.label)}</span><b>${esc(row.format(player[row.field], player))}</b></div>`
  )).join('')}</section>`;
}

function podiumCards(p) {
  return card(p, 'Podium', [
    stat('Premières places', 'firstPlaces'),
    stat('Deuxièmes places', 'secondPlaces'),
    stat('Troisièmes places', 'thirdPlaces'),
    RULE,
    stat('Montées sur le podium', 'podiumFinishes'),
    stat('Points podium', 'podiumPoints', int, true),
  ]) + card(p, 'Duo', [
    stat('Parties en duo', 'duoGamesPlayed'),
    stat('Victoires en duo', 'duoWins'),
    stat('Taux de victoire', 'duoWinRatio', percent, true),
    RULE,
    stat('Coéquipiers différents', 'duoPartners'),
  ]);
}

function modeCards(p) {
  return card(p, '301 / 501', [
    stat('Victoires', 'x01Wins'),
    RULE,
    stat('Lancers', 'x01TotalThrows'),
    stat('Moyenne par fléchette', 'x01PPD', averagePoints),
    stat('Moyenne par volée', 'x01PPR', averagePoints, true),
    stat('Meilleure fléchette', 'bestDartScore', points),
    stat('Meilleure volée', 'bestTurnScore', points),
    RULE,
    stat('Triples', 'x01TripleCount'),
    stat('Doubles', 'x01DoubleCount'),
    stat('Ratés', 'x01ZeroThrows'),
    stat('Taux de raté', 'x01ZeroRatio', precisePercent),
    stat('Tours à vide', 'x01EmptyTurns'),
    stat('Volées perdues (bust)', 'x01Busts'),
  ]) + card(p, 'Cricket', [
    stat('Victoires', 'cricketWins'),
    RULE,
    stat('Lancers', 'cricketTotalHits'),
    stat('Cibles touchées', 'cricketUsefulHits'),
    stat('Triples', 'cricketTriples'),
    stat('Doubles', 'cricketDoubles'),
    RULE,
    stat('Tours à vide', 'cricketEmptyTurns', int, true),
    stat('Taux de tour à vide', 'cricketEmptyTurnRatio', precisePercent),
  ]) + card(p, 'Killer', [
    stat('Victoires', 'killerWins'),
    RULE,
    stat('Adversaires éliminés', 'killerEliminations', int, true),
    stat('Fois éliminé', 'killerTimesEliminated'),
    stat('Éliminations par élimination subie', 'killerEliminationRatio', dec),
    RULE,
    stat('Lancers', 'killerTotalThrows'),
    stat('Tours à vide', 'killerEmptyTurns'),
    stat('Taux de tour à vide', 'killerEmptyTurnRatio', precisePercent),
  ]);
}

/* Le 25 s'appelle le bull sur un plateau, ici comme dans l'app. */
const numberLabel = (value) => (int(value) === 25 ? 'Bull' : String(int(value)));

/** `topNumbers` arrive déjà classé par l'app : ici on ne fait que dessiner. */
function favoriteNumbers(top) {
  if (top.length === 0) return '<p class="stat"><span>Aucune fléchette enregistrée.</span></p>';
  const best = Math.max(1, num(top[0].hits));
  return top.map((entry) => `<div class="number"><b>${esc(numberLabel(entry.value))}</b>
    <span class="track"><span class="bar" style="width:${Math.min(100, Math.max(4, (num(entry.hits) / best) * 100))}%"></span></span>
    <span class="hits">${int(entry.hits)}</span></div>`).join('');
}

function numberCards(p) {
  const top = Array.isArray(p.topNumbers) ? p.topNumbers : null;
  // Document publié avant l'ajout de ce volet : on le dit, plutôt que
  // d'afficher des zéros que personne n'a marqués.
  const note = top ? '' : '<p class="note">Les chiffres favoris et la précision apparaîtront quand la nouvelle version de l\'application aura publié ses statistiques.</p>';

  return note + (top ? card(p, 'Chiffres favoris', [
    RULE,
    stat('Fléchettes lancées', 'totalDarts'),
    stat('Part du chiffre préféré', 'favoriteNumberRatio', precisePercent, true),
  ], favoriteNumbers(top)) : '') + card(p, 'Records', [
    stat('Meilleure volée', 'bestTurnScore', points, true),
    stat('Meilleure fléchette', 'bestDartScore', points),
    stat('Meilleure sortie', 'x01BestCheckout', (value) => (int(value) > 0 ? points(value) : '–')),
    stat('Victoire la plus rapide', 'x01FastestWinDarts', (value) => (int(value) > 0 ? `${int(value)} fléchettes` : '–')),
    RULE,
    stat('Volées à 180', 'x01Turns180'),
    stat('Volées à 140 et plus', 'x01Turns140Plus'),
    stat('Volées à 100 et plus', 'x01Turns100Plus'),
    stat('Triples 20', 'x01TripleTwenty'),
    RULE,
    stat("Victoires d'affilée", 'currentWinStreak'),
  ]) + card(p, 'Précision', [
    stat('Bulls', 'bullHits'),
    stat('Dont au centre (50)', 'doubleBullHits'),
    RULE,
    stat('Cible fétiche au Cricket', 'cricketFavoriteTarget', (value, player) => (int(value) > 0
      ? `${numberLabel(value)} (${int(player.cricketFavoriteTargetHits)} fois)` : '–')),
    stat('Cibles touchées au Cricket', 'cricketAccuracy', precisePercent),
    RULE,
    stat('Killer : son propre chiffre', 'killerOwnHits'),
    stat('Killer : chiffres adverses', 'killerHitsOnOpponents'),
    stat('Fléchettes utiles au Killer', 'killerAccuracy', precisePercent, true),
  ]);
}

const SHEET_VIEWS = { podium: podiumCards, byMode: modeCards, numbers: numberCards };

function renderSheet(keepScroll) {
  const p = sheet.player;
  if (!p) return;
  const kpi = (value, label) => `<div class="kpi"><b>${value}</b><span>${label}</span></div>`;
  el('sheetAvatar').innerHTML = avatar(p);
  el('sheetName').textContent = p.name || '';
  el('sheetKpis').innerHTML = kpi(int(p.gamesPlayed), 'Parties') + kpi(int(p.totalWins), 'Victoires') + kpi(percent(p.winRatio), 'Réussite');
  el('sheetBody').innerHTML = SHEET_VIEWS[sheet.tab](p);
  if (!keepScroll) el('sheetBody').scrollTop = 0;
}

const selectSheetTab = bindTabs(
  { podium: el('sheetTabPodium'), byMode: el('sheetTabByMode'), numbers: el('sheetTabNumbers') },
  (name) => { sheet.tab = name; renderSheet(); },
);

function openSheet(player, tab) {
  sheet.player = player;
  sheet.opener = document.activeElement;
  selectSheetTab(tab);
  el('playerSheet').classList.remove('hidden');
  // La page derrière ne doit pas défiler sous la fiche.
  document.body.classList.add('locked');
  el('sheetClose').focus();
}

function closeSheet() {
  el('playerSheet').classList.add('hidden');
  document.body.classList.remove('locked');
  sheet.player = null;
  if (sheet.opener) sheet.opener.focus();
}

el('sheetClose').addEventListener('click', closeSheet);
el('playerSheet').addEventListener('click', (event) => { if (event.target === el('playerSheet')) closeSheet(); });

// -------------------------------------------------------------- ACCUEIL

let welcomeShown = false;

function showWelcome() {
  if (welcomeShown) return;
  welcomeShown = true;
  el('welcome').classList.remove('hidden');
  el('welcomeClose').focus();
  if (!window.matchMedia('(prefers-reduced-motion: reduce)').matches) confetti();
}

function hideWelcome() {
  el('welcome').classList.add('hidden');
  el('confetti').classList.remove('on');
}

el('welcomeClose').addEventListener('click', hideWelcome);
el('welcome').addEventListener('click', (event) => { if (event.target === el('welcome')) hideWelcome(); });

/** Une seule pluie de confettis, arrêtée avec l'accueil. */
function confetti() {
  const canvas = el('confetti');
  const ctx = canvas.getContext('2d');
  canvas.classList.add('on');
  canvas.width = window.innerWidth;
  canvas.height = window.innerHeight;
  const colors = ['#D9B36A', '#F4F1EA', '#4CC38A', '#0F3A2D'];
  const pieces = Array.from({ length: 110 }, (_, i) => ({
    x: Math.random() * canvas.width,
    y: -Math.random() * canvas.height,
    speed: 140 + Math.random() * 160,
    drift: (Math.random() - 0.5) * 60,
    size: 7 + Math.random() * 6,
    angle: Math.random() * Math.PI,
    spin: (Math.random() - 0.5) * 8,
    color: colors[i % colors.length],
  }));
  let last = performance.now();
  const draw = (now) => {
    const dt = Math.max(0, Math.min(0.05, (now - last) / 1000));
    last = now;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    if (!canvas.classList.contains('on') || pieces.every((p) => p.y > canvas.height)) {
      canvas.classList.remove('on');
      return;
    }
    pieces.forEach((p) => {
      p.x += p.drift * dt;
      p.y += p.speed * dt;
      p.angle += p.spin * dt;
      ctx.setTransform(Math.cos(p.angle), Math.sin(p.angle), -Math.sin(p.angle), Math.cos(p.angle), p.x, p.y);
      ctx.fillStyle = p.color;
      ctx.fillRect(-p.size / 2, -p.size / 4, p.size, p.size / 2);
    });
    requestAnimationFrame(draw);
  };
  requestAnimationFrame(draw);
}

document.addEventListener('keydown', (event) => {
  const dialog = ['welcome', 'playerSheet'].map(el).filter((node) => !node.classList.contains('hidden'))[0];
  if (!dialog) return;
  if (event.key === 'Escape') {
    if (dialog.id === 'welcome') hideWelcome();
    else closeSheet();
  } else if (event.key === 'Tab') {
    // Le clavier reste dans la fenêtre ouverte.
    const stops = Array.from(dialog.querySelectorAll('button, [tabindex="0"]')).filter((node) => node.tabIndex >= 0);
    const edge = event.shiftKey ? stops[0] : stops[stops.length - 1];
    if (document.activeElement === edge || !dialog.contains(document.activeElement)) {
      event.preventDefault();
      (event.shiftKey ? stops[stops.length - 1] : stops[0]).focus();
    }
  }
});

// ------------------------------------------------------------ DÉMARRAGE

/** Joueurs inventés : aucun nom ni score réel dans ce dépôt public. */
function demoData(withRecentFields) {
  const names = ['Alice', 'Bruno', 'Chloé', 'David', 'Emma', 'Farid', 'Gaëlle', 'Maximilien-Alexandre'];
  const colors = ['#7E57C2', '#EC407A', '#26A69A', '#42A5F5', '#FFA726', '#8D6E63', '#66BB6A', '#E53935'];
  return {
    updatedAt: new Date(Date.now() - 12 * 60000),
    players: names.map((name, i) => {
      const wins = Math.max(0, 9 - i * 2);
      const games = 18 - i * 2;
      const duoGames = 5 - (i % 5);
      const recent = {
        totalDarts: 468, currentWinStreak: 2,
        favoriteNumber: 20, favoriteNumberHits: 96, favoriteNumberRatio: 20.5,
        bullHits: 24, doubleBullHits: 7,
        topNumbers: [[20, 96], [19, 61], [17, 44], [25, 24], [18, 19], [5, 12]].map(([value, hits]) => ({ value, hits })),
        x01Turns100Plus: 14, x01Turns140Plus: 5, x01Turns180: 1, x01TripleTwenty: 32,
        x01BestCheckout: 84, x01FastestWinDarts: 15,
        cricketFavoriteTarget: 25, cricketFavoriteTargetHits: 38, cricketAccuracy: 86.4,
        killerOwnHits: 21, killerHitsOnOpponents: 44, killerUsefulThrows: 65, killerAccuracy: 67.7,
      };
      return Object.assign({
        name, avatarColorHex: colors[i], gamesPlayed: games, totalWins: wins, winRatio: (wins / games) * 100,
        firstPlaces: wins, secondPlaces: 4, thirdPlaces: 2, podiumFinishes: wins + 6, podiumPoints: wins * 3 + 10,
        x01Wins: Math.ceil(wins / 2), cricketWins: Math.floor(wins / 3), killerWins: wins ? 1 : 0,
        duoWins: Math.min(duoGames, 2), duoGamesPlayed: duoGames, duoWinRatio: (Math.min(duoGames, 2) / duoGames) * 100, duoPartners: 2,
        x01TotalThrows: 240, x01PPD: 18.4, x01PPR: 55.2, bestDartScore: 60, bestTurnScore: 140,
        x01TripleCount: 21, x01DoubleCount: 17, x01ZeroThrows: 26, x01ZeroRatio: 10.8, x01EmptyTurns: 5, x01Busts: 9,
        cricketTotalHits: 132, cricketTriples: 9, cricketDoubles: 14, cricketEmptyTurns: 6, cricketUsefulHits: 114, cricketEmptyTurnRatio: 13.6,
        killerTotalThrows: 96, killerEmptyTurns: 7, killerEmptyTurnRatio: 21.9,
        killerEliminations: 6, killerTimesEliminated: 4, killerEliminationRatio: 1.5,
      }, withRecentFields ? recent : {});
    }),
  };
}

async function start() {
  try {
    const [appSdk, storeSdk, config] = await Promise.all([
      import(`${FIREBASE}/firebase-app.js`),
      import(`${FIREBASE}/firebase-firestore.js`),
      import('./firebase-config.js'),
    ]);
    const db = storeSdk.getFirestore(appSdk.initializeApp(config.firebaseConfig));
    storeSdk.onSnapshot(
      storeSdk.doc(db, 'leaderboard', 'current'),
      (snapshot) => {
        if (snapshot.exists()) render(snapshot.data());
        // Hors ligne, Firestore répond d'abord « absent » depuis son cache.
        else showState(snapshot.metadata && snapshot.metadata.fromCache ? 'error' : 'empty');
      },
      () => showState('error'),
    );
  } catch (error) {
    showState('error');
  }
}

el('retry').addEventListener('click', () => location.reload());
selectBoardTab('podium');

const params = new URLSearchParams(location.search);
if (params.has('demo')) render(demoData(params.get('demo') !== 'ancien'));
else start();
