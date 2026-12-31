using SambarreyDart.Data.Dao;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests;

/// <summary>
/// Les séances d'entraînement contre une vraie base.
///
/// Seules les séances terminées entrent dans les records et la progression : une séance abandonnée
/// après deux fléchettes donnerait un faux record sur un échantillon qui ne veut rien dire.
/// </summary>
public class TrainingDaoTest : DatabaseTest
{
    private long Session(long playerId, TrainingKind kind, long startedAt, long? endedAt, int score = 0, int darts = 0, int points = 0, int hits = 0, int attempts = 0) =>
        new TrainingDao(Db).InsertSession(
            new TrainingSessionEntity
            {
                PlayerId = playerId, Kind = kind, StartedAt = startedAt, EndedAt = endedAt, Score = score,
                DartsThrown = darts, PointsScored = points, Hits = hits, Attempts = attempts,
            });

    [Fact]
    public async Task Une_seance_ouverte_ne_compte_qu_une_fois_close()
    {
        var adrien = await AddPlayer("Adrien");
        var before = Timestamps.Now();

        var sessionId = await Repository.StartTrainingSessionAsync(adrien, TrainingKind.Scoring20);

        Assert.Empty(await Repository.GetTrainingSessionsAsync(adrien));
        Assert.Equal(0, await Repository.GetTrainingSessionCountAsync(adrien));
        Assert.Equal(1, Count(Db, DartTables.TrainingSessions));

        await Repository.FinishTrainingSessionAsync(sessionId, score: 180, dartsThrown: 9, pointsScored: 180, hits: 7, attempts: 9);

        var session = Assert.Single(await Repository.GetTrainingSessionsAsync(adrien));
        Assert.Equal(sessionId, session.Id);
        Assert.Equal(TrainingKind.Scoring20, session.Kind);
        Assert.True(session.IsFinished);
        Assert.InRange(session.StartedAt, before, Timestamps.Now());
        Assert.InRange(session.EndedAt!.Value, session.StartedAt, Timestamps.Now());
        Assert.Equal((180, 9, 180, 7, 9), (session.Score, session.DartsThrown, session.PointsScored, session.Hits, session.Attempts));
        Assert.Equal(60.0, session.ThreeDartAverage, 3);
        Assert.Equal(1, await Repository.GetTrainingSessionCountAsync(adrien));
    }

    [Fact]
    public async Task Les_seances_reviennent_de_la_plus_recente_a_la_plus_ancienne_joueur_par_joueur()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var old = Session(adrien, TrainingKind.Bobs27, 100, endedAt: 200);
        var recent = Session(adrien, TrainingKind.Checkout, 300, endedAt: 400);
        Session(adrien, TrainingKind.Checkout, 500, endedAt: null);
        Session(laura, TrainingKind.Checkout, 600, endedAt: 700);

        Assert.Equal([recent, old], (await Repository.GetTrainingSessionsAsync(adrien)).Select(session => session.Id));
        Assert.Equal(2, await Repository.GetTrainingSessionCountAsync(adrien));
        Assert.Equal([recent], new TrainingDao(Db).ObserveRecentSessions(adrien, limit: 1).Select(session => session.Id));
    }

    /// <summary>Le dernier et non le meilleur : un palier doit refléter le niveau actuel.</summary>
    [Fact]
    public async Task Le_palier_vient_du_dernier_test_de_niveau_termine()
    {
        var adrien = await AddPlayer("Adrien");
        Assert.Null(await Repository.GetLatestSkillTestAsync(adrien));

        Session(adrien, TrainingKind.SkillTest, 100, endedAt: 200, score: 600);
        var latest = Session(adrien, TrainingKind.SkillTest, 300, endedAt: 400, score: 450);
        Session(adrien, TrainingKind.SkillTest, 500, endedAt: null, score: 900);
        Session(adrien, TrainingKind.Scoring20, 600, endedAt: 700, score: 999);

        var test = await Repository.GetLatestSkillTestAsync(adrien);
        Assert.Equal(latest, test?.Id);
        Assert.Equal(450, test?.Score);
    }

    [Fact]
    public async Task La_meilleure_moyenne_ignore_les_seances_abandonnees_et_sans_flechette()
    {
        var adrien = await AddPlayer("Adrien");
        Assert.Null(await Repository.GetTrainingBestAverageAsync(adrien, TrainingKind.Scoring20));

        Session(adrien, TrainingKind.Scoring20, 100, endedAt: 200, darts: 30, points: 450);
        Session(adrien, TrainingKind.Scoring20, 300, endedAt: 400, darts: 9, points: 171);
        Session(adrien, TrainingKind.Scoring20, 500, endedAt: null, darts: 3, points: 180);
        Session(adrien, TrainingKind.Scoring20, 600, endedAt: 700, darts: 0, points: 0);
        Session(adrien, TrainingKind.SkillTest, 800, endedAt: 900, darts: 3, points: 180);

        Assert.Equal(57.0, (await Repository.GetTrainingBestAverageAsync(adrien, TrainingKind.Scoring20))!.Value, 3);
        Assert.Equal(180.0, (await Repository.GetTrainingBestAverageAsync(adrien, TrainingKind.SkillTest))!.Value, 3);
        Assert.Null(await Repository.GetTrainingBestAverageAsync(adrien, TrainingKind.Checkout));
    }

    [Fact]
    public async Task Le_meilleur_score_est_le_plus_haut_ou_le_plus_bas_selon_l_exercice()
    {
        var adrien = await AddPlayer("Adrien");
        Assert.Null(await Repository.GetTrainingBestScoreAsync(adrien, TrainingKind.Bobs27));
        Assert.Null(await Repository.GetTrainingLowestScoreAsync(adrien, TrainingKind.AroundTheClock));

        Session(adrien, TrainingKind.Bobs27, 100, endedAt: 200, score: -40);
        Session(adrien, TrainingKind.Bobs27, 300, endedAt: 400, score: 127);
        Session(adrien, TrainingKind.Bobs27, 500, endedAt: null, score: 900);
        Session(adrien, TrainingKind.AroundTheClock, 100, endedAt: 200, score: 63);
        Session(adrien, TrainingKind.AroundTheClock, 300, endedAt: 400, score: 41);
        // Un score à 0 n'est pas un record : la séance n'a rien enregistré.
        Session(adrien, TrainingKind.AroundTheClock, 500, endedAt: 600, score: 0);
        Session(adrien, TrainingKind.AroundTheClock, 700, endedAt: null, score: 21);

        Assert.Equal(127, await Repository.GetTrainingBestScoreAsync(adrien, TrainingKind.Bobs27));
        Assert.Equal(41, await Repository.GetTrainingLowestScoreAsync(adrien, TrainingKind.AroundTheClock));
    }

    [Fact]
    public async Task Le_menage_retire_les_seances_abandonnees_du_joueur_et_d_elles_seules()
    {
        var adrien = await AddPlayer("Adrien");
        var laura = await AddPlayer("Laura");
        var finished = Session(adrien, TrainingKind.Bobs27, 100, endedAt: 200);
        Session(adrien, TrainingKind.Bobs27, 300, endedAt: null);
        Session(adrien, TrainingKind.Checkout, 400, endedAt: null);
        Session(laura, TrainingKind.Checkout, 500, endedAt: null);

        await Repository.ClearUnfinishedTrainingSessionsAsync(adrien);

        Assert.Equal(2, Count(Db, DartTables.TrainingSessions));
        Assert.Equal([finished], (await Repository.GetTrainingSessionsAsync(adrien)).Select(session => session.Id));

        await Repository.DeleteTrainingSessionAsync(finished);
        Assert.Empty(await Repository.GetTrainingSessionsAsync(adrien));
        Assert.Equal(1, Count(Db, DartTables.TrainingSessions));
    }
}
