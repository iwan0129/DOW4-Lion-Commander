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
    public void ProductionOptionIsUnhiddenOnlyWhenAnExistingLimitedModelIsHidden()
    {
        Assert.True(LionProductionOptionVisibility.ShouldUnhide(
            productionModelExists: true,
            isLimitedUnit: true,
            isHidden: true));
        Assert.False(LionProductionOptionVisibility.ShouldUnhide(
            productionModelExists: false,
            isLimitedUnit: true,
            isHidden: true));
        Assert.False(LionProductionOptionVisibility.ShouldUnhide(
            productionModelExists: true,
            isLimitedUnit: false,
            isHidden: true));
        Assert.False(LionProductionOptionVisibility.ShouldUnhide(
            productionModelExists: true,
            isLimitedUnit: true,
            isHidden: false));
    }

    [Fact]
    public void ProductionActorIsCreatedOnlyForSelectedChapterKeepWhenMissing()
    {
        Assert.True(LionProductionOptionActorRegistration.ShouldCreate(
            selectedEntityId: 229,
            registeredEntityId: 229,
            actorAlreadyExists: false));
        Assert.False(LionProductionOptionActorRegistration.ShouldCreate(
            selectedEntityId: 230,
            registeredEntityId: 229,
            actorAlreadyExists: false));
        Assert.False(LionProductionOptionActorRegistration.ShouldCreate(
            selectedEntityId: 229,
            registeredEntityId: 229,
            actorAlreadyExists: true));
    }

    [Fact]
    public void ProductionTemplatePrefersUniqueVisibleLimitedUnitFromSameProvider()
    {
        var candidates = new[]
        {
            new LionProductionOptionTemplateCandidate("1", "unit_spm_commander", true, true, false, true),
            new LionProductionOptionTemplateCandidate("2", "unit_spm_other_player_commander", true, true, false, true),
            new LionProductionOptionTemplateCandidate("1", "unit_spm_lion", true, true, false, true),
            new LionProductionOptionTemplateCandidate("1", "unit_spm_hidden_commander", true, true, false, false),
            new LionProductionOptionTemplateCandidate("1", "unit_spm_building", true, true, true, true),
            new LionProductionOptionTemplateCandidate("1", "unit_spm_infantry", true, false, false, true),
            new LionProductionOptionTemplateCandidate("1", "unit_ork_commander", false, true, false, true)
        };

        Assert.True(LionProductionOptionTemplateSelector.TrySelectUniqueVisibleUnitTemplate(
            candidates,
            "1",
            "unit_spm_lion",
            out var templateIdentifier));
        Assert.Equal("unit_spm_commander", templateIdentifier);
    }

    [Fact]
    public void ProductionTemplateFallsBackToTheOnlyVisibleUnitWhenNoLimitedUnitExists()
    {
        var candidates = new[]
        {
            new LionProductionOptionTemplateCandidate("1", "unit_spm_infantry", true, false, false, true),
            new LionProductionOptionTemplateCandidate("2", "unit_spm_other_player_infantry", true, false, false, true),
            new LionProductionOptionTemplateCandidate("1", "unit_spm_hidden_infantry", true, false, false, false),
            new LionProductionOptionTemplateCandidate("1", "unit_spm_building", true, false, true, true)
        };

        Assert.True(LionProductionOptionTemplateSelector.TrySelectUniqueVisibleUnitTemplate(
            candidates,
            "1",
            "unit_spm_lion",
            out var templateIdentifier));
        Assert.Equal("unit_spm_infantry", templateIdentifier);
    }

    [Fact]
    public void ProductionTemplateUsesTheOnlyVisibleNonLimitedUnitWhenLimitedTemplatesAreAmbiguous()
    {
        var candidates = new[]
        {
            new LionProductionOptionTemplateCandidate("2", "unit_spm_commander_a", true, true, false, true),
            new LionProductionOptionTemplateCandidate("2", "unit_spm_commander_b", true, true, false, true),
            new LionProductionOptionTemplateCandidate("2", "unit_spm_infantry", true, false, false, true)
        };

        Assert.True(LionProductionOptionTemplateSelector.TrySelectUniqueVisibleUnitTemplate(
            candidates,
            "2",
            "unit_spm_lion",
            out var templateIdentifier));
        Assert.Equal("unit_spm_infantry", templateIdentifier);
    }

    [Fact]
    public void ProductionTemplateIsNotGuessedWhenCandidatesAreMissingOrAmbiguous()
    {
        var ambiguousCandidates = new[]
        {
            new LionProductionOptionTemplateCandidate("1", "unit_spm_commander_a", true, true, false, true),
            new LionProductionOptionTemplateCandidate("1", "unit_spm_commander_b", true, true, false, true)
        };

        Assert.False(LionProductionOptionTemplateSelector.TrySelectUniqueVisibleUnitTemplate(
            ambiguousCandidates,
            "1",
            "unit_spm_lion",
            out var ambiguousTemplate));
        Assert.Empty(ambiguousTemplate);
        Assert.False(LionProductionOptionTemplateSelector.TrySelectUniqueVisibleUnitTemplate(
            ambiguousCandidates,
            "2",
            "unit_spm_lion",
            out var missingTemplate));
        Assert.Empty(missingTemplate);

        var otherFactionCandidate = new[]
        {
            new LionProductionOptionTemplateCandidate("1", "unit_ork_commander", false, true, false, true)
        };
        Assert.False(LionProductionOptionTemplateSelector.TrySelectUniqueVisibleUnitTemplate(
            otherFactionCandidate,
            "1",
            "unit_spm_lion",
            out var otherFactionTemplate));
        Assert.Empty(otherFactionTemplate);
    }

    [Fact]
    public void ProductionProviderSelectorChoosesTheProviderForTheSelectedEntity()
    {
        var providers = new[]
        {
            new LionProductionProviderCandidate(1, "2"),
            new LionProductionProviderCandidate(2, "1")
        };

        Assert.True(LionProductionProviderSelector.TrySelectUniqueProvider(
            providers,
            selectedEntityId: 1,
            "1",
            out var selectedProvider));
        Assert.Equal("2", selectedProvider);
    }

    [Fact]
    public void ProductionProviderSelectorDoesNotRedirectAmbiguousOrAlreadySelectedProviders()
    {
        var ambiguousProviders = new[]
        {
            new LionProductionProviderCandidate(1, "2"),
            new LionProductionProviderCandidate(1, "3"),
            new LionProductionProviderCandidate(2, "1")
        };
        Assert.False(LionProductionProviderSelector.TrySelectUniqueProvider(
            ambiguousProviders,
            selectedEntityId: 1,
            "1",
            out var ambiguousProvider));
        Assert.Empty(ambiguousProvider);

        Assert.False(LionProductionProviderSelector.TrySelectUniqueProvider(
            ambiguousProviders,
            selectedEntityId: 1,
            "4",
            out var multipleProviderMatches));
        Assert.Empty(multipleProviderMatches);

        Assert.False(LionProductionProviderSelector.TrySelectUniqueProvider(
            ambiguousProviders,
            selectedEntityId: 1,
            "2",
            out var alreadySelectedProvider));
        Assert.Empty(alreadySelectedProvider);

        Assert.False(LionProductionProviderSelector.TrySelectUniqueProvider(
            ambiguousProviders,
            selectedEntityId: 0,
            "1",
            out var missingEntityProvider));
        Assert.Empty(missingEntityProvider);
    }

    [Fact]
    public void ChapterKeepResolverRequiresTheSpaceMarineFactionAndMatchingDisplayName()
    {
        Assert.True(LionChapterKeepResolver.IsChapterKeep(" Chapter Keep ", isSpaceMarine: true));
        Assert.True(LionChapterKeepResolver.IsChapterKeep("chapter keep", isSpaceMarine: true));
        Assert.False(LionChapterKeepResolver.IsChapterKeep("Chapter Keep", isSpaceMarine: false));
        Assert.False(LionChapterKeepResolver.IsChapterKeep("Fortress", isSpaceMarine: true));
        Assert.False(LionChapterKeepResolver.IsChapterKeep(null!, isSpaceMarine: true));
    }
}
