/*
  Parties inventées, pour voir l'écran sans Chromecast ni tablette.

    ?demo=1            une partie de chaque jeu, en boucle
    ?demo=501&n=8      un écran figé : 501, cricket, killer, vies,
                       501-duo, cricket-duo, killer-duo, sortie, perdu
    ?demo=roi          une annonce : killer-event, elimine, victoire, roi

  Tous les messages passent par onMessage(), comme ceux de la vraie tablette.
*/

'use strict';

(function demo() {
  const NAMES = ['Alice', 'Bruno', 'Chloé', 'David', 'Emma', 'Farid', 'Gaëlle', 'Hugo', 'Maximilien', 'Jules', 'Karim', 'Lina',
    'Manon', 'Noé', 'Olga', 'Paul', 'Quentin', 'Rose', 'Sami', 'Théa', 'Ugo', 'Vera', 'Will', 'Yann'];
  const COLORS = ['#7E57C2', '#EC407A', '#26A69A', '#42A5F5', '#FFA726', '#8D6E63', '#66BB6A', '#E53935', '#5C6BC0', '#26C6DA', '#D4E157', '#3F51B5'];
  const TEAM_COLORS = ['#1E88E5', '#E53935', '#43A047', '#FB8C00', '#8E24AA', '#00ACC1'];
  const TARGETS = [20, 19, 18, 17, 16, 15, 25];
  const DARTS = [{ label: 'T20', points: 60 }, { label: 'RATÉ', points: 0 }];

  const person = (i) => ({ id: i + 1, name: NAMES[i % NAMES.length], color: COLORS[i % COLORS.length] });
  const people = (n, extra) => Array.from({ length: n }, (_, i) => Object.assign(person(i), extra(i)));
  const teams = (n, extra, memberExtra) => Array.from({ length: n }, (_, t) => Object.assign({
    id: -(t + 1),
    name: `Équipe ${t + 1}`,
    color: TEAM_COLORS[t % TEAM_COLORS.length],
    members: [t * 2, t * 2 + 1].map((i) => Object.assign(person(i), memberExtra ? memberExtra(i) : {})),
  }, extra(t)));

  function state(mode, matchTitle, players, active, extra) {
    const current = players[active];
    const isTeam = current.id < 0;
    return Object.assign({
      type: 'state', mode, matchTitle, turnIndex: 7, isCompetitive: false,
      activePlayerId: current.id,
      activePlayerName: current.name,
      activePlayerInitial: isTeam ? String(-current.id) : current.name.charAt(0),
      activeTeamNumber: isTeam ? -current.id : null,
      activePlayerColor: current.color,
      activePlayerRemainingScore: mode === 'x01' ? current.score : null,
      checkout: [], bustMessage: null, currentDarts: DARTS,
      players: players.map((p, i) => Object.assign({}, p, { isActive: i === active })),
    }, mode === 'cricket' ? { cricketTargets: TARGETS } : {}, extra);
  }

  const score = (i) => [81, 164, 232, 97, 301, 268, 189, 345, 40, 501][i % 10];
  const marks = (i) => {
    const row = [[3, 3, 2, 1, 0, 0, 1], [3, 1, 3, 0, 2, 0, 0], [3, 3, 0, 3, 0, 1, 0], [3, 0, 1, 0, 0, 3, 2]][i % 4];
    return TARGETS.reduce((all, target, k) => Object.assign(all, { [target]: row[k] }), {});
  };
  const killer = (i) => ({
    targetNumber: (i * 7) % 20 + 1,
    touches: [3, 2, 3, 1, 0, 0][i % 6],
    isKiller: [true, false, true, false, false, false][i % 6],
    isEliminated: i % 6 === 4,
  });
  const lives = (i) => {
    const left = [5, 3, 4, 1, 0, 2][i % 6];
    return { targetNumber: (i * 7) % 20 + 1, touches: left, lives: left, isKiller: false, isEliminated: left === 0 };
  };
  const full = (i) => ({ score: score(i), average: 32.4 + i * 3.1, lastTurn: 26 + i * 7 });

  const scenes = {
    501: (n) => state('x01', '501', people(n, full), 0),
    ancienne: (n) => state('x01', '501', people(n, (i) => ({ score: score(i) })), 0),
    sortie: (n) => state('x01', '501', people(n, full), 0, { checkout: ['T19 D12', 'T15 D18', '20 T11 D14'] }),
    perdu: (n) => state('x01', '501', people(n, full), 1, { bustMessage: 'Bust : score dépassé !' }),
    cricket: (n) => state('cricket', 'Cricket', people(n, (i) => ({ score: [40, 18, 19, 0, 120][i % 5], marks: marks(i) })), 0),
    killer: (n) => state('killer', 'Killer', people(n, killer), 1),
    vies: (n) => state('killer', 'Killer compétitif', people(n, lives), 1, { isCompetitive: true }),
    '501-duo': (n) => state('x01', '501 duo', teams(n, (t) => ({ score: score(t) })), 0),
    'cricket-duo': (n) => state('cricket', 'Cricket duo', teams(n, (t) => ({ score: t * 15, marks: marks(t) })), 1),
    'killer-duo': (n) => state('killer', 'Killer compétitif duo', teams(n, () => ({ lives: 6, isEliminated: false }), (i) => {
      const life = lives(i);
      return { targetNumber: life.targetNumber, lives: life.lives, isEliminated: life.isEliminated };
    }), 0, { isCompetitive: true }),
  };
  const withEvent = (scene, event) => (n) => Object.assign(scenes[scene](n), { event });
  scenes['killer-event'] = withEvent('killer', { kind: 'becameKiller', player: 'Bruno' });
  scenes.elimine = withEvent('killer', { kind: 'eliminated', player: 'Emma' });
  scenes.victoire = withEvent('501-duo', { kind: 'victory', player: 'Équipe 3', subtitle: 'Emma + Farid', isKing: false });
  scenes.roi = withEvent('501', { kind: 'victory', player: 'Alice', subtitle: '', isKing: true });

  const params = new URLSearchParams(location.search);
  const wanted = params.get('demo');
  const count = Math.max(1, Math.min(32, parseInt(params.get('n'), 10) || 4));

  if (scenes[wanted]) {
    onMessage(scenes[wanted](count));
    return;
  }

  // La boucle : chaque jeu, seul puis à plusieurs, avec les annonces.
  const script = [
    () => scenes['501'](4), () => scenes.sortie(4), () => scenes.perdu(4), () => scenes['501'](8),
    () => scenes['501-duo'](4), () => scenes.victoire(4),
    () => scenes.cricket(4), () => scenes.cricket(8), () => scenes['cricket-duo'](3),
    () => scenes.killer(6), () => scenes['killer-event'](6), () => scenes.elimine(6),
    () => scenes.vies(8), () => scenes['killer-duo'](3), () => scenes.roi(4), () => ({ type: 'reset' }),
  ];
  let step = 0;
  const next = () => { onMessage(script[step % script.length]()); step += 1; };
  next();
  setInterval(next, 4500);
}());
