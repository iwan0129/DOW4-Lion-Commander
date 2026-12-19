#nullable disable
using System;
using System.Collections.Generic;

internal sealed class LionDefinition
{
    internal LionDefinition(string identifier, string icon)
    {
        Identifier = identifier;
        Icon = icon;
    }

    internal string Identifier { get; }
    internal string Icon { get; }
}

internal readonly struct LionDefinitionCandidate
{
    internal LionDefinitionCandidate(
        string identifier,
        string displayName,
        bool isSpaceMarine,
        string icon)
    {
        Identifier = identifier;
        DisplayName = displayName;
        IsSpaceMarine = isSpaceMarine;
        Icon = icon;
    }

    internal string Identifier { get; }
    internal string DisplayName { get; }
    internal bool IsSpaceMarine { get; }
    internal string Icon { get; }
}

internal static class LionDefinitionResolver
{
    private const string LionDisplayName = "Lion El'Jonson";

    internal static bool MatchesLionIdentity(string displayName, bool isSpaceMarine)
    {
        return isSpaceMarine
            && string.Equals(displayName?.Trim(), LionDisplayName, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool TryResolve(
        IEnumerable<LionDefinitionCandidate> candidates,
        out LionDefinition definition)
    {
        definition = null;
        if (candidates == null)
        {
            return false;
        }

        LionDefinitionCandidate match = default;
        bool found = false;
        foreach (var candidate in candidates)
        {
            if (!MatchesLionIdentity(candidate.DisplayName, candidate.IsSpaceMarine)
                || string.IsNullOrWhiteSpace(candidate.Identifier)
                || string.IsNullOrWhiteSpace(candidate.Icon))
            {
                continue;
            }

            if (found)
            {
                return false;
            }

            match = candidate;
            found = true;
        }

        if (!found)
        {
            return false;
        }

        definition = new LionDefinition(match.Identifier, match.Icon);
        return true;
    }
}
