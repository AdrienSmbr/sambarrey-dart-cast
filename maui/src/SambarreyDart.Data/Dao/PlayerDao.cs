using Microsoft.Data.Sqlite;
using static SambarreyDart.Data.SqliteExtensions;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Dao;

/// <summary>Les fiches joueur. Lectures et écritures synchrones : c'est <see cref="DartRepository"/>
/// qui les sort du thread UI et les sérialise.</summary>
public sealed class PlayerDao
{
    private readonly SqliteConnection _connection;

    public PlayerDao(SqliteConnection connection)
    {
        _connection = connection;
    }

    public PlayerDao(DartDatabase database)
        : this(database.Connection)
    {
    }

    public IReadOnlyList<PlayerEntity> GetAllPlayers() =>
        _connection.Query("SELECT * FROM players ORDER BY name ASC", EntityMappers.Player);

    public PlayerEntity? GetPlayerById(long id) =>
        _connection.QueryFirstOrDefault("SELECT * FROM players WHERE id = :id", EntityMappers.Player, P(":id", id));

    /// <summary>Insère (ou remplace, à identifiant égal) un joueur. Un identifiant à 0 en fait
    /// attribuer un neuf, que la méthode rend.</summary>
    public long InsertPlayer(PlayerEntity player) =>
        _connection.Insert(
            "INSERT OR REPLACE INTO `players` (`id`,`name`,`avatarColorHex`,`createdAt`,`turnAnnouncement`) "
            + "VALUES (nullif(:id, 0),:name,:avatarColorHex,:createdAt,:turnAnnouncement)",
            P(":id", player.Id),
            P(":name", player.Name),
            P(":avatarColorHex", player.AvatarColorHex),
            P(":createdAt", player.CreatedAt),
            P(":turnAnnouncement", player.TurnAnnouncement));

    public void UpdatePlayer(PlayerEntity player) =>
        _connection.Execute(
            "UPDATE OR ABORT `players` SET `name` = :name,`avatarColorHex` = :avatarColorHex,"
            + "`createdAt` = :createdAt,`turnAnnouncement` = :turnAnnouncement WHERE `id` = :id",
            P(":id", player.Id),
            P(":name", player.Name),
            P(":avatarColorHex", player.AvatarColorHex),
            P(":createdAt", player.CreatedAt),
            P(":turnAnnouncement", player.TurnAnnouncement));

    public void DeletePlayer(PlayerEntity player) =>
        _connection.Execute("DELETE FROM `players` WHERE `id` = :id", P(":id", player.Id));
}
