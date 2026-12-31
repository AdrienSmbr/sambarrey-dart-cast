namespace SambarreyDart.Cloud.Tests;

public class FirebaseConfigTests
{
    [Fact]
    public void La_config_par_defaut_est_la_config_web_publique_du_projet()
    {
        var config = FirebaseConfig.Default;

        Assert.Equal("sambarrey-dart", config.ProjectId);
        Assert.Equal("AIzaSyB84B-FNljbXeC1bDeonYIuIXIiP2eNHl8", config.ApiKey);
        Assert.Equal("(default)", config.DatabaseId);
        Assert.True(config.IsValid);
    }

    [Fact]
    public void Les_url_des_api_sont_celles_de_firebase()
    {
        var config = new FirebaseConfig("projet-test", "cle-test");

        Assert.Equal(
            "https://firestore.googleapis.com/v1/projects/projet-test/databases/(default)/documents/leaderboard/current",
            config.DocumentUrl("leaderboard/current"));
        Assert.Equal(
            "https://firestore.googleapis.com/v1/projects/projet-test/databases/(default)/documents:commit",
            config.CommitUrl);
        Assert.Equal(
            "projects/projet-test/databases/(default)/documents/leaderboard/current",
            config.DocumentName("leaderboard/current"));
        Assert.Equal("https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=cle-test", config.SignUpUrl);
        Assert.Equal("https://securetoken.googleapis.com/v1/token?key=cle-test", config.TokenUrl);
    }

    [Theory]
    [InlineData("", "cle")]
    [InlineData("projet", "")]
    [InlineData("   ", "cle")]
    public void Une_config_sans_projet_ou_sans_cle_est_invalide(string projectId, string apiKey)
    {
        Assert.False(new FirebaseConfig(projectId, apiKey).IsValid);
    }

    [Fact]
    public void Les_racines_sont_surchargeables_pour_l_emulateur()
    {
        var config = new FirebaseConfig("projet-test", "cle-test") { FirestoreBaseUrl = "http://localhost:8080/" };

        Assert.Equal(
            "http://localhost:8080/v1/projects/projet-test/databases/(default)/documents:commit",
            config.CommitUrl);
    }
}
