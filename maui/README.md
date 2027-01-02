# Sambarrey Dart

L'app de fléchettes, pour l'iPad mini 2 (iOS 12.5) et Android : 301, 501, 701, Cricket, Killer, entraînement,
statistiques, affichage sur la télé par Chromecast et classement en ligne.

.NET 10, MAUI Blazor : tous les écrans vivent dans une seule vue web. La racine du dépôt est autre chose : la page
affichée par la télé et le classement en ligne, publiés tels quels par GitHub Pages.

| Dossier | Contenu |
| --- | --- |
| `src/SambarreyDart.Domain` | Règles des jeux, statistiques, entraînement. Aucune dépendance. |
| `src/SambarreyDart.Data` | Base SQLite, export et import. |
| `src/SambarreyDart.Cast` | Protocole Chromecast et recherche des télés sur le réseau. |
| `src/SambarreyDart.Cloud` | Classement en ligne (Firestore). |
| `src/SambarreyDart.Presentation` | Logique des écrans, sons et voix. |
| `src/SambarreyDart.Ui` | Écrans Blazor et styles. |
| `src/SambarreyDart.App` | L'app iOS et Android. |
| `tools/SambarreyDart.DevHost` | Les mêmes écrans dans un navigateur, sur une base de démonstration. |

## Développer

Les écrans et les tests n'ont besoin que du SDK .NET 10, sur n'importe quel système. Depuis `maui/` :

    dotnet run --project tools/SambarreyDart.DevHost -- --urls http://localhost:5100
    for projet in Domain Data Cast Cloud Presentation; do dotnet test tests/SambarreyDart.$projet.Tests; done

L'app elle-même demande un Mac avec Xcode et `dotnet workload install maui`. Pour Android :

    dotnet build src/SambarreyDart.App -f net10.0-android -c Release

À respecter pour l'iPad mini 2 :

- aucune API iOS 13 ou plus récente sans vérification de version, et pas de `Shell`, qui plante sous iOS 12 ;
- CSS et JavaScript limités à Safari 12 : pas de `gap` sur une flexbox, d'`aspect-ratio` ni d'`inset` ;
- `wwwroot/js/blazor.webview.ios12.js` est le script de MAUI 10.0.110 converti pour Safari 12. À refaire à chaque
  mise à jour de MAUI.

Les clips au nom des joueurs ne sont pas dans ce dépôt public. L'app les prend dans
`src/SambarreyDart.App/Resources/Raw/sons-prives` s'ils y sont, et fonctionne sans.

## Installer sur l'iPad, une fois par an

Apple limite cette signature à un an. Passé la date, l'app ne s'ouvre plus tant qu'elle n'est pas réinstallée.

1. La première fois, créer `tools/installer-ipad.local`, que git ignore, avec deux lignes : `DART_EQUIPE=` (équipe
   Apple) et `DART_IPAD_UDID=` (identifiant de l'iPad). Installer aussi `ios-deploy` (`brew install ios-deploy`).
2. Par précaution, exporter les données : Réglages, Sauvegarde, Exporter.
3. Brancher l'iPad au Mac et le déverrouiller. Le compte Apple développeur doit être actif et connecté dans Xcode.
4. Lancer `tools/installer-ipad.sh`. Il compile, signe, installe, puis affiche la prochaine date limite.

**Ne pas supprimer l'app de l'iPad** : la réinstaller par-dessus garde les joueurs et les parties, la supprimer les
efface.

## Reprendre les parties de l'ancienne app

1. Sur l'ancienne tablette, dans les réglages de l'ancienne app, exporter la base. On obtient un fichier `.sql`.
2. L'envoyer sur l'iPad, par exemple dans l'app Fichiers.
3. Dans la nouvelle app : Réglages, Sauvegarde, Importer, puis choisir de fusionner ou de remplacer. Fusionner garde
   les parties déjà jouées sur l'iPad.

La base brute de l'ancienne app (`.db`), récupérée par câble, s'importe aussi, seulement en fusion.

Tant que cet import n'a pas ramené au moins autant de parties que l'ancien classement en ligne, l'iPad ne publie rien :
le classement en ligne ne peut pas être remplacé par un plus pauvre. Les anciens totaux restent visibles dans
Classement, « Avant l'iPad ».

## Appareils récents

Compilée ainsi, l'app se ferme au lancement sous iOS 27, qui exige la gestion des scènes (`UIScene`). L'iPad mini 2
n'est pas concerné. Pour un iPhone ou un iPad récent, il faudra une compilation à part avec un `SceneDelegate` MAUI et
`UIApplicationSceneManifest` dans `Info.plist`, sans toucher à celle de l'iPad mini 2.
