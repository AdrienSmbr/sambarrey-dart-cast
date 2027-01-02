using SambarreyDart.Presentation.Device;

namespace SambarreyDart.Presentation.Tests.Device;

/// <summary>
/// Le profil décide de règles qu'on ne peut pas rattraper plus tard : partie
/// interdite sans Chromecast, classement non publié. Se tromper d'appareil, c'est
/// soit bloquer la tablette, soit laisser un téléphone écraser le classement de
/// la maison.
/// </summary>
public class DeviceProfileTests
{
    private sealed class FakeDevice(double smallest) : IDeviceInfoProvider
    {
        public double SmallestScreenWidth { get; } = smallest;
    }

    [Fact]
    public void Le_seuil_tablette_est_le_600_habituel_et_il_est_inclusif()
    {
        // Valeurs en dur volontairement : reprendre la constante ferait bouger
        // l'attendu avec elle, et le test ne vérifierait plus le seuil choisi.
        Assert.Equal(DeviceProfile.Tablet, DeviceProfiles.Of(600));
        Assert.Equal(DeviceProfile.Phone, DeviceProfiles.Of(599));
        Assert.Equal(DeviceProfile.Phone, DeviceProfiles.Of(599.9));
        Assert.Equal(600, DeviceProfiles.TabletMinWidth);
    }

    [Fact]
    public void Un_vrai_telephone_reste_un_telephone_une_vraie_tablette_reste_une_tablette()
    {
        // Pixel ~411, Galaxy Tab ~800 de plus petit côté, iPad mini 768.
        Assert.Equal(DeviceProfile.Phone, DeviceProfiles.Of(411));
        Assert.Equal(DeviceProfile.Tablet, DeviceProfiles.Of(800));
        Assert.Equal(DeviceProfile.Tablet, DeviceProfiles.Of(768));
    }

    [Fact]
    public void Tourner_un_telephone_n_en_fait_pas_une_tablette()
    {
        // C'est tout l'intérêt du plus petit côté : il ne dépend pas de
        // l'orientation, là où la largeur d'un téléphone couché dépasse
        // largement les 600.
        var phone = new FakeDevice(smallest: 411);

        Assert.Equal(DeviceProfile.Phone, DeviceProfiles.Of(phone));
    }

    [Fact]
    public void Les_deux_roles_se_lisent_dans_les_deux_sens()
    {
        Assert.True(DeviceProfile.Phone.IsPhone());
        Assert.False(DeviceProfile.Phone.IsTablet());
        Assert.True(DeviceProfile.Tablet.IsTablet());
        Assert.False(DeviceProfile.Tablet.IsPhone());
    }
}
