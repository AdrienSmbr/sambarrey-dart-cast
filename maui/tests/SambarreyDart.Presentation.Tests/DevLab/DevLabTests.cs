using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.DevLab;

namespace SambarreyDart.Presentation.Tests.DevLab;

public class DevLabTests
{
    [Fact]
    public void Le_catalogue_ne_garde_que_les_clips_presents()
    {
        var categories = ClipCatalog.Existing(name => name is "sfx_bull" or "voice_num_en_t20" or "voice_laura_became_killer_1");

        Assert.Equal("sfx_bull", Assert.Single(categories[0].Clips).ClipName);
        Assert.Equal(GameSoundExtensions.All.Count, categories[0].ExpectedCount);
        Assert.Equal("triple 20", Assert.Single(categories[2].Clips).Label);
        // Le repli générique se dit avec la voix de la personnalité.
        Assert.Contains(categories, category => category.Clips.Any(clip => clip.ClipName == "voice_laura_became_killer_1"));
        Assert.Equal(3, categories.Sum(category => category.Clips.Count));
    }

    [Fact]
    public void Chaque_nom_de_clip_est_propose_une_seule_fois()
    {
        var names = ClipCatalog.Existing(_ => true).SelectMany(category => category.Clips).Select(clip => clip.ClipName).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void Chaque_intonation_a_sa_phrase_d_essai() =>
        Assert.Equal(Enum.GetValues<VoiceTone>(), DevLabViewModel.SpeechSamples.Select(sample => sample.Tone));

    [Fact]
    public void Le_pave_d_essai_gere_depassement_et_annulation()
    {
        var preview = new KeypadPreview();
        for (var dart = 0; dart < 8; dart++) preview.Throw(20, 3);
        Assert.Equal(21, preview.Remaining);

        preview.Throw(20, 1);
        Assert.NotNull(preview.BustMessage);
        Assert.Equal(21, preview.Remaining);
        Assert.Equal(3, preview.DartsRemaining);

        // Annuler le lancer qui suit un dépassement rend la volée perdue, pas une volée à continuer.
        preview.Throw(20, 1);
        preview.Undo();
        Assert.NotNull(preview.BustMessage);
        Assert.Equal(3, preview.DartsRemaining);

        preview.Undo();
        Assert.Null(preview.BustMessage);
        Assert.Equal(1, preview.DartsRemaining);
        preview.MissTurn();
        Assert.Equal(3, preview.DartsRemaining);
    }
}
