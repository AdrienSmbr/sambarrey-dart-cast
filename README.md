# Sambarrey Dart : télé et classement

Deux pages statiques servies par GitHub Pages depuis la racine de `main`.
**Tout ce qui arrive sur `main` est en ligne aussitôt.**

| Page | Fichiers | Rôle |
|---|---|---|
| Affichage télé | `index.html`, `receiver.js`, `styles.css` | Page réceptrice Chromecast (application `05B8B88B`) |
| Classement | `leaderboard/` | Lecture en direct du document Firestore `leaderboard/current` |

Aucune règle de jeu, aucun nom ni score réel dans ce dépôt : il est public.

## Voir les pages sans matériel

```bash
python3 -m http.server 4173
```

- <http://localhost:4173/?demo=1> : une partie de chaque jeu, en boucle.
- `?demo=501&n=8` : un écran figé, à 8 joueurs. Écrans disponibles : `501`, `sortie`,
  `perdu`, `cricket`, `killer`, `vies`, `501-duo`, `cricket-duo`, `killer-duo`,
  `killer-event`, `elimine`, `victoire`, `roi`, et `ancienne` (sans les champs facultatifs).
- <http://localhost:4173/leaderboard/?demo> : joueurs inventés. `?demo=ancien` : les mêmes,
  sans les statistiques les plus récentes.

## Messages reçus par la télé

Canal `urn:x-cast:com.sambarrey.dart`. L'application envoie un instantané complet
à chaque changement ; la page ne calcule rien. L'ancienne app Android utilise la
même page : un champ existant ne change pas, un champ nouveau reste facultatif.

`{ "type": "reset" }` ramène l'écran d'attente. `{ "type": "state", ... }` affiche la partie :

| Champ | Rôle |
|---|---|
| `mode` | `x01`, `cricket` ou `killer` |
| `matchTitle`, `turnIndex` | Titre et numéro du tour |
| `isCompetitive` | Killer compétitif : des vies plutôt que trois touches |
| `activePlayerName`, `activePlayerInitial`, `activePlayerColor` | Joueur ou équipe au lancer |
| `currentDarts` | Volée en cours : `{ "label": "T20", "points": 60 }` ; `points` à 0 = raté |
| `checkout` | Sorties possibles, la meilleure en premier : `["T20 D20"]` |
| `bustMessage` | Message de volée perdue, ou `null` |
| `cricketTargets` | Cibles, dans l'ordre d'affichage (25 = bull) |
| `players[]` | `id`, `name`, `color`, `isActive`, puis selon le jeu `score`, `marks`, `targetNumber`, `touches`, `lives`, `isKiller`, `isEliminated` |
| `players[].members` | Équipes seulement (`id` négatif) : `id`, `name`, `color`, et au Killer `targetNumber`, `lives`, `isEliminated` |
| `players[].average`, `players[].lastTurn` | **Facultatifs** (501) : moyenne par volée et total de la dernière volée, deux nombres |
| `event` | Facultatif : `{ "kind": "becameKiller" / "eliminated" / "victory", "player": "…", "subtitle": "…", "isKing": false }` |

Un même `event` renvoyé deux fois de suite ne rejoue pas l'annonce. Les messages
`olympiad` de l'ancienne app sont reconnus et ramènent l'écran d'attente.
