/*
  Affichage télé de Sambarrey Dart.

  La tablette reste seule maîtresse du jeu : elle envoie un instantané complet
  de la partie à chaque changement, cette page ne fait que l'afficher. Un
  message perdu est donc sans conséquence, le suivant remet tout d'aplomb.

  Le format des messages (canal `urn:x-cast:com.sambarrey.dart`) est décrit dans
  le README. L'ancienne app Android et la nouvelle parlent à cette même page :
  un champ ajouté doit rester facultatif, un champ existant ne change pas.
*/

'use strict';

const NAMESPACE = 'urn:x-cast:com.sambarrey.dart';
const DEFAULT_CRICKET_TARGETS = [20, 19, 18, 17, 16, 15, 25];
const DARTS_PER_TURN = 3;
const FALLBACK_COLOR = '#D9B36A';

const el = (id) => document.getElementById(id);
const dom = {
  app: el('app'),
  idle: el('idle'),
  game: el('game'),
  matchTitle: el('matchTitle'),
  turnIndex: el('turnIndex'),
  players: el('players'),
  footer: el('footer'),
  overlay: el('overlay'),
  overlayCard: el('overlayCard'),
  overlayIcon: el('overlayIcon'),
  overlayTitle: el('overlayTitle'),
  overlayName: el('overlayName'),
  overlaySub: el('overlaySub'),
};

const HEART = '<svg viewBox="0 0 24 24" fill="currentColor"><path d="M12 21s-6.7-4.35-9.33-8.2C.9 10.02 1.4 6.6 4.1 5.1c2.1-1.17 4.53-.6 5.9 1.2.3.4 2 2.6 2 2.6s1.7-2.2 2-2.6c1.37-1.8 3.8-2.37 5.9-1.2 2.7 1.5 3.2 4.92 1.43 7.7C18.7 16.65 12 21 12 21z"/></svg>';

const line = (paths) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const EVENT_ICONS = {
  target: line('<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="5"/><circle cx="12" cy="12" r="1"/>'),
  out: line('<circle cx="12" cy="12" r="9"/><path d="M8.5 8.5l7 7M15.5 8.5l-7 7"/>'),
  trophy: line('<path d="M7 4h10v6a5 5 0 0 1-10 0V4z"/><path d="M7 6H4v1.5A3.5 3.5 0 0 0 7.5 11M17 6h3v1.5a3.5 3.5 0 0 1-3.5 3.5"/><path d="M12 15v4M8.5 20h7"/>'),
  crown: line('<path d="M4 18h16M4.5 15L3 7l5 3.5L12 5l4 5.5L21 7l-1.5 8z"/>'),
};

/** Marques du Cricket : barre, croix, croix cerclée une fois la cible fermée. */
const mark = (cls, paths) => `<svg class="${cls}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round">${paths}</svg>`;
const MARKS = [
  '<span class="dot"></span>',
  mark('', '<path d="M7 17L17 7"/>'),
  mark('', '<path d="M7 17L17 7M7 7l10 10"/>'),
  mark('closed', '<path d="M8 16l8-8M8 8l8 8"/><circle cx="12" cy="12" r="10"/>'),
];

/** Dernier état reçu, pour ne réagir qu'aux vraies transitions. */
let previous = null;
let overlayTimer = null;
let encoreTimer = null;

// -------------------------------------------------------------- OUTILS

/** Tout texte reçu est inséré comme du texte, jamais comme du HTML. */
function esc(text) {
  return String(text === null || text === undefined ? '' : text)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

const list = (value) => (Array.isArray(value) ? value : []);
const isSet = (value) => value !== null && value !== undefined && value !== '';
const repeat = (count, build) => Array.from({ length: count }, (_, i) => build(i)).join('');

/** `#RRGGBB`, y compris depuis le format Android `#AARRGGBB`. */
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

function avatar(name, color, initial) {
  const background = cssColor(color);
  const letter = String(initial || name || '?').trim().charAt(0).toUpperCase() || '?';
  return `<div class="avatar" style="background:${background};color:${textOn(background)}"><span>${esc(letter)}</span></div>`;
}

/** Une équipe porte un identifiant négatif : son numéro sert d'initiale. */
function playerAvatar(player) {
  const isTeam = Array.isArray(player.members) && player.id < 0;
  return avatar(player.name, player.color, isTeam ? String(-player.id) : '');
}

function membersHtml(player) {
  const members = list(player.members);
  if (members.length === 0) return '';
  return `<div class="members">${members.map((m) =>
    `<div class="member">${avatar(m.name, m.color)}<span class="name">${esc(m.name)}</span></div>`).join('')}</div>`;
}

function dartsHtml(state) {
  const darts = list(state.currentDarts);
  return `<div class="darts">${repeat(Math.max(DARTS_PER_TURN, darts.length), (i) => {
    const dart = darts[i];
    if (!dart) return '<span class="dart empty">–</span>';
    return `<span class="dart${dart.points === 0 ? ' miss' : ''}">${esc(dart.label)}</span>`;
  })}</div>`;
}

const pips = (filled, total) => `<div class="pips">${repeat(total, (i) =>
  `<span class="pip${i < filled ? ' on' : ''}"></span>`)}</div>`;

const livesHtml = (count) => `<div class="lives">${HEART}${Number(count) || 0}</div>`;

function replayAnimation(node, className) {
  node.classList.remove(className);
  // Force un recalcul, sinon retirer puis remettre la classe ne relance rien.
  void node.offsetWidth;
  node.classList.add(className);
}

/**
 * Pose un bloc par joueur, sans retoucher ceux qui n'ont pas changé : une
 * fléchette ne redessine qu'une carte sur huit.
 */
function patchChildren(items) {
  const parent = dom.players;
  while (parent.children.length > items.length) parent.removeChild(parent.lastChild);
  items.forEach((item, i) => {
    let node = parent.children[i];
    if (!node) {
      node = document.createElement('div');
      parent.appendChild(node);
    }
    if (node.className !== item.cls) node.className = item.cls;
    if (node.sourceHtml === item.html) return;
    node.innerHTML = item.html;
    node.sourceHtml = item.html;
    const score = node.querySelector('[data-score]');
    if (score && node.playerId === item.id && node.score !== score.dataset.score) replayAnimation(score, 'bump');
    node.playerId = item.id;
    node.score = score ? score.dataset.score : null;
  });
}

function setLayout(cls, cols, rows) {
  if (dom.players.className !== cls) dom.players.className = cls;
  dom.players.style.setProperty('--cols', cols);
  dom.players.style.setProperty('--rows', rows);
}

// --------------------------------------------------- CARTES : 501, KILLER

/** Jusqu'à 4 joueurs une rangée, puis deux, puis trois et plus. */
function gridFor(count) {
  if (count <= 4) return { cols: count, rows: 1, size: 'l' };
  if (count <= 6) return { cols: 3, rows: 2, size: 'm' };
  if (count <= 8) return { cols: 4, rows: 2, size: 'm' };
  if (count <= 10) return { cols: 5, rows: 2, size: 'm tight' };
  const cols = count <= 12 ? 4 : count <= 15 ? 5 : count <= 24 ? 6 : 8;
  const rows = Math.ceil(count / cols);
  return { cols, rows, size: rows > 3 ? 's dense' : 's' };
}

function renderCards(state) {
  const players = state.players;
  const isKiller = state.mode === 'killer';
  const grid = gridFor(players.length);
  setLayout(`players cards n${players.length} size-${grid.size}${isKiller ? ' killer' : ''}`, grid.cols, grid.rows);

  patchChildren(players.map((player) => {
    const teamTargets = isKiller && Array.isArray(player.members);
    const cls = ['card'];
    if (player.isActive) cls.push('active');
    if (player.isActive && state.bustMessage) cls.push('bust-card');
    if (isKiller && player.isEliminated) cls.push('is-out');
    if (isKiller && player.isKiller && !player.isEliminated) cls.push('killer-on');

    const head = `<div class="head">${grid.size === 'l' ? tagHtml(player) : ''}${playerAvatar(player)}
      <div class="who">${grid.size === 'l' ? '' : tagHtml(player)}<div class="name">${esc(player.name)}</div>${teamTargets ? '' : membersHtml(player)}</div></div>`;

    let body;
    if (teamTargets) {
      body = `<div class="targets">${player.members.map(targetHtml).join('')}</div>`;
    } else if (isKiller) {
      body = `<div class="big">${isSet(player.targetNumber) ? esc(player.targetNumber) : '–'}</div>
        <div class="foot">${killerStatus(player, state)}</div>`;
    } else {
      const score = isSet(player.score) ? player.score : 0;
      body = `<div class="big" data-score="${esc(score)}">${esc(score)}</div>
        <div class="foot">${player.isActive && dartsFitInCard(state) ? dartsHtml(state) : ''}${averages(player, grid.size)}</div>`;
    }
    return { id: player.id, cls: cls.join(' '), html: head + body };
  }));
}

const dartsFitInCard = (state) => state.mode !== 'cricket' && state.mode !== 'killer' && state.players.length <= 10;

function tagHtml(player) {
  return `<div class="tag">${player.isActive ? 'AU LANCER' : ''}</div>`;
}

/** Champs facultatifs, absents des messages de l'ancienne app. */
function averages(player, size) {
  const average = isSet(player.average) ? `Moyenne ${Number(player.average).toFixed(1).replace('.', ',')}` : '';
  const last = isSet(player.lastTurn) ? `Dernière volée ${player.lastTurn}` : '';
  if (size !== 'l') return player.isActive || !average ? '' : `<span class="detail">${average}</span>`;
  return [player.isActive ? '' : last, average].filter(Boolean)
    .map((text) => `<span class="detail">${esc(text)}</span>`).join('');
}

function killerStatus(player, state) {
  if (player.isEliminated) return '<span class="badge out">ÉLIMINÉ</span>';
  if (state.isCompetitive) {
    const lives = Number(isSet(player.lives) ? player.lives : player.touches) || 0;
    return `${livesHtml(lives)}${pips(lives, Math.max(5, lives))}`;
  }
  return `${pips(Number(player.touches) || 0, 3)}${player.isKiller ? '<span class="badge killer">KILLER</span>' : ''}`;
}

/** Un numéro abattu est barré mais reste affiché : son joueur lance toujours. */
function targetHtml(member) {
  return `<div class="target${member.isEliminated ? ' is-out' : ''}">
    <span class="name">${esc(member.name)}</span>
    <span class="big">${isSet(member.targetNumber) ? esc(member.targetNumber) : '–'}</span>
    ${member.isEliminated ? '<span class="badge out">ABATTU</span>' : livesHtml(member.lives)}
  </div>`;
}

// ------------------------------------------------------------- CRICKET

function renderCricket(state) {
  const players = state.players;
  const targets = list(state.cricketTargets).length ? state.cricketTargets : DEFAULT_CRICKET_TARGETS;
  const hits = (player, target) => Math.max(0, Math.min(3, Number((player.marks || {})[target]) || 0));
  // Fermée par tout le monde : la rangée s'efface, elle ne rapporte plus rien.
  const dead = targets.map((target) => players.every((player) => hits(player, target) === 3));

  setLayout(`players cricket n${players.length}${players.length > 6 ? ' tight' : ''}${players[0].members ? ' duo' : ''}`, players.length, 1);

  const targetColumn = {
    id: 'targets',
    cls: 'col col-targets',
    html: `<div class="col-head"></div>${targets.map((t, i) =>
      `<div class="cell${t === 25 ? ' bull' : ''}${dead[i] ? ' dead' : ''}">${t === 25 ? 'Bull' : esc(t)}</div>`).join('')}`,
  };

  patchChildren([targetColumn].concat(players.map((player) => {
    const score = isSet(player.score) ? player.score : 0;
    return {
      id: player.id,
      cls: `col${player.isActive ? ' active' : ''}`,
      html: `<div class="col-head">${tagHtml(player)}
        <div class="col-who">${playerAvatar(player)}<span class="name">${esc(player.name)}</span></div>
        ${membersHtml(player)}
        <div class="score" data-score="${esc(score)}">${esc(score)}</div></div>
        ${targets.map((t, i) => `<div class="cell${dead[i] ? ' dead' : ''}">${MARKS[hits(player, t)]}</div>`).join('')}`,
    };
  })));
}

// --------------------------------------------------------- BAS D'ÉCRAN

function renderFooter(state) {
  let html = '';
  if (state.bustMessage) {
    html = `<div class="bust">${esc(state.bustMessage)}</div>`;
  } else {
    // Au 501, la volée tient dans la carte du joueur tant qu'il y a la place.
    if (!dartsFitInCard(state)) {
      html += `<div class="turn">${avatar(state.activePlayerName, state.activePlayerColor, state.activePlayerInitial)}
        <span class="name">${esc(state.activePlayerName)}</span>${dartsHtml(state)}</div>`;
    }
    const options = list(state.checkout);
    if (options.length) {
      html += `<div class="checkout"><span class="badge">SORTIE</span>${options.map((option, i) =>
        `${i ? '<span class="or">ou</span>' : ''}<span${i ? ' class="alt"' : ''}>${esc(String(option).split(' ').join(' · '))}</span>`).join('')}</div>`;
    }
  }
  if (dom.footer.sourceHtml !== html) {
    dom.footer.innerHTML = html;
    dom.footer.sourceHtml = html;
  }
}

// ------------------------------------------------------------ ANNONCES

function showOverlay(options) {
  clearTimeout(overlayTimer);
  dom.overlayIcon.innerHTML = options.icon;
  dom.overlayTitle.textContent = options.title;
  dom.overlayName.textContent = options.name || '';
  dom.overlaySub.textContent = options.sub || '';
  dom.overlay.dataset.flavor = options.flavor;
  dom.overlay.classList.remove('hidden');
  replayAnimation(dom.overlayCard, 'pop');
  overlayTimer = setTimeout(hideOverlay, options.duration);
}

function hideOverlay() {
  clearTimeout(overlayTimer);
  dom.overlay.classList.add('hidden');
}

const BRAND_CONFETTI = ['#D9B36A', '#F4F1EA', '#4CC38A', '#0F3A2D'];
const GOLD_CONFETTI = ['#D9B36A', '#F0D9A8', '#F4F1EA', '#A9803A'];

function handleEvent(event) {
  // La seconde gerbe du roi ne doit pas tomber sur une autre annonce.
  clearTimeout(encoreTimer);
  switch (event.kind) {
    case 'becameKiller':
      replayAnimation(dom.game, 'quake');
      showOverlay({ icon: EVENT_ICONS.target, title: 'Nouveau killer', name: event.player, flavor: 'killer', duration: 2800 });
      confetti({ count: 60, duration: 2800, fromBottom: true, colors: GOLD_CONFETTI });
      break;

    case 'eliminated':
      replayAnimation(dom.game, 'quake');
      showOverlay({ icon: EVENT_ICONS.out, title: 'Éliminé', name: event.player, flavor: 'gameover', duration: 3400 });
      break;

    case 'victory': {
      // C'est la tablette qui déclare le roi : la télé ne connaît aucune règle.
      const king = !!event.isKing;
      const duration = king ? 5000 : 3800;
      showOverlay({
        icon: king ? EVENT_ICONS.crown : EVENT_ICONS.trophy,
        title: king ? 'Gloire au roi' : 'Victoire',
        name: event.player,
        sub: event.subtitle || (king ? 'Longue vie au roi' : ''),
        flavor: king ? 'king' : 'victory',
        duration,
      });
      confetti({ count: king ? 180 : 130, duration, colors: king ? GOLD_CONFETTI : BRAND_CONFETTI });
      if (king) {
        encoreTimer = setTimeout(() => confetti({ count: 90, duration: 3200, fromBottom: true, colors: GOLD_CONFETTI }), 500);
      }
      break;
    }

    default:
      break;
  }
}

/** Compare l'état reçu au précédent pour déclencher les effets. */
function reactToChanges(state) {
  if (state.bustMessage && (!previous || previous.bustMessage !== state.bustMessage)) {
    replayAnimation(dom.game, 'quake');
  }
  // Le même instantané renvoyé deux fois ne rejoue pas l'annonce.
  if (state.event && (!previous || JSON.stringify(previous.event) !== JSON.stringify(state.event))) {
    handleEvent(state.event);
  }
}

// ----------------------------------------------------------- CONFETTIS

const canvas = el('fx');
const ctx = canvas.getContext('2d');
let particles = [];
let frame = null;
let lastFrame = 0;

function confetti({ count, colors, duration, fromBottom = false }) {
  if (frame === null) {
    canvas.width = window.innerWidth;
    canvas.height = window.innerHeight;
  }
  const { width, height } = canvas;
  const unit = height / 720;
  const dieAt = performance.now() + duration;
  for (let i = 0; i < count; i += 1) {
    particles.push({
      x: Math.random() * width,
      y: fromBottom ? height + 20 : -Math.random() * height * 0.5,
      vx: (Math.random() - 0.5) * 180 * unit,
      vy: (fromBottom ? -(520 + Math.random() * 300) : 90 + Math.random() * 200) * unit,
      gravity: (fromBottom ? 430 : 130) * unit,
      size: (8 + Math.random() * 8) * unit,
      angle: Math.random() * Math.PI,
      spin: (Math.random() - 0.5) * 12,
      color: colors[Math.floor(Math.random() * colors.length)],
      dieAt,
    });
  }
  if (frame === null) {
    lastFrame = performance.now();
    frame = requestAnimationFrame(drawConfetti);
  }
}

/** Mouvement calculé sur le temps écoulé : même vitesse à 20 ou 60 images/s. */
function drawConfetti(now) {
  const dt = Math.max(0, Math.min(0.05, (now - lastFrame) / 1000));
  lastFrame = now;
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  particles = particles.filter((p) => now < p.dieAt && p.y < canvas.height + 40);
  particles.forEach((p) => {
    p.vy += p.gravity * dt;
    p.x += p.vx * dt;
    p.y += p.vy * dt;
    p.angle += p.spin * dt;
    const cos = Math.cos(p.angle);
    const sin = Math.sin(p.angle);
    ctx.setTransform(cos, sin, -sin, cos, p.x, p.y);
    ctx.fillStyle = p.color;
    ctx.fillRect(-p.size / 2, -p.size / 4, p.size, p.size / 2);
  });
  // Plus rien à dessiner : on rend la main plutôt que de tourner à vide.
  frame = particles.length ? requestAnimationFrame(drawConfetti) : null;
}

// ---------------------------------------------------------------- ÉTAT

function showIdle() {
  hideOverlay();
  clearTimeout(encoreTimer);
  particles = [];
  previous = null;
  dom.game.classList.add('hidden');
  dom.idle.classList.remove('hidden');
}

function render(state) {
  if (list(state.players).length === 0) {
    showIdle();
    return;
  }
  dom.idle.classList.add('hidden');
  dom.game.classList.remove('hidden');
  dom.matchTitle.textContent = state.matchTitle || '';
  dom.turnIndex.textContent = state.turnIndex ? `Tour ${state.turnIndex}` : '';
  if (state.mode === 'cricket') renderCricket(state);
  else renderCards(state);
  renderFooter(state);
  reactToChanges(state);
  previous = state;
}

function onMessage(data) {
  let message = data;
  if (typeof data === 'string') {
    try { message = JSON.parse(data); } catch (error) { return; }
  }
  if (!message) return;
  // L'olympiade n'existe plus. L'ancienne app peut encore l'envoyer : la télé
  // montre alors l'écran d'attente, pas une partie périmée.
  if (message.type === 'reset' || message.type === 'olympiad') showIdle();
  else render(message);
}

// ----------------------------------------------------------- DÉMARRAGE

function startCast() {
  const context = cast.framework.CastReceiverContext.getInstance();
  const options = new cast.framework.CastReceiverOptions();
  // Sans ça le Chromecast coupe la session au bout de quelques minutes, faute
  // de lecture média : un tableau de scores ne « joue » rien.
  options.disableIdleTimeout = true;
  options.maxInactivity = 3600;
  context.addCustomMessageListener(NAMESPACE, (event) => onMessage(event.data));
  context.start(options);
}

if (new URLSearchParams(location.search).has('demo')) {
  const script = document.createElement('script');
  script.src = 'demo.js?v=2';
  document.body.appendChild(script);
} else if (typeof cast !== 'undefined' && cast.framework) {
  try {
    startCast();
  } catch (error) {
    console.warn('Contexte Cast indisponible', error);
  }
}
