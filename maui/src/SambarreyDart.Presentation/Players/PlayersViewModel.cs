using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Players;

/// <summary>Écran Joueurs : la liste, la fiche ouverte, les écritures. Garde sa liste d'une visite à l'autre.</summary>
public sealed class PlayersViewModel
{
    private readonly DartRepository _repository;
    private readonly IDialogService _dialogs;
    private int _refreshVersion;
    private bool _isVisible;
    private bool _isStale = true;
    private bool _isSaving;

    public PlayersViewModel(DartRepository repository, IDialogService dialogs)
    {
        _repository = repository;
        _dialogs = dialogs;
        repository.Changed += OnDataChanged;
    }

    /// <summary>Peut être levé hors du thread d'affichage.</summary>
    public event Action? Changed;

    public bool IsLoaded { get; private set; }

    public IReadOnlyList<PlayerEntity> Players { get; private set; } = [];

    /// <summary>La fiche ouverte ; <c>null</c> si la fenêtre est fermée.</summary>
    public PlayerForm? Form { get; private set; }

    /// <summary>Un autre joueur porte déjà le nom saisi. Simple avertissement : deux personnes peuvent avoir le même prénom.</summary>
    public bool IsNameTaken =>
        Form is { CanSave: true } form
        && PlayerNaming.Capitalize(form.Name) is var name
        && Players.Any(player => player.Id != form.Existing?.Id && string.Equals(player.Name, name, StringComparison.OrdinalIgnoreCase));

    public async Task OnAppearingAsync()
    {
        _isVisible = true;
        if (_isStale) await RefreshAsync();
    }

    public void OnDisappearing()
    {
        _isVisible = false;
        Form = null;
    }

    public void OpenNew() => SetForm(new PlayerForm());

    public void OpenEdit(PlayerEntity player) => SetForm(new PlayerForm(player));

    public void CloseForm() => SetForm(null);

    public async Task SaveAsync()
    {
        if (Form is not { CanSave: true } form || _isSaving) return;
        _isSaving = true;
        try
        {
            var name = PlayerNaming.Capitalize(form.Name);
            if (form.Existing is { } player)
            {
                await _repository.UpdatePlayerAsync(
                    player with { Name = name, AvatarColorHex = form.ColorHex, TurnAnnouncement = form.SavedAnnouncement });
            }
            else
            {
                await _repository.InsertPlayerAsync(name, form.ColorHex, form.SavedAnnouncement);
            }
        }
        finally
        {
            _isSaving = false;
        }
        CloseForm();
    }

    public async Task DeleteAsync(PlayerEntity player)
    {
        var confirmed = await _dialogs.ConfirmAsync(
            $"Supprimer {player.Name} ?",
            "Ses lancers, ses résultats et ses séances d'entraînement seront effacés avec sa fiche. Cette action est définitive.",
            "Supprimer",
            isDestructive: true);
        if (confirmed) await _repository.DeletePlayerAsync(player);
    }

    private void SetForm(PlayerForm? form)
    {
        Form = form;
        Changed?.Invoke();
    }

    private void OnDataChanged(object? sender, DataChangedEventArgs e)
    {
        if (!e.Touches(DartTables.Players)) return;
        _isStale = true;
        if (_isVisible) _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var version = ++_refreshVersion;
        _isStale = false;
        var players = await _repository.GetAllPlayersAsync();
        if (version != _refreshVersion) return;
        Players = players;
        IsLoaded = true;
        Changed?.Invoke();
    }
}
