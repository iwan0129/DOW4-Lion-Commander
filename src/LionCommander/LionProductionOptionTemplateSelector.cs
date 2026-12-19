using System.Collections.Generic;

internal sealed class LionProductionOptionTemplateCandidate
{
    internal LionProductionOptionTemplateCandidate(
        string providerId,
        string identifier,
        bool isSpaceMarineUnit,
        bool isLimitedUnit,
        bool spawnsBuildingInsteadOfUnit,
        bool isVisible)
    {
        ProviderId = providerId;
        Identifier = identifier;
        IsSpaceMarineUnit = isSpaceMarineUnit;
        IsLimitedUnit = isLimitedUnit;
        SpawnsBuildingInsteadOfUnit = spawnsBuildingInsteadOfUnit;
        IsVisible = isVisible;
    }

    internal string ProviderId { get; }
    internal string Identifier { get; }
    internal bool IsSpaceMarineUnit { get; }
    internal bool IsLimitedUnit { get; }
    internal bool SpawnsBuildingInsteadOfUnit { get; }
    internal bool IsVisible { get; }
}

internal static class LionProductionOptionTemplateSelector
{
    internal static bool TrySelectUniqueVisibleUnitTemplate(
        IEnumerable<LionProductionOptionTemplateCandidate> candidates,
        string providerId,
        string lionIdentifier,
        out string templateIdentifier)
    {
        templateIdentifier = string.Empty;
        if (candidates == null || string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(lionIdentifier))
        {
            return false;
        }

        var limitedUnitIdentifiers = new HashSet<string>();
        var nonLimitedUnitIdentifiers = new HashSet<string>();
        foreach (var candidate in candidates)
        {
            if (candidate == null
                || candidate.ProviderId != providerId
                || string.IsNullOrWhiteSpace(candidate.Identifier)
                || candidate.Identifier == lionIdentifier
                || !candidate.IsSpaceMarineUnit
                || candidate.SpawnsBuildingInsteadOfUnit
                || !candidate.IsVisible)
            {
                continue;
            }

            if (!candidate.IsLimitedUnit)
            {
                nonLimitedUnitIdentifiers.Add(candidate.Identifier);
                continue;
            }

            limitedUnitIdentifiers.Add(candidate.Identifier);
        }

        if (limitedUnitIdentifiers.Count == 1)
        {
            foreach (var identifier in limitedUnitIdentifiers)
            {
                templateIdentifier = identifier;
                return true;
            }
        }

        if (nonLimitedUnitIdentifiers.Count != 1)
        {
            return false;
        }

        foreach (var identifier in nonLimitedUnitIdentifiers)
        {
            templateIdentifier = identifier;
            return true;
        }

        return false;
    }
}
