using System.Net;
using System.Net.Sockets;
using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;

namespace SambarreyDart.Presentation.Scoreboard;

/// <summary>
/// Fenêtre de connexion à la télé : dernière télé en tête, puis celles du réseau au fil de leur
/// découverte, puis la saisie d'une adresse. À utiliser depuis le thread d'affichage.
/// </summary>
public sealed class CastPanel(ICastScoreboard cast) : IDisposable
{
    private readonly List<CastDevice> _found = [];
    private CancellationTokenSource? _search;

    /// <summary>Levé quand il faut redessiner ; peut l'être hors du thread d'affichage.</summary>
    public event Action? Changed;

    public bool IsOpen { get; private set; }

    public bool IsSearching { get; private set; }

    /// <summary>Dernière télé utilisée.</summary>
    public CastDevice? LastDevice { get; private set; }

    /// <summary>Télés trouvées sur le réseau, sans la dernière utilisée, déjà proposée en tête.</summary>
    public IReadOnlyList<CastDevice> Others { get; private set; } = [];

    /// <summary>Nom de la télé visée par la connexion en cours ou la dernière tentative.</summary>
    public string? TargetName { get; private set; }

    /// <summary>Ce qui n'a pas marché, en clair ; null si tout va bien.</summary>
    public string? Error { get; private set; }

    public bool IsManualEntryVisible { get; private set; }

    public string ManualAddress { get; set; } = "";

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        IsManualEntryVisible = false;
        TargetName = cast.DeviceName;
        LastDevice = cast.LastDevice;
        Error = cast.State == CastConnectionState.Error ? FailureOf(TargetName) : null;
        if (cast.State is CastConnectionState.Disconnected or CastConnectionState.Error) _ = SearchAsync();
        else Changed?.Invoke();
    }

    public void Close()
    {
        IsOpen = false;
        StopSearch();
        Changed?.Invoke();
    }

    public async Task SearchAsync()
    {
        StopSearch();
        var search = _search = new CancellationTokenSource();
        _found.Clear();
        Others = [];
        IsSearching = true;
        Changed?.Invoke();

        // Progress ramène chaque télé trouvée sur le thread d'affichage.
        var progress = new Progress<CastDevice>(device =>
        {
            if (_search == search) Add(device);
        });
        var devices = await cast.DiscoverAsync(progress, search.Token);
        if (_search != search) return;

        foreach (var device in devices) Add(device);
        IsSearching = false;
        Changed?.Invoke();
    }

    public async Task ConnectAsync(CastDevice device)
    {
        StopSearch();
        Error = null;
        TargetName = device.Name;
        Changed?.Invoke();

        var isConnected = await cast.ConnectAsync(device);
        if (TargetName != device.Name || cast.State == CastConnectionState.Connecting) return;

        if (isConnected)
        {
            Close();
            return;
        }

        // Une connexion annulée ne laisse pas d'erreur.
        if (cast.State == CastConnectionState.Error) Error = FailureOf(device.Name);
        LastDevice = cast.LastDevice;
        Changed?.Invoke();
    }

    public void ShowManualEntry()
    {
        IsManualEntryVisible = true;
        Changed?.Invoke();
    }

    public Task ConnectManuallyAsync()
    {
        if (ParseAddress(ManualAddress) is { } address)
        {
            return ConnectAsync(CastDevice.FromHost($"Télé {address}", address));
        }

        Error = "Cette adresse n'est pas valable. Elle ressemble à 192.168.1.20.";
        Changed?.Invoke();
        return Task.CompletedTask;
    }

    /// <summary>Coupe la liaison, ou annule la connexion en cours.</summary>
    public async Task DisconnectAsync()
    {
        TargetName = null;
        Error = null;
        await cast.DisconnectAsync();
        if (IsOpen) await SearchAsync();
    }

    public void Dispose() => StopSearch();

    /// <summary>Adresse IPv4 saisie à la main ; la virgule du pavé numérique français vaut un point.</summary>
    public static string? ParseAddress(string? text)
    {
        var address = (text ?? "").Trim().Replace(',', '.');
        return address.Split('.').Length == 4
            && IPAddress.TryParse(address, out var parsed)
            && parsed.AddressFamily == AddressFamily.InterNetwork
                ? parsed.ToString()
                : null;
    }

    private static string FailureOf(string? name) =>
        $"Connexion impossible à {name ?? "la télé"}. Vérifiez qu'elle est allumée et sur le même Wi-Fi.";

    private void Add(CastDevice device)
    {
        if (_found.Any(known => known.Id == device.Id)) return;
        _found.Add(device);
        Others = _found.Where(found => found.Id != LastDevice?.Id).ToList();
        Changed?.Invoke();
    }

    private void StopSearch()
    {
        _search?.Cancel();
        _search = null;
        IsSearching = false;
    }
}
