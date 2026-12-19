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
            && !string.IsNullOrWhiteSpace(stratagemIdentifier)
            && !stratagemIdentifier.StartsWith("strat_gm_", StringComparison.Ordinal)
            && !string.IsNullOrWhiteSpace(connectedHeroIdentifier)
            && !string.Equals(connectedHeroIdentifier, lionIdentifier, StringComparison.Ordinal)
            && factionCommanderIdentifiers != null
            && factionCommanderIdentifiers.Contains(connectedHeroIdentifier);
    }
}
