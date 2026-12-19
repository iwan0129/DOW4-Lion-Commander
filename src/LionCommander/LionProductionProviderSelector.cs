using System;
using System.Collections.Generic;

internal sealed class LionProductionProviderCandidate
{
    internal LionProductionProviderCandidate(int entityId, string providerId)
    {
        EntityId = entityId;
        ProviderId = providerId;
    }

    internal int EntityId { get; }
    internal string ProviderId { get; }
}

internal static class LionProductionProviderSelector
{
    internal static bool TrySelectUniqueProvider(
        IEnumerable<LionProductionProviderCandidate> providers,
        int selectedEntityId,
        string requestedProviderId,
        out string selectedProviderId)
    {
        selectedProviderId = string.Empty;
        if (providers == null
            || selectedEntityId <= 0
            || string.IsNullOrWhiteSpace(requestedProviderId))
        {
            return false;
        }

        var matchingProviders = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in providers)
        {
            if (provider == null
                || string.IsNullOrWhiteSpace(provider.ProviderId)
                || provider.EntityId != selectedEntityId)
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
