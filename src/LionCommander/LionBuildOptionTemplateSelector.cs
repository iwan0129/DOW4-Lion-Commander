using System;
using System.Collections.Generic;

internal readonly struct LionBuildOptionCandidate
{
    internal LionBuildOptionCandidate(string unitIdentifier, bool spawnsBuildingInsteadOfUnit, float totalCost)
    {
        UnitIdentifier = unitIdentifier;
        SpawnsBuildingInsteadOfUnit = spawnsBuildingInsteadOfUnit;
        TotalCost = totalCost;
    }

    internal string UnitIdentifier { get; }
    internal bool SpawnsBuildingInsteadOfUnit { get; }
    internal float TotalCost { get; }
}

internal static class LionBuildOptionTemplateSelector
{
    // Picks the most expensive unit the Chapter Keep already builds, so the Lion inherits
    // the build time and resource costs of the keep's top-tier unit.
    internal static bool TrySelect(
        IEnumerable<LionBuildOptionCandidate> candidates,
        string lionIdentifier,
        out string templateIdentifier)
    {
        templateIdentifier = string.Empty;
        if (candidates == null || string.IsNullOrWhiteSpace(lionIdentifier))
        {
            return false;
        }

        bool found = false;
        LionBuildOptionCandidate best = default;
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate.UnitIdentifier)
                || candidate.UnitIdentifier == lionIdentifier
                || candidate.SpawnsBuildingInsteadOfUnit)
            {
                continue;
            }

            if (!found
                || candidate.TotalCost > best.TotalCost
                || (candidate.TotalCost == best.TotalCost
                    && string.CompareOrdinal(candidate.UnitIdentifier, best.UnitIdentifier) < 0))
            {
                best = candidate;
                found = true;
            }
        }

        if (found)
        {
            templateIdentifier = best.UnitIdentifier;
        }

        return found;
    }
}
