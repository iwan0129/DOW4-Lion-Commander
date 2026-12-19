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

    public sealed class LionDefinitionResolverTests
    {
        [Fact]
        public void ResolvesIdentifierAndIconFromUniqueSpaceMarineMetadata()
        {
            var candidates = new[]
            {
                new LionDefinitionCandidate(
                    "hero_lion_renamed_by_patch",
                    "Lion El'Jonson",
                    isSpaceMarine: true,
                    "UnitCardSpriteAtlas$$Square_UnitCard_Lion_After_Rename"),
                new LionDefinitionCandidate(
                    "unit_spm_captain",
                    "Space Marine Captain",
                    isSpaceMarine: true,
                    "UnitCardSpriteAtlas$$Square_UnitCard_Captain"),
                new LionDefinitionCandidate(
                    "unit_necron_lion",
                    "Lion El'Jonson",
                    isSpaceMarine: false,
                    "UnitCardSpriteAtlas$$Square_UnitCard_Necron"),
                new LionDefinitionCandidate(
                    "unit_spm_lion_guard",
                    "Lion El'Jonson Guard",
                    isSpaceMarine: true,
                    "UnitCardSpriteAtlas$$Square_UnitCard_Lion_Guard")
            };

            Assert.True(LionDefinitionResolver.TryResolve(candidates, out var definition));
            Assert.NotNull(definition);
            Assert.Equal("hero_lion_renamed_by_patch", definition.Identifier);
            Assert.Equal("UnitCardSpriteAtlas$$Square_UnitCard_Lion_After_Rename", definition.Icon);
        }

        [Fact]
        public void DoesNotResolveWhenMetadataIsMissingOrAmbiguous()
        {
            var missingMetadata = new[]
            {
                new LionDefinitionCandidate("candidate", "Lion El'Jonson", true, null),
                new LionDefinitionCandidate("candidate", null, true, "icon")
            };
            var ambiguous = new[]
            {
                new LionDefinitionCandidate("candidate-a", "Lion El'Jonson", true, "icon-a"),
                new LionDefinitionCandidate("candidate-b", "Lion El'Jonson", true, "icon-b")
            };

            Assert.False(LionDefinitionResolver.TryResolve(missingMetadata, out var missingDefinition));
            Assert.Null(missingDefinition);
            Assert.False(LionDefinitionResolver.TryResolve(ambiguous, out var ambiguousDefinition));
            Assert.Null(ambiguousDefinition);
            Assert.False(LionDefinitionResolver.TryResolve(null, out var nullDefinition));
            Assert.Null(nullDefinition);
        }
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
