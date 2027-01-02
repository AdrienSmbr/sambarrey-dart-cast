using SambarreyDart.Ui.Services;

namespace SambarreyDart.Presentation.Tests.Services;

public sealed class DialogServiceTests
{
    private readonly DialogService _dialogs = new();

    [Fact]
    public async Task Un_double_appui_ne_pose_la_question_qu_une_fois()
    {
        var first = _dialogs.ConfirmAsync("Quitter ?", "La séance sera perdue.");
        var second = _dialogs.ConfirmAsync("Quitter ?", "La séance sera perdue.");
        Assert.False(await second);

        _dialogs.Close(true);

        Assert.True(await first);
        Assert.Null(_dialogs.Current);
    }

    [Fact]
    public async Task Deux_questions_differentes_se_suivent()
    {
        var first = _dialogs.ConfirmAsync("Supprimer ?", "Une partie.");
        var second = _dialogs.ConfirmAsync("Vraiment ?", "Tout.");

        _dialogs.Close(false);
        Assert.False(await first);
        Assert.Equal("Vraiment ?", _dialogs.Current!.Title);

        _dialogs.Close(true);
        Assert.True(await second);
    }
}
