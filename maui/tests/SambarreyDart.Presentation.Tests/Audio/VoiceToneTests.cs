using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Tests.Audio;

public class VoiceToneTests
{
    [Theory]
    [InlineData(VoiceTone.Normal, 1.0, 1.0, 1.0)]
    [InlineData(VoiceTone.Shout, 1.6, 1.35, 1.0)]
    [InlineData(VoiceTone.Whisper, 0.75, 0.8, 0.28)]
    [InlineData(VoiceTone.Cry, 1.45, 0.72, 0.85)]
    [InlineData(VoiceTone.Laugh, 1.5, 1.15, 0.95)]
    [InlineData(VoiceTone.Excited, 1.3, 1.2, 1.0)]
    [InlineData(VoiceTone.Solemn, 0.8, 0.85, 1.0)]
    [InlineData(VoiceTone.Disappointed, 0.85, 0.9, 0.9)]
    [InlineData(VoiceTone.Surprised, 1.55, 1.1, 1.0)]
    public void Chaque_intonation_garde_ses_reglages_d_origine(
        VoiceTone tone,
        double pitch,
        double speechRate,
        double volume)
    {
        Assert.Equal(new VoiceToneProfile(pitch, speechRate, volume), tone.Profile());
        Assert.Equal(pitch, tone.Pitch());
        Assert.Equal(speechRate, tone.SpeechRate());
        Assert.Equal(volume, tone.Volume());
    }

    [Fact]
    public void Toutes_les_intonations_sont_reglees()
    {
        Assert.Equal(Enum.GetValues<VoiceTone>(), VoiceToneExtensions.All);
        Assert.Equal(9, VoiceToneExtensions.All.Count);
    }

    [Fact]
    public void Une_annonce_est_neutre_et_sans_clip_par_defaut()
    {
        var announcement = new Announcement("Au tour de Zoé");

        Assert.Equal(VoiceTone.Normal, announcement.Tone);
        Assert.Null(announcement.VoiceClipName);
    }
}
