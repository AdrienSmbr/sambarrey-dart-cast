using SambarreyDart.Data.Tests.Support;

namespace SambarreyDart.Data.Tests;

/// <summary>Les réglages de vitesse posés à l'ouverture, sur une base neuve comme à la réouverture.</summary>
public sealed class DatabaseTuningTest
{
    [Fact]
    public void L_ouverture_pose_le_journal_wal_et_l_index_du_classement()
    {
        using var folder = new TempFolder();
        var path = folder.File(DartDatabase.DatabaseName);
        for (var opening = 0; opening < 2; opening++)
        {
            using var db = DartDatabase.Open(path);
            Assert.Equal("wal", db.Connection.Scalar("PRAGMA journal_mode"));
            Assert.Equal(1L, db.Connection.Scalar("PRAGMA synchronous"));
            Assert.Equal(
                1L,
                db.Connection.Scalar(
                    "SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = $name",
                    new SqlParameter("$name", DartDatabase.StatsIndexName)));
        }
    }
}
