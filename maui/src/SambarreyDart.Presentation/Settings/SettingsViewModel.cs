using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Data.Leaderboard;
using SambarreyDart.Data.Transfer;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Common;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Settings;

/// <summary>Le résultat d'une opération, affiché tel quel.</summary>
public sealed record SettingsNotice(string Text, bool IsError = false);

/// <summary>La rubrique d'où part une opération sur la base : c'est là que son résultat s'affiche.</summary>
public enum SettingsArea { Backup, Cleanup }

/// <summary>Un fichier choisi, en attente de la réponse « fusionner ou remplacer ».</summary>
/// <param name="CanReplace">Faux pour la base brute de l'ancienne app, qui ne peut que se fusionner.</param>
public sealed record PendingImport(string Name, string Path, bool CanReplace);

/// <summary>État de la partie « base de données » et « classement en ligne » des réglages.</summary>
public sealed record SettingsState
{
    public PurgeOptions Options { get; init; } = new();

    /// <summary>Ce que la purge effacerait maintenant ; absent tant que le compte n'est pas fait.</summary>
    public PurgePreview? Preview { get; init; }

    /// <summary>L'opération en cours sur la base, ou null.</summary>
    public string? BusyText { get; init; }

    public PendingImport? Pending { get; init; }

    /// <summary>Le résultat de la dernière opération sur la base, et la rubrique qui l'a lancée.</summary>
    public SettingsNotice? Notice { get; init; }
    public SettingsArea NoticeArea { get; init; }

    public bool IsPublishing { get; init; }
    public SettingsNotice? PublishNotice { get; init; }

    public bool IsBusy => BusyText is not null;

    public bool CanPurge => !IsBusy && Preview is { } preview && Options.Scope switch
    {
        PurgeScope.ThrowsOnly => preview.Throws > 0,
        PurgeScope.Matches => preview.Matches > 0,
        _ => preview.Matches + preview.Players > 0,
    };
}

/// <summary>
/// La base de données et le classement en ligne, vus des réglages : sauvegarde, import, ménage, publication.
///
/// Vit aussi longtemps que l'app : une fusion lancée continue si l'on change d'onglet, et son résultat
/// attend au retour. Les réglages simples (thème, sons…) se lisent directement dans <see cref="IAppPreferences"/>.
/// </summary>
public sealed class SettingsViewModel(
    DartRepository repository,
    DatabaseTransfer transfer,
    ILeaderboardPublisher publisher,
    IDialogService dialogs,
    IClock? clock = null) : ViewModelBase
{
    private readonly IClock _clock = clock ?? SystemClock.Instance;

    private SettingsState _state = new();
    private int _progressPercent;
    private int _previewVersion;
    private bool _isVisible;

    /// <summary>Levé après un import ou une fusion réussis qui ont ajouté au moins une partie.</summary>
    public event Action? MatchesImported;

    public SettingsState State
    {
        get => _state;
        private set => SetProperty(ref _state, value);
    }

    /// <summary>Avancement de l'import, en pourcentage. Change depuis un thread de travail.</summary>
    public int ProgressPercent
    {
        get => _progressPercent;
        private set => SetProperty(ref _progressPercent, value);
    }

    public override Task OnAppearingAsync()
    {
        if (!_isVisible)
        {
            _isVisible = true;
            repository.Changed += OnDataChanged;
        }

        return RefreshPreviewAsync();
    }

    public override Task OnDisappearingAsync()
    {
        _isVisible = false;
        repository.Changed -= OnDataChanged;
        return Task.CompletedTask;
    }

    // ---------------------------------------------------------- SAUVEGARDE

    /// <summary>Exporte la base. <paramref name="share"/> reçoit le nom du fichier et de quoi l'écrire, et
    /// rend faux si l'utilisateur a renoncé.</summary>
    public Task ExportAsync(Func<string, Func<Stream, Task>, Task<bool>> share) =>
        RunAsync(SettingsArea.Backup, "Export en cours…", async () =>
        {
            var shared = await share(DatabaseTransfer.SuggestedFileName(), async output =>
            {
                // Un export raté ne doit pas partir comme s'il était bon : l'exception arrête le partage.
                if (await transfer.ExportAsync(output) is TransferResult.Failure failure)
                {
                    throw new InvalidOperationException(failure.Message);
                }
            });
            return new SettingsNotice(shared ? "Sauvegarde prête : choisissez où l'enregistrer." : "Export annulé, aucun fichier enregistré.");
        });

    // -------------------------------------------------------------- IMPORT

    /// <summary>Un fichier vient d'être choisi : on demande quoi en faire avant d'y toucher.</summary>
    public async Task PrepareImportAsync(string name, string path)
    {
        if (State.IsBusy) return;
        try
        {
            var isDatabase = await Task.Run(() => DatabaseTransfer.IsSqliteFile(path));
            State = State with { Pending = new PendingImport(name, path, CanReplace: !isDatabase), Notice = null };
        }
        catch (Exception error)
        {
            ReportUnreadableFile(error);
        }
    }

    /// <summary>Le fichier n'a pas pu être lu ni même récupéré (iCloud hors ligne, plus de place…).</summary>
    public void ReportUnreadableFile(Exception error) => State = State with
    {
        Notice = new SettingsNotice($"Fichier illisible : {error.Message}", IsError: true),
        NoticeArea = SettingsArea.Backup,
    };

    public void CancelImport() => State = State with { Pending = null };

    /// <summary>Ajoute le contenu du fichier à la base, sans rien effacer ni ajouter deux fois.</summary>
    public async Task MergeAsync()
    {
        if (State.IsBusy || State.Pending is not { } file) return;
        State = State with { Pending = null };

        await RunAsync(SettingsArea.Backup, "Fusion en cours…", async () =>
        {
            var result = await transfer.MergeAsync(file.Path, new PercentProgress(this));
            if (!result.IsSuccess) return new SettingsNotice($"{result.Message} Rien n'a été modifié.", IsError: true);
            if (result.MatchesAdded > 0) MatchesImported?.Invoke();
            return new SettingsNotice(MergeSummary(result));
        });
    }

    /// <summary>Efface tout puis restaure le fichier, après confirmation.</summary>
    public async Task ReplaceAsync()
    {
        if (State.IsBusy || State.Pending is not { CanReplace: true } file) return;
        State = State with { Pending = null };

        var confirmed = await dialogs.ConfirmAsync(
            "Tout remplacer ?",
            "Toutes les données de cet appareil seront effacées, puis remplacées par le contenu du fichier.\n\n"
            + "Cette action est définitive.",
            accept: "Remplacer",
            isDestructive: true);
        if (!confirmed) return;

        await RunAsync(SettingsArea.Backup, "Restauration en cours…", async () =>
        {
            await using var input = File.OpenRead(file.Path);
            if (await transfer.ImportAsync(input, replaceExisting: true, new PercentProgress(this)) is TransferResult.Failure failure)
            {
                return new SettingsNotice($"{failure.Message} Rien n'a été modifié.", IsError: true);
            }

            var content = await repository.PreviewPurgeAsync(new PurgeFilter(), includePlayers: true);
            if (content.Matches > 0) MatchesImported?.Invoke();
            return new SettingsNotice(
                $"Sauvegarde restaurée : {FrenchCount.Of(content.Players, "joueur")}, "
                + $"{FrenchCount.Of(content.Matches, "partie")}, {FrenchCount.Of(content.Throws, "lancer")}.");
        });
    }

    private static string MergeSummary(MergeResult result)
    {
        var parts = new List<string>();
        if (result.MatchesAdded > 0) parts.Add(FrenchCount.Of(result.MatchesAdded, "partie"));
        if (result.ThrowsAdded > 0) parts.Add(FrenchCount.Of(result.ThrowsAdded, "lancer"));
        if (result.PlayersCreated > 0) parts.Add(FrenchCount.Of(result.PlayersCreated, "joueur"));
        if (result.TrainingSessionsAdded > 0)
        {
            parts.Add(FrenchCount.Of(result.TrainingSessionsAdded, "séance d'entraînement", "séances d'entraînement"));
        }

        if (parts.Count == 0) return "Fusion terminée : tout le contenu du fichier était déjà là, rien n'a été ajouté.";

        var known = result.MatchesSkipped > 0
            ? $" {FrenchCount.Of(result.MatchesSkipped, "partie déjà présente", "parties déjà présentes")}, sans doublon."
            : "";
        return $"Fusion terminée. Ajouts : {string.Join(", ", parts)}.{known}";
    }

    // -------------------------------------------------------------- MÉNAGE

    public Task SetScopeAsync(PurgeScope scope) => UpdateOptionsAsync(State.Options with { Scope = scope });

    public Task ToggleGameTypeAsync(GameType type) => UpdateOptionsAsync(State.Options.Toggle(type));

    public Task ToggleOnlyCompletedAsync() =>
        UpdateOptionsAsync(State.Options with { OnlyCompleted = !State.Options.OnlyCompleted });

    public Task ToggleOnlyRecentAsync() =>
        UpdateOptionsAsync(State.Options with { OnlyRecent = !State.Options.OnlyRecent });

    /// <summary>Efface ce qui est coché, après confirmation du compte exact ; deux fois pour tout effacer.</summary>
    public async Task PurgeAsync()
    {
        if (State.IsBusy) return;
        var options = State.Options;
        // Le même filtre pour l'aperçu et la suppression : on efface exactement ce qui a été annoncé.
        var filter = options.ToFilter(_clock.NowMs);
        var preview = await repository.PreviewPurgeAsync(filter, options.Scope == PurgeScope.Everything);

        var confirmed = await dialogs.ConfirmAsync(
            "Confirmer la suppression",
            $"{options.Scope.Description()}\n\nSeront supprimés : {Describe(options.Scope, preview)}.\n\nCette action est définitive.",
            accept: "Supprimer",
            isDestructive: true);
        if (!confirmed) return;

        if (options.Scope == PurgeScope.Everything && !await dialogs.ConfirmAsync(
                "Vraiment tout effacer ?",
                "Il ne restera ni joueur, ni partie, ni statistique, ni séance d'entraînement sur cet appareil. "
                + "Exportez d'abord une sauvegarde si vous avez un doute.",
                accept: "Tout effacer",
                isDestructive: true))
        {
            return;
        }

        await RunAsync(SettingsArea.Cleanup, "Suppression en cours…", async () =>
        {
            switch (options.Scope)
            {
                case PurgeScope.ThrowsOnly:
                    var throws = await repository.PurgeThrowsAsync(filter);
                    return new SettingsNotice($"{FrenchCount.Of(throws, "lancer supprimé", "lancers supprimés")}.");

                case PurgeScope.Matches:
                    var matches = await repository.PurgeMatchesAsync(filter);
                    return new SettingsNotice($"{FrenchCount.Of(matches, "partie supprimée", "parties supprimées")}.");

                default:
                    var allMatches = await repository.PurgeMatchesAsync(filter);
                    var players = await repository.DeleteAllPlayersAsync();
                    return new SettingsNotice(
                        $"Supprimés : {FrenchCount.Of(allMatches, "partie")} et {FrenchCount.Of(players, "joueur")}.");
            }
        });
    }

    public async Task DeleteOrphanPlayersAsync()
    {
        if (State.IsBusy) return;
        var confirmed = await dialogs.ConfirmAsync(
            "Supprimer les joueurs sans partie ?",
            "Les fiches qui n'apparaissent dans aucune partie seront supprimées, avec leurs séances d'entraînement.",
            accept: "Supprimer",
            isDestructive: true);
        if (!confirmed) return;

        await RunAsync(SettingsArea.Cleanup, "Suppression en cours…", async () =>
        {
            var removed = await repository.DeleteOrphanPlayersAsync();
            return new SettingsNotice(
                $"{FrenchCount.Of(removed, "joueur sans partie supprimé", "joueurs sans partie supprimés")}.");
        });
    }

    /// <summary>Le compte annoncé avant de supprimer. Les parties restent quand seuls les lancers partent.</summary>
    public static string Describe(PurgeScope scope, PurgePreview preview)
    {
        var throws = FrenchCount.Of(preview.Throws, "lancer");
        var matches = FrenchCount.Of(preview.Matches, "partie");
        return scope switch
        {
            PurgeScope.ThrowsOnly => $"{throws} dans {matches}",
            PurgeScope.Matches => $"{matches}, {throws}",
            _ => $"{matches}, {throws}, {FrenchCount.Of(preview.Players, "joueur")}",
        };
    }

    // ------------------------------------------------- CLASSEMENT EN LIGNE

    /// <summary>Publie le classement de cet appareil. Un classement en ligne plus riche n'est jamais écrasé.</summary>
    public async Task PublishAsync()
    {
        if (State.IsPublishing) return;
        State = State with { IsPublishing = true, PublishNotice = null };

        SettingsNotice notice;
        try
        {
            var stats = await repository.GetLeaderboardAsync();
            var hits = await repository.GetNumberHitsAsync();
            var players = await Task.Run(() => LeaderboardPayload.Players(stats, hits));
            notice = players.Count == 0
                ? new SettingsNotice("Rien à publier : aucune partie terminée sur cet appareil.", IsError: true)
                : Explain(await publisher.PublishAsync(players));
        }
        catch (Exception error)
        {
            notice = new SettingsNotice($"La publication a échoué : {error.Message}", IsError: true);
        }

        State = State with { IsPublishing = false, PublishNotice = notice };
    }

    private static SettingsNotice Explain(PublishResult result) => result.Status switch
    {
        PublishStatus.Published => new SettingsNotice("C'est publié : le classement en ligne est à jour."),
        PublishStatus.SkippedRemoteIsRicher => new SettingsNotice(
            "Rien n'a été publié, pour ne rien perdre : le classement en ligne contient des parties que cet appareil n'a pas "
            + $"({FrenchCount.Number(result.RemoteGamesPlayed ?? 0)} contre {FrenchCount.Number(result.LocalGamesPlayed ?? 0)}, tous joueurs additionnés). "
            + "Importez d'abord la sauvegarde de l'ancien appareil, puis recommencez.",
            IsError: true),
        PublishStatus.Offline => new SettingsNotice(
            "Pas de connexion à Internet : rien n'a été publié. Vérifiez le Wi-Fi, puis recommencez.", IsError: true),
        PublishStatus.Unauthorized => new SettingsNotice(
            "Le service en ligne a refusé la publication : rien n'a été modifié.", IsError: true),
        _ => new SettingsNotice(
            $"La publication a échoué{(result.Message is null ? "." : $" : {result.Message}")}", IsError: true),
    };

    // -------------------------------------------------------------- OUTILS

    private Task UpdateOptionsAsync(PurgeOptions options)
    {
        State = State with { Options = options };
        return RefreshPreviewAsync();
    }

    private async Task RefreshPreviewAsync()
    {
        var version = ++_previewVersion;
        var options = State.Options;
        var preview = await repository.PreviewPurgeAsync(
            options.ToFilter(_clock.NowMs), includePlayers: options.Scope == PurgeScope.Everything);
        // Une case cochée entre-temps a déjà demandé un compte plus récent.
        if (version == _previewVersion) State = State with { Preview = preview };
    }

    private void OnDataChanged(object? sender, DataChangedEventArgs e)
    {
        // Pendant une opération d'ici, le compte est refait une seule fois, à la fin.
        if (!State.IsBusy && e.Touches(DartTables.Players, DartTables.Matches, DartTables.Throws)) _ = RefreshPreviewAsync();
    }

    private async Task RunAsync(SettingsArea area, string busyText, Func<Task<SettingsNotice>> work)
    {
        if (State.IsBusy) return;
        ProgressPercent = 0;
        State = State with { BusyText = busyText, Notice = null, NoticeArea = area };

        SettingsNotice notice;
        try
        {
            notice = await work();
        }
        catch (Exception error)
        {
            notice = new SettingsNotice(error.Message, IsError: true);
        }

        State = State with { BusyText = null, Notice = notice };
        await RefreshPreviewAsync();
    }

    /// <summary>Ne prévient l'écran que lorsque le pourcentage affiché change.</summary>
    private sealed class PercentProgress(SettingsViewModel owner) : IProgress<double>
    {
        public void Report(double value) => owner.ProgressPercent = (int)(Math.Clamp(value, 0, 1) * 100);
    }
}
