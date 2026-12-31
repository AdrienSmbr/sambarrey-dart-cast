# Hôte de développement

Affiche les écrans de l'app dans un navigateur, sur une base de démonstration en mémoire.

    dotnet run --project tools/SambarreyDart.DevHost -- --route scoreboard --urls http://localhost:5100
    node tools/SambarreyDart.DevHost/capture.js http://localhost:5100 /tmp/ecran.png "text=Joueurs"

`--empty` part d'une base vide (premier lancement), `--phone` prend le rôle téléphone, `--tv` simule une télé
connectée. L'état vit dans le
serveur : relancer l'hôte remet tout à zéro. Rien n'est jamais publié en ligne.
