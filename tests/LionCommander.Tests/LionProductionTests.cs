using Xunit;

public sealed class LionProductionTests
{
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
    public void BuildOptionTemplateIsTheMostExpensiveKeepUnit()
    {
        var candidates = new[]
        {
            new LionBuildOptionCandidate("unit_spm_chaplainuniq_default", false, 300),
            new LionBuildOptionCandidate("unit_spm_termcptuniq_default", false, 450),
            new LionBuildOptionCandidate("unit_spm_primarch_lion", false, 9999),
            new LionBuildOptionCandidate("structure_spm_upgrade", true, 5000),
            new LionBuildOptionCandidate("unit_spm_infiltrat_default", false, 200)
        };

        Assert.True(LionBuildOptionTemplateSelector.TrySelect(candidates, "unit_spm_primarch_lion", out var template));
        Assert.Equal("unit_spm_termcptuniq_default", template);
    }

    [Fact]
    public void BuildOptionTemplateBreaksCostTiesByIdentifierAndRejectsMissingUnits()
    {
        var tied = new[]
        {
            new LionBuildOptionCandidate("unit_spm_b", false, 300),
            new LionBuildOptionCandidate("unit_spm_a", false, 300)
        };
        Assert.True(LionBuildOptionTemplateSelector.TrySelect(tied, "unit_spm_primarch_lion", out var tiedTemplate));
        Assert.Equal("unit_spm_a", tiedTemplate);

        var onlyLionAndBuildings = new[]
        {
            new LionBuildOptionCandidate("unit_spm_primarch_lion", false, 9999),
            new LionBuildOptionCandidate("structure_spm_upgrade", true, 100)
        };
        Assert.False(LionBuildOptionTemplateSelector.TrySelect(onlyLionAndBuildings, "unit_spm_primarch_lion", out var missing));
        Assert.Empty(missing);
        Assert.False(LionBuildOptionTemplateSelector.TrySelect(null!, "unit_spm_primarch_lion", out var none));
        Assert.Empty(none);
    }

    [Fact]
    public void ChapterKeepResolverRequiresTheSpaceMarineFactionAndMatchingDisplayName()
    {
        Assert.True(LionChapterKeepResolver.IsChapterKeep(" Chapter Keep ", isSpaceMarine: true));
        Assert.True(LionChapterKeepResolver.IsChapterKeep("chapter keep", isSpaceMarine: true));
        Assert.True(LionChapterKeepResolver.IsChapterKeep("Headquarter", isSpaceMarine: true));
        Assert.True(LionChapterKeepResolver.IsChapterKeep(" headquarter ", isSpaceMarine: true));
        Assert.False(LionChapterKeepResolver.IsChapterKeep("Chapter Keep", isSpaceMarine: false));
        Assert.False(LionChapterKeepResolver.IsChapterKeep("Headquarter", isSpaceMarine: false));
        Assert.False(LionChapterKeepResolver.IsChapterKeep("Fortress", isSpaceMarine: true));
        Assert.False(LionChapterKeepResolver.IsChapterKeep(null!, isSpaceMarine: true));
    }
}
