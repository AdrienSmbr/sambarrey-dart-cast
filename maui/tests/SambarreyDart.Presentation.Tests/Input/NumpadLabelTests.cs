using SambarreyDart.Presentation.Input;

namespace SambarreyDart.Presentation.Tests.Input;

public class NumpadLabelTests
{
    [Fact]
    public void Le_triple_n_existe_pas_au_bull()
    {
        Assert.Equal(1, NumpadLabel.BullMultiplier(1));
        Assert.Equal(2, NumpadLabel.BullMultiplier(2));
        Assert.Equal(2, NumpadLabel.BullMultiplier(3));
    }
}
