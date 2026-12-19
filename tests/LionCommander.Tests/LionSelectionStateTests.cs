using Xunit;

public sealed class LionSelectionStateTests
{
    [Fact]
    public void SelectionIsTrackedAndClearedPerBattleSlot()
    {
        var selection = new LionSelectionState<int>();

        selection.SelectLion(12);

        Assert.True(selection.IsLionSelected(12));
        Assert.False(selection.IsLionSelected(13));

        selection.Clear(12);

        Assert.False(selection.IsLionSelected(12));
    }

    [Fact]
    public void HeroMappingRequiresLionSelectionAndLionInChosenIdentifiers()
    {
        var selection = new LionSelectionState<int>();
        selection.SelectLion(12);

        Assert.True(selection.ShouldRegisterHero(12, chosenIdentifierIsLion: true));
        Assert.False(selection.ShouldRegisterHero(12, chosenIdentifierIsLion: false));
        Assert.False(selection.ShouldRegisterHero(13, chosenIdentifierIsLion: true));

        selection.Clear(12);

        Assert.False(selection.ShouldRegisterHero(12, chosenIdentifierIsLion: true));
    }
}
