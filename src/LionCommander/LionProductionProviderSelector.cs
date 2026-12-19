using System;
using System.Collections.Generic;

internal sealed class LionProductionProviderCandidate
{
    internal LionProductionProviderCandidate(string providerId, string battleSlotId)
    {
        ProviderId = providerId;
        BattleSlotId = battleSlotId;
    }

    internal string ProviderId { get; }
    internal string BattleSlotId { get; }
}

internal static class LionProductionProviderSelector
{
    internal static bool TrySelectUniqueProvider(
        IEnumerable<LionProductionProviderCandidate> providers,
        IEnumerable<string> selectedBattleSlotIds,
        string requestedProviderId,
        out string selectedProviderId)
    {
        selectedProviderId = string.Empty;
        if (providers == null
            || selectedBattleSlotIds == null
            || string.IsNullOrWhiteSpace(requestedProviderId))
        {
            return false;
        }

        var selectedSlots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var battleSlotId in selectedBattleSlotIds)
        {
            if (!string.IsNullOrWhiteSpace(battleSlotId))
            {
                selectedSlots.Add(battleSlotId);
            }
        }

        if (selectedSlots.Count != 1)
        {
            return false;
        }

        string selectedBattleSlotId = string.Empty;
        foreach (var battleSlotId in selectedSlots)
        {
            selectedBattleSlotId = battleSlotId;
            break;
        }

        var matchingProviders = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in providers)
        {
            if (provider == null
                || string.IsNullOrWhiteSpace(provider.ProviderId)
                || !string.Equals(
                    provider.BattleSlotId,
                    selectedBattleSlotId,
                    StringComparison.Ordinal))
            {
                continue;
            }

            if (string.Equals(
                    provider.ProviderId,
                    requestedProviderId,
                    StringComparison.Ordinal))
            {
                return false;
            }

            matchingProviders.Add(provider.ProviderId);
            if (matchingProviders.Count > 1)
            {
                return false;
            }
        }

        if (matchingProviders.Count != 1)
        {
            return false;
        }

        foreach (var providerId in matchingProviders)
        {
            selectedProviderId = providerId;
            return true;
        }

        return false;
    }
}
