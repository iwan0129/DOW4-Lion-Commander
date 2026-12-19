using System;
using System.Collections.Generic;

// Detects battle slots whose chosen commander is the Lion.
internal static class LionCommanderStratagems
{
    internal static bool IsLionChosen(IEnumerable<string> chosenHeroIdentifiers, string lionIdentifier)
    {
        if (chosenHeroIdentifiers == null || string.IsNullOrWhiteSpace(lionIdentifier))
        {
            return false;
        }

        foreach (var identifier in chosenHeroIdentifiers)
        {
            if (string.Equals(identifier, lionIdentifier, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // Abilities of the other faction commanders. "strat_gm_" entries are God Machines call-ins that the
    // game keeps hidden for every commander, so they are left untouched.
    internal static bool ShouldWhitelist(
        IEnumerable<string> chosenHeroIdentifiers,
        string lionIdentifier,
        string stratagemIdentifier,
        string connectedHeroIdentifier,
        ICollection<string> factionCommanderIdentifiers)
    {
        return IsLionChosen(chosenHeroIdentifiers, lionIdentifier)
            && GetSkipReason(lionIdentifier, stratagemIdentifier, connectedHeroIdentifier, factionCommanderIdentifiers) == null;
    }

    // Why a command point ability offered to the Lion's slot is not granted, or null when it is granted.
    internal static string GetSkipReason(
        string lionIdentifier,
        string stratagemIdentifier,
        string connectedHeroIdentifier,
        ICollection<string> factionCommanderIdentifiers)
    {
        if (string.IsNullOrWhiteSpace(stratagemIdentifier))
        {
            return "no ability identifier";
        }

        if (stratagemIdentifier.StartsWith("strat_gm_", StringComparison.Ordinal))
        {
            return "God Machines call-in hidden for every commander";
        }

        if (string.IsNullOrWhiteSpace(connectedHeroIdentifier))
        {
            return "not tied to a commander (the game grants it to every commander)";
        }

        if (string.Equals(connectedHeroIdentifier, lionIdentifier, StringComparison.Ordinal))
        {
            return "the Lion's own ability";
        }

        if (factionCommanderIdentifiers == null || !factionCommanderIdentifiers.Contains(connectedHeroIdentifier))
        {
            return $"belongs to '{connectedHeroIdentifier}', which is not a Space Marines commander";
        }

        return null;
    }
}
